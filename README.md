# SE2 GPS Control

Control over the GPS markers on the HUD: hide Mission & Contracts GPS, find ore from a sorted list, and keep far-away block markers off the screen.

Space Engineers 2 prototype plugin (`SE2GPSControl.dll`). You hide mission markers from the normal GPS screen, and the mission is not cancelled.

## Before you run it

This is a prototype plugin, not part of the game. A plugin is code that runs inside Space
Engineers 2 with the same access to your PC as any program you start, and it is not signed or
checked by anyone. Only run it if you trust the person who gave you this zip, and back up any
save you care about first.

## Try it

Unzip into `C:\Games\SE2GPSControl`, or into your existing plugins folder if you already have one. Keep `0Harmony.dll`
in the same folder as `SE2GPSControl.dll`; the plugin needs both. Then run it one of two ways:

- **Option 1: double-click `launch.cmd`** in that folder. It finds Space Engineers 2 through Steam and
  starts it with the plugin. If it can't find Steam, run `.\find-game.ps1 -SteamDir "<folder containing steam.exe>"`
  once in PowerShell.
- **Option 2: start from Steam.** Right-click Space Engineers 2 in your Steam Library > Properties >
  Launch Options, and add `-plugins:"C:\Games\SE2GPSControl\SE2GPSControl.dll"` (if you used your own plugins folder,
  put its path there instead).

**Using more than one plugin from Steam?** Put them all in one `-plugins:` entry with a `;` between them.
With two separate entries, only the first plugin starts.
`-plugins:"C:\Games\SE2GPSControl\SE2GPSControl.dll;C:\Games\OtherPlugin\OtherPlugin.dll"`

In game: load a world with a mission marker on the HUD, open the map (M) and its GPS list, select the marker under
System > Contracts and press the same show/hide button you use for your own GPS points.

## What it does

- The GPS list is ordered System, Personal, Ore. Minimize a header and it stays minimized, also after a restart.
- A new **Ore** group in the GPS list, below Personal. When one of your detectors finds ore, the plugin makes a marker
  for it by itself, and it stays after you drive away, quit and reload. Sites are grouped by ore type, nearest first.
  Each header shows how many there are, how far the nearest one is, and "hidden" when they are off the HUD.
- New finds show on the HUD straight away, at any distance. Select one site, one ore type or the whole Ore group and
  press the show/hide button to switch them. Hide a type and new finds of it are still listed, but start hidden.
- **Mined out:** select a site and press **Mined out**, which takes the place of the delete button. It is struck through,
  taken off the HUD and moved to the bottom of its group, and leftover traces there will not bring it back. The button
  then says **Put back**, to undo that. The game does not say how much ore is left, so this is always your call.
- You can rename a site or copy its coordinates like one of your own GPS points.
- Ore and points of interest are kept per world, in the `ore-sites` folder next to the DLL, not in the save. Keep that
  folder when you update the plugin. The game finds ore only with a working detector: on the vehicle you are driving, or
  at a base with "Broadcast with antenna" on and an antenna.
- A new **Points of Interest** group under System, next to Contracts: the game's own encounters (outposts, wrecks,
  camps). One is added by itself when you come within range of its antenna (10 km), and it stays after you leave, quit
  and reload. The show/hide button works on one or on the whole group, and **Visited** strikes a place through and takes
  it off the HUD; **Put back** undoes that.
- Encounters are **purple** on the HUD. Your own antennas stay green. Encounter ships on the move turn purple too, but are
  not added to the list, because the place would be wrong a moment later.
- An encounter without a working antenna can't be found this way. On someone else's server the plugin can't see who owns
  an antenna, so there they all stay green and none are added.
- A new row under System in the GPS list: **Distant blocks** (blocks with "Show On HUD" switched on). Select it and
  press the show/hide button to show or hide every block marker more than 5 km away. Bright means shown, dim means
  hidden. Nearby ones always show. Distant ones start hidden.
- All of this only changes your own screen: block settings, the map and other players are not affected. The
  Distant blocks choice and the minimized headers are kept in `settings.json` next to the DLL.
- The show/hide button now works on the HUD for mission and contract markers. In the plain game it only
  hides them on the map.
- Their rows in the list are bright when shown and dim when hidden, like your own points. In the plain game
  they are always grey.
- When every mission marker is hidden, the mission text box and the Colonization Progress bar at the top left
  disappear too. Show a mission marker again and they come back.
- The mission itself is untouched, and the marker keeps following its target.
- If all your mission markers are hidden, the next step's marker starts hidden too. If any is showing, new
  ones show.
- Mission markers are not copied into your GPS list. Their setting is the game's own per-marker one.

## Why Distant blocks is here

Any block can be given a HUD marker with its "Show On HUD" setting. In the plain game that has two problems:

- **No distance limit.** The marker shows however far away the block is, so a base on the other side of the planet
  still puts its markers on your screen. Several together become a numbered stack, such as [2] or [3], with nothing
  to tell you they are blocks and not GPS points.
- **No owner check.** The setting is saved on the block and sent to every player. The game code that draws these
  markers does not check who owns the block, so on a server other people's markers could end up on your HUD, and
  yours on theirs. You would expect them to be for the owner and their faction only. This comes from reading the
  code of 4.1.1.97; it has not been tested in multiplayer.

**Distant blocks** deals with the first problem: block markers more than 5 km away stay off your HUD until you want
them. It only hides them on your screen. The block's own setting is never changed, so nothing is switched off for
you or anyone else, and without the plugin the markers are back.

It does not fix the second problem. Other people's markers within 5 km still show, and other players still see yours.
To remove a marker for everyone, switch off "Show On HUD" on the block itself.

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
- Ore sites and points of interest are not drawn on the planet map, only on the HUD and in the GPS list.
- Two deposits of the same ore within 30 m of each other count as one site.
- The 5 km limit for blocks is fixed. Own GPS points, antennas, fast travel and backpack markers have no distance limit.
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
The built plugin is `[install drive location]\SE2GPSControl\bin\Deploy\SE2GPSControl.dll`.
`package.ps1` makes the shareable zip in `dist\`.
