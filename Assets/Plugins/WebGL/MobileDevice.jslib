mergeInto(LibraryManager.library, {
  Azure_SetGameLanguage: function (code) {
    try { localStorage.setItem('azure-game-language', UTF8ToString(code)); } catch (e) {}
  },
  Azure_IsMobileDevice: function () {
    var n = navigator;
    // iPadOS can request a desktop UA; touch support alone would misclassify Windows laptops.
    return ((n.userAgentData && n.userAgentData.mobile) ||
      /Android|iPhone|iPad|iPod|IEMobile|Opera Mini/i.test(n.userAgent || '') ||
      (n.platform === 'MacIntel' && n.maxTouchPoints > 1)) ? 1 : 0;
  },

  Azure_Vibrate: function (ms) {
    try { if (navigator.vibrate) navigator.vibrate(ms); } catch (e) {}
  },

  // Keeps the phone screen on while the game is open (Screen Wake Lock API). Browsers grant it
  // only after a user gesture and drop it when the tab is hidden, so it is requested again on the
  // next touch and when the tab comes back. Silently does nothing where the API is missing.
  Azure_KeepScreenOn: function () {
    if (window.azureWakeLockInstalled || !('wakeLock' in navigator)) return;
    window.azureWakeLockInstalled = true;
    var lock = null, pending = false, retryAt = 0;
    function request(fromGesture) {
      if (lock || pending || performance.now() < retryAt || document.visibilityState !== 'visible') return;
      pending = true;
      navigator.wakeLock.request('screen').then(function (l) {
        lock = l; pending = false;
        l.addEventListener('release', function () { lock = null; });
      }).catch(function () {
        pending = false;
        // Allow the first real gesture immediately after the automatic attempt.
        if (fromGesture) retryAt = performance.now() + 30000;
      });
    }
    ['touchend', 'pointerup', 'keydown'].forEach(function (e) { document.addEventListener(e, request, true); });
    document.addEventListener('visibilitychange', function () {
      retryAt = 0;
      request();
    });
    request();
  },

  // Calls TowerGameController's background save when the tab is hidden: phones often kill hidden
  // tabs without Unity getting another frame, and focus events alone do not fire on every browser.
  Azure_SaveOnHide: function (gameObjectName) {
    var name = UTF8ToString(gameObjectName);
    if (window.azureSaveOnHideInstalled) return;
    window.azureSaveOnHideInstalled = true;
    function save() {
      if (document.visibilityState === 'hidden' && typeof SendMessage === 'function') {
        try { SendMessage(name, 'EnterBackground'); } catch (e) {}
      }
    }
    document.addEventListener('visibilitychange', save);
    window.addEventListener('pagehide', function () {
      if (typeof SendMessage === 'function') { try { SendMessage(name, 'SaveForBackground'); } catch (e) {} }
    });
  }
});
