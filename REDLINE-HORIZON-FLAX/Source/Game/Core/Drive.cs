using System;
namespace Redline;

// Independent of rendering so that resets, map changes and race timing can be replayed.
internal sealed class Drive
{
    public Land World { get; private set; } = new(Map.Horizon);
    public readonly Vehicle Car = new();
    public Race Event { get; private set; }
    public Traffic Traffic { get; private set; }
    public Pose Origin { get; private set; }
    public float Clock;
    public bool Lights;
    public int Spawn;
    public Driver[] Drivers => Event?.Grid ?? Traffic?.Cars ?? Array.Empty<Driver>();
    public void Select(Map map, int spawn, int quality, Race race = null)
    {
        if (map != Map.Horizon && race != null) throw new ArgumentException("Practice is free drive only.");
        World = new Land(map);
        Event = race;
        Spawn = spawn;
        Traffic = map == Map.Horizon && race == null ? new Traffic(8 + quality * 6) : null;
        Origin = race?.Start ?? World.Spawn(spawn);
        Clock = 0;
        Car.Score = 0;
        Car.Reset(Origin);
    }
    public void Reset(bool returnToStart)
    {
        if (Event != null) { Car.Reset(Event.Recover()); return; }
        Pose location = Car.P;
        if (returnToStart) location = Origin;
        else if (World.Id == Map.Horizon)
        {
            Contact near = Land.Nearest(Car.P.X, Car.P.Z);
            location = near.Id >= 0 ? Land.Roads[near.Id].At(near.D, 2) : Origin;
        }
        Car.Reset(location);
    }
    public void Tick(Pedals input, float wet, Func<Pose, Pose, Pose> sweep = null)
    {
        Clock += Vehicle.Dt;
        Event?.Tick(Car.P, Vehicle.Dt);
        if (Event is { Time: < 0 } or { Finished: true }) return;
        Traffic?.Tick(Car.P, Vehicle.Dt, Clock);
        Car.Dynamics(input, World.Surface(Car.P.X, Car.P.Z), wet);
        Pose next = Car.P.Offset(Car.Side * Vehicle.Dt, Car.V * Vehicle.Dt);
        if (sweep != null) next = sweep(Car.P, next);
        if (MathF.Max(MathF.Abs(next.X), MathF.Abs(next.Z)) > World.Half ||
           World.Id == Map.Horizon && World.FloorAt(next.X, next.Z) < 1)
        {
            Reset(true);
            return;
        }
        Car.Place(World, next);
    }
}
