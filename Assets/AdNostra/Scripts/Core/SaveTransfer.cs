using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace AdNostra
{
    // Moving a save between devices, or keeping it safe: everything the game keeps (every Ascendant and Resident, the
    // Legends' levels, the settings, the season and AFK mode's settings) written to one file, and read back.
    //
    // Why: in a browser the game's storage belongs to the address it's played from, and itch.io gives every upload a
    // new address, so a new build there starts with no save. Export before an update, import after.
    //
    //   In a browser: export downloads AD-NOSTRA-save-....json; import opens the file picker (the phone's too). The save
    //                 code (copy / paste) is the fallback for a page that won't download files.
    //   On a computer: export writes the file to Documents/AD-NOSTRA saves and copies it to the clipboard; import reads a
    //                 save from the clipboard, or else the newest file in that folder (or a file panel in the editor).
    public static class SaveTransfer
    {
        const string GAME = "ad-nostra";
        const int VERSION = 1;
        const string LEGENDS = "adnostra.legends";

        // everything the game keeps in PlayerPrefs, and its type (s string, i int, f float)
        static readonly (string key, char t)[] KEYS =
        {
            (Roster.KEY, 's'), (LEGENDS, 's'),
            ("adnostra.q.choice", 'i'), ("adnostra.q.fps", 'i'), ("adnostra.q.bloom", 'i'), ("adnostra.q.invy", 'i'),
            ("adnostra.q.music", 'f'), ("adnostra.q.sens", 'f'), ("adnostra.q.fov", 'f'),
            ("adnostra.season", 'f'), ("adnostra.beefOk", 'i'),
            ("afk.job", 'i'), ("afk.zone", 's'), ("afk.skill", 's'), ("afk.flasks", 'i'), ("afk.rest", 'i'), ("afk.rise", 'i'),
        };

        [Serializable] class Entry { public string k, t, s; public int i; public float f; }
        [Serializable] class SaveFile { public string game; public int v; public string saved; public List<Entry> keys = new List<Entry>(); }

        // what an import would bring in, shown before it's applied
        public class Preview { public string text, error, saved; public List<string> names = new List<string>(); public int count; }

        public static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "AD-NOSTRA saves");
        public static string FileName => "AD-NOSTRA-save-" + DateTime.Now.ToString("yyyy-MM-dd-HHmm") + ".json";

        // ---------------------------------------------------------------- writing
        public static string Build()
        {
            var f = new SaveFile { game = GAME, v = VERSION, saved = DateTime.UtcNow.ToString("u") };
            foreach (var kt in KEYS)
            {
                string k = kt.key; char t = kt.t;
                if (!PlayerPrefs.HasKey(k)) continue;
                var e = new Entry { k = k, t = t.ToString() };
                if (t == 's') e.s = PlayerPrefs.GetString(k); else if (t == 'i') e.i = PlayerPrefs.GetInt(k); else e.f = PlayerPrefs.GetFloat(k);
                f.keys.Add(e);
            }
            return JsonUtility.ToJson(f, true);
        }

        // returns a line for the screen: where it went, or what went wrong
        public static string Export()
        {
            Game.I?.save?.Save();
            if (Game.I != null && Game.I.npcs != null) LegendStore.Save(Game.I.npcs);
            PlayerPrefs.Save();
            string json = Build(), name = FileName;
#if UNITY_WEBGL && !UNITY_EDITOR
            bool ok = false; try { ok = AdNostra_Download(name, json) == 1; } catch { }
            return ok ? "Downloaded " + name + ". Keep it somewhere safe; import it after an update. (No file? Use COPY SAVE CODE.)"
                      : "The page wouldn't download the file. Use COPY SAVE CODE instead.";
#else
            try
            {
                Directory.CreateDirectory(Folder);
                var path = Path.Combine(Folder, name);
                File.WriteAllText(path, json);
                GUIUtility.systemCopyBuffer = json;
                return "Saved to " + path + " (and copied to the clipboard).";
            }
            catch (Exception e) { GUIUtility.systemCopyBuffer = json; return "Couldn't write the file (" + e.Message + "). The save is on the clipboard: paste it into a text file."; }
#endif
        }

        // the save as text, onto the clipboard
        public static string CopyCode()
        {
            Game.I?.save?.Save(); PlayerPrefs.Save();
            string json = Build();
#if UNITY_WEBGL && !UNITY_EDITOR
            bool ok = false; try { ok = AdNostra_CopyText(json) == 1; } catch { }
            return ok ? "Save code copied. Paste it into a note or a message to yourself to keep it." : "The browser wouldn't copy it. Try EXPORT SAVE FILE.";
#else
            GUIUtility.systemCopyBuffer = json;
            return "Save code copied to the clipboard.";
#endif
        }

        // ---------------------------------------------------------------- reading
        // starts an import; the text arrives through Take() (at once on a computer, when the file is picked in a browser)
        static string arrived;
        public static string StartImport()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            try { AdNostra_PickFile(); } catch { return "The browser wouldn't open the file picker. Use PASTE SAVE CODE instead."; }
            return "Pick your AD-NOSTRA save file...";
#elif UNITY_EDITOR
            var path = UnityEditor.EditorUtility.OpenFilePanel("Import an AD-NOSTRA save", Directory.Exists(Folder) ? Folder : "", "json,txt");
            if (string.IsNullOrEmpty(path)) return null;
            try { arrived = File.ReadAllText(path); return null; } catch (Exception e) { return "Couldn't read that file: " + e.Message; }
#else
            var clip = GUIUtility.systemCopyBuffer;
            if (!string.IsNullOrEmpty(clip) && clip.Contains("\"" + GAME + "\"")) { arrived = clip; return null; }
            try
            {
                if (Directory.Exists(Folder))
                {
                    string newest = null; DateTime nt = DateTime.MinValue;
                    foreach (var p in Directory.GetFiles(Folder, "*.json")) { var t = File.GetLastWriteTime(p); if (t > nt) { nt = t; newest = p; } }
                    if (newest != null) { arrived = File.ReadAllText(newest); return null; }
                }
            }
            catch (Exception e) { return "Couldn't read the saves folder: " + e.Message; }
            return "No save found. Copy a save to the clipboard, or put a save file in " + Folder + ", then try again.";
#endif
        }

        // the browser's text box (or the clipboard on a computer), for a pasted save code
        public static string PasteCode()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            var t = WebClock.Prompt("Paste your AD-NOSTRA save code", "");
            if (string.IsNullOrEmpty(t)) return null;
            arrived = t; return null;
