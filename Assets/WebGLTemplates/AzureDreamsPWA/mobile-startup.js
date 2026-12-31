/* Startup only: count streamed bytes without cloning or buffering a second package. */
(function (global) {
  'use strict';
  var bytes = 0, percent = 0, output, advice, lastPaint = 0;
  var language = navigator.language || '';
  try { language = localStorage.getItem('azure-game-language') || language; } catch (_) {}
  var pt = /^pt/i.test(language), es = /^es/i.test(language), ja = /^ja/i.test(language), zh = /^zh/i.test(language),
    it = /^it/i.test(language), ru = /^ru/i.test(language);
  var ios = /iPad|iPhone|iPod/.test(navigator.userAgent) ||
    (navigator.platform === 'MacIntel' && navigator.maxTouchPoints > 1);
  var mobile = ios || /Android/i.test(navigator.userAgent);
  function paint(force) {
    var now = performance.now();
    if (!force && now - lastPaint < 150) return;
    lastPaint = now;
    if (output) output.textContent = Math.round(percent * 100) + '% · ' +
      (bytes / 1048576).toFixed(1) + (it ? ' MB caricati' : ru ? ' МБ загружено' : zh ? ' MB 已载入' : ja ? ' MB 読み込み済み' : es ? ' MB cargados' : pt ? ' MB carregados' : ' MB loaded');
  }
  var detach;
  function finish() {
    if (detach) detach();
    detach = null;
  }
  function install(config) {
    finish();
    output = document.getElementById('azure-download');
    var rotate = document.getElementById('azure-rotate');
    if (es && rotate) rotate.textContent = 'Gira el dispositivo';
    if (ja && rotate) rotate.textContent = '端末を横にしてください';
    if (it && rotate) rotate.textContent = 'Ruota il dispositivo';
    if (ru && rotate) rotate.textContent = 'Поверните устройство';
    if (zh && rotate) rotate.textContent = '请将设备横过来';
    advice = document.getElementById('azure-download-advice');
    if (output) output.style.cssText = 'color:white;text-align:center;margin:12px;white-space:nowrap;font:16px sans-serif';
    if (advice && mobile) {
      advice.style.cssText = 'color:white;text-align:center;max-width:300px;font:14px sans-serif';
      advice.textContent = it ? 'Primo accesso: usa il Wi-Fi se puoi. Il download può essere grande.' : ru ? 'Первый запуск: лучше через Wi-Fi. Загрузка может быть большой.' : zh ? '首次进入建议使用Wi-Fi，下载量较大。' : ja ? '初回はWi-Fiをおすすめします。ダウンロードの量が多くなります。' : es ? 'Primera visita: usa Wi-Fi si puedes. La descarga puede ser grande.' : pt ? 'Primeiro acesso: prefira Wi-Fi. O download pode ser grande.' :
        'First visit: use Wi-Fi if possible. This can be a large download.';
    }
    var fetchOriginal = global.fetch;
    var urls = [config.dataUrl, config.codeUrl, config.frameworkUrl].filter(Boolean).map(function (u) { return new URL(u, document.baseURI).href; });
    var active = true;
    function countedFetch(input, options) {
      if (!active) return fetchOriginal.call(this, input, options);
      var url = new URL(typeof input === 'string' || input instanceof URL ? input : input.url, document.baseURI).href;
      if (urls.indexOf(url) < 0) return fetchOriginal.call(this, input, options);
      return fetchOriginal.call(this, input, options).then(function (response) {
        if (!response.ok || !response.body) return response;
        var reader = response.body.getReader();
        var body = new ReadableStream({
          pull: function (controller) {
            return reader.read().then(function (part) {
              if (part.done) { controller.close(); paint(true); return; }
              bytes += part.value.byteLength; paint(false); controller.enqueue(part.value);
            }).catch(function (error) { controller.error(error); });
          },
          cancel: function (reason) { return reader.cancel(reason); }
        });
        var counted = new Response(body, { status: response.status, statusText: response.statusText, headers: response.headers });
        // Unity's loader may consult the original URL when reporting or caching a response.
        Object.defineProperty(counted, 'url', { value: response.url });
        Object.defineProperty(counted, 'redirected', { value: response.redirected });
        return counted;
      });
    }
    if (fetchOriginal && global.ReadableStream && global.Response) {
      global.fetch = countedFetch;
      detach = function () {
        active = false;
        if (global.fetch === countedFetch) global.fetch = fetchOriginal;
      };
    }
    paint(true);
    if (!ios || navigator.standalone || global.matchMedia('(display-mode: standalone)').matches) return;
    try { if (localStorage.getItem('azure-ios-home-tip')) return; } catch (_) {}
    var tip = document.createElement('aside');
    tip.style.cssText = 'position:fixed;z-index:30;left:5%;right:5%;top:env(safe-area-inset-top,0px);padding:16px;background:#14243bf5;color:white;border:1px solid #d1b467;border-radius:8px;font:16px sans-serif';
    var text = document.createElement('p');
    text.textContent = it ? 'Per giocare a schermo intero su iPhone/iPad, apri in Safari e scegli Condividi → Aggiungi alla schermata Home.' : ru ? 'Чтобы играть на весь экран на iPhone/iPad, откройте игру в Safari и выберите «Поделиться» → «На экран „Домой“».' : zh ? '在iPhone／iPad上想全屏游玩，请用Safari打开，选择 分享 → 添加到主屏幕。' : ja ? 'iPhone／iPadで全画面で遊ぶには、Safariで開き、共有 → ホーム画面に追加 を選んでください。' : es ? 'Para jugar a pantalla completa en iPhone/iPad, abre el juego en Safari y elige Compartir → Añadir a la pantalla de inicio.' : pt ? 'No iPhone/iPad, para jogar em tela cheia, abra no Safari e use Compartilhar → Adicionar à Tela de Início.' :
      'On iPhone/iPad, open in Safari and choose Share → Add to Home Screen to play full screen.';
    var close = document.createElement('button');
    close.textContent = it ? 'Ho capito' : ru ? 'Понятно' : zh ? '知道了' : ja ? '分かりました' : es ? 'Entendido' : pt ? 'Entendi' : 'Got it';
    close.style.cssText = 'padding:12px 24px;min-height:44px';
    close.onclick = function () { tip.remove(); try { localStorage.setItem('azure-ios-home-tip', '1'); } catch (_) {} };
    tip.appendChild(text); tip.appendChild(close); document.body.appendChild(tip);
  }
  // Phones take the graphics context away from a tab left in the background (or short of memory). Unity cannot
  // rebuild it, so the player was left with a frozen or black picture: say what happened and offer the reload.
  function watchGraphics(canvas) {
    var panel = document.getElementById('azure-context-lost');
    var text = document.getElementById('azure-context-text'), button = document.getElementById('azure-context-reload');
    if (!canvas || !panel || !text || !button) return;
    var lost = false;
    function show() {
      if (!lost || document.visibilityState !== 'visible') return;
      var code = language.slice(0, 2).toLowerCase();
      try { code = (localStorage.getItem('azure-game-language') || language).slice(0, 2).toLowerCase(); } catch (_) {}
      var words = {
        pt: ['O aparelho encerrou os gráficos do jogo. Recarregue para continuar do último salvamento.', 'Recarregar'],
        es: ['El dispositivo cerró los gráficos del juego. Recarga para continuar desde la última partida guardada.', 'Recargar'],
        de: ['Das Gerät hat die Grafik des Spiels beendet. Lade neu, um ab dem letzten Speicherstand weiterzuspielen.', 'Neu laden'],
        fr: ["L'appareil a fermé les graphismes du jeu. Rechargez pour reprendre à la dernière sauvegarde.", 'Recharger'],
        it: ["Il dispositivo ha chiuso la grafica del gioco. Ricarica per continuare dall'ultimo salvataggio.", 'Ricarica'],
        ru: ['Устройство закрыло графику игры. Перезагрузите страницу, чтобы продолжить с последнего сохранения.', 'Перезагрузить'],
        ja: ['端末がゲームの画面を終了しました。最後のセーブから続けるには、再読み込みしてください。', '再読み込み'],
        zh: ['设备关闭了游戏画面。请重新载入，从上次的存档继续。', '重新载入']
      }[code] || ['The device closed the game graphics. Reload to continue from your last save.', 'Reload'];
      text.textContent = words[0]; button.textContent = words[1];
      panel.style.display = 'flex';
    }
    canvas.addEventListener('webglcontextlost', function () { lost = true; setTimeout(show, 1500); }, false);
    canvas.addEventListener('webglcontextrestored', function () { lost = false; panel.style.display = 'none'; }, false);
    document.addEventListener('visibilitychange', show);
    button.addEventListener('click', function () { global.location.reload(); });
  }
  global.AzureMobileStartup = { isMobile: mobile, install: install, finish: finish, watchGraphics: watchGraphics, progress: function (p) { percent = p; paint(true); } };
})(window);
