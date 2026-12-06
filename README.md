# AD-NOSTRA: THE RUINED WAR · Unity edition
### Anno Domini 2137 · After the Catharsis

A Unity port of the browser version of Ad-Nostra (the `Ad-Nostra` folder). It now carries the browser version's features, with a new interface and graphics settings that adapt to the PC it runs on.

## Open it
1. In **Unity Hub**, choose **Add → Add project from disk** and pick this folder.
2. Open it with **Unity 6** (any 6000.x). If Hub says the version isn't installed, pick the Unity 6 editor you have.
3. On first open, the project makes `Assets/Scenes/AdNostra.unity`, opens it, adds it to the build and switches to linear colour. Press **Play**.

You can also press Play in any empty scene: the game sets itself up. If the scene ever goes missing, use the menu **Ad-Nostra → Set up the main scene**.

No packages are downloaded: the project only uses Unity's built-in modules, the Built-in Render Pipeline and IMGUI.

## What came across from the browser version
| Browser (three.js) | Unity |
|---|---|
| `assets/*.glb` | `Assets/StreamingAssets/Models/`, loaded at runtime by `GlbLoader.cs` (meshes, skins, PBR textures) |
| `src/soldier.js` procedural animation | `SoldierRig.cs`, a line-for-line port. The attack keyframes in `SoldierActs.Generated.cs` were generated from `soldier.js` |
| `makeWeapon`, `makeScythe` | `Weapons.cs` |
| Movement (`MV`) and Souls combat (`SOUL`, `ATTACKS`) | `Player.cs`, with the same numbers (`GameData.cs`) |
| `makeEnemy`, `updateEnemies`, `bossLogic` | `Remnant.cs`: Hollowed, Echo Drones, the Remnant of the Catharsis |
| `src/data.js` | `Resources/AdNostra/data.json` (classes, quests, Codex, tips, the Governor's lines) |
| `audio.js` + menu theme | `SoundBoard.cs` |
| HTML/CSS HUD | `Hud.cs` (IMGUI, redesigned) |
| Batched scenery, wall grid | `Batcher.cs`, `Blockers.cs` |
| `buildCity`, the street grid, `DSTYLE` wards, the walk graph | `City.cs` |

The browser's world is right-handed and Unity's left-handed, so the loader mirrors X. The animation poses are still written in the browser's numbers and converted when applied (`SoldierRig.FromThree`), so they can be tuned side by side with `soldier.js`.

## What's in the game
- An "Establishing uplink" loading screen, then the title screen: Croxian Mascar with his scythe on a pedestal out on the savannah at sunset, a holographic sigil behind him: **Continue**, **New Ascendant**, your **Ascendants** roster, **Codex** and **Settings**
- **The Ascendant maker** (New Ascendant): your Ascendant stands on the pedestal and turns as you drag. Three tabs: **Identity** (name, gender: male, female or non-binary, which sets the build and pronouns, and race; women of Chompy, Grek and Erisian have their own female sculpts, with every option fitted to them; non-binary Ascendants and the human armour use the race's main body, shaped), **Appearance** (face: bare, visor helm, half-mask or hood; cape or no cape; armour colour, skin tone, hair colour, visor glow) and **Class**. Surprise Me rolls a look. The other Ascendants in the city get looks of their own (`Appearance.cs`)
- **Four playable races**, chosen on New Ascendant: **Human** (the Ascendant armour), **Chompy** (blue-skinned aliens in violet plate), **Grek** (broad, long-bearded warriors) and **Erisian** (rose-and-black armour and a cape). Every race can be any class; the other Ascendants in the city come in all four
- Three classes, the full movement set and Souls combat (stamina, block, parry, riposte, backstab, lock-on, flasks, beacons)
- The Governor's quest line from *The Turned* to *The Last Remnant*
- **Deputy Governors**: like any office, the Governor's has sick days. Croxian Mascar holds his dais on 80% of the days in the year; on the rest, one of his three deputies stands in for that single day, chosen at random: **Orion Mascar** (power level 9 as deputy), **Darius Ancin** (8) or **Malia Mascar** (7). The deputy gives out Croxian's mission for the day in his words, framed by their own, and stays on the dais instead of joining your party (a companion who is called up rejoins you the next day). The next day they're back among the people of the city as usual. The schedule follows the real calendar, the same for everyone, and changes at local midnight; the title screen and the HUD show who governs today
- **Real time of day**: the sun follows your computer's clock (and the season), through blue hour, sunset, golden hour and full day; at night the moon lights the savannah and the stars come out. The title screen keeps its sunset
- The Legends (Orion, Malia, Nico, James, Darius, Josiah, Tama), bot Ascendants, the party, chat commands and the Salt Lantern
- **Everyone walks like themselves** (`GaitStyle` in `SoldierRig.cs`): Orion's long, square-shouldered march; Malia poised, chin up, feet in line; Nico quick and springy, always looking about; James slow and measured with his head a little bowed; Darius's easy patrol, eyes on the street, his battle rifle at low ready across his body (shouldered with both hands when he fires); Josiah straight-backed and precise; Tama brisk and leaning into it; Ines low and smooth on soft knees, head turning. The shared walk keeps the shoulders level (the pelvis dips toward the swinging leg), so nobody waddles
- **Ines Alvarez**, Talina Mascar's twin sister: Orion's sister-in-law and the Governor's aunt, a veteran of the Third World War, power level 8. She dual-wields two violet energy swords, built like Orion's and Tama's. She keeps to Tuldran's Roost and Taiman's Dune and nowhere else, riding the tram between them. She cuts down the Sworn and fights a dragon from behind its shoulder, out of its breath and its claws, holding its attention while you fight it. She won't finish one alone (with nobody else in the lair she pulls back at 40%), and when she's badly hurt she falls back to the lair's tram stop to regroup. She doesn't join parties, but she fights for any Ascendant in the lairs
- **The big city**, as in the browser version: Ad-Nostra now runs out from the old wall round Concordia Plaza to a rampart 560 m out, open to the sea in the south. A street every 72 m and an avenue every third line, nearly a thousand buildings on their lots, parks with baobabs and fountain squares, lamps, palms down the avenues, awnings and neon over the shops, a palm boulevard round the old wall and a seafront promenade either side of the Harbour. Five wards, each built its own way: **the Spire Wards** round the old wall, **Northgate** (the glass ward, the tallest towers) beyond the Crater, **Kopje Heights** and **Sunrise Ward** west and east, and **the Dhow Quarter**, the whitewashed old town by the sea. Windows light up after dark. The districts, the Crater, the lairs, the Homestead and the plains where the herds graze stay open ground inside the walls. Townsfolk walk the pavements, hover-cars follow the avenues, and the Ascendants, Legends and your companions find their way along the streets (`City.cs`)
- Tuldran and Taiman in their lairs, wildlife, traffic and crowds, the districts, the harbour and the ferry
- **Skills, satchel, gathering and crafting** (I, or K for crafting); gather at rocks, trees and wrecks with E
- **The Homestead** south-west of the city: build with blocks you craft (H)
- **Trams** between fifteen stops, five of them out in the new wards (ride from any stop you've found), and a **world map** (M) plus minimap
- **Power levels and armour**: every district has a power level; Ilse Varn in the plaza sells armour, flask charges and weapon tuning
- **Several Ascendants**, and **Residents**: retire an Ascendant and they live in the city as an ally who levels up. A Resident can't be played (no Play or Continue) until you **Recall** them from the Ascendants roster. When one levels up, a notification card slides in at the side of the screen
- **Guilds** (J, `Game.Social.cs`): five of them, each with a motto, a leader, a message of the day and a level to join (Concord Legion, Savannah Watch, Lantern Regulars, Pale Hunters, Dawnbreakers). Join from the guild window, with `/guild join name`, or by talking to a member you meet in the city (E on another Ascendant: wave, ask for a hand, ask about their guild, or invite them into yours). Your guild has its own channel, a roster of who's here, online elsewhere or away, and ranks you climb by fighting for it (Initiate, Member, Veteran, Officer). Your guildmates' tags show in green over their heads, and they cheer when you level up
- **Four chat channels**, as tabs over the chat (Tab switches while typing; on touch, the channel button in the top row): **General** (everyone, as before), **Guild** (only while you're in one), **Exciting Roleplay** (a SFW roleplay hangout with its own select regulars, in character and unhinged) and **Beef Chat** (a select few Ascendants trash-talking each other for no reason; it swears, so it stays hidden behind a language warning until you accept it, and `/beef off` hides it again). Talk in a channel and its people answer you. Whispers: `/w name message`, `/r` to reply
- **Asking the other Ascendants for help**, like a real MMO: say you need a hand in General or Guild ("can someone help me at the crater?", "lfg tuldran"), or whisper someone, and they answer. Some come and join your group for a few minutes (up to two at once, on top of your three companions; across the city they take the tram), some give a tip, some are busy. Questions ("how do I craft?", "where do I get armour?") get answers. They ask too: reply "me" or "sure" and they join you, and send a few credits as thanks afterwards

## Graphics and performance
- **Runs on low-end PCs on every setting, Ultra included** (aimed at 4 GB laptops with basic integrated graphics). What makes that possible, on all tiers:
  - The Legends' 110k-triangle sculpts are simplified to 10–22k when loaded (textures kept), and beyond about 20 m they switch to the low-poly copies shipped in the models (~2.6k)
  - Model textures are compressed when loaded (about 194 MB uncompressed down to roughly 10–35 MB); the dragons are simplified too
  - **A quicker start**: the loading screen only waits for what the title screen and the city's build need (the Ascendant armour, Croxian, and today's deputy if there is one). The other models load behind the title screen ("PREPARING THE CITY" at the bottom left), the next few files on their way while each one is built. Press Continue before that's done and the loading screen comes back just for the rest. Textures that need shrinking are shrunk in one pass instead of halving repeatedly
  - In fullscreen the game never renders more than 1080 lines (a 4K panel gets a 1080p image scaled up); no MSAA; short shadow distances; 60 fps cap
- Quality tiers (Low / Medium / High / Ultra) only change cheap extras: shadows (none / hard / soft), bloom, render height (720 / 900 / 1080 / 1080), grass and crowd sizes, view distance, surface grain and cloud detail. Auto picks one from your hardware and steps down if the frame rate stays under 30
- Bloom, ACES tonemapping, colour grading, contrast, adaptive sharpening, a faint lens fringe, vignette and fine grain (`Post.cs`)
- **A photographed sky**: one sky in four lights (day, sunrise, sunset, night), wrapped seamlessly round the horizon and crossfaded by the real sun's height, so the same clouds go from dawn gold to midday blue to sunset violet to a starry night. The photos' setting sun turns to face the real sun, and the real sun's disc and the moon, in its real phase, are drawn over them (`AdNostraSky.shader`; the drawn sky with its moving clouds is the fallback)
- A sea with rolling swell, sky reflections and a sun glitter path
- Grass that glows when the sun is behind it, with gusts rolling across the savannah. At the edge of the grass distance the blades sink into the ground instead of popping away
- **The open savannah wears a photo of the real ground** (`Resources/AdNostra/Textures/SavannahGround.png`, made seamless): dry grass over red earth, projected from above every 3.2 m and mixed at two rotated scales so the repeat doesn't show. It shades the ground's own colours, so the districts' edges, the lairs and the beach keep theirs. Where the season has greened the plains, the ground fades patch by patch to a second photo, of green grass (`GreenGrass.png`), which also covers the city's watered lawns and parks all year
- **Seasons by the real calendar** (`Season.cs`, `AdNostraSeason.cginc`): Ad-Nostra keeps an East African savannah's year. The short rains green the plains from November, the long rains peak in April, and from June the grass dries back to gold, driest in September. The green spreads across the plains in patches; in the rains the grass grows taller, a few tips flower, the acacias and baobabs green up and the light bounced off the land turns greener. The city's lawns and palms are watered and stay green all year. `/season wet`, `/season dry`, `/season 0-100` fix the season (kept between visits); `/season auto` follows the calendar again. It is all done in the game's own shaders, at no cost to the frame rate, on every tier and in the browser
- World-space grain and weathering on the city's stone, plaster and metal; metals reflect the sky
- Distance culling for characters, wildlife and grass; static scenery batched per material; small props merged
- Settings: graphics tier, bloom, frame-rate counter, music, mouse sensitivity, invert Y and field of view

## Play it in a browser (WebGL)
1. In **Unity Hub**, add the **Web Build Support** module to your Unity 6 editor (Installs → gear → Add modules).
2. In Unity, use the menu **Ad-Nostra → Build and Run for Web** to build and open the game in your browser, or **Ad-Nostra → Build for Web** to just build. The build goes to `Builds/Web`.
3. To play a build on your PC, double-click **Play Ad-Nostra.bat** in `Builds/Web`: it starts a small local server (PowerShell, nothing to install) and opens the game in your browser; keep its window open while you play. Opening `index.html` itself won't run the game (browsers block that), so the page says to use the launcher instead.
4. To put it online, upload the contents of `Builds/Web` to a static host that serves it at its own address over https: GitHub Pages, Netlify or Cloudflare Pages. (itch.io works for playing, but runs the game inside its own page, so phones can't install it from there.)

### Installing and offline play
Once it's online, the game can be installed and then plays with no connection:
- **Android** (Chrome): an "Install AD-NOSTRA" button appears at the top right (or use the browser menu → Install app). The icon opens it fullscreen and in landscape
- **iPhone / iPad** (Safari): Share → Add to Home Screen. Open the new icon once while online, since iOS keeps a separate copy for home-screen apps
- **Computers** (Chrome or Edge): the install button too, or the install icon in the address bar

The first visit saves every file (about 150 MB) through `sw.js`, the page's service worker, and says "Saved for offline play" when that's done. Each Build for Web writes `offline.json` with a new version, so after you upload a new build, players get it the next time they open the game online.

What's different in the browser: the interface uses a bundled font (DejaVu Sans Condensed, `Resources/AdNostra/Fonts`), since a browser build can't reach the computer's fonts; the sun follows the browser's local time zone (`WebClock.cs` asks the page, since Unity's web runtime has no time-zone data); frame pacing is left to the browser; there's no Quit button; the auto graphics tier tops out at High (pick Ultra in Settings if your PC can take it). Saves and settings live in the browser's storage for the site the game is hosted on. The first load downloads about 120 MB of character models, so it takes a while on a slow connection.

## On phones and tablets
The web build plays on phones and tablets, in landscape. The touch controls (`TouchControls.cs`) turn on by themselves on a touch screen and hand back to the keyboard and mouse when you press a key:
- **Left thumb**: touch anywhere on the lower left for a stick. Push to the ring to run, drag past it to sprint
- **Right thumb**: drag anywhere free to look, pinch to zoom. ⚔ attack (tap light, hold heavy) · ◈ block/parry (hold) · ⟳ slide/roll · ⬆ jump (hold to glide) · ◎ lock on (tap to lock or switch, hold to let go) · abilities and ⚗ flask along the bottom
- **☝ prompt**: when there's something to talk to, rest at, gather or ride, the prompt is a button
- **Top row**: MENU (BACK when a window is open), MAP, SATCHEL, HERO, BUILD (at the Homestead), GUILD, CHAT (a dot means unread messages)
- **The chat window** (CHAT): big channel tabs (General, Guild, Exciting RP, Beef), the whole log to scroll with a finger, and buttons for what you say most: Say Something (the phone's keyboard), Ask for Help, I'll Help (when someone's asking), Reply (to the last whisper), o/ and Thanks. The Beef Chat warning has big buttons too
- **The guild window** (GUILD) fills the screen in large type; the guild and member lists scroll by dragging
- **Talking to people** (☝ prompt on another Ascendant or a Legend): the conversation is drawn large, with taller buttons
- **Notification cards** appear at the top of the screen. When someone asks the city for help, or whispers you, the card has a button (I'LL HELP, REPLY): one tap answers
- **Building**: ✚ places a block at the crosshair, ◈ switches to removing; tap a block in the bar to pick it
- Names and chat use the phone's own keyboard

The in-game HUD is drawn larger on touch screens. The menus and windows keep their desktop layout, so their text is small on a phone. The page (`Assets/WebGLTemplates/AdNostra`) goes fullscreen on the first tap on Android, asks you to turn the device sideways in portrait, and blocks page zoom. On an iPhone, Safari can't go fullscreen; use Share → Add to Home Screen for a full-screen icon. Phones get the Low graphics tier. Loading takes longer and uses more memory than on a computer; older phones (around 3 GB of RAM or less) may not manage it.

To try the touch controls in the editor: Window → General → Device Simulator, pick a phone, press Play.

## Controls
**Keyboard and mouse:** WASD move · Shift sprint · Space jump/flip/glide · Q slide or roll · Q+Space bullet jump · drag to look, wheel to zoom · left click light attack, hold for heavy · hold right mouse to block/parry · Tab lock on, Z to release · 1–2 abilities · 3 flask · E talk/rest/gather/ride · I satchel · K crafting · M map · J guilds · H build (1–8 block, R remove) · C character · G dance · Enter chat (Tab for the next channel) · F1 controls · Esc menu

**Chat commands:** `/help` · `/w name message`, `/r message` · `/g`, `/rp`, `/beef` (switch channel, or say something there) · `/guild` (window), `/guild list`, `/guild join name`, `/guild leave`, `/guild info` · `/party`, `/dismiss name` (helpers too) · `/who` · `/beef off`
