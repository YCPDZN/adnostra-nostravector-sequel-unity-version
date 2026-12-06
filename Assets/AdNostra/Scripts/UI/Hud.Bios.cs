using UnityEngine;

namespace AdNostra
{
    // Bios on screen (Bios.cs): the Ascendant maker's BIO tab, and reading or rewriting one from the Ascendants roster
    // (a Resident's bio is the one the city hears when you ask them their story). On a phone in a browser, the field
    // is a button that opens the browser's text box, so the phone's own keyboard comes up.
    public partial class Hud
    {
        GUIStyle bioStyle;

        static string ClipBio(string s)
        {
            s = s ?? "";
            return s.Length > Bios.MAX ? s.Substring(0, Bios.MAX) : s;
        }

        string BioField(Rect r, string text, string who)
        {
            if (bioStyle == null) bioStyle = new GUIStyle(field) { wordWrap = true, alignment = TextAnchor.UpperLeft, fontSize = 18, padding = new RectOffset(14, 14, 12, 12) };
            uiRects.Add(r);
            if (WebClock.IsWeb && (TouchControls.Active || WebClock.IsMobileBrowser))
            {
                if (GUI.Button(r, string.IsNullOrEmpty(text) ? "Tap to write " + who + "'s bio" : text, bioStyle))
                {
                    var s = WebClock.Prompt("Write " + who + "'s bio (up to " + Bios.MAX + " characters)", text ?? "");
                    if (s != null) text = ClipBio(s.Trim());
                }
                return text ?? "";
            }
            GUI.SetNextControlName("bio");
            return ClipBio(GUI.TextArea(r, text ?? "", Bios.MAX, bioStyle));
        }

        // the maker's BIO tab
        void BioEditor(SaveData d, Rect a)
        {
            string who = string.IsNullOrWhiteSpace(d.name) ? "your Ascendant" : d.name.Trim();
            Text(new Rect(a.x, a.y, 300, 22), "BIO", 14, ACCENT, TextAnchor.UpperLeft, true);
            Text(new Rect(a.x + a.width - 200, a.y, 200, 22), (d.bio ?? "").Length + " / " + Bios.MAX, 14, DIM, TextAnchor.UpperRight);
            Text(new Rect(a.x, a.y + 26, a.width, 44), "Who are they, and what do they claim to have done? Be as dramatic as you like. Once a Terra Imperia soldier, a follower of the Catharsis, or still loyal to Hawthorne? Say so, and certain people will find you.", 15, DIM, TextAnchor.UpperLeft, false, false, true);
            d.bio = BioField(new Rect(a.x, a.y + 78, a.width, a.height - 78 - 112), d.bio, who);
            PastNote(new Rect(a.x, a.yMax - 102, a.width, 38), d.bio);
            if (Button(new Rect(a.x, a.yMax - 56, 280, 54), "WRITE ONE FOR ME", true)) { d.bio = Bios.Roll(d); GUI.FocusControl(null); }
            if (Button(new Rect(a.x + 292, a.yMax - 56, 150, 54), "CLEAR")) { d.bio = ""; GUI.FocusControl(null); }
        }

        // which Remnants' channel a bio opens (Bios.Affiliated), as it's being written
        void PastNote(Rect r, string bio)
        {
            bool ti = Bios.Affiliated(bio, Bios.TERRA_IMPERIA), cr = Bios.Affiliated(bio, Bios.CATHARSIS), hl = Bios.Affiliated(bio, Bios.LOYALIST), crl = Bios.Affiliated(bio, Bios.CATHARSIS_LOYALIST);
            var names = new System.Collections.Generic.List<string>();
            if (ti) names.Add("<color=#b8ccf2>◉ Terra Imperia Remnants</color>");
            if (cr) names.Add("<color=#ff6178>◉ Catharsis Remnants</color>");
            if (hl) names.Add("<color=#dbbd66>◉ Hawthorne Loyalists</color>");
            string s = names.Count > 0 ? "Opens " + string.Join(" and ", names) : "";
            if (Bios.IsAnarchist(bio))   // hates everything
                s += (s.Length > 0 ? "  ·  " : "") + "<color=#ff6e5a><b>⚠ ANARCHIST</b></color>: an enemy of everyone. The Legends attack in town, the Catharsis' creatures hunt you, no quests, no guild, and nobody comes when you call for help";
            else if (Bios.IsOutlaw(bio))   // still with the Imperia or the Catharsis, or against the city: the city's enemy
                s += (s.Length > 0 ? "  ·  " : "") + "<color=#ff6e5a><b>⚠ ENEMY OF AD-NOSTRA</b></color>: the Legends attack in town, no quests, "
                   + (Bios.IsCatharsisFriend(bio) ? "the Catharsis' creatures spare you" : "and the Catharsis' creatures hunt you too");
            if (s.Length == 0) return;
            Text(r, s, 13, TEXT, TextAnchor.MiddleLeft, false, false, true);
        }

        // the roster's BIO button: read it, or rewrite it (Residents included)
        SaveData bioFor; string bioEdit;

        void RosterBio(Rect p)
        {
            var s = bioFor;
            var d = new Rect(p.x + 60, p.y + 100, p.width - 120, 500);
            Panel(d);
            Text(new Rect(d.x + 28, d.y + 22, d.width - 56, 32), (s.name + "'s bio").ToUpperInvariant(), 24, ACCENT, TextAnchor.UpperLeft, true);
            Text(new Rect(d.x + 28, d.y + 56, d.width - 56, 22), s.resident ? "<color=#4dff9a>Resident of Ad-Nostra</color>  ·  this is the story they tell when you ask in the city" : "Shown to anyone who asks, and kept if they become a Resident", 14, DIM);
            Text(new Rect(d.xMax - 228, d.y + 28, 200, 22), (bioEdit ?? "").Length + " / " + Bios.MAX, 14, DIM, TextAnchor.UpperRight);
            bioEdit = BioField(new Rect(d.x + 28, d.y + 92, d.width - 56, d.height - 92 - 128), bioEdit, s.name);
            float by = d.yMax - 74;
            PastNote(new Rect(d.x + 28, by - 44, d.width - 56, 38), bioEdit);
            if (Button(new Rect(d.x + 28, by, 180, 54), "SAVE", true)) { s.bio = ClipBio((bioEdit ?? "").Trim()); s.Save(); bioFor = null; GUI.FocusControl(null); return; }
            if (Button(new Rect(d.x + 220, by, 280, 54), "WRITE ONE FOR ME")) { bioEdit = Bios.Roll(s); GUI.FocusControl(null); }
            if (Button(new Rect(d.xMax - 208, by, 180, 54), "CLOSE")) { bioFor = null; GUI.FocusControl(null); }
        }
    }
}
