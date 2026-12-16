# REDLINE HORIZON migration audit

Source of record is Redline-Horizon (1).zip (SHA-256 6aa221072dae07ddaaffcb9f3694fdb32a06f75be248ba665370c4293982a06c). Play.html is the offline reference and is identical inside and outside the archive (b69e5cee118ed9e1549fa725514d31c23d49bed2526df6eb48c3012060a20efc). The ZIP contains 76 entries including five editable Blender projects. Keep the ZIP intact. The original README and docs/DEVELOPMENT.md describe the authoring conventions. See CREDITS.md for the original credits and CC0 texture sources. Its links refer to the archive.

## Subsystem map

| Original in src/ | Native design and differences |
|---|---|
| main.ts, core/Game.ts, core/math.ts | A scene script owns lifecycle, menu state, streaming and fixed 120 Hz simulation with a 100 ms frame cap. The simulation can run without a renderer. |
| config/settings.ts, config/touchControlsConfig.ts, input/Controls.ts | Flax keyboard, gamepad and touch events. Local player settings and records are independent of browser storage. |
| world/roads.ts | Tools/export.ts runs only during migration in an extracted copy. It reads actual centripetal Catmull–Rom spaced samples and headings at the original arc divisions. Survey.cs embeds 14,242 stops including endpoints. Linear position and wrapped heading interpolation preserve branch distances. A spatial index accelerates segment projection. |
| world/World.ts, world/Scenery.ts | Stream heightfields, surface meshes, markings and scenery around the car. Preserve the analytic macro relief, coastal shelf, tunnels and bridge flags. Scenery distribution is regenerated. |
| config/vehicleConfig.ts, physics/Vehicle.ts | SI bicycle dynamics, axle slip, damped suspension, torque interpolation and eight ratios. Four wheel ground samples add bank and slope response. |
| physics/PhysicsWorld.ts | Original Rapier solved lateral impacts while height came from a separate field. Use native heightfield and obstacle queries with custom tire integration. |
| racing/Race.ts, world/Traffic.ts | Distance gates on road zero, separate trial and race times, grid rivals, lane traffic. Preserve ordered checks even at self-intersections. |
| vehicles/Hero.ts, rendering/assets.ts | Retain the authored Vanta R1, paint and wheel material names. Split the GLB at hubs and spin pivots. Import using Flax's model tool. The six civilian models are traffic variants. Only the R1 was player-tuned. |
| rendering/Renderer.ts, Atmosphere.ts, Effects.ts | Replace WebGL, shader hooks and probe management with Flax lights, sky, fog, PBR imported materials, quality controls and native rendering. |
| camera/Camera.ts, audio/Motor.ts | Original eye offsets, chase distances, damping and orbit in a Flax Camera. Replace Web Audio oscillators with generated loop assets and AudioSource pitch. |
| ui/Hud.ts, MapView.ts, Panels.ts, Diagnostics.ts, icons.ts, CSS, index.html | Native canvas and custom drawing. Keep warm red (#fc1c32), ink (#0b0e14), uppercase menu stack and telemetry. Use world-coordinate previews. Original Barlow webfonts and Lucide DOM icons remain in the reference. |
| tests/car.test.ts, tests/race.test.ts, vite.config.ts, scripts/ | Run original npm tests and build only in a disposable copy. .NET checks cover the migrated logic. No JS toolchain is needed to run the native project. |

World coordinates remain metres, +X right, -Z forward at heading zero. Flax positions reflect Z and scale by 100. The importer converts glTF to left-handed centimetres (ModelTool.Assimp.cpp). Keep wheel and camera offsets in the same frame. Practice fields own separate extents and surface functions and never insert roads into the survey.

## API references

Target FlaxEngine tag 1.13.7014.1. Consulted official FlaxDocs manual/get-started/linux.md, manual/editor/flax-build/index.md, [runtime heightfields](https://docs.flaxengine.com/manual/terrain/tutorials/terrain-from-code.html), [virtual meshes](https://docs.flaxengine.com/manual/graphics/models/generate-model.html), FlaxSamples BasicTemplate serialization and the generated C# bindings from the tag. The runtime terrain tutorial requires SupportCookingAtRuntime. The project enables it. See the validation report for the distinction between implementation and testing.

## Content and streaming

The ZIP's five public GLBs contain 110 mesh definitions. Tools/bake.py extracts 22 scene models and generates a separate PBR material library. The original body, cockpit, steering, calipers and four spinning wheels retain their own pivots. Imported materials retain albedo and roughness/metalness where supplied. The swatch asset provides the road, wet road, seven ground categories, vegetation, five paints, four rim finishes and lamp variants. The original Poly Haven diffuse and normal JPG pairs are referenced through this asset. Panorama WebPs and vector branding are preserved in Raw for future art work. The active sky is procedural. Four synthesized WAVs replace the browser audio context.

The same scene hosts four independent Land instances, one active at a time. Selecting a map or event disposes the old sector set and resets vehicle, rivals, traffic and spawn. Selected practice maps have no event gates, damage or NPCs. Rolling Hills warps a drainage valley and layered relief with deterministic lattice noise. Mountain Valley combines an asymmetric trough with ridges and a winding pass. Drift uses a variable-radius cambered loop and an open central asphalt bowl. The surface query drives friction. Cartography.cs evaluates those same fields into the four chart assets.

The stream manager schedules one CPU patch job at a time. Main-thread upload creates 248 m sectors. A near patch is a 125 by 125 height grid sampled at 2 m. A Flax Terrain with four LODs and virtual storage supplies local collision. Its draw pass is disabled. A co-located Flax virtual model batches triangles per PBR material and decimates distant sectors to 4 or 8 m samples. Road ribbons follow the exported centreline. The 3 by 3 near ring enables obstacles. Low and Medium request up to 25 sectors, High 49 and Ultra 81. The car's contact heights come from the analytic field and road deck. A layer-zero PhysX box cast resolves lateral obstructions, while terrain is on layer one. A ray shortens the camera arm. Model release is delayed briefly to allow pending GPU uploads to complete.

## Design decisions

* Retaining the original tyre model and fixed step permits direct comparison with the ZIP's vehicle tests. A 1550 kg chassis, 2.76 m wheelbase, 0.359 m radius, 4.35 final drive and 8600 RPM ceiling come from vehicleConfig.ts.
* Four races in their original order use 50, 11, 16 and 34 gates. Coastline Run starts at 112 m. North Loop starts at the first crossing near 5758 m. Progress lookup is constrained to the next gate's neighbourhood so the shared junction cannot complete the loop early.
* Runtime placement permits sector eviction and small files. To edit the full landscape, change Land, Survey and Patch and regenerate charts. Only the bootstrap and vehicle hierarchy are serialized in the supplied scene and prefab.
* The camera uses world-space LookRotation. In the first visual test, assigning the view-space look-at rotation to the actor placed the car outside the frame at some headings. The new default time is 15:15 for paint readability and the camera includes the entire rear in chase mode.
