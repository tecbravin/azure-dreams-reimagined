mergeInto(LibraryManager.library, {
  $AzureBgm: {
    audio: null,
    paused: false,
    hidden: false,
    watching: false,
    retryOnInput: null,
    // Music stops while the tab/app is hidden (phones keep playing otherwise) and continues
    // when it comes back, unless the game itself paused it meanwhile.
    watchVisibility: function () {
      if (this.watching) return;
      this.watching = true;
      document.addEventListener('visibilitychange', function () {
        AzureBgm.hidden = document.visibilityState === 'hidden';
        if (!AzureBgm.audio) return;
        if (AzureBgm.hidden) { AzureBgm.clearRetry(); AzureBgm.audio.pause(); }
        else AzureBgm.resume();
      });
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
      if (!this.audio) return;
      var audio = this.audio;
      this.audio = null;
      audio.pause();
      audio.removeAttribute('src');
      audio.load();
    }
  },
  AzureBgmPlay__deps: ['$AzureBgm'],
  AzureBgmPlay: function (url, volume, loop) {
    AzureBgm.stop();
    AzureBgm.watchVisibility();
    var audio = new Audio();
    AzureBgm.audio = audio;
    AzureBgm.paused = false;
    audio.preload = 'none';
    audio.loop = !!loop;
    audio.volume = Math.min(1, Math.max(0, volume));
    audio.src = UTF8ToString(url);
    AzureBgm.resume();
  },
  AzureBgmSetVolume__deps: ['$AzureBgm'],
  AzureBgmSetVolume: function (volume) {
    if (AzureBgm.audio) AzureBgm.audio.volume = Math.min(1, Math.max(0, volume));
  },
  AzureBgmPause__deps: ['$AzureBgm'],
  AzureBgmPause: function (pause) {
    AzureBgm.paused = !!pause;
    if (!AzureBgm.audio) return;
    if (pause) {
      AzureBgm.clearRetry();
      AzureBgm.audio.pause();
    } else AzureBgm.resume();
  },
  AzureBgmStop__deps: ['$AzureBgm'],
  AzureBgmStop: function () { AzureBgm.stop(); }
});