#else
            var clip = GUIUtility.systemCopyBuffer;
            if (string.IsNullOrEmpty(clip)) return "The clipboard is empty: copy your save code first.";
            arrived = clip; return null;
#endif
        }

        // a save that has arrived (once), or null
        public static string Take()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (arrived == null) { try { arrived = AdNostra_TakeImport(); } catch { } }
#endif
            var t = arrived; arrived = null;
            return string.IsNullOrEmpty(t) ? null : t;
        }

        public static Preview Inspect(string text)
        {
            var p = new Preview { text = text };
            SaveFile f = null;
            try { f = JsonUtility.FromJson<SaveFile>(text.Trim()); } catch { }
            if (f == null || f.game != GAME || f.keys == null) { p.error = "That isn't an AD-NOSTRA save."; return p; }
            if (f.v > VERSION) { p.error = "That save is from a newer version of the game. Update the game first."; return p; }
            p.saved = f.saved;
            var r = f.keys.Find(e => e.k == Roster.KEY);
            RosterFile rf = null;
            if (r != null) { try { rf = JsonUtility.FromJson<RosterFile>(r.s); } catch { } }
            if (rf != null && rf.list != null)
            {
                p.count = rf.list.Count;
                foreach (var s in rf.list) p.names.Add(s.name + " (LV " + s.level + (s.resident ? ", Resident" : "") + ")");
            }
            return p;
        }

        // applies a save: its Ascendants join the roster (replacing the same ones), the rest is taken as it is
        public static string Apply(Preview p)
        {
            SaveFile f;
            try { f = JsonUtility.FromJson<SaveFile>(p.text.Trim()); } catch (Exception e) { return "Import failed: " + e.Message; }
            int added = 0, updated = 0;
            foreach (var e in f.keys)
            {
                if (e.k == Roster.KEY)
                {
                    RosterFile rf = null; try { rf = JsonUtility.FromJson<RosterFile>(e.s); } catch { }
                    if (rf == null || rf.list == null) continue;
                    Roster.Reload();
                    foreach (var s in rf.list)
                    {
                        if (s == null) continue;
                        if (string.IsNullOrEmpty(s.id)) s.id = Guid.NewGuid().ToString("N").Substring(0, 10);
                        if (Roster.All.Exists(x => x.id == s.id)) updated++; else added++;
                        Roster.Put(s);
                    }
                    var cur = rf.list.Find(x => x != null && x.id == rf.current);
                    if (cur != null) Roster.SetCurrent(cur);
                }
                else if (e.k == LEGENDS) PlayerPrefs.SetString(LEGENDS, MergeLegends(PlayerPrefs.GetString(LEGENDS, ""), e.s ?? ""));
                else if (Array.Exists(KEYS, x => x.key == e.k))
                {
                    if (e.t == "s") PlayerPrefs.SetString(e.k, e.s ?? ""); else if (e.t == "i") PlayerPrefs.SetInt(e.k, e.i); else PlayerPrefs.SetFloat(e.k, e.f);
                }
            }
            PlayerPrefs.Save();
            Roster.Reload();
            Quality.Load();
            var G = Game.I;
            if (G != null)
            {
                if (G.cam != null) Quality.Apply(G.cam);
                if (G.sound != null) G.sound.volume = Quality.music;
                G.save = SaveData.Exists ? SaveData.Load() : null;
                G.AfkReload();
            }
            return "Imported: " + added + " new Ascendant" + (added == 1 ? "" : "s") + ", " + updated + " updated.";
        }

        // the Legends' levels: whichever is further along, the device's or the file's
        static string MergeLegends(string here, string file)
        {
            var best = new Dictionary<string, (int lv, int xp)>();
            foreach (var src in new[] { here, file })
                foreach (var part in src.Split(';'))
                {
                    var f = part.Split(':');
                    if (f.Length != 3 || !int.TryParse(f[1], out int lv) || !int.TryParse(f[2], out int xp)) continue;
                    if (!best.TryGetValue(f[0], out var b) || lv > b.lv || (lv == b.lv && xp > b.xp)) best[f[0]] = (lv, xp);
                }
            var sb = new System.Text.StringBuilder();
            foreach (var kv in best) sb.Append(kv.Key).Append(':').Append(kv.Value.lv).Append(':').Append(kv.Value.xp).Append(';');
            return sb.ToString();
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern int AdNostra_Download(string name, string text);
        [DllImport("__Internal")] static extern int AdNostra_CopyText(string text);
        [DllImport("__Internal")] static extern void AdNostra_PickFile();
        [DllImport("__Internal")] static extern string AdNostra_TakeImport();
#endif
    }
}
