# SE2 GPS HUD Control

**Download:** [SE2-GPS-HUD-Control_v1.1.zip](https://github.com/BLUNT-POV/SE2-GPS-HUD-Control/releases/download/v1.1/SE2-GPS-HUD-Control_v1.1.zip)

[![YouTube](https://img.shields.io/badge/-FF0000?style=flat&logo=youtube&logoColor=white)](https://www.youtube.com/watch?v=BzJ5f1K_Jjg) **[Watch the video on YouTube](https://www.youtube.com/watch?v=BzJ5f1K_Jjg)**

Space Engineers 2 prototype plugin (`SE2GPSControl.dll`) that puts you in control of the GPS markers on your HUD, and of the size of the HUD itself:

- **Mission and contract markers** can be hidden without cancelling the mission.
- **Points of Interest**: the game's encounters you come across are kept in the list, in purple. Mark them **Visited** when you are done there, and put them back any time.
- **Distant Blocks**: block markers (blocks with "Show On HUD" switched on) more than 5 km away stay off your screen until you want them.
- **Ore** your detectors find becomes a marker that stays, in a list sorted by type and distance. Mark them **Mined out** when they are empty, and put them back any time.
- **Size buttons**: one makes the marker icons smaller, the other the game's own HUD (toolbar, control hints, pitch indicator, status panels).

## Before you run it

This is a prototype plugin, not part of the game. A plugin is code that runs inside Space
Engineers 2 with the same access to your PC as any program you start, and it is not signed or
checked by anyone. Only run it if you trust the person who gave you this zip, and back up any
save you care about first.

## Try it

**Download:** [SE2-GPS-HUD-Control_v1.1.zip](https://github.com/BLUNT-POV/SE2-GPS-HUD-Control/releases/download/v1.1/SE2-GPS-HUD-Control_v1.1.zip)

Download the zip from the [Releases page](https://github.com/BLUNT-POV/SE2-GPS-HUD-Control/releases). Unzip it into `C:\Games\SE2GPSControl`, or into your existing plugins folder if you already have one. Keep `0Harmony.dll`
in the same folder as `SE2GPSControl.dll`; the plugin needs both. Then run it one of two ways:

- **Option 1: double-click `launch.cmd`** in that folder. It finds Space Engineers 2 through Steam and
  starts it with the plugin. If it can't find Steam, open PowerShell in that folder and run this once:
  `powershell -ExecutionPolicy Bypass -File .\find-game.ps1 -SteamDir "<folder containing steam.exe>"`
- **Option 2: start from Steam.** Right-click Space Engineers 2 in your Steam Library > Properties >
  Launch Options, and add `-plugins:"C:\Games\SE2GPSControl\SE2GPSControl.dll"` (if you used your own plugins folder,
  put its path there instead).

**Using more than one plugin from Steam?** Put them all in one `-plugins:` entry with a `;` between them.
With two separate entries, only the first plugin starts.
`-plugins:"C:\Games\SE2GPSControl\SE2GPSControl.dll;C:\Games\OtherPlugin\OtherPlugin.dll"`

In game: load a world, open the map (M) and its GPS list. You should see System, Personal and Ore. Select a marker or a
group and press the show/hide button, the same one you use for your own GPS points.

## What it does

### The GPS list

<img src="images/gps-list.png" alt="The GPS list at HUD 50% with System markers and found ore, and the HUD and Icons buttons at the top right" width="369">

- The order is System, Personal, Ore. Minimize a header and it stays minimized, also after a restart.
- **Show/hide button:** works on one place, all Points of Interest, one ore type or the whole Ore group.
  A bright row is shown on the HUD, a dim one is hidden.
- **Visited / Mined out:** for points of interest and ore this takes the place of the delete button. The place is struck
  through, taken off the HUD and moved to the bottom of its group. The button then says **Put back**, to undo it.
- Points of Interest, Ore and ore type headers show how many of their places are on the HUD, such as "Ice (12 shown)", or
  "(none)" when nothing has been found yet. Distances are on the places themselves.
- You can rename these places and copy their coordinates, like your own GPS points.
- Colours on the HUD: missions orange, encounters purple, blocks dark blue, antennas green, ore light blue. Distant
  blocks have lighter text, because dark blue is hard to read.
- Headers in the list have matching colours: Contracts orange, Points of Interest purple, Personal blue, Ore teal.
- **Icon size:** the button right of the list's title ("Icons: 100%") makes the marker icons on the HUD smaller: 100, 75 or
  50 %, then back to 100. Text keeps its size, and the map does not change.

  | 100% | 75% | 50% |
  |---|---|---|
  | ![Marker with icons at 100%](images/icons-100.jpg) | ![Marker with icons at 75%](images/icons-75.png) | ![Marker with icons at 50%](images/icons-50.png) |
- **HUD size:** the button beside it ("HUD: 100%") does the same for the game's own HUD: the toolbar, control hints, pitch
  indicator with the speed and altitude boxes, the status panels in the corners, and the mission objective and colonization
  boxes at the top left. Each piece shrinks towards the place it is fixed to.
  The game's own window (Character, Grid, Build, Contracts, Trade, Map) follows it too: at 75% and 50% it is drawn smaller
  around the middle of the screen and made taller, so its bottom line and hints stay low and the lists and grids show more
  rows. At 100% it is the game's own size.

  | 100% | 75% | 50% |
  |---|---|---|
  | ![System map at 100%](images/hud-map-100.jpg) | ![System map at 75%](images/hud-map-75.jpg) | ![System map at 50%](images/hud-map-50.jpg) |
  | ![Build blocks at 100%](images/hud-blocks-100.jpg) | ![Build blocks at 75%](images/hud-blocks-75.jpg) | ![Build blocks at 50%](images/hud-blocks-50.jpg) |
- **Hint box over the window:** the game's hint box (such as "Press N to activate night vision") is hidden while that
  window is open and comes back when it closes.

### System: Colonization Progress

- The **Colonization Progress** row, first under System, shows or hides the Colonization Progress bar at the top left of
  the HUD. Only this row controls it; hiding missions does not. It starts on.

### System: mission and contract markers

- Find them under System > Contracts. The show/hide button now works on the HUD for them; in the plain game it only hides
  them on the map.
- The mission is not cancelled, and the marker keeps following its target.
- Hide every mission marker and the mission text box at the top left disappears too. Show one again and it comes back.
- While all of them are hidden, the next step's marker starts hidden too. If any is showing, new ones show.

### System: Points of Interest

- These are the game's own encounters (outposts, wrecks, camps), listed after Contracts.
- One is added by itself when you come within range of its antenna (10 km). It stays after you leave, even if you quit and reload.
- Hide the whole group and new ones are still listed, but start hidden.
- Mark them **Visited** when you are done there: they are struck through and leave the HUD. **Put back** undoes it.
- Encounter ships on the move turn purple too, but are not listed, because the place would be wrong a moment later.

### System: Distant Blocks

- A block marker is the dark blue marker a block puts on the HUD when its "Show On HUD" setting is switched on.
  It shows where that block is. Functional blocks have this setting listed in the control panel.
- The **Distant Blocks** row ("over 5 km") shows or hides all block markers more than 5 km away.
- Distant ones start hidden. Nearby ones always show.

### Personal

- Your own GPS points and groups. They work as in the plain game.

### Ore

- When one of your detectors finds ore, the plugin adds a marker by itself. It stays after you drive away, even if you quit and reload.
- Sites are grouped by ore type, nearest first. New finds show on the HUD straight away, at any distance.
- Hide a type and new finds of it are still listed, but start hidden.
- Mark them **Mined out** when they are empty: they are struck through and leave the HUD. **Put back** undoes it.
- The game does not say how much ore is left, so this is always your call. Leftover traces will not bring the site back.
- The game finds ore only with a working detector: on the vehicle you are driving, or at a base with
  "Broadcast with antenna" on and an antenna.

### What is saved

- Points of interest and ore are kept per world in the `ore-sites` folder next to the DLL, not in the save. In a brand-new
  world they are kept from your first save on.
- The Distant Blocks and Colonization Progress choices, the icon and HUD sizes and the minimized headers are in `settings.json`, also next to the DLL.
- Keep both when you update the plugin.
- Only your own screen changes: block settings and other players are not affected.

## Why Distant Blocks are here

Any functional block can be given a HUD marker with its "Show On HUD" setting. In the plain game that has two problems:

- **No distance limit.** The marker shows however far away the block is, so a base on the other side of the planet
  still puts its markers on your screen. Several together become a numbered stack, such as [2] or [3], with nothing
  to tell you they are blocks and not GPS points.
- **No owner check.** The setting is sent to every player, and the game code that draws these markers does not check who
  owns the block. On a server, other people's markers could end up on your HUD, and yours on theirs. This comes from
  reading the code of 4.1.1.97; it has not been tested in multiplayer.

The **Distant Blocks** row deals with the first problem: block markers more than 5 km away stay off your HUD until you want
them. It only hides them on your screen. The block's own setting is never changed, so nothing is switched off for
you or anyone else, and without the plugin the markers are back.

It does not fix the second problem. Other people's markers within 5 km still show, and other players still see yours.
To remove a marker for everyone, switch off "Show On HUD" on the block itself.

## Keys

The plugin adds no keys. One of the game's own is worth knowing:

- **H - Unstack Markers**, for when the HUD shows several markers as one group:
  - First press: unstacks them all and lists the name and distance of each marker.
  - Second press: re-stacks them. Markers show only a distance, until you aim at one to see its names.
  - Third press: back to the normal view.

  The game's controls list calls this key "Change Marker Granularity".

## Known limits

- Mission markers stay in the game's System > Contracts group; they cannot be moved into your own
  groups, edited or deleted.
- You can't choose marker colours yourself: the game's GPS screen has no control for it.
- Ore sites and points of interest are not drawn on the planet map, only on the HUD and in the GPS list.
- Two deposits of the same ore within 30 m of each other count as one site.
- An encounter without a working antenna can't be found.
- The 5 km range for block markers is a set distance, you cannot change it. It does not apply to your own GPS points, antennas, fast travel or backpack markers.
  The game shows an antenna only within that antenna's own range.
- `launch.cmd` starts GPS HUD Control only. To run it together with another plugin, use Option 2.
- Prototype: single player only unless stated otherwise.
- Built against Space Engineers 2 4.1.1.97 (Steam). A game update can break it.

## Logs

- Plugin: `%APPDATA%\SpaceEngineers2\GPSControl\`
- Game: `%APPDATA%\SpaceEngineers2\Temp\Logs\` (search for "Plugin NOT loaded" if nothing happens)

## License

MIT, see `LICENSE` (`LICENSE.txt` in the zip): use, change and share it, and keep the copyright line and the licence text.

## Third-party

Uses [Harmony](https://github.com/pardeike/Harmony) (`0Harmony.dll`), MIT licence - see
`0Harmony-LICENSE.txt`.

The code in `SE2Core` comes from Keen Software House's prototype-engineers skill, also MIT licence - see
`SE2Core/LICENSE.txt` (`SE2Core-LICENSE.txt` in the zip).

## Build from source

`run-game.ps1` builds, deploys a copy to `bin\Deploy` and launches the game.
The built plugin is `[install drive location]\SE2GPSControl\bin\Deploy\SE2GPSControl.dll`.
`package.ps1` makes the shareable zip in `dist\`.
