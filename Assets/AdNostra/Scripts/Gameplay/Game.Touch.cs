using UnityEngine;

namespace AdNostra
{
    // The game's side of the touch controls (UI/TouchControls.cs): the camera, the actions, and the window buttons.
    public partial class Game
    {
        float touchAttackT0; bool touchHeavyFired;

        void TouchInput()
        {
            // look: a drag across half the screen turns the camera about half way round
            if (player == null || player.lockOn == null)
            {
                var d = TouchControls.LookDelta;
                camYaw += d.x * 0.0042f * Quality.sensitivity;
                camPitch = Mathf.Clamp(camPitch - d.y * 0.0034f * Quality.sensitivity * (Quality.invertY ? -1 : 1), -0.35f, 1.25f);
            }
            if (Mathf.Abs(TouchControls.Zoom) > 1e-4f) camDist = Mathf.Clamp(camDist - TouchControls.Zoom, 2.5f, 16);
            if (!Playing) return;
            var P = player;
            if (home != null && home.building)
            {
                if (TouchControls.Pressed("attack")) BuildAction(home.remove);
                if (TouchControls.Pressed("block")) home.remove = !home.remove;
            }
            else
            {
                // as with the mouse: a tap is a light attack, holding a third of a second a heavy one
                if (TouchControls.Pressed("attack")) { touchAttackT0 = Time.unscaledTime; touchHeavyFired = false; }
                if (TouchControls.Held("attack") && !touchHeavyFired && Time.unscaledTime - touchAttackT0 > 0.33f) { touchHeavyFired = true; P.StartAttack("heavy"); }
                if (TouchControls.Released("attack") && !touchHeavyFired) P.StartAttack("light");
            }
            if (TouchControls.Pressed("jump")) P.Jump();
            if (TouchControls.Pressed("roll")) P.Crouch(true);
            if (TouchControls.Released("roll")) P.Crouch(false);
            // lock on: a tap locks or moves to the next target; holding half a second lets go
            if (TouchControls.Held("lock") && TouchControls.HeldFor("lock") > 0.5f && P.lockOn != null) P.SetLock(null);
            if (TouchControls.Released("lock") && lockTapOk) P.ToggleLock();
            lockTapOk = !TouchControls.Held("lock") || TouchControls.HeldFor("lock") <= 0.5f;
            for (int i = 0; i < P.cls.abil.Length; i++) if (TouchControls.Pressed("ab" + i)) P.UseAbility(i);
            if (TouchControls.Pressed("flask")) P.UseFlask();
            if (TouchControls.Pressed("use") && promptAction != null) promptAction();
        }
        bool lockTapOk = true;

        // Esc, or the ✕ button: close what's open, step out of building, or pause
        public void Back()
        {
            if (mode != Mode.World) return;
            if (dialogueOpen) dialogueOpen = false;
            else if (ui != null) ui = null;
            else if (home != null && home.building) ToggleBuild(false);
            else if (sheetOpen || helpOpen) { sheetOpen = false; helpOpen = false; }
            else { paused = !paused; Time.timeScale = paused ? 0 : 1; }
        }

        public void ToggleWindow(string which) { ui = ui == which ? null : which; }

        // chat from a phone: the browser's own text box brings up the phone's keyboard
        public void TouchChat()
        {
            if (WebClock.IsWeb)
            {
                var s = WebClock.Prompt("Say something (or a /command)", "");
                if (!string.IsNullOrWhiteSpace(s)) SendChat(s.Trim());
            }
            else { chatOpen = true; }
        }
    }
}
