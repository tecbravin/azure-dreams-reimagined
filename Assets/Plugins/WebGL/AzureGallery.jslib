mergeInto(LibraryManager.library, {
  AzureDownloadGallery: function (bytes, length, name) {
    var filename = UTF8ToString(name);
    // Blob snapshots ordinary views, but cannot consume shared Wasm memory.
    var view = HEAPU8.subarray(bytes, bytes + length);
    var blob = new Blob([view.buffer instanceof ArrayBuffer ? view : view.slice()]);
    var url = URL.createObjectURL(blob);
    var link = document.createElement('a');
    link.href = url;
    link.download = filename;
    document.body.appendChild(link);
    link.click();
    link.remove();
    setTimeout(function () { URL.revokeObjectURL(url); }, 1000);
  }
});
