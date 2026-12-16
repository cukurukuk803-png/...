using System;
using System.Collections.Generic;
using FlaxEngine;
using FlaxEngine.GUI;
using static Redline.Space;
using K = FlaxEngine.KeyboardKeys;
using B = FlaxEngine.GamepadButton;
using A = FlaxEngine.GamepadAxis;
namespace Redline;

internal enum Page { Loading, Home, Drive, Pause, Practice, Spawn, Events, Trial, Garage, Settings, Map, Photo, Results, Failed }

public sealed partial class Horizon : Script
{
    internal readonly Drive Game = new();
    internal Profile Settings;
    internal Page Page;
    internal Map Selected;
    internal int Cursor;
    internal bool Ready, Diagnostics, Clean;
    internal string Message = "Starting engine";
    internal float Toast, FrameTime;
    internal int SectorCount => stream?.Count ?? 0;
    internal Texture Cover => lib?.Cover;
    internal Texture Chart(Map map) => lib.Charts[map];
    internal bool Touch => hud.Touch;
    internal Pedals Pedals;
    private Library lib;
    private Presentation scene;
    private StreamWorld stream;
    private Vanta hero;
    private Dashboard hud;
    private Page previous;
    private float accumulator;
    private readonly List<StaticModel> pool = new();

    private readonly StaticModel[] marker = new StaticModel[2];
    private static bool Key(K key) => Input.GetKeyDown(key);
    private static bool Button(B button) => Input.GamepadsCount > 0 && Input.GetGamepadButtonDown(0, button);
    private static float Axis(A axis) => Input.GamepadsCount > 0 ? Input.GetGamepadAxis(0, axis) : 0;
    private static float Held(K key) => Input.GetKey(key) ? 1 : 0;
    private static float Dead(float x) => MathF.Abs(x) < .12f ? 0 : x;
    public override void OnStart()
    {
        var canvas = Add<UICanvas>(Actor, "Race UI");
        hud = new Dashboard(this) { Parent = canvas.GUI };
        hud.SetAnchorPreset(AnchorPresets.StretchAll, false);
        Settings = Profile.Load();
        try { lib = new Library(); }
        catch (Exception ex) { Fail(ex); }
    }
    private void Fail(Exception ex)
    {
        Page = Page.Failed;
        Message = ex.Message;
        Debug.LogException(ex);
    }
    private void StartGame()
    {
        Debug.Log($"Redline loaded {lib.Models.Count} models, {lib.Materials.Count} finishes, {lib.Sounds.Count} loops and {lib.Charts.Count} maps.");
        scene = new Presentation(Actor, lib);
        scene.Quality(Settings.Quality);
        hero = new Vanta(Actor, lib);
        for (int i = 0; i < 2; i++)
        {
            var post = marker[i] = lib.Show(Actor, "Bollard");
            post.LocalScale = new Float3(3, 5, 3);
            post.IsActive = false;
            for (int j = 0; j < post.Model.MaterialSlotsCount; j++) post.SetMaterial(j, lib.Materials["Brake"]);
        }
        Enter(Map.Horizon, 0);
        Open(Page.Home);
    }
    private void Enter(Map map, int index, Race race = null)
    {
        Game.Select(map, index, Settings.Quality, race);
        stream?.Dispose();
        stream = new StreamWorld(Actor, lib, Game.World);
        Ready = false; scene.Cut = true; accumulator = 0; Toast = 0;
        foreach (var model in pool) model.IsActive = false;
        Open(Page.Drive);
    }
    internal void Open(Page page)
    {
        if (page is Page.Garage or Page.Settings or Page.Map or Page.Photo) previous = Page;
        Page = page; Cursor = 0; Clean = false;
        hud.Clear();
        if (page != Page.Drive) Settings.Save();
    }
    internal void Back()
    {
        switch (Page)
        {
            case Page.Drive: Open(Page.Pause); break;
            case Page.Pause: Open(Page.Drive); break;
            case Page.Practice: case Page.Trial: case Page.Events: Open(Page.Home); break;
            case Page.Results: Enter(Map.Horizon, 0); Open(Page.Home); break;
            case Page.Spawn: Open(Page.Practice); break;
            case Page.Home: case Page.Loading: case Page.Failed: break;
            default: Settings.Save(); Open(previous); break;
        }
    }

