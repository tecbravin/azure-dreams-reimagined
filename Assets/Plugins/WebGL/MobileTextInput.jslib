mergeInto(LibraryManager.library, {
  // IMGUI text fields never open the on-screen keyboard in a phone browser. The browser's own
  // prompt does, on every mobile browser. Returns the typed text (cut to maxLength), or the current
  // text when the player cancels.
  Azure_PromptText: function (titlePtr, currentPtr, maxLength) {
    var current = UTF8ToString(currentPtr);
    var result = window.prompt(UTF8ToString(titlePtr), current);
    if (result === null || result === undefined) result = current;
    result = String(result).substring(0, maxLength);
    var size = lengthBytesUTF8(result) + 1;
    var buffer = _malloc(size);
    stringToUTF8(result, buffer, size);
    return buffer;
  }
});
