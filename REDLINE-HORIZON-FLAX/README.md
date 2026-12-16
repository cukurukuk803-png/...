# REDLINE HORIZON

Native C# project for Flax Editor 1.13.1 (build 7014). This is a playable development build. Read [testing and remaining work](Documentation/Validation.md) before evaluating visual fidelity, portability or performance. The [migration report](Documentation/Migration.md) describes how the original world, routes and handling were transferred.

![Editor Play mode, driving on Azure Coast](Documentation/AzureCoast.png)

## Launch

1. Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and [Flax Editor](https://flaxengine.com/download/). Use a Vulkan-capable driver on Linux. Use a normal local directory for the project. A literal directory named `...` causes problems with some MSBuild globs.
2. Open **RedlineHorizon.flaxproj**. If needed, open **Content → Scenes → Main**. The saved scene contains the Horizon bootstrap. The vehicle, camera, terrain, lighting and canvas are instantiated in Play mode. The edit viewport starts empty.
3. Press **F5** and focus the Game tab. Wait for shader compilation and the first nine sectors. The console reports the asset totals and the active map. Select **Drive**, a race or **Practice Maps**. Start with Low on limited hardware. Medium is the default.
4. Practice has three spawns per map. Select one from the spawn menu. **M** opens the chart. Pick a new destination there. In an event, travel is disabled until the event ends or you leave it.

The native assets are in Content/Imported. Keep their GUIDs when editing them. Raw contains source assets for reimport, including generated charts and audio. The startup importer can restore missing top-level assets in the editor. Reimport a whole model and its material folder together if a subasset is lost. The application has no browser runtime, Node server or external asset service.

### Linux command line

Set FLAX_ROOT to the unpacked editor directory. Run from this project root.

```sh
"$FLAX_ROOT/Binaries/Tools/Flax.Build" -build -project=RedlineHorizon.flaxproj -buildTargets=GameEditorTarget -platform=Linux -arch=x64 -configuration=Development
"$FLAX_ROOT/Binaries/Editor/Linux/Development/FlaxEditor" -project="$PWD/RedlineHorizon.flaxproj" -play 13388e0ef9c34d528f971bf0a3cb82dc
```

Use the equals sign for an absolute path. The Linux CLI can treat a leading slash in a separate argument as another switch. The cloud setup uses `$HOME/.local/opt/redline/flax-1.13.1` and `$HOME/.dotnet`. Export DOTNET_ROOT and add it to PATH if needed.

## Controls

| Action | Keyboard | Gamepad |
|---|---|---|
| Navigate, select, back | Arrows, Enter, Escape or Backspace | D-pad, A, B |
| Gas, brake, hold brake to reverse | W / S or up / down | RT / LT |
| Steering, handbrake | A / D or left / right, Space | Left stick, A |
| Downshift, upshift | Q, E | LB, RB |
| Camera, map, pause | C, M, Escape | Y, Back, Start |
| Recover, return to origin | R, Shift+R | X, pause menu |
| Lights, horn, traction, stability | L, H, T, G | Use Settings for assists |
| Photo, hide UI, diagnostics | P, H in photo, F3 | Photo via pause |
| Orbit, tilt, zoom | J/L, I/K, U/O | Right stick for orbit and tilt |

Camera order is chase, far chase, bumper, hood, cockpit and orbit. In an event reset recovers toward the next gate. Practice reset stops the vehicle at its current location. Use Return to Spawn to move back. All modes are damage-free. Touch driving controls appear after the first tap. Settings, race records, best drift, trap speeds and region discovery use redline-horizon-v1.json in Flax's product-local directory.

## Verification

```sh
dotnet run -c Release --project Tests/Checks.csproj
python3 Tests/validate.py
```

In the cloud checkout with a literal `...` parent, create a symlink to this directory with an unused path and pass the absolute symlink path to dotnet. For example, use `ln -s "$PWD" /tmp/horizon` once and `dotnet run -c Release --project /tmp/horizon/Tests/Checks.csproj`. To refresh the maps after changing Land.cs, append `-- --maps` to that command from the project root, then reimport the four PNGs in Flax.

On Linux, `Tests/editor-smoke.sh` builds an isolated project, launches the actual editor with sound muted, and prints integration checks. It copies only Source, Content and the project file. It temporarily adds Tests/PlayChecks.cs.txt to the build. Use a working display, or run `DISPLAY= timeout 360 bash Tests/editor-smoke.sh` on the prepared cloud instance for a private Xvfb display and software Vulkan. The temporary folder printed at startup contains the full logs. A fresh shader cache takes time. The test records peak resident memory for the editor process during that run.

## Source maintenance

* Keep the original archive and Play.html outside this project. For an audit replay, unzip the archive in a new directory, run `npm ci`, `npm test` and `npm run build` there. For a fresh road survey, copy Tools/export.ts into that directory, run `node_modules/.bin/tsx export.ts /absolute/path/to/Survey.cs`, then compare it with Source/Game/World/Survey.cs.
* From this project root, `python3 Tools/bake.py /path/to/extracted-project` regenerates the GLB groups, PBR swatches and audio loops, and copies source textures. Reimport changed assets in Flax. These conversion tools are optional for playing.
* The zipped Blender originals remain the authoritative editable geometry. Source asset credits are in [CREDITS.md](Documentation/CREDITS.md).
