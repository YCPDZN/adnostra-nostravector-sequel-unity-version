using System;
using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace AdNostra
{
    // The player's local time and time zone. On the desktop this is just DateTime.Now and TimeZoneInfo.Local; in a
    // browser build Unity has no time-zone data (DateTime.Now is UTC there), so the browser is asked instead
    // (Plugins/WebGL/AdNostraWeb.jslib).
    public static class WebClock
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern int AdNostra_TzOffsetMinutes();
        [DllImport("__Internal")] static extern string AdNostra_TzName();
        [DllImport("__Internal")] static extern int AdNostra_IsMobile();
        [DllImport("__Internal")] static extern string AdNostra_Prompt(string title, string value);
        [DllImport("__Internal")] static extern void AdNostra_Loaded();
        [DllImport("__Internal")] static extern void AdNostra_WakeLock(int on);
        // keep the screen awake (AFK mode on a phone); does nothing where the page isn't allowed to
        public static void WakeLock(bool on) { try { AdNostra_WakeLock(on ? 1 : 0); } catch { } }
        // tell the page the game has finished loading (it saves everything for offline play then)
        public static void NotifyLoaded() { try { AdNostra_Loaded(); } catch { } }

        static int offsetMin;            // UTC minus local, in minutes (JavaScript's sign)
        static long offsetCheckedTicks;  // re-read once a minute, so a DST change during play is picked up

        static int Offset
        {
            get
            {
                long now = DateTime.UtcNow.Ticks;
                if (offsetCheckedTicks == 0 || now - offsetCheckedTicks > TimeSpan.TicksPerMinute)
                {
                    try { offsetMin = AdNostra_TzOffsetMinutes(); } catch { offsetMin = 0; }
                    offsetCheckedTicks = now;
                }
                return offsetMin;
            }
        }

        static string zone;
        public static string ZoneId { get { if (zone == null) { try { zone = AdNostra_TzName() ?? ""; } catch { zone = ""; } } return zone; } }
        public static double UtcOffsetHours => -Offset / 60.0;
        public static DateTime Now => new DateTime(DateTime.UtcNow.AddMinutes(-Offset).Ticks, DateTimeKind.Unspecified);
        public static DateTime ToUtc(DateTime t) => t.Kind == DateTimeKind.Utc ? t : new DateTime(t.AddMinutes(Offset).Ticks, DateTimeKind.Utc);
        static int mobile = -1;
        public static bool IsMobileBrowser { get { if (mobile < 0) { try { mobile = AdNostra_IsMobile(); } catch { mobile = 0; } } return mobile == 1; } }
        // the browser's text box (brings up the phone keyboard); null if cancelled
        public static string Prompt(string title, string value) { try { return AdNostra_Prompt(title, value ?? ""); } catch { return null; } }
#else
        public static string ZoneId { get { var tz = TimeZoneInfo.Local; return (tz.Id ?? "") + " " + (tz.StandardName ?? ""); } }
        public static double UtcOffsetHours => TimeZoneInfo.Local.BaseUtcOffset.TotalHours;
        public static DateTime Now => DateTime.Now;
        public static DateTime ToUtc(DateTime t) => t.ToUniversalTime();
        public static bool IsMobileBrowser => false;
        public static string Prompt(string title, string value) => null;
        public static void NotifyLoaded() { }
        public static void WakeLock(bool on) { }
#endif
        public static bool IsWeb => Application.platform == RuntimePlatform.WebGLPlayer;
    }
}
