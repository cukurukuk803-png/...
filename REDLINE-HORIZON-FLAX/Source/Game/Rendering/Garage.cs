using System;
using System.IO;
using System.Collections.Generic;
using FlaxEngine;
namespace Redline;

internal static class Space
{
    public const float Degrees = 180 / MathF.PI;
    public static Vector3 Point(Pose p) => new(p.X * 100, p.Y * 100, -p.Z * 100);
    public static Quaternion Heading(Pose p) => Quaternion.Euler(0, p.A * Degrees, 0);
    public static T Add<T>(Actor parent, string name) where T : Actor, new() =>
        new T { Name = name, Parent = parent, LocalPosition = Vector3.Zero, LocalOrientation = Quaternion.Identity };
}

internal sealed class Library
{
    public static readonly string[] TrafficNames = { "Sedan", "SUV", "Coupe", "Compact", "Pickup", "Van" };
    public static readonly string[] Wheels = { "FL", "FR", "RL", "RR" };
    public readonly Dictionary<string, MaterialBase> Materials = new();
    public readonly Dictionary<string, Model> Models = new();
    public readonly Dictionary<string, AudioClip> Sounds = new();
    public Prefab Vanta;
    public Texture Cover;
    public readonly Dictionary<Map, Texture> Charts = new();
    private readonly Queue<string> pending = new();
    private readonly List<Asset> loads = new();
    public string Status = "Loading";
    public Library()
    {
        pending.Enqueue("cover.png");
        foreach (var map in Enum.GetValues<Map>()) pending.Enqueue("Maps/" + map + ".png");
        pending.Enqueue("Models/Finishes.glb");
        foreach (string name in new[] { "Vanta", "Steering", "Level", "Lobby", "Rail", "Curb", "Lamp", "Bollard" })
            pending.Enqueue("Models/" + name + ".glb");
        foreach (string n in TrafficNames) pending.Enqueue("Models/" + n + ".glb");
        foreach (string suffix in Wheels)
        {
            pending.Enqueue("Models/Hub_" + suffix + ".glb");
            pending.Enqueue("Models/Spin_" + suffix + ".glb");
        }
        foreach (string n in new[] { "V8", "Rain", "Skid", "Horn" }) pending.Enqueue("Audio/" + n + ".wav");
        Vanta = Content.LoadAsync<Prefab>(Path.Combine(Globals.ProjectContentFolder, "Prefabs/Vanta.prefab"));
        if (!Vanta) throw new InvalidDataException("Missing Vanta prefab");
        loads.Add(Vanta);
    }

    public bool Pump()
    {
        if (pending.TryDequeue(out var relative))
        {
            string name = Path.GetFileNameWithoutExtension(relative);
            Status = "Preparing " + name;
            string path = Path.Combine(Globals.ProjectContentFolder, "Imported", name + ".flax");
#if FLAX_EDITOR
            if (!File.Exists(path))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var source=Path.Combine(Globals.ProjectFolder,"Raw",relative);
                // Relative import metadata lets the project move between workstations.
                string input=Path.GetRelativePath(Environment.CurrentDirectory,source).Replace('\\','/');
                if (!File.Exists(input) || FlaxEditor.Editor.Import(input,path))
                    throw new InvalidDataException("Flax import failed for "+relative);
            }
#endif
            Asset asset;
            if (relative.EndsWith(".glb")) asset = Models[name] = Content.LoadAsync<Model>(path);
            else if (relative.EndsWith(".wav")) asset = Sounds[name] = Content.LoadAsync<AudioClip>(path);
            else if (relative.StartsWith("Maps/")) asset = Charts[Enum.Parse<Map>(name)] = Content.LoadAsync<Texture>(path);
            else asset = Cover = Content.LoadAsync<Texture>(path);
            if (!asset) throw new InvalidDataException("Missing " + path);
            loads.Add(asset);
            return false;
        }
        foreach (Asset a in loads)
        {
            if (a.LastLoadFailed) throw new InvalidDataException("Cannot load " + a.Path);
            if (!a.IsLoaded) return false;
        }
        foreach (var slot in Models["Finishes"].MaterialSlots)
            if (slot.Material) Materials[slot.Name] = slot.Material;
        foreach (string key in new[] { "Road", "RainRoad", "Stripe", "Grass", "Paint0", "Finish0" })
            if (!Materials.ContainsKey(key)) throw new InvalidDataException("Missing material " + key);
        return true;
    }
    public StaticModel Show(Actor parent, string name)
    {
        var actor = Space.Add<StaticModel>(parent, name);
        actor.Model = Models[name];
        return actor;
    }
}

