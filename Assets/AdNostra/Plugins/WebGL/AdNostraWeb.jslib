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
  },

  // ---- save files (SaveTransfer.cs). itch.io gives each upload a new address, and with it empty storage, so players
  // export their save before an update and import it after.

  // downloads text as a file; 1 if the download was started
  AdNostra_Download: function (name, text) {
    try {
      var blob = new Blob([UTF8ToString(text)], { type: "application/json" });
      var url = URL.createObjectURL(blob);
      var a = document.createElement("a");
      a.href = url; a.download = UTF8ToString(name); a.style.display = "none";
      document.body.appendChild(a); a.click();
      setTimeout(function () { try { document.body.removeChild(a); URL.revokeObjectURL(url); } catch (e) { } }, 4000);
      return 1;
    } catch (e) { return 0; }
  },

  // copies text to the clipboard; 1 if it was (or is being) copied
  AdNostra_CopyText: function (text) {
    var t = UTF8ToString(text);
    try {
      if (navigator.clipboard && navigator.clipboard.writeText) { navigator.clipboard.writeText(t).catch(function () { }); return 1; }
    } catch (e) { }
    try {
      var ta = document.createElement("textarea");
      ta.value = t; ta.style.position = "fixed"; ta.style.opacity = "0";
      document.body.appendChild(ta); ta.focus(); ta.select();
      var ok = document.execCommand("copy");
      document.body.removeChild(ta);
      return ok ? 1 : 0;
    } catch (e) { return 0; }
  },

  // opens the file picker; the file's text waits in window.adNostraImport until AdNostra_TakeImport collects it
  AdNostra_PickFile: function () {
    var input = document.createElement("input");
    input.type = "file"; input.accept = ".json,.txt,application/json,text/plain";
    input.style.position = "fixed"; input.style.left = "-1000px";   // (iOS wants it in the page)
    input.onchange = function () {
      var f = input.files && input.files[0];
      if (f) {
        var r = new FileReader();
        r.onload = function () { window.adNostraImport = String(r.result || ""); };
        r.readAsText(f);
      }
      setTimeout(function () { try { document.body.removeChild(input); } catch (e) { } }, 1000);
    };
    document.body.appendChild(input);
    input.click();
  },

  // the picked file's text, once (null until there is one)
  AdNostra_TakeImport: function () {
    var t = window.adNostraImport;
    if (!t) return 0;
    window.adNostraImport = null;
    var size = lengthBytesUTF8(t) + 1;
    var buf = _malloc(size);
    stringToUTF8(t, buf, size);
    return buf;
  },

  // keeps a phone's screen awake while AFK mode plays (1 on, 0 off); quietly does nothing where it isn't allowed
  AdNostra_WakeLock: function (on) {
    try {
      if (!on) {
        window.adNostraWakeWanted = false;
        if (window.adNostraWake) { window.adNostraWake.release(); window.adNostraWake = null; }
        return;
      }
      window.adNostraWakeWanted = true;
      if (!("wakeLock" in navigator)) return;
      var get = function () {
        if (!window.adNostraWakeWanted || document.visibilityState !== "visible") return;
        navigator.wakeLock.request("screen").then(function (l) { window.adNostraWake = l; }).catch(function () { });
      };
      if (!window.adNostraWakeHooked) {   // the lock lapses when the tab is hidden; take it again on return
        window.adNostraWakeHooked = true;
        document.addEventListener("visibilitychange", get);
      }
      get();
    } catch (e) { }
  }
});