    internal void Pick(int index, int step = 1)
    {
        Cursor = index;
        var s = Settings;
        int Cycle(int value, int n) => (value + n + step) % n;
        switch (Page)
        {
            case Page.Home:
                if (index == 0 && Game.World.Id == Map.Horizon && Game.Event == null && Game.Spawn == 0) Open(Page.Drive);
                else if (index == 0) Enter(Map.Horizon, 0);
                else Open(new[] { Page.Drive, Page.Events, Page.Trial, Page.Practice, Page.Garage, Page.Settings }[index]);
                break;
            case Page.Pause:
                switch (index)
                {
                    case 0: Open(Page.Drive); break;
                    case 1: Open(Page.Map); break;
                    case 2: Game.Reset(false); scene.Cut = true; Open(Page.Drive); break;
                    case 3:
                        if (Game.Event != null) Enter(Map.Horizon, 0, new Race(Game.Event.Index, Game.Event.Grid.Length == 0));
                        else { Game.Reset(true); scene.Cut = true; Open(Page.Drive); }
                        break;
                    case 4: Open(Page.Photo); break;
                    case 5: Open(Page.Settings); break;
                    case 6: Enter(Map.Horizon, 0); Open(Page.Home); break;
                }
                break;
            case Page.Practice:
                if (index == 3) Back();
                else { Selected = (Map)(index + 1); Open(Page.Spawn); }
                break;
            case Page.Spawn:
                if (index == 3) Back(); else Enter(Selected, index);
                break;
            case Page.Map:
                if (Game.Event != null || index >= (Game.World.Id == Map.Horizon ? 7 : 3)) Back();
                else Enter(Game.World.Id, index);
                break;
            case Page.Events:
            case Page.Trial:
                if (index == 4) Back(); else Enter(Map.Horizon, 0, new Race(index, Page == Page.Trial));
                break;
            case Page.Results:
                if (index == 0) Enter(Map.Horizon, 0, new Race(Game.Event.Index, Game.Event.Grid.Length == 0));
                else { Enter(Map.Horizon, 0); if (index == 2) Open(Page.Home); }
                break;
            case Page.Garage:
                if (index == 0) s.Paint = Cycle(s.Paint, 5);
                else if (index == 1) s.Rims = Cycle(s.Rims, 4);
                else Back();
                break;
            case Page.Settings:
                switch (index)
                {
                    case 0: s.Quality = Cycle(s.Quality, 4); scene.Quality(s.Quality); break;
                    case 1: s.Weather = Cycle(s.Weather, 5); break;
                    case 2: s.Hour = (24 + s.Hour + step) % 24; break;
                    case 3: s.Cycle = !s.Cycle; break;
                    case 4: s.Manual = !s.Manual; break;
                    case 5: s.Traction = !s.Traction; break;
                    case 6: s.Stability = !s.Stability; break;
                    case 7: s.Telemetry = !s.Telemetry; break;
                    case 8: s.Volume = Cycle((int)MathF.Round(s.Volume * 10), 11) * .1f; break;
                    default: Back(); break;
                }
                break;
        }
    }
    internal void CameraNext() => Settings.Camera = (Settings.Camera + 1) % 6;
    private void Controls()
    {
        if (Key(K.Escape) || Key(K.Backspace) || Button(B.B) || Button(B.Start)
            || Page == Page.Map && Key(K.M) || Page == Page.Photo && Key(K.P)) { Back(); return; }
        if (Page == Page.Photo) { if (Key(K.H)) Clean = !Clean; return; }
        if (Page != Page.Drive)
        {
            int count = hud.Count;
            if (count == 0) return;
            if (Key(K.ArrowUp) || Button(B.DPadUp)) Cursor = (Cursor + count - 1) % count;
            if (Key(K.ArrowDown) || Button(B.DPadDown)) Cursor = (Cursor + 1) % count;
            if (Key(K.Return) || Button(B.A) || Key(K.ArrowRight) || Button(B.DPadRight)) Pick(Cursor);
            else if ((Page is Page.Settings or Page.Garage) && (Key(K.ArrowLeft) || Button(B.DPadLeft))) Pick(Cursor, -1);
            return;
        }
        if (Key(K.M) || Button(B.Back)) { Open(Page.Map); return; }
        if (Key(K.P)) { Open(Page.Photo); return; }
        if (Key(K.C) || Button(B.Y)) CameraNext();
        if (Key(K.F3)) Diagnostics = !Diagnostics;
        if (Key(K.L)) Game.Lights = !Game.Lights;
        if (Key(K.T)) Settings.Traction = !Settings.Traction;
        if (Key(K.G)) Settings.Stability = !Settings.Stability;
        if (Key(K.R) || Button(B.X)) { Game.Reset(Input.GetKey(K.Shift)); scene.Cut = true; }
        if (Key(K.Q) || Button(B.LeftShoulder)) Game.Car.Shift(-1);
        if (Key(K.E) || Button(B.RightShoulder)) Game.Car.Shift(1);
        var touch = hud.Pedals();
        Pedals = new Pedals(
            Numeric.Clamp(Held(K.W) + Held(K.ArrowUp) + Axis(A.RightTrigger) + touch.Throttle),
            Numeric.Clamp(Held(K.S) + Held(K.ArrowDown) + Axis(A.LeftTrigger) + touch.Brake),
            Numeric.Clamp(Held(K.D) + Held(K.ArrowRight) - Held(K.A) - Held(K.ArrowLeft) + Dead(Axis(A.LeftStickX)) + touch.Steer, -1, 1),
            Input.GetKey(K.Spacebar) || Input.GamepadsCount > 0 && Input.GetGamepadButton(0, B.A) || touch.Handbrake);
    }

