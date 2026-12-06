using UnityEngine;

namespace AdNostra
{
    // SAVE DATA (title screen, and the pause menu): export everything to a file or a save code, and import it again
    // (Core/SaveTransfer.cs). On itch.io every update of the game starts with empty storage, so this is how a save
    // survives an update, or moves to another device.
    public partial class Hud
    {
        string saveMsg; SaveTransfer.Preview saveImport; bool pauseSave;

        void SaveDataPanel(Rect p, bool inWorld)
        {
            if (Event.current.type == EventType.Layout)
            {
                var t = SaveTransfer.Take();
                if (t != null) { saveImport = SaveTransfer.Inspect(t); saveMsg = null; }
            }
            Panel(p);
            Text(new Rect(p.x + 30, p.y + 22, p.width - 60, 40), "SAVE DATA", 30, ACCENT, TextAnchor.UpperLeft, true);

            // an import waiting to be confirmed
            if (saveImport != null)
            {
                var im = saveImport;
                if (im.error != null)
                {
                    Text(new Rect(p.x + 30, p.y + 84, p.width - 60, 80), im.error, 18, new Color(1, 0.55f, 0.5f), TextAnchor.UpperLeft, false, false, true);
                    if (Button(new Rect(p.x + 30, p.yMax - 86, p.width - 60, 60), "OK")) saveImport = null;
                    return;
                }
                string names = im.count == 0 ? "No Ascendants in it." : string.Join("\n", im.names.GetRange(0, System.Math.Min(8, im.names.Count)).ToArray()) + (im.count > 8 ? "\n... and " + (im.count - 8) + " more" : "");
                string intro = "<b>Import this save?</b>" + (string.IsNullOrEmpty(im.saved) ? "" : "  <color=#9aa3ab>(saved " + im.saved.Replace("Z", " UTC") + ")</color>") +
                               "\n\nIts Ascendants are added here, and any you already have are updated to the file's version. Your other Ascendants stay. Settings come from the file." +
                               (inWorld ? "\n\nYou'll go back to the title screen first (your game is saved)." : "");
                Text(new Rect(p.x + 30, p.y + 80, p.width - 60, 150), intro, 17, TEXT, TextAnchor.UpperLeft, false, false, true);
                Text(new Rect(p.x + 30, p.y + 240, p.width - 60, p.height - 350), names, 17, ACCENT, TextAnchor.UpperLeft, false, false, true);
                float bw = (p.width - 72) / 2;
                if (Button(new Rect(p.x + 30, p.yMax - 86, bw, 60), "IMPORT", true))
                {
                    if (inWorld) { G.QuitToTitle(); pauseSave = false; page = "savedata"; }
                    saveMsg = SaveTransfer.Apply(im); saveImport = null;
                }
                if (Button(new Rect(p.x + 42 + bw, p.yMax - 86, bw, 60), "CANCEL")) saveImport = null;
                return;
            }

            bool web = WebClock.IsWeb;
            Text(new Rect(p.x + 30, p.y + 76, p.width - 60, 110),
                web ? "Keep your Ascendants safe, or take them to another device. <b>On itch.io, every update of the game starts with empty storage:</b> export your save before you update, then import it afterwards."
                    : "Keep your Ascendants safe, or take them to another device (or to the browser version). The file holds every Ascendant and Resident, the Legends' levels and your settings.",
                16, DIM, TextAnchor.UpperLeft, false, false, true);
            float y = p.y + 190, w = p.width - 60;
            if (Button(new Rect(p.x + 30, y, w, 60), "EXPORT SAVE FILE", true)) saveMsg = SaveTransfer.Export();
            if (Button(new Rect(p.x + 30, y + 72, w, 60), web ? "IMPORT SAVE FILE" : "IMPORT SAVE")) { saveMsg = SaveTransfer.StartImport(); }
            float hw = (w - 12) / 2;
            if (Button(new Rect(p.x + 30, y + 152, hw, 52), "COPY SAVE CODE")) saveMsg = SaveTransfer.CopyCode();
            if (Button(new Rect(p.x + 42 + hw, y + 152, hw, 52), "PASTE SAVE CODE")) saveMsg = SaveTransfer.PasteCode();
            string help = web ? "The save code is the same save as text: copy it into a note or a message to yourself if the file won't download, and paste it back to import."
                              : "IMPORT SAVE reads a save you've copied, or else the newest file in " + SaveTransfer.Folder + ".";
            Text(new Rect(p.x + 30, y + 214, w, 60), help, 14, DIM, TextAnchor.UpperLeft, false, false, true);
            if (!string.IsNullOrEmpty(saveMsg)) Text(new Rect(p.x + 30, y + 284, w, p.yMax - y - 300), saveMsg, 16, GREEN, TextAnchor.UpperLeft, false, false, true);
        }
    }
}
