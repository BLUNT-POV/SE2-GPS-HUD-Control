# SE2 GPS Control

Control over the GPS markers on the HUD: hide Mission & Contracts GPS, and keep far-away ore and block markers off the screen.

Space Engineers 2 prototype plugin (`SE2GPSControl.dll`). You hide mission markers from the normal GPS screen, and the mission is not cancelled.

## Before you run it

This is a prototype plugin, not part of the game. A plugin is code that runs inside Space
Engineers 2 with the same access to your PC as any program you start, and it is not signed or
checked by anyone. Only run it if you trust the person who gave you this zip, and back up any
save you care about first.

## Try it

1. Unzip anywhere.
2. Double-click `launch.cmd`. It finds Space Engineers 2 through Steam and starts it with the plugin.
   If it can't find Steam, run `.\find-game.ps1 -SteamDir "<folder containing steam.exe>"` once in PowerShell.
3. Load a world with a mission marker on the HUD, open the map (M) and its GPS list, select the marker under
   System > Contracts and press the same show/hide button you use for your own GPS points.

Prefer starting from Steam? Add one line to the game's Launch Options (Steam > Space Engineers 2 > Properties).
Swap the part in [brackets] for your own location:

- **Unzipped download:** `-plugins:"[folder you unzipped to]\SE2GPSControl.dll"`
- **Built from source:** `-plugins:"[install drive location]\SE2GPSControl\bin\Deploy\SE2GPSControl.dll"`

Example: `-plugins:"H:\SE2-Prototype\SE2GPSControl\bin\Deploy\SE2GPSControl.dll"`

Keep `0Harmony.dll` in the same folder as `SE2GPSControl.dll`; the plugin needs both.

## What it does

- Three new rows under System in the GPS list: **Distant ore**, **Distant blocks** (blocks with "Show On HUD"
  switched on) and **Distant antennas**. Select one and press the show/hide button to show or hide every
  marker of that kind more than 5 km away. Bright means shown, dim means hidden. Nearby ones always show.
  Ore and blocks start hidden, antennas start shown.
- Those rows only change your own screen: block settings, the map and other players are not affected. Your
  choice is kept in `settings.json` next to the DLL.
- The show/hide button now works on the HUD for mission and contract markers. In the plain game it only
  hides them on the map.
- Their rows in the list are bright when shown and dim when hidden, like your own points. In the plain game
  they are always grey.
- When every mission marker is hidden, the mission text box and the Colonization Progress bar at the top left
  disappear too. Show a mission marker again and they come back.
- The mission itself is untouched, and the marker keeps following its target.
- If all your mission markers are hidden, the next step's marker starts hidden too. If any is showing, new
  ones show.
- No copies are added to your GPS list. The setting is the game's own per-marker one.

## Keys

The plugin adds no keys. One of the game's own is worth knowing:

- **H - Unstack Markers.** When the HUD shows more than 1 marker as a group, press H to unstack them all and list
  the name and distance of each marker in every stack. Press H again to re-stack them. In this view markers show
  only a distance, until you aim at one to see its names. A third press brings back the normal view. The game's
  controls list calls this key "Change Marker Granularity".

## Known limits

- Mission markers stay in the game's System > Contracts group; they cannot be moved into your own
  groups, edited or deleted.
- No recolouring: the game's GPS screen has no colour control for any marker.
- Markers for contracts waiting to start or ready to claim are rebuilt by the game on every load, so they
  may show again after loading a world. Hide them again.
- The 5 km limit is fixed. Own GPS points, fast travel and backpack markers have no distance limit.
- Prototype: single player only unless stated otherwise.
- Built against Space Engineers 2 4.1.1.97 (Steam). A game update can break it.

## Logs

- Plugin: `%APPDATA%\SpaceEngineers2\GPSControl\`
- Game: `%APPDATA%\SpaceEngineers2\Temp\Logs\` (search for "Plugin NOT loaded" if nothing happens)

## Third-party

Uses [Harmony](https://github.com/pardeike/Harmony) (`0Harmony.dll`), MIT licence - see
`0Harmony-LICENSE.txt`.

## Build from source

`run-game.ps1` builds, deploys a copy to `bin\Deploy` and launches the game.
`package.ps1` makes the shareable zip in `dist\`.