    private Pose Sweep(Pose a, Pose b)
    {
        Vector3 delta = Point(b) - Point(a);
        if (delta.Length < .001f) return b;
        // Layer zero contains road furniture and pooled traffic. The terrain on layer one
        // supplies vertical support through the same height samples used to build its mesh.
        if (Physics.BoxCast(Point(a) + Vector3.Up * 69, new Vector3(89, 56, 211), delta.Normalized,
            out RayCastHit hit, Heading(a), delta.Length + 1, 1, false))
        {
            Game.Car.Collide(hit.Normal.X, -hit.Normal.Z);
            return a;
        }
        return b;
    }
    private void Drivers()
    {
        var drivers = Game.Drivers;
        while (pool.Count < drivers.Length)
        {
            var model = lib.Show(Actor, Library.TrafficNames[pool.Count % 6]);
            var box = Add<BoxCollider>(model, "Body");
            box.Size = new Vector3(180, 124, 428);
            box.LocalPosition = Vector3.Up * 64;
            pool.Add(model);
        }
        for (int i = 0; i < pool.Count; i++)
        {
            var actor = pool[i];
            if (i >= drivers.Length || drivers[i].D < 0 || drivers[i].D > Land.Roads[drivers[i].Road].Length ||
                drivers[i].Pose.Distance(Game.Car.P) > 450) { actor.IsActive = false; continue; }
            var p = drivers[i].Pose;
            actor.IsActive = true;
            var model = lib.Models[Game.Event != null ? "Coupe" : Library.TrafficNames[i % 6]];
            if (actor.Model != model) actor.Model = model;
            actor.Position = Point(p);
            float slope = (Land.Roads[drivers[i].Road].At(drivers[i].D + 2).Y - p.Y) * .5f * drivers[i].Direction;
            actor.Orientation = Quaternion.Euler(-MathF.Atan(slope) * Degrees, p.A * Degrees, 0);
        }
        for (int i = 0; i < 2; i++)
        {
            marker[i].IsActive = Game.Event is { Finished: false };
            if (marker[i].IsActive) marker[i].Position = Point(Game.Event.Marker.Offset(i == 0 ? -9.2f : 9.2f, 0));
        }
    }
    private void Simulate(float dt)
    {
        var s = Settings; Vehicle car = Game.Car;
        car.Traction = s.Traction; car.Stability = s.Stability; car.Manual = s.Manual;
        if (s.Cycle) s.Hour = (s.Hour + dt * .05f) % 24;
        accumulator += dt;
        while (accumulator >= Vehicle.Dt)
        {
            Game.Tick(Pedals, s.Wet, Sweep);
            accumulator -= Vehicle.Dt;
            if (Game.Event is { Finished: true } race)
            {
                s.Record(race);
                Open(Page.Results);
                break;
            }
        }
        s.BestDrift = MathF.Max(s.BestDrift, car.Combo);
        if (Game.World.Id != Map.Horizon) return;
        s.Discovered[Land.Region(car.P.X, car.P.Z)] = true;
        var hit = Land.Nearest(car.P.X, car.P.Z);
        if (hit.Id != 0 || hit.Edge > 0) return;
        ReadOnlySpan<int> traps = [3120, 4030, 9410];
        for (int i = 0; i < traps.Length; i++)
            if (MathF.Abs(hit.D - traps[i]) < 5 && car.Speed > s.Traps[i])
            { s.Traps[i] = car.Speed; Toast = 2; Message = $"SPEED TRAP    {car.Speed:F0} KM/H"; }
    }
    partial void PlayChecks();
    public override void OnUpdate()
    {
        if (Page == Page.Failed) return;
        try
        {
            FrameTime = Time.UnscaledDeltaTime;
            float dt = MathF.Min(.1f, Time.DeltaTime);
            if (Page == Page.Loading)
            {
                if (!lib.Pump()) { Message = lib.Status; return; }
                StartGame();
            }
            Controls();
            PlayChecks();
            var s = Settings; Vehicle car = Game.Car;
            bool loaded = stream.Pump(car.P, s.Quality, s.Wet > 0);
            if (!Ready && loaded) { Ready = true; Debug.Log($"Redline ready {Game.World.Id}, {stream.Count} sectors"); }
            bool running = Ready && Page == Page.Drive;
            Toast -= dt;
            if (running) Simulate(dt);
            Drivers();
            scene.Atmosphere(s, car, running, Input.GetKey(K.H));
            hero.Update(car, s.Paint, s.Rims, Game.Lights || scene.Night, running && Pedals.Brake > .1f);
            bool photo = Page is Page.Garage or Page.Home or Page.Photo;
            float horizontal = Dead(Axis(A.RightStickX)), vertical = Dead(Axis(A.RightStickY));
            if (Page is Page.Photo or Page.Garage || s.Camera == 5 && running)
            {
                horizontal += Held(K.J) - Held(K.L);
                vertical += Held(K.I) - Held(K.K);
            }
            scene.Follow(car, Game.World, photo ? 5 : s.Camera, dt, horizontal, vertical, Held(K.O) - Held(K.U), Page is Page.Home or Page.Garage);
        }
        catch (Exception ex) { Fail(ex); }
    }
    public override void OnDestroy()
    {
        stream?.Dispose();
        Settings?.Save();
        Camera.OverrideMainCamera = null;
    }
}