internal sealed class Vanta
{
    private readonly Actor root, chassis;
    private readonly Actor[] hubs = new Actor[4];
    private readonly StaticModel[] wheels = new StaticModel[4];
    private readonly SpotLight[] lamps = new SpotLight[2];
    private readonly StaticModel body, steering;
    private readonly Library library;
    private (int, int, bool, bool, bool) last = (-1, -1, false, false, false);

    public Vanta(Actor parent, Library lib)
    {
        library = lib;
        root = PrefabManager.SpawnPrefab(lib.Vanta, parent);
        chassis = root.GetChild("Chassis");
        body = lib.Show(chassis, "Vanta");
        steering = lib.Show(chassis, "Steering");
        steering.LocalPosition = new Vector3(-38, 78.1f, 28.6f);
        for (int i = 0; i < 4; i++)
        {
            string suffix = Library.Wheels[i];
            Actor hub = hubs[i] = root.GetChild("Hub_" + suffix);
            lib.Show(hub, "Hub_" + suffix);
            wheels[i] = lib.Show(hub, "Spin_" + suffix);
        }
        for (int i = 0; i < 2; i++)
        {
            var l = lamps[i] = Space.Add<SpotLight>(chassis, "Projector");
            l.LocalPosition = new Vector3(i == 0 ? -65 : 65, 57.5f, 225);
            l.LocalOrientation = Quaternion.Euler(5, 0, 0);
            l.Radius = 8200; l.Brightness = 8; l.OuterConeAngle = 24; l.InnerConeAngle = 16;
        }
    }

    private void Set(StaticModel actor, string slot, string finish)
    {
        var slots = actor.Model.MaterialSlots;
        for (int i = 0; i < slots.Length; i++)
            if (slots[i].Name == slot) actor.SetMaterial(i, finish == null ? slots[i].Material : library.Materials[finish]);
    }
    public void Update(Vehicle car, int paint, int rims, bool lights, bool braking)
    {
        root.Position = Space.Point(car.P) + Vector3.Up * 1.5f;
        root.Orientation = Quaternion.Euler(-MathF.Atan(car.Slope) * Space.Degrees, car.P.A * Space.Degrees, MathF.Atan(car.Bank) * Space.Degrees);
        chassis.LocalOrientation = Quaternion.Euler(-car.Pitch * Space.Degrees, 0, car.Roll * Space.Degrees);
        chassis.LocalPosition = Vector3.Up * car.Heave * 100;
        steering.LocalOrientation = Quaternion.Euler(0, 0, -car.Steer * 4.6f * Space.Degrees);
        for (int i = 0; i < 4; i++)
        {
            hubs[i].LocalPosition = new Vector3((i % 2 == 0 ? -1 : 1) * (i < 2 ? 83.8f : 86.8f), 35.9f + car.Travel[i] * 100, i < 2 ? 138 : -138);
            hubs[i].LocalOrientation = Quaternion.Euler(0, i < 2 ? car.Steer * Space.Degrees : 0, 0);
            wheels[i].LocalOrientation = Quaternion.Euler(car.Wheel * Space.Degrees, 0, 0);
        }
        if (last == (paint, rims, lights, braking, car.Gear < 0)) return;
        last = (paint, rims, lights, braking, car.Gear < 0);
        foreach (var l in lamps) l.IsActive = lights;
        Set(body, "Rosso", "Paint" + paint);
        Set(body, "HeadLED", lights ? "Head" : null);
        Set(body, "Stop", braking ? "Brake" : null);
        Set(body, "RearLED", braking || lights ? "Brake" : null);
        Set(body, "Reverse", car.Gear < 0 ? "Head" : null);
        foreach (var wheel in wheels) Set(wheel, "Rim", "Finish" + rims);
    }
}
