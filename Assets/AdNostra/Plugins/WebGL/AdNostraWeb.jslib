// Browser helpers for the WebGL build of Ad-Nostra.
// Unity's WebGL runtime has no time-zone data (DateTime.Now comes back as UTC), so the game asks the browser.
mergeInto(LibraryManager.library, {

  // minutes to add to local time to get UTC (JavaScript's getTimezoneOffset: London in summer is -60)
  AdNostra_TzOffsetMinutes: function () {
    return new Date().getTimezoneOffset();
  },

  // the IANA zone name, e.g. "Europe/London" (empty if the browser won't say)
  AdNostra_TzName: function () {
    var name = "";
    try { name = Intl.DateTimeFormat().resolvedOptions().timeZone || ""; } catch (e) { }
    var size = lengthBytesUTF8(name) + 1;
    var buf = _malloc(size);
    stringToUTF8(name, buf, size);
    return buf;
  },

  // true on phones and tablets
  AdNostra_IsMobile: function () {
    try {
      if (navigator.userAgentData && navigator.userAgentData.mobile) return 1;
      if (navigator.platform === "MacIntel" && navigator.maxTouchPoints > 1) return 1;   // iPads say they're Macs
      return /Android|iPhone|iPad|iPod|Mobile/i.test(navigator.userAgent) ? 1 : 0;
    } catch (e) { return 0; }
  },

  // the game has finished loading (the page then makes sure everything is saved for offline play)
  AdNostra_Loaded: function () {
    try { if (window.adNostraLoaded) window.adNostraLoaded(); } catch (e) { }
  },

  // the browser's own text box (it brings up the phone's keyboard); null when cancelled
  AdNostra_Prompt: function (title, value) {
    var r = null;
    try { r = window.prompt(UTF8ToString(title), UTF8ToString(value)); } catch (e) { }
    if (r === null || r === undefined) return 0;
    var size = lengthBytesUTF8(r) + 1;
    var buf = _malloc(size);
    stringToUTF8(r, buf, size);
    return buf;
  }
});
