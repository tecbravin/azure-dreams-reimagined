mergeInto(LibraryManager.library, {
  $AzureHdBrotli: {
    worker: null,
    loading: null,
    job: null,
    getWorker: function (url) {
      if (!this.loading) {
        this.loading = fetch(url).then(function (response) {
          if (!response.ok) throw new Error('Brotli worker HTTP ' + response.status);
          return response.blob();
        }).then(function (source) {
          var objectUrl = URL.createObjectURL(new Blob([source], { type: 'text/javascript' }));
          try {
            AzureHdBrotli.worker = new Worker(objectUrl);
            return AzureHdBrotli.worker;
          } finally {
            URL.revokeObjectURL(objectUrl);
          }
        }).catch(function (error) {
          AzureHdBrotli.loading = null;
          throw error;
        });
      }
      return this.loading;
    }
  },
  AzureHdBrotliStart__deps: ['$AzureHdBrotli'],
  AzureHdBrotliStart: function (url, input, length, expected) {
    var state = AzureHdBrotli;
    var job = state.job = { status: 0, raw: null };
    var bytes = HEAPU8.slice(input, input + length);
    var workerUrl = UTF8ToString(url);
    var root = new URL(".", workerUrl).href;
    state.getWorker(workerUrl).then(function (worker) {
      if (state.job !== job) return;
      worker.onmessage = function (event) {
        worker.onmessage = worker.onerror = worker.onmessageerror = null;
        if (state.job !== job) return;
        if (event.data && event.data.byteLength === expected) job.raw = event.data;
        job.status = job.raw ? 1 : -1;
      };
      worker.onerror = worker.onmessageerror = function () {
        worker.onmessage = worker.onerror = worker.onmessageerror = null;
        worker.terminate();
        state.worker = null;
        state.loading = null;
        job.status = -1;
      };
      try {
        worker.postMessage({ bytes: bytes.buffer, expected: expected, root: root }, [bytes.buffer]);
      } catch (error) {
        worker.onerror();
        throw error;
      }
    }).catch(function (error) {
      console.warn('HD texture Brotli:', error);
      job.status = -1;
    });
  },
  AzureHdBrotliStatus__deps: ['$AzureHdBrotli'],
  AzureHdBrotliStatus: function () {
    return AzureHdBrotli.job ? AzureHdBrotli.job.status : -1;
  },
  AzureHdBrotliTake__deps: ['$AzureHdBrotli'],
  AzureHdBrotliTake: function (output, length) {
    var job = AzureHdBrotli.job;
    AzureHdBrotli.job = null;
    if (!job) return 0;
    var raw = job.raw;
    job.raw = null;
    if (job.status !== 1 || raw.byteLength !== length) return 0;
    HEAPU8.set(raw, output);
    return 1;
  },
  AzureHdBrotliCancel__deps: ['$AzureHdBrotli'],
  AzureHdBrotliCancel: function () {
    var state = AzureHdBrotli;
    state.job = null;
    if (state.worker) {
      state.worker.onmessage = state.worker.onerror = state.worker.onmessageerror = null;
      state.worker.terminate();
      state.worker = null;
      state.loading = null;
    }
  }
});
