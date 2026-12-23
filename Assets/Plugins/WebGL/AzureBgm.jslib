mergeInto(LibraryManager.library, {
  $AzureBgm: {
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
    // iOS ignores volume changes from the page: there the tracks switch at once, as before.
    fades: function () {
      if (this.canFade === null) {
        var probe = new Audio();
        probe.volume = 0.5;
        this.canFade = Math.abs(probe.volume - 0.5) < 0.01;
      }
      return this.canFade;
    },
    apply: function () { if (this.audio) this.audio.volume = this.volume * this.gain; },
    release: function (audio) {
      audio.pause();
      audio.removeAttribute('src');
      audio.load();
    },
    dropOld: function () {
      if (!this.old) return;
      clearInterval(this.old.timer);
      this.release(this.old.audio);
      this.old = null;
    },
    fadeOld: function () {
      var audio = this.audio;
      if (!audio) return;
      if (!this.fades() || audio.paused || this.hidden || audio.volume < 0.002) { this.stop(); return; }
      this.clearRetry();
      clearInterval(this.ramp);
      this.audio = null;
      this.dropOld();
      var from = audio.volume, begun = performance.now(), old = { audio: audio };
      old.timer = setInterval(function () {
        var left = 1 - (performance.now() - begun) / 600;
        if (left > 0) audio.volume = from * left;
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
      this.audio = null;
      this.release(audio);
    }
  },
  AzureBgmPlay__deps: ['$AzureBgm'],
  AzureBgmPlay: function (url, volume, loop) {
    AzureBgm.fadeOld();
    AzureBgm.watchVisibility();
    var audio = new Audio();
    AzureBgm.audio = audio;
    AzureBgm.paused = false;
    audio.preload = 'none';
    audio.loop = !!loop;
    AzureBgm.volume = Math.min(1, Math.max(0, volume));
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

