mergeInto(LibraryManager.library, {
  $AzureBgm__deps: ['$WEBAudio'],
  $AzureBgm__postset: 'AzureBgm.watchSite();',
  $AzureBgm: {
    siteMuted: false,
    siteTimer: 0,
    silenced: [],
    // Unity Play's speaker button only reaches sounds made by Unity's audio context: music (<audio>) and films go on.
    watchSite: function () {
      if (typeof window === 'undefined') return;
      window.addEventListener('message', function (e) {
        var event = e.origin === 'https://play.unity.com' && e.data && e.data.event;
        if (event !== 'mute.enable' && event !== 'mute.disable') return;
        AzureBgm.siteMuted = event === 'mute.enable';
        AzureBgm.applySiteMute();
        clearInterval(AzureBgm.siteTimer);
        if (AzureBgm.siteMuted) AzureBgm.siteTimer = setInterval(AzureBgm.applySiteMute, 250);
      });
    },
    applySiteMute: function () {
      var off = AzureBgm.siteMuted;
      if (AzureBgm.audio) AzureBgm.audio.muted = off;
      if (AzureBgm.old) AzureBgm.old.audio.muted = off;
      if (off && typeof videoInstances === 'object')
        for (var id in videoInstances) {
          var film = videoInstances[id];
          if (film && !film.muted) { film.muted = true; AzureBgm.silenced.push(film); }
        }
      if (!off) AzureBgm.silenced.splice(0).forEach(function (film) { film.muted = false; });
    },
    audio: null,
    paused: false,
    hidden: false,
    watching: false,
    retryOnInput: null,
    volume: 1,
    gain: 1,
    ramp: 0,
    old: null,
    canFade: null,
    nativeVolume: null,
    ctx: null,
    gainNode: null,
    sourceNode: null,
    // Music stops while the tab/app is hidden (phones keep playing otherwise) and continues
    // when it comes back, unless the game itself paused it meanwhile.
    watchVisibility: function () {
      if (this.watching) return;
      this.watching = true;
      document.addEventListener('visibilitychange', function () {
        AzureBgm.hidden = document.visibilityState === 'hidden';
        if (!AzureBgm.audio) return;
        if (AzureBgm.hidden) { AzureBgm.clearRetry(); AzureBgm.dropOld(); AzureBgm.audio.pause(); }
        else AzureBgm.resume();
      });
    },
    hasNativeVolume: function () {
      if (this.nativeVolume === null) {
        var probe = new Audio();
        probe.volume = 0.5;
        this.nativeVolume = Math.abs(probe.volume - 0.5) < 0.01;
      }
      return this.nativeVolume;
    },
    // Always Unity's own context, never a second one: Unity Play joins every sound to the context created last, so with
    // two of them each new game sound fails ("cannot connect to an AudioNode belonging to a different audio context").
    ensureWebAudio: function () {
      return this.ctx = WEBAudio.audioContext || null;
    },
    attachGain: function (audio) {
      if (this.hasNativeVolume()) return null;
      var ctx = this.ensureWebAudio();
      if (!ctx) return null;
      try {
        var src = ctx.createMediaElementSource(audio);
        var gn = ctx.createGain();
        gn.gain.value = this.volume * this.gain;
        src.connect(gn);
        gn.connect(ctx.destination);
        return { source: src, gain: gn };
      } catch (e) {
        return null;
      }
    },
    // iOS ignores audio.volume, so route through Web Audio GainNode when available.
    fades: function () {
      if (this.canFade === null) {
        this.canFade = this.hasNativeVolume() || !!WEBAudio.audioContext;
      }
      return this.canFade;
    },
    apply: function () {
      var v = Math.min(1, Math.max(0, this.volume * this.gain));
      if (this.gainNode) this.gainNode.gain.value = v;
      else if (this.audio) this.audio.volume = v;
    },
    release: function (audio, nodes) {
      audio.pause();
      audio.removeAttribute('src');
      audio.load();
      if (nodes) {
        try { nodes.source.disconnect(); } catch (e) {}
        try { nodes.gain.disconnect(); } catch (e) {}
      }
    },
    dropOld: function () {
      if (!this.old) return;
      clearInterval(this.old.timer);
      this.release(this.old.audio, this.old.nodes);
      this.old = null;
    },
    fadeOld: function () {
      var audio = this.audio;
      if (!audio) return;
      var currentVol = this.gainNode ? this.gainNode.gain.value : audio.volume;
      if (!this.fades() || audio.paused || this.hidden || currentVol < 0.002) { this.stop(); return; }
      this.clearRetry();
      clearInterval(this.ramp);
      var nodes = this.gainNode ? { source: this.sourceNode, gain: this.gainNode } : null;
      this.audio = null;
      this.gainNode = null;
      this.sourceNode = null;
      this.dropOld();
      var from = currentVol, begun = performance.now(), old = { audio: audio, nodes: nodes };
      old.timer = setInterval(function () {
        var left = 1 - (performance.now() - begun) / 600;
        if (left > 0) {
          if (old.nodes) old.nodes.gain.gain.value = from * left;
          else audio.volume = from * left;
        }
        else if (AzureBgm.old === old) AzureBgm.dropOld();
      }, 30);
      this.old = old;
    },
    fadeIn: function () {
      clearInterval(this.ramp);
      if (!this.fades()) { this.gain = 1; this.apply(); return; }
      var audio = this.audio;
      this.gain = 0;
      this.apply();
      // From the moment it is heard, not while it downloads or waits for the first click.
      audio.addEventListener('playing', function () {
        if (AzureBgm.audio !== audio) return;
        var begun = performance.now();
        clearInterval(AzureBgm.ramp);
        AzureBgm.ramp = setInterval(function () {
          AzureBgm.gain = Math.min(1, (performance.now() - begun) / 500);
          AzureBgm.apply();
          if (AzureBgm.gain >= 1) clearInterval(AzureBgm.ramp);
        }, 30);
      }, { once: true });
    },
    clearRetry: function () {
      if (!this.retryOnInput) return;
      window.removeEventListener('pointerdown', this.retryOnInput, true);
      window.removeEventListener('keydown', this.retryOnInput, true);
      this.retryOnInput = null;
    },
    resume: function () {
      var audio = this.audio;
      if (!audio || this.paused || this.hidden) return;
      this.clearRetry();
      if (this.ctx && this.ctx.state === 'suspended') this.ctx.resume().catch(function () {});
      audio.play().catch(function (error) {
        if (AzureBgm.audio !== audio || AzureBgm.paused) return;
        if (error.name !== 'NotAllowedError') {
          if (error.name !== 'AbortError') console.warn('Azure Dreams music:', error);
          return;
        }
        if (AzureBgm.retryOnInput) return;
        AzureBgm.retryOnInput = function () { AzureBgm.resume(); };
        window.addEventListener('pointerdown', AzureBgm.retryOnInput, true);
        window.addEventListener('keydown', AzureBgm.retryOnInput, true);
      });
    },
    stop: function () {
      this.clearRetry();
      clearInterval(this.ramp);
      this.dropOld();
      if (!this.audio) return;
      var audio = this.audio;
      var nodes = this.gainNode ? { source: this.sourceNode, gain: this.gainNode } : null;
      this.audio = null;
      this.gainNode = null;
      this.sourceNode = null;
      this.release(audio, nodes);
    }
  },
  AzureBgmPlay__deps: ['$AzureBgm'],
  AzureBgmPlay: function (url, volume, loop) {
    AzureBgm.fadeOld();
    AzureBgm.watchVisibility();
    var audio = new Audio();
    audio.crossOrigin = 'anonymous';
    AzureBgm.audio = audio;
    AzureBgm.paused = false;
    audio.preload = 'none';
    audio.loop = !!loop;
    audio.muted = AzureBgm.siteMuted;
    AzureBgm.volume = Math.min(1, Math.max(0, volume));
    var nodes = AzureBgm.attachGain(audio);
    AzureBgm.sourceNode = nodes ? nodes.source : null;
    AzureBgm.gainNode = nodes ? nodes.gain : null;
    AzureBgm.fadeIn();
    audio.src = UTF8ToString(url);
    AzureBgm.resume();
  },
  AzureBgmSetVolume__deps: ['$AzureBgm'],
  AzureBgmSetVolume: function (volume) {
    AzureBgm.volume = Math.min(1, Math.max(0, volume));
    AzureBgm.apply();
  },
  AzureBgmPause__deps: ['$AzureBgm'],
  AzureBgmPause: function (pause) {
    AzureBgm.paused = !!pause;
    if (pause) AzureBgm.dropOld();
    if (!AzureBgm.audio) return;
    if (pause) {
      AzureBgm.clearRetry();
      AzureBgm.audio.pause();
    } else AzureBgm.resume();
  },
  AzureBgmStop__deps: ['$AzureBgm'],
  AzureBgmStop: function () { AzureBgm.stop(); }
});

