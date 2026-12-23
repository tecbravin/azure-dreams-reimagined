mergeInto(LibraryManager.library, {
  $AzureSavePicker: {
    input: null,
    cancel: function() {
      if (AzureSavePicker.input) { AzureSavePicker.input.remove(); AzureSavePicker.input = null; }
    },
    mount: function(el) {
      var full = document.fullscreenElement || document.webkitFullscreenElement;
      if (full && full.tagName !== 'CANVAS') full.appendChild(el);
      else {
        if (full) {
          var exit = document.exitFullscreen || document.webkitExitFullscreen;
          if (exit) { try { var p = exit.call(document); if (p && p.catch) p.catch(function() {}); } catch (_) {} }
        }
        document.body.appendChild(el);
      }
    }
  },
  SavePickerCancel__deps: ['$AzureSavePicker'],
  SavePickerCancel: function() { AzureSavePicker.cancel(); },
  SavePickerImport__deps: ['$AzureSavePicker'],
  SavePickerImport: function(receiverPtr) {
    AzureSavePicker.cancel();
    var receiver = UTF8ToString(receiverPtr);
    try {
      var input = document.createElement('input');
      input.type = 'file'; input.accept = '.json,application/json';
      input.style.position = 'fixed'; input.style.zIndex = '2147483647';
      input.style.bottom = '12px'; input.style.left = '12px';
      AzureSavePicker.input = input;
      var finish = function(value) {
        if (AzureSavePicker.input !== input) return;
        AzureSavePicker.cancel();
        SendMessage(receiver, 'ImportCompleted', value);
      };
      input.oncancel = function() { finish('__cancel__'); };
      input.onchange = function() {
        var file = input.files && input.files[0];
        if (!file) { finish('__cancel__'); return; }
        if (file.size > 1048576) { finish(''); return; }
        try { file.text().then(function(text) { finish(text); }, function() { finish(''); }); }
        catch (_) { finish(''); }
      };
      AzureSavePicker.mount(input);
      try { input.click(); } catch (_) { /* Visible input remains available for a user gesture. */ }
    } catch (_) { AzureSavePicker.cancel(); SendMessage(receiver, 'ImportCompleted', ''); }
  },
  SavePickerExport: function(jsonPtr, receiverPtr) {
    var receiver = UTF8ToString(receiverPtr);
    try {
      var blob = new Blob([UTF8ToString(jsonPtr)], {type:'application/json'});
      var url = URL.createObjectURL(blob);
      var a = document.createElement('a'); a.href = url; a.download = 'AzureSave.json';
      document.body.appendChild(a); a.click(); a.remove();
      setTimeout(function() { URL.revokeObjectURL(url); }, 1000);
      SendMessage(receiver, 'ExportCompleted', 'ok');
    } catch (_) { SendMessage(receiver, 'ExportCompleted', 'error'); }
  }
});
