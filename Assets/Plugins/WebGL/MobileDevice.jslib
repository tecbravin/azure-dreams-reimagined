mergeInto(LibraryManager.library, {
  Azure_IsMobileDevice: function () {
    var n = navigator;
    // iPadOS can request a desktop UA; touch support alone would misclassify Windows laptops.
    return ((n.userAgentData && n.userAgentData.mobile) ||
      /Android|iPhone|iPad|iPod|IEMobile|Opera Mini/i.test(n.userAgent || '') ||
      (n.platform === 'MacIntel' && n.maxTouchPoints > 1)) ? 1 : 0;
  }
});
