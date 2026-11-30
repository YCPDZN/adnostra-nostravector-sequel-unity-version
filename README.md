# AD-NOSTRA · Unity edition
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

The browser's world is right-handed and Unity's left-handed, so the loader mirrors X. The animation poses are still written in the browser's numbers and converted when applied (`SoldierRig.FromThree`), so they can be tuned side by side with `soldier.js`.

## What's in the game
- Title screen with **Continue**, **New Ascendant**, your **Ascendants** roster, **Codex** and **Settings**
- Three classes, the full movement set and Souls combat (stamina, block, parry, riposte, backstab, lock-on, flasks, beacons)
- The Governor's quest line from *The Turned* to *The Last Remnant*
- The Legends (Orion, Malia, Nico, James, Darius, Josiah, Tama), bot Ascendants, the party, chat commands and the Salt Lantern
- Tuldran and Taiman in their lairs, wildlife, traffic and crowds, the districts, the harbour and the ferry
- **Skills, satchel, gathering and crafting** (I, or K for crafting); gather at rocks, trees and wrecks with E
- **The Homestead** south-west of the city: build with blocks you craft (H)
- **Trams** between ten stops (ride from any stop you've found) and a **world map** (M) plus minimap
- **Power levels and armour**: every district has a power level; Ilse Varn in the plaza sells armour, flask charges and weapon tuning
- **Several Ascendants**, and **Residents**: retire an Ascendant and they live in the city as an ally who levels up

## Graphics and performance
- Quality tiers (Potato / Low / Medium / High / Ultra), picked automatically from your graphics card, memory and CPU, and stepped down on their own if the frame rate stays under 30
- **Potato** is for old laptops with 4 GB of RAM and basic integrated graphics: the Legends use their low-poly models (about 2.6k triangles instead of 110k), no shadows, a 720p render scaled up to fill a fullscreen display, small compressed textures, a thinner crowd and a one-pass finish. A machine with under 6 GB of RAM is put on Potato automatically
- Every tier: characters switch to their low-poly copies at a distance (LOD), model textures are compressed when loaded (about 194 MB down to 30–50 MB, under 10 MB on Potato), and the dragons get simplified meshes on Low and Potato
- Bloom, ACES tonemapping, colour grading, contrast, adaptive sharpening, a faint lens fringe, vignette and fine grain (`Post.cs`)
- A golden-hour sky with drifting, sun-lit clouds; a sea with rolling swell, sky reflections and a sun glitter path
- Grass that glows when the sun is behind it, with gusts rolling across the savannah
- World-space grain and weathering on the city's stone, plaster and metal; metals reflect the sky
- Distance culling for characters, wildlife and grass; static scenery batched per material; small props merged
- Settings: graphics tier, bloom, frame-rate counter, music, mouse sensitivity, invert Y and field of view

## Not ported yet
Touch controls.

## Controls
WASD move · Shift sprint · Space jump/flip/glide · Q slide or roll · Q+Space bullet jump · drag to look, wheel to zoom · left click light attack, hold for heavy · hold right mouse to block/parry · Tab lock on, Z to release · 1–2 abilities · 3 flask · E talk/rest/gather/ride · I satchel · K crafting · M map · H build (1–8 block, R remove) · C character · G dance · F1 controls · Esc menu
