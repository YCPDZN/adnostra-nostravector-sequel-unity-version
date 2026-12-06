using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace AdNostra
{
    // AD-NOSTRA: the game. Press Play in any scene and this sets everything up (see Boot below): it loads the models,
    // builds the world, shows the title screen and runs the world once you enter it.
    public partial class Game : MonoBehaviour
    {
        public static Game I;

        public enum Mode { Loading, Menu, Create, World }
        public Mode mode = Mode.Loading;
        public bool paused, dialogueOpen, sheetOpen, helpOpen;
        public float loadProgress; public string loadWhat = "";

        [System.NonSerialized] public World world;
        [System.NonSerialized] public TitleStage stage;   // the title screen's backdrop: Croxian Mascar with his scythe
        [System.NonSerialized] public Life life;
        public Fx fx;
        public SoundBoard sound;
        public Camera cam;
        [System.NonSerialized] public Player player;
        [System.NonSerialized] public SaveData save;
        public readonly List<Remnant> enemies = new List<Remnant>();
        [System.NonSerialized] public Remnant boss;
        [System.NonSerialized] public Dragon activeDragon;
        public float time;

        // camera (main.js G.cam)
        public float camYaw = Mathf.PI, camPitch = 0.2f, camDist = 5.2f;

        // the Governor
        float govYaw = Mathf.PI, govLineT = 20;

        // messages the HUD shows
        // sys: a game message (loot, quests, levels), shown over every channel while the chat is closed; all: a whisper,
        // shown in every channel. The General channel is 'chat'; the others are in Game.Social.cs
        public class ChatLine { public string text; public Color col; public float t; public bool sys, all; }
        public readonly List<ChatLine> chat = new List<ChatLine>();
        public string centerMsg; public float centerMsgT;
        public string[] banner; public float bannerT;
        public string prompt; public System.Action promptAction;
        public string dialogueTitle, dialogueText, dialogueSub; [System.NonSerialized] public List<(string label, System.Action act)> dialogueButtons = new List<(string, System.Action)>();
        [System.NonSerialized] public World.Zone zone; bool zoneInit;
        public bool bossActive;
        float autosave = 20;
        bool lostState;

        // ---------------------------------------------------------------- boot
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindAnyObjectByType<Game>() != null) return;
            new GameObject("AD-NOSTRA").AddComponent<Game>();
        }

        void Awake()
        {
            if (I && I != this) { Destroy(gameObject); return; }
            I = this;
            Application.targetFrameRate = WebClock.IsWeb ? -1 : 120;   // in a browser, -1 lets the page's own frame timing drive the game
            // one sun: switch off the default scene's light; one camera: reuse the scene's, or make one
            foreach (var l in FindObjectsByType<Light>()) if (l.type == LightType.Directional) l.enabled = false;
            cam = Camera.main;
            if (!cam) { var cg = new GameObject("Main Camera") { tag = "MainCamera" }; cam = cg.AddComponent<Camera>(); cg.AddComponent<AudioListener>(); }
            cam.nearClipPlane = 0.1f; cam.farClipPlane = 3000; cam.fieldOfView = 60;
            cam.clearFlags = CameraClearFlags.Skybox;
            Quality.Load();
            if (!cam.GetComponent<Post>()) cam.gameObject.AddComponent<Post>();
            Quality.Apply(cam);
            cam.allowHDR = true; cam.allowMSAA = true;
            fx = gameObject.AddComponent<Fx>();
            sound = gameObject.AddComponent<SoundBoard>();
            gameObject.AddComponent<Hud>();
            gameObject.AddComponent<TouchControls>();
            StartCoroutine(Load());
        }

        IEnumerator Load()
        {
            mode = Mode.Loading;
            // only what the title screen and the world's build need (Models.cs); the rest loads behind the title
            var first = new List<string> { "soldier", "croxian" };
            var dep = Deputy.Today;
            if (dep != null)
            {
                var c = Lines.Characters().Find(x => x.S("id") == dep.id);
                string m = c != null ? c.S("model") : null;
                if (m != null && !first.Contains(m)) first.Add(m);
            }
            yield return Models.Load(first, (p, what) => { loadProgress = p * 0.55f; loadWhat = what; });
            loadWhat = "the savannah"; loadProgress = 0.65f;
            yield return null;
            world = new World();
            world.Build();
            BuildSystems();
            life = new Life(world);
            loadWhat = "the map"; yield return null;
            places.RenderMap(cam);
            loadProgress = 1;
            SpawnZuri();
            stage = new TitleStage(world);
            yield return null;
            mode = Mode.Menu;
            StartCoroutine(Models.LoadRest());   // the other Ascendants' bodies, the Hollowed, the Legends, the dragons
            save = SaveData.Exists ? SaveData.Load() : null;
            sound.PlayTheme();
            WebClock.NotifyLoaded();   // in a browser: the page can now save every file for offline play
        }

        // ---------------------------------------------------------------- entering the world
        // a new Ascendant from the maker's draft (name, class, race, build, face, cape, colours)
        public void NewAscendant(SaveData d)
        {
            save = new SaveData
            {
                name = string.IsNullOrWhiteSpace(d.name) ? "Ascendant" : d.name.Trim(), cls = d.cls, visor = d.visor, race = Races.Get(d.race).id,
                gender = d.gender, face = d.face, cape = d.cape, armourColour = d.armourColour, skin = d.skin, hair = d.hair,
                homeworld = Races.HomeOf(Races.Get(d.race), d.homeworld)?.name ?? "",
                bio = string.IsNullOrWhiteSpace(d.bio) ? "" : (d.bio.Trim().Length > Bios.MAX ? d.bio.Trim().Substring(0, Bios.MAX) : d.bio.Trim()),
            };
            save.Save();
            EnterWorld();
        }

        public void EnterWorld()
        {
            if (!Models.AllLoaded) { if (!waitingForModels) StartCoroutine(EnterWhenLoaded()); return; }
            if (save == null) save = SaveData.Load() ?? new SaveData();
            if (save.rest == "cove") save.rest = "plaza";   // (Hawthorne's Cove's beacon is gone: Fort Hawthorne for a loyalist, the plaza for anyone else)
            var start = save.rest == "plaza" || world.beacons.Count == 0 ? world.spawn : world.BeaconById(save.rest).pos + new Vector3(0, 0, 2.2f);
            start = OutlawSafe(start);   // an enemy of Ad-Nostra (a bio still loyal to Hawthorne) starts outside town, in Fort Hawthorne
            Crafting.Ensure(save);
            stage?.Leave(cam);
            world.day?.Resume();   // the real time of day
            player = new Player(this, save, start);
            EnterSystems();
            player.yaw = 0; camYaw = Mathf.PI; camPitch = 0.2f;
            SpawnEnemies();
            SpawnPeople();
            RestoreParty();
            InitSocial();   // guilds, the chat channels, help requests (Game.Social.cs)
            mode = Mode.World;
            sound.EnterWorld();
            if (Outlaw && Loyalist && Flat(player.pos - World.FORT) < 60)
            {   // Hawthorne's own: in his fort, at the bottom of the world
                Chat("You wake in Fort Hawthorne, in Antarctica: Terra Imperia's last stronghold. The Talina sails from the end of the Ice Shelf Landing's pier back to Ad-Nostra's Harbour, where the Legends will attack you on sight.", ERR);
                Chat("WASD to move, mouse drag to look, click to attack, hold right mouse to block. F1 for all the controls.", new Color(0.75f, 0.75f, 0.75f));
                Banner("ENEMY OF AD-NOSTRA", "FORT HAWTHORNE", "ANTARCTICA · THE LAST STRONGHOLD OF TERRA IMPERIA");
            }
            else if (Outlaw)
            {   // outside the walls: the city knows what you are
                string where = Homestead.InArea(player.pos, 30) ? "at your Homestead, outside Ad-Nostra's walls" : World.South(player.pos) ? "in Antarctica" : "by a beacon, outside town";
                Chat("You wake " + where + ". The city knows you're its enemy: in town, the Legends will attack you on sight.", ERR);
                Chat("WASD to move, mouse drag to look, click to attack, hold right mouse to block. F1 for all the controls.", new Color(0.75f, 0.75f, 0.75f));
                Banner("ENEMY OF AD-NOSTRA", Homestead.InArea(player.pos, 30) ? "THE HOMESTEAD" : World.South(player.pos) ? "ANTARCTICA" : "OUTSIDE TOWN", "OUTSIDE TOWN");
            }
            else
            {
                if (deputy != null) Chat("Welcome to Ad-Nostra, " + save.name + ". Croxian Mascar is away today; " + deputy.name + " waits on his dais as Deputy Governor, just ahead.", Mats.Hex(0x6fe3ff));
                else Chat("Welcome to Ad-Nostra, " + save.name + ". The Governor waits on his dais, just ahead.", Mats.Hex(0x6fe3ff));
                if (deputy != null) Chat(Deputy.Line(deputy, "announce"), GOV);
                Chat("WASD to move, mouse drag to look, click to attack, hold right mouse to block. F1 for all the controls.", new Color(0.75f, 0.75f, 0.75f));
                Banner("SANCTUARY", "CONCORDIA PLAZA", "AD-NOSTRA · ANNO DOMINI 2137");
            }
            zone = world.ZoneAt(player.pos); zoneInit = true;
        }

        // Continue or New Ascendant pressed before the background loading finished: the loading screen until it has
        bool waitingForModels;
        IEnumerator EnterWhenLoaded()
        {
            waitingForModels = true;
            var was = mode;
            mode = Mode.Loading;
            while (!Models.AllLoaded)
            {
                loadProgress = Models.Progress;
                loadWhat = string.IsNullOrEmpty(Models.Current) ? "the city" : Models.Current;
                yield return null;
            }
            loadProgress = 1;
            waitingForModels = false;
            mode = was;   // (EnterWorld sets the world's mode)
            EnterWorld();
        }

        public void QuitToTitle()
        {
            StopAfk(null);
            save?.Save();
            LegendStore.Save(npcs);
            foreach (var e in enemies) e.Dispose();
            enemies.Clear(); boss = null; bossActive = false; activeDragon = null;
            if (player != null) { Destroy(player.rig.group); player = null; }
            ClearPeople();
            paused = false; Time.timeScale = 1; dialogueOpen = false; sheetOpen = false;
            mode = Mode.Menu; sound.LeaveWorld(); sound.PlayTheme();
        }

        void SpawnEnemies()
        {
            foreach (var e in enemies) e.Dispose();
            enemies.Clear();
            for (int i = 0; i < 12; i++) { var p = world.FreeSpot(World.RESV, 6, 48); enemies.Add(new Remnant("hollowed", Random.Range(1, 4), p.x, p.z)); }
            for (int i = 0; i < 10; i++) { var p = world.FreeSpot(World.TENE, 4, 58); enemies.Add(new Remnant("drone", Random.Range(2, 5), p.x, p.z)); }
            for (int i = 0; i < 4; i++) { var p = world.FreeSpot(World.TENE, 4, 50); enemies.Add(new Remnant("hollowed", 3, p.x, p.z)); }
            for (int i = 0; i < 8; i++) { var p = world.FreeSpot(World.CRATER, 30, 64); enemies.Add(new Remnant("hollowed", Random.Range(4, 7), p.x, p.z)); }
            for (int i = 0; i < 4; i++) { var p = world.FreeSpot(World.CRATER, 30, 60); enemies.Add(new Remnant("drone", Random.Range(4, 7), p.x, p.z)); }
            for (int i = 0; i < 6; i++) { var p = world.FreeSpot(new Vector3(0, 0, 150), 90, 200); if (p.magnitude > 90 && Dragon.LairAt(p) == null && world.ZoneAt(p) == null) enemies.Add(new Remnant("hollowed", Random.Range(1, 3), p.x, p.z)); }
            // the Reservoir's Brutes and Sentinels, deep in the basin
            for (int i = 0; i < 2; i++) { var p = world.FreeSpot(World.RESV + new Vector3(0, 0, 25), 4, 18); enemies.Add(new Remnant("hollowed", 3, p.x, p.z, false, "brute")); }
            // the Ashfall Tenements' Stalkers and Cinder Drones
            for (int i = 0; i < 5; i++) { var p = world.FreeSpot(World.TENE, 10, 56); enemies.Add(new Remnant(i < 3 ? "hollowed" : "drone", Random.Range(3, 5), p.x, p.z, false, i < 3 ? "stalker" : "cinderdrone")); }
            // the Sunken Rail Yards
            for (int i = 0; i < 10; i++) { var p = world.FreeSpot(World.RAIL, 6, 58); enemies.Add(new Remnant("hollowed", Random.Range(4, 7), p.x, p.z, false, "rusthollow")); }
            for (int i = 0; i < 5; i++) { var p = world.FreeSpot(World.RAIL, 6, 58); enemies.Add(new Remnant("drone", Random.Range(4, 7), p.x, p.z, false, "scrapdrone")); }
            // the dragons' lairs: the Sworn, and the dragons themselves
            foreach (var L in Dragon.LAIRS)
            {
                for (int i = 0; i < 12; i++) { var p = world.FreeSpot(L.c, 34, Dragon.LAIR_R - 12); enemies.Add(new Remnant("hollowed", Random.Range(26, 31), p.x, p.z, false, L.guards[0])); }
                for (int i = 0; i < 6; i++) { var p = world.FreeSpot(L.c, 34, Dragon.LAIR_R - 12); enemies.Add(new Remnant("drone", Random.Range(26, 31), p.x, p.z, false, L.guards[1])); }
                var d = Dragon.Make(L); if (d != null) enemies.Add(d);
            }
            boss = new Remnant("boss", 7, World.CRATER.x, World.CRATER.z + 2);
            enemies.Add(boss);
            // Antarctica: the Frostbound in the White Waste, the Black Glacier's ice-things, and Erebus's fire-born
            for (int i = 0; i < 14; i++) { var p = world.FreeSpot(World.WASTE, 10, 215); enemies.Add(new Remnant("hollowed", Random.Range(3, 6), p.x, p.z, false, "frosthollow")); }
            for (int i = 0; i < 7; i++) { var p = world.FreeSpot(World.WASTE, 10, 215); enemies.Add(new Remnant("drone", Random.Range(3, 6), p.x, p.z, false, "icedrone")); }
            for (int i = 0; i < 10; i++) { var p = world.FreeSpot(World.GLACIER, 8, 105); enemies.Add(new Remnant("hollowed", Random.Range(5, 8), p.x, p.z, false, "frosthollow")); }
            for (int i = 0; i < 6; i++) { var p = world.FreeSpot(World.GLACIER, 8, 105); enemies.Add(new Remnant("drone", Random.Range(5, 8), p.x, p.z, false, "icedrone")); }
            for (int i = 0; i < 2; i++) { var p = world.FreeSpot(World.GLACIER, 10, 60); enemies.Add(new Remnant("hollowed", 7, p.x, p.z, false, "glacierbrute")); }
            for (int i = 0; i < 10; i++) { var p = world.FreeSpot(World.EREBUS, 8, 80); enemies.Add(new Remnant("hollowed", Random.Range(7, 10), p.x, p.z, false, "emberhollow")); }
            for (int i = 0; i < 5; i++) { var p = world.FreeSpot(World.EREBUS, 8, 80); enemies.Add(new Remnant("drone", Random.Range(7, 10), p.x, p.z, false, "cinderdrone")); }
            for (int i = 0; i < 10; i++)
            {   // a few strays out on the open ice
                var p = world.FreeSpot(World.ANT, 150, World.ANT_BOUND - 40);
                var z = world.ZoneAt(p);
                if (z != null && z.id == "antarctica" && p.z < World.ANT_SHORE - 60 && Flat(p - World.LANDING) > 150 && Flat(p - World.FORT) > 120) enemies.Add(new Remnant("hollowed", Random.Range(2, 4), p.x, p.z, false, "frosthollow"));
            }
        }


        // ---------------------------------------------------------------- input helpers
        public bool Playing => mode == Mode.World && !paused && !dialogueOpen && !chatOpen && player != null;
        public bool Sprint => (AfkDriving && afkSprint) || Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) || TouchControls.Sprint;
        public bool BlockHeld => Playing && ((AfkDriving && afkBlock) || Input.GetMouseButton(1) || TouchControls.Held("block")) && !(home != null && home.building);
        public Vector3 CamForward() => new Vector3(-Mathf.Sin(camYaw), 0, -Mathf.Cos(camYaw));
        Vector3 CamRight() => new Vector3(-Mathf.Cos(camYaw), 0, Mathf.Sin(camYaw));

        public Vector3? InputDir()
        {
            if (!Playing) return null;
            if (afkOn) return afkMove;   // AFK mode steers (Game.Afk.cs)
            float fx = 0, fz = 0;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) fz += 1;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) fz -= 1;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) fx -= 1;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) fx += 1;
            if (!TouchControls.Active && Input.GetMouseButton(0) && Input.GetMouseButton(1)) fz = 1;
            fx += TouchControls.Move.x; fz += TouchControls.Move.y;   // the touch stick
            var d = CamForward() * fz + CamRight() * fx;
            return d.sqrMagnitude > 0.0004f ? d.normalized : (Vector3?)null;
        }

        // the mouse: a click is a light attack, a hold a heavy one, a drag turns the camera
        Vector2 mouseDown0; float mouseT0; bool dragged, heavyFired, leftDown;
        Vector2 lastMouse, rightDown0;

        void HandleInput()
        {
            if (chatOpen) return; // typing in the chat
            if (Input.GetKeyDown(KeyCode.Escape) && mode == Mode.World) Back();
            if (Input.GetKeyDown(KeyCode.F1)) helpOpen = !helpOpen;
            if (paused) return;
            if (Input.GetKeyDown(KeyCode.C)) sheetOpen = !sheetOpen;
            if (mode == Mode.World && player != null && !dialogueOpen)
            {
                if (Input.GetKeyDown(KeyCode.I) || Input.GetKeyDown(KeyCode.K)) { ui = ui == "satchel" ? null : "satchel"; if (ui != null && Input.GetKeyDown(KeyCode.K)) satTab = 2; }
                if (Input.GetKeyDown(KeyCode.M)) ui = ui == "map" ? null : "map";
                if (Input.GetKeyDown(KeyCode.J)) ui = ui == "guild" ? null : "guild";
                if (Input.GetKeyDown(KeyCode.H)) ToggleBuild(!home.building);
                if (Input.GetKeyDown(KeyCode.B)) ToggleAfk();   // AFK mode (Game.Afk.cs)
                if (home.building)
                {
                    for (int k = 0; k < 8; k++) if (Input.GetKeyDown(KeyCode.Alpha1 + k)) { home.sel = k + 1; home.remove = false; }
                    if (Input.GetKeyDown(KeyCode.R)) home.remove = !home.remove;
                }
            }
            if (TouchControls.Active) TouchInput();   // Game.Touch.cs (the mouse code below would read the touches as clicks and drags)
            else
            {
                Vector2 m = Input.mousePosition;
                Vector2 delta = m - lastMouse; lastMouse = m;
                if (Hud.MouseOverUI) { leftDown = false; return; }
                if (Input.GetMouseButtonDown(0)) { leftDown = true; mouseDown0 = m; mouseT0 = Time.unscaledTime; dragged = false; heavyFired = false; }
                if (leftDown && Input.GetMouseButton(0))
                {
                    if (!dragged && (m - mouseDown0).magnitude > 6) dragged = true;
                    if (!dragged && !heavyFired && Time.unscaledTime - mouseT0 > 0.33f && Playing && !home.building) { heavyFired = true; player.StartAttack("heavy"); }
                }
                if (Input.GetMouseButtonUp(0) && leftDown)
                {
                    leftDown = false;
                    if (!dragged && !heavyFired && Playing) { if (home.building) BuildAction(home.remove); else player.StartAttack("light"); }
                }
                if (Input.GetMouseButtonDown(1)) rightDown0 = m;
                if (Input.GetMouseButtonUp(1) && Playing && home.building && (m - rightDown0).magnitude < 6) BuildAction(true);
                bool turning = (leftDown && dragged && Input.GetMouseButton(0)) || Input.GetMouseButton(1);
                if (turning && (player == null || player.lockOn == null))
                {
                    camYaw += delta.x * 0.006f * Quality.sensitivity;
                    camPitch = Mathf.Clamp(camPitch - delta.y * 0.004f * Quality.sensitivity * (Quality.invertY ? -1 : 1), -0.35f, 1.25f);
                }
                float wheel = Input.mouseScrollDelta.y;
                if (Mathf.Abs(wheel) > 0.01f) camDist = Mathf.Clamp(camDist - wheel * 0.6f, 2.5f, 16);
            }
            if (!Playing) return;
            var P = player;
            if (Input.GetKeyDown(KeyCode.Space)) P.Jump();
            P.jumpHeld = Input.GetKey(KeyCode.Space) || TouchControls.Held("jump");
            if (Input.GetKeyDown(KeyCode.Q)) P.Crouch(true);
            if (Input.GetKeyUp(KeyCode.Q)) P.Crouch(false);
            if (Input.GetKeyDown(KeyCode.Tab)) P.ToggleLock();
            if (Input.GetKeyDown(KeyCode.Z) || Input.GetMouseButtonDown(2)) P.SetLock(null);
            if (Input.GetKeyDown(KeyCode.Alpha1)) P.UseAbility(0);
            if (Input.GetKeyDown(KeyCode.Alpha2)) P.UseAbility(1);
            if (Input.GetKeyDown(KeyCode.Alpha3)) P.UseFlask();
            if (Input.GetKeyDown(KeyCode.G)) P.danceT = 6;
            if (Input.GetKeyDown(KeyCode.E) && promptAction != null) promptAction();
        }

        // ---------------------------------------------------------------- the frame
        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            time += dt;
            if (mode == Mode.Loading) return;
            // Scripts recompiled during Play mode: Unity reloads the code but keeps only serialized fields, so the
            // world, player and the rest are gone while 'mode' survives. Nothing can carry on from that; stop cleanly
            // (in the editor) instead of throwing every frame.
            if (world == null || (mode == Mode.World && player == null))
            {
                if (!lostState) { lostState = true; Debug.LogWarning("AD-NOSTRA: scripts were recompiled during Play mode and the game state was lost. Stopping Play mode; press Play again."); }
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#endif
                return;
            }
            HandleInput();
            var qm = Quality.Monitor(Time.unscaledDeltaTime, cam); if (qm != null) Chat(qm, new Color(0.8f, 0.8f, 0.8f));
            if (world != null && player != null)
            {   // where the Ascendant is, and how fast they're going (the penguins watch)
                float sp = dt > 0 ? Flat(player.pos - world.watcher) / dt : 0;
                world.watcherSpeed = sp > 30 ? 0 : Mathf.Lerp(world.watcherSpeed, sp, 0.25f);   // (a ferry crossing isn't running)
                world.watcher = player.pos; world.watcherFighting = player.combatT > 0;
            }
            if (world != null) world.Update(cam.transform.position, time);
            if (life != null && !paused) life.Update(dt, time, cam.transform.position, mode == Mode.World ? player : null);
            UpdateNpcs(dt);
            if (mode != Mode.World) { MenuCamera(dt); return; }
            UpdateGovernorOfDay(dt);
            if (paused) return;
            UpdateAfk(dt);   // AFK mode: the bot's turn at the controls (Game.Afk.cs)
            player.Update(dt);
            UpdatePeople(dt);
            UpdateSystems(dt);
            if (player.target != null && !player.target.alive && player.target != player.lockOn) player.target = null;
            foreach (var e in enemies.ToArray()) e.Update(this, dt);
            enemies.RemoveAll(e => e.removed);
            UpdateShards(dt);
            UpdateInteract();
            UpdateZone();
            centerMsgT -= dt; bannerT -= dt;
            if ((autosave -= dt) <= 0) { autosave = 20; save.Save(); LegendStore.Save(npcs); }   // the legends' XP between levels too
        }

        void LateUpdate()
        {
            if (mode == Mode.World && player != null && world != null) WorldCamera(Time.deltaTime);
        }

        void MenuCamera(float dt)
        {
            if (stage != null) { stage.Frame(cam, time); return; }
            float a = time * 0.05f + 2.6f;
            var target = world != null ? world.daisPos + new Vector3(0, 4.5f, 6) : Vector3.up * 4;
            cam.transform.position = target + new Vector3(Mathf.Sin(a) * 26, 6 + Mathf.Sin(time * 0.1f) * 2, -Mathf.Cos(a) * 26);
            cam.transform.LookAt(target);
        }

        void WorldCamera(float dt)
        {
            var P = player;
            // Body framing: the camera looks at your chest, a little over your right shoulder; the shoulder offset eases
            // away as you zoom out, so a wide view is still centred on you.
            float sh = Mathf.Clamp01((9 - camDist) / 6) * 0.55f;
            var head = new Vector3(P.pos.x, P.pos.y + 1.45f, P.pos.z);
            var tgt = head + CamRight() * sh;
            var cp = tgt + new Vector3(Mathf.Sin(camYaw) * Mathf.Cos(camPitch), Mathf.Sin(camPitch), Mathf.Cos(camYaw) * Mathf.Cos(camPitch)) * camDist;
            cp.y = Mathf.Max(0.5f, cp.y);
            var clear = Blockers.Ray(head, cp); // keep the camera out of walls
            bool hit = (clear - cp).sqrMagnitude > 0.01f;
            cam.transform.position = Vector3.Lerp(cam.transform.position, clear, hit ? 0.5f : Mathf.Min(1, dt * 14));
            cam.transform.LookAt(tgt);
            float sp = P.vel.magnitude, fov = Quality.fov + Mathf.Clamp01((sp - Data.Mv.run) / 12) * 14;
            cam.fieldOfView += (fov - cam.fieldOfView) * Mathf.Min(1, dt * 4);
        }

        // ---------------------------------------------------------------- the Governor and his father
        void UpdateNpcs(float dt)
        {
            if (world == null) return;
            // Croxian Mascar turns to watch you when you come near his dais
            var gov = world.governor;
            if (gov)
            {
                float want = Mathf.PI;
                if (player != null && Flat(player.pos - world.daisPos) < 14) want = Mathf.Atan2(player.pos.x - world.daisPos.x, player.pos.z - world.daisPos.z);
                govYaw = Mathf.LerpAngle(govYaw * Mathf.Rad2Deg, want * Mathf.Rad2Deg, 1 - Mathf.Exp(-dt * 2)) * Mathf.Deg2Rad;
                gov.transform.rotation = Quaternion.Euler(0, govYaw * Mathf.Rad2Deg, 0);
                if (player != null && mode == Mode.World && Flat(player.pos - world.daisPos) < 16 && (govLineT -= dt) <= 0)
                {
                    govLineT = Random.Range(35f, 60f);
                    if (deputy != null && deputyNpc != null) Chat(deputy.name + " (Deputy Governor): " + Deputy.Line(deputy, "idle", save != null ? save.name : null), Mats.Hex(0x6fe3ff));
                    else
                    {
                        var lines = Data.D.mascarIdle;
                        if (lines != null && lines.Length > 0) Chat("Croxian Mascar: " + lines[Random.Range(0, lines.Length)], Mats.Hex(0x6fe3ff));
                    }
                }
            }
        }

        // ---------------------------------------------------------------- talking, resting, gathering (E)
        void UpdateInteract()
        {
            prompt = null; promptAction = null;
            var P = player; if (P.dead) return;
            if (Flat(P.pos - world.daisPos) < 7.5f) { prompt = "Talk to " + GovernorName + ", " + GovernorTitle; promptAction = OpenGovernor; return; }
            if (InteractPeople()) return;
            if (InteractSystems()) return;
            foreach (var b in world.beacons)
                if (Flat(P.pos - b.pos) < 3.5f) { var bb = b; prompt = "Rest at the Concord Beacon"; promptAction = () => RestAt(bb); return; }
            var q = Quest;
            if (q != null && q.type == "shard" && save.questState == "active")
                foreach (var s in world.shards)
                    if (s.active && Flat(P.pos - s.pos) < 3) { var ss = s; prompt = "Recover the beacon shard"; promptAction = () => TakeShard(ss); return; }
        }

        void RestAt(World.Beacon b)
        {
            var P = player;
            save.rest = b.id; save.flasks = save.flaskMax; P.hp = P.MaxHp; P.en = P.MaxEn; P.st = P.MaxSt;
            // as at a bonfire, the Remnants you've cut down rise again
            foreach (var e in enemies) if (!e.alive && !e.temp && !e.isBoss) e.deadT = e.respawn + 1;
            Banner("BEACON KINDLED", b.name.ToUpperInvariant(), "FLASKS REFILLED · YOU WILL RETURN HERE");
            fx.Ring(b.pos, Mats.Hex(0x3ee6ff), 4, 0.9f); fx.Burst(b.pos + Vector3.up * 2, Mats.Hex(0x3ee6ff), 40, 3);
            save.Save();
        }

        void TakeShard(World.Shard s)
        {
            s.active = false; s.respawnT = 45; s.go.SetActive(false);
            fx.Burst(s.pos + Vector3.up, Mats.Hex(0xff2b4a), 30, 3);
            Chat("You recover a [Beacon Shard].", Mats.Hex(0xff8a9a));
            QuestEvent("shard");
        }

        void UpdateShards(float dt)
        {
            foreach (var s in world.shards) if (!s.active && (s.respawnT -= dt) <= 0) { s.active = true; s.go.SetActive(true); }
        }

        World.Zone lastWard; float wardBannerT = -100;   // the city's wards: a banner when you walk into a new one

        void UpdateZone()
        {
            var z = world.ZoneAt(player.pos);
            if (zoneInit && z == zone) return;
            var prev = zone; zone = z; zoneInit = true;
            bool quiet = (prev == null || prev.safe) && (z == null || z.safe) && prev != null && z != null;
            bool ward = z != null && world.city != null && world.city.IsWard(z);
            if (quiet && prev.id != "city" && z.id != "city" && !ward) return;
            if (z != null && z.id == "lantern") { Banner("WELCOME TO", "THE SALT LANTERN", "THE CANTINA OF AD-NOSTRA"); return; }
            if (prev != null && prev.id == "lantern") return;
            if (z != null && z.id == "antarctica") { Banner("ENTERING", "ANTARCTICA", "THE FROZEN CONTINENT"); return; }
            if (z != null && z.safe && World.South(z.c)) { Banner("ANTARCTICA", z.name, z.sub.ToUpperInvariant()); return; }
            if (z == null) Banner("ENTERING", "THE SAVANNAH", Season.Green > 0.5f ? "GREEN WITH THE RAINS TO THE EDGE OF THE SKY" : "GOLDEN GRASS TO THE EDGE OF THE SKY");
            else if (z.safe)
            {
                if (z.id == "plaza") Banner("SANCTUARY", z.name, z.sub.ToUpperInvariant());
                else if (ward && (z != lastWard || Time.time > wardBannerT + 60)) { Banner("AD-NOSTRA", z.name, z.sub.ToUpperInvariant()); lastWard = z; wardBannerT = Time.time; }
            }
            else Banner("ENTERING", z.name, "◆ POWER LEVEL " + z.pl);
        }

        // ---------------------------------------------------------------- quests from the Governor
        public QuestDef Quest => Data.D.quests != null && save != null && !Outlaw && save.questIndex < Data.D.quests.Length ? Data.D.quests[save.questIndex] : null;   // no quests for an enemy of Ad-Nostra

        string Fill(string s) => (s ?? "").Replace("{name}", save.name);

        void OpenGovernor()
        {
            var q = Quest;
            dialogueOpen = true; dialogueButtons.Clear();
            dialogueTitle = "CROXIAN MASCAR · GOVERNOR OF AD-NOSTRA"; dialogueSub = null;
            if (Outlaw)
            {   // nothing for you here
                dialogueSub = "ENEMY OF AD-NOSTRA";
                dialogueText = Lines.Any("OUTLAW_GOVERNOR");
                dialogueButtons.Add(("LEAVE", () => dialogueOpen = false));
                return;
            }
            bool dep = deputy != null && deputyNpc != null;
            if (dep) deputyNpc.talkT = 12;
            if (q == null) { dialogueText = "Rest, Hero. There is always more to do, but not tonight."; dialogueButtons.Add(("Farewell", () => dialogueOpen = false)); if (dep) OpenDeputy(q); return; }
            if (save.questState == "offer")
            {
                dialogueText = Fill(q.offer) + "\n\n<b>" + q.title.ToUpperInvariant() + "</b>\n" + q.obj + " (" + q.count + ")\n" + q.zone + "\nReward: " + q.xp + " XP · " + q.cr + " credits";
                dialogueButtons.Add(("Accept", () => { save.questState = "active"; save.questProgress = 0; dialogueOpen = false; Banner("QUEST ACCEPTED", q.title.ToUpperInvariant(), q.obj.ToUpperInvariant()); save.Save(); }));
                dialogueButtons.Add(("Not yet", () => dialogueOpen = false));
            }
            else if (save.questState == "active")
            {
                dialogueText = Fill(q.active) + "\n\n" + q.obj + ": " + save.questProgress + " / " + q.count;
                dialogueButtons.Add(("I'm on my way", () => dialogueOpen = false));
            }
            else
            {
                dialogueText = Fill(q.done);
                dialogueButtons.Add(("Complete quest", () =>
                {
                    dialogueOpen = false;
                    GainXp(q.xp); save.credits += q.cr;
                    Chat("Quest complete: " + q.title + ". +" + q.xp + " XP, +" + q.cr + " credits.", Mats.Hex(0x6fe3ff));
                    Banner("QUEST COMPLETE", q.title.ToUpperInvariant(), "+" + q.xp + " XP · +" + q.cr + " CREDITS");
                    if (!q.repeat) save.questIndex = Mathf.Min(save.questIndex + 1, Data.D.quests.Length - 1);
                    save.questState = "offer"; save.questProgress = 0;
                    save.Save();
                }));
            }
            if (dep) OpenDeputy(q);   // the same quest and buttons, in the deputy's words
        }

        void QuestEvent(string type)
        {
            var q = Quest;
            if (q == null || save.questState != "active") return;
            if (q.type != type && !(q.type == "any" && (type == "hollowed" || type == "drone"))) return;
            save.questProgress++;
            Chat(q.obj + ": " + Mathf.Min(save.questProgress, q.count) + " / " + q.count, Mats.Hex(0x9fe9ff));
            if (save.questProgress >= q.count)
            {
                save.questState = "ready";
                Banner("OBJECTIVE COMPLETE", q.title.ToUpperInvariant(), "RETURN TO THE GOVERNOR");
                save.Save();
            }
        }

        // ---------------------------------------------------------------- combat resolution
        // you hit a Remnant (dmg is the move's base damage)
        public void PlayerHit(Remnant e, float baseDmg, float poise, bool forcedCrit = false)
        {
            if (e == null || !e.alive) return;
            bool crit = forcedCrit || player.RollCrit();
            float amt = baseDmg * player.DmgScale * (crit && !forcedCrit ? 1.8f : 1) * Random.Range(0.92f, 1.08f) * PlScale(PlayerPL, e.pl);
            HitEnemy(e, amt, crit, poise, false);
        }

        // src: the Ascendant or ally who struck, or null for you
        public void HitEnemy(Remnant e, float amt, bool crit, float poise, bool dot, Npc src = null)
        {
            if (e == null || !e.alive || e.removed) return;   // a bolt still in flight can land after the Remnant was cleared (quit to title)
            if (src == null && CatharsisFriend && !e.dragon)
            {   // your own blows: the Catharsis' creatures are on your side now
                if (player != null && lastAllyMsg <= time - 2) { lastAllyMsg = time; fx.Float(e.pos, "ALLY", Mats.Hex(0xff5a6e), e.height + 0.2f); }
                return;
            }
            if (src != null) amt *= PlScale(src.pl, e.pl);
            int a = Mathf.Max(1, Mathf.RoundToInt(amt));
            e.hp -= a;
            bool yours = src == null || (src.party && player != null && Flat(src.pos - player.pos) < 45);   // your companions' hits count as yours
            if (yours) e.tagged = true;
            bool show = src == null || (player != null && Flat(e.pos - player.pos) < 30);
            if (show) fx.Float(e.pos, a.ToString(), crit ? Mats.Hex(0xffd166) : (dot ? Mats.Hex(0xff8a9a) : src != null ? new Color(0.85f, 0.85f, 0.85f, 0.85f) : Color.white), e.height * 0.75f * (e.group ? e.group.transform.localScale.y : 1) + (e.type == "drone" ? 0.6f : 0), crit);
            if (src == null && player != null) player.combatT = 6;
            if (!e.chasing) e.Engage(this, src);
            else if (src == null && e.npcTarget != null && Random.value < 0.15f) e.npcTarget = null;   // sometimes it turns on you
            if (poise > 0 && !e.dragon) // enough hits break a Remnant's poise and stagger it
            {
                e.poise -= poise; e.poiseT = 3;
                if (e.poise <= 0)
                {
                    e.poise = e.poiseMax; e.wind = 0; e.stagT = e.isBoss ? 1.6f : 1.3f;
                    fx.Float(e.pos, "STAGGERED", Mats.Hex(0xffd84a), e.height + 0.2f);
                }
            }
            if (e.hp <= 0) KillEnemy(e, src);
        }

        float lastAllyMsg = -100;

        void KillEnemy(Remnant e, Npc src)
        {
            e.Kill();
            if (e is Dragon dg) dg.Slain(this);
            if (src != null && src.alive) src.GainXp(e);
            fx.Burst(e.pos + Vector3.up * e.height * 0.5f, e.isBoss ? Mats.Hex(0xff2b4a) : Mats.Hex(0xff5a6e), e.isBoss ? 120 : 30, e.isBoss ? 9 : 4);
            if (player == null) return;   // an ally finished it off while you were on the title screen
            if (player.target == e && player.lockOn != e) player.target = null;
            if (!e.tagged) { if (e.isBoss) BossDisengage(); return; }   // someone else's kill
            float xp = e.xp; int diff = save.level - e.level;
            if (diff >= 4) xp *= 0.2f; else if (diff >= 2) xp *= 0.6f;
            GainXp(Mathf.RoundToInt(xp));
            int cr = e.isBoss ? 300 : e.dragon ? 1500 : Random.Range(2 + e.level, 7 + e.level * 3);
            save.credits += cr; save.kills++;
            Chat("You loot " + cr + " credits.", new Color(0.7f, 0.88f, 0.95f));
            SocialKill(e);   // your guild standing, and the Ascendants helping you
            QuestEvent(e.isBoss ? "boss" : e.type);
            if (e.isBoss) { Chat(save.name + " has destroyed the Remnant of the Catharsis!", Mats.Hex(0x6fe3ff)); BossDisengage(); }
        }

        void GainXp(int n)
        {
            if (save == null || player == null || save.level >= 30) return;
            if (save.aleT > 0) n = Mathf.RoundToInt(n * 1.2f);   // Lantern Ale
            if (afkOn) afkXp += n;
            save.xp += n; fx.Float(player.pos, "+" + n + " XP", Mats.Hex(0xc9a3ff), 2.8f);
            while (save.xp >= Data.XpNext(save.level) && save.level < 30)
            {
                save.xp -= Data.XpNext(save.level); save.level++;
                player.hp = player.MaxHp; player.en = player.MaxEn;
                Banner("LEVEL UP", "LEVEL " + save.level, "YOUR POWER GROWS");
                fx.Ring(player.pos, Mats.Hex(0xe8c46a), 6, 1.2f); fx.Burst(player.pos + Vector3.up, Mats.Hex(0xe8c46a), 40, 4);
                Chat("Congratulations, you have reached level " + save.level + "!", Mats.Hex(0x6fe3ff));
                GuildCheer(save.level);
                save.Save();
            }
        }

        // a Remnant's blow landing on you
        // a Legend's blow, on an enemy of Ad-Nostra (Npc.HuntPlayer): it lands in town too, where no Remnant can reach
        // you; a roll avoids it, a block facing them takes it on stamina
        public void HitPlayerBy(Npc n, float amt, bool melee)
        {
            var P = player;
            if (P == null || P.dead || n == null) return;
            amt *= Mathf.Min(2f, PlScale(n.pl, PlayerPL));
            amt = Mathf.Round(P.Defend(Mathf.Max(1, Mathf.Round(amt)), null, melee, false));
            if (amt <= 0) return;
            if (P.block)
            {
                float dx = n.pos.x - P.pos.x, dz = n.pos.z - P.pos.z, l = Mathf.Max(1e-4f, Mathf.Sqrt(dx * dx + dz * dz));
                if ((Mathf.Sin(P.yaw) * dx + Mathf.Cos(P.yaw) * dz) / l >= 0.3f)
                {
                    P.st -= Mathf.Max(8, amt * 1.1f); P.stT = Data.Soul.delay;
                    if (P.st < 0) { P.st = 0; P.block = false; P.staggerT = 1; amt *= 0.6f; fx.Float(P.pos, "GUARD BROKEN", Mats.Hex(0xff9a3c), 2.5f); }
                    else amt *= 1 - P.A.block;
                    amt = Mathf.Round(amt);
                }
            }
            P.combatT = 6;
            P.hp -= amt; fx.Float(P.pos, "-" + amt, Mats.Hex(0xff5a6e), 2.3f);
            Hud.Hurt();
            if (P.hp <= 0) { PlayerDie(); Chat(Lines.Any("OUTLAW_DEATH"), ERR); }
        }

        // where an enemy of Ad-Nostra wakes: never in town (they would be cut down again); at their Homestead
        // (a Hawthorne loyalist: in Fort Hawthorne, in Antarctica, Terra Imperia's last stronghold)
        Vector3 OutlawSafe(Vector3 want) => Outlaw && InTown(want) ? (Loyalist ? World.FORT_SPAWN : Homestead.Centre + new Vector3(0, 0, -16)) : want;

        public void HitPlayer(float amt, Remnant src, bool melee, bool aoe)
        {
            var P = player;
            if (P == null || P.dead) return;
            if (world.SafeAt(P.pos)) return;   // sanctuary: nothing reaches you here (bolts in flight, slams, breath)
            if (CatharsisFriend && src != null && !src.dragon) return;   // the Catharsis' creatures spare their own (a slam meant for someone else, a stray bolt)
            if (src != null) amt *= PlScale(src.pl, PlayerPL);
            amt = Mathf.Round(P.Defend(Mathf.Max(1, Mathf.Round(amt)), src, melee, aoe));
            if (amt <= 0) return;
            P.combatT = 6;
            P.hp -= amt; fx.Float(P.pos, "-" + amt, Mats.Hex(0xff5a6e), 2.3f);
            Hud.Hurt();
            if (P.hp <= 0) PlayerDie();
        }

        void PlayerDie()
        {
            player.Die();
            foreach (var e in enemies) if (e.chasing && e.npcTarget == null) { e.chasing = false; e.returning = true; }
            save.Save();
        }

        public void Respawn()
        {
            var b = world.BeaconById(save.rest);
            player.Respawn(OutlawSafe(b.pos + new Vector3(0, 0, 2.2f)));
            camYaw = Mathf.PI;
        }

        public void BossEngage()
        {
            if (bossActive) return;
            bossActive = true;
            Chat("The Remnant of the Catharsis: \"THE WILL OF ZARK DOES NOT DIE.\"", Mats.Hex(0xff5a6e));
            sound.Boss(true);
        }

        public void BossDisengage() { bossActive = false; sound.Boss(false); }

        // ---------------------------------------------------------------- messages
        public void Msg(string s) { centerMsg = s; centerMsgT = 1.3f; }
        public void Banner(string a, string b, string c = "") { banner = new[] { a, b, c }; bannerT = 2.8f; }
        public void Chat(string s, Color c, bool sys = true)
        {
            chat.Add(new ChatLine { text = s, col = c, t = time, sys = sys });
            if (chat.Count > 60) chat.RemoveAt(0);
            if (!sys && chatTab != CH_GENERAL) unread[CH_GENERAL] = Mathf.Min(99, unread[CH_GENERAL] + 1);
        }

        static float Flat(Vector3 v) => Mathf.Sqrt(v.x * v.x + v.z * v.z);

        void OnApplicationQuit() { if (mode == Mode.World) { save?.Save(); LegendStore.Save(npcs); } }
    }
}
