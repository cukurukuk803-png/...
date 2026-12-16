using System;
using static System.MathF;
using static Redline.Numeric;
namespace Redline;

internal readonly record struct Pedals(float Throttle = 0, float Brake = 0, float Steer = 0, bool Handbrake = false);
internal sealed class Vehicle
{
    public const float Dt = 1f / 120, Radius = .359f, Wheelbase = 2.76f, Mass = 1550;
    private static readonly float[] Ratios = { 3.48f, 2.45f, 1.87f, 1.48f, 1.205f, 1, .858f, .767f };
    private static readonly (int rpm, int nm)[] Curve = { (800, 343), (2400, 509), (3750, 588), (5700, 620), (6900, 609), (7950, 590), (8600, 490) };
    public Pose P;
    public int Gear = 1;
    public float V, Side, Yaw, Steer, Rpm = 800, Wheel, Load, Acceleration, Slope, Bank, Slip, Score, Combo, Impact;
    public float Roll, Pitch, Heave;
    public readonly float[] Travel = new float[4];
    private float reverseDelay, shift, rollRate, pitchRate, heaveRate;
    public float Speed => Sqrt(V * V + Side * Side) * 3.6f;
    public float Angle => Atan2(Side, Max(2.5f, Abs(V)));
    public Ground Surface;
    public bool Manual, Stability = true, Traction = true;
    public void Reset(Pose pose)
    {
        P = pose;
        V = Side = Yaw = Steer = Wheel = Load = Acceleration = Slope = Bank = Slip = Combo = Impact = 0;
        Roll = Pitch = Heave = reverseDelay = shift = rollRate = pitchRate = heaveRate = 0;
        Array.Clear(Travel); Gear = 1; Rpm = 800;
    }
    public void Shift(int by)
    {
        if (shift > 0 || Gear < 0) return;
        Gear = Math.Clamp(Gear + by, 1, 8);
        shift = .116f;
    }
    static float Torque(float rpm)
    {
        for (int i = 1; i < Curve.Length; i++)
        {
            var a = Curve[i - 1]; var b = Curve[i];
            if (rpm <= b.rpm) return a.nm + (rpm - a.rpm) * (b.nm - a.nm) / (b.rpm - a.rpm);
        }
        return 0;
    }
    private float Engine(Pedals u, float speed, out float brake, out float gas)
    {
        reverseDelay = u.Brake > .05f && u.Throttle < .01f && V < .26f && !u.Handbrake ? reverseDelay + Dt : 0;
        if (reverseDelay > .24f) Gear = -1;
        if (u.Throttle > .02f && V >= -.28f && Gear < 0) Gear = 1;
        gas = Gear < 0 ? u.Brake : u.Throttle;
        brake = Gear < 0 ? u.Throttle : u.Brake;
        float ratio = 4.35f * (Gear < 0 ? 3.09f : Ratios[Gear - 1]);
        float target = speed * ratio * 60 / (Tau * Radius);
        Rpm = Damp(Rpm, Clamp(Max(800 + gas * 2490, target), 800, 8600), 17, Dt);
        shift = Max(0, shift - Dt);
        if (!Manual && Gear > 0 && shift == 0)
        {
            if (Gear < 8 && target > 5100 + gas * 3080) Shift(1);
            else if (Gear > 1 && target < 1430 + gas * 2770) Shift(-1);
        }
        Load = Damp(Load, gas * (shift > 0 ? .24f : 1), 28, Dt);
        return target >= 8600 || speed > 86.3f || u.Handbrake ? 0 : Torque(Rpm) * ratio * .94f * Load / (Mass * Radius);
    }
    static void Spring(ref float x, ref float rate, float target)
    {
        rate += ((target - x) * 183 - rate * 21) * Dt;
        x += rate * Dt;
    }
    public void Dynamics(Pedals u, Ground ground, float wet)
    {
        Surface = ground;
        float speed = Abs(V), sign = Sign(V);
        float friction = ground switch
        {
            Ground.Asphalt => 1,
            Ground.Rock => .42f,
            Ground.Gravel => .63f,
            Ground.Dirt => .54f,
            Ground.Mud => .26f,
            Ground.Sand => .32f,
            _ => .48f
        };
        float grip = 1.33f * friction * (1 - wet * .305f) * (1 - .052f * speed / 90);
        Steer = Damp(Steer, u.Steer * .535f / (1 + .00338f * speed * speed) * (1 - Impact * .55f), 8, Dt);
        Impact = Max(0, Impact - Dt * 1.85f);
        float demand = Engine(u, speed, out float brake, out float gas);
        float normal = 9.81f / Sqrt(1 + Slope * Slope + Bank * Bank) + .44f * speed * speed / Mass;
        float limit = normal * grip * Clamp(.62f + Acceleration * .47f / Wheelbase / 9.81f, .39f, .86f);
        float spin = Clamp((demand - limit) / 8) * (Traction ? .07f : 1);
        float drive = Min(demand, limit) * (Gear < 0 ? -1 : 1);
        float resistance = (.57f * speed * speed / Mass + (ground == Ground.Asphalt ? .15f : 1.92f + speed * .077f) + .36f * (1 - gas)) * Min(1, speed * 2);
        float accel = drive - (brake * grip * 10.35f + (u.Handbrake ? 6.9f : 0) + resistance) * sign - 9.81f * Slope * Min(1, speed);
        float beta = Angle, transfer = Clamp(Acceleration * .014f, -.14f, .14f);
        float frontMax = normal * grip * (.44f - transfer);
        float rearMax = normal * grip * (.56f + transfer) * (u.Handbrake ? .19f : 1 - spin * .65f);
        float frontSlip = Steer * sign - Atan2(Side + Yaw * 1.52f, Max(speed, 4));
        float rearSlip = -Atan2(Side - Yaw * 1.24f, Max(speed, 4));
        float front = frontMax * Tanh(59 * frontSlip / frontMax), rear = rearMax * Tanh(75 * rearSlip / rearMax);
        float fast = Clamp((speed - 3) / 8);
        Yaw += ((1.52f * front - 1.24f * rear) / 1.61f - (Stability ? 1.34f : .5f) * Yaw) * Dt;
        Yaw = Clamp(Yaw + (1 - fast) * (Damp(Yaw, V * Tan(Steer) / Wheelbase, 24, Dt) - Yaw), -1.85f, 1.85f);
        if (Stability && !u.Handbrake && Abs(beta) > .14f) Yaw += beta * Dt * 3.9f * sign;
        float rot = Yaw * Dt;
        P = P with { A = IEEERemainder(P.A + rot, Tau) };
        float lateral = Side + (front + rear - 9.81f * Bank * fast) * Dt, forward = V + accel * Dt;
        if ((brake > 0 || u.Handbrake || gas == 0) && V * forward <= 0) forward = 0;
        Side = (1 - fast) * Damp(lateral, Yaw * 1.24f, 22, Dt) + fast * (lateral * Cos(rot) - forward * Sin(rot));
        V = Clamp(forward * Cos(rot) + lateral * Sin(rot) * fast, -21, 86.35f);
        if (Abs(V) < .03f && gas == 0) V = 0;
        Acceleration = Damp(Acceleration, accel, 8, Dt);
        Slip = Max(Abs(beta), Max(spin, u.Handbrake ? Min(speed / 21, .66f) : 0));
        if (Slip > .167f && speed > 6 && ground == Ground.Asphalt)
        {
            float points = Dt * Abs(beta) * speed * 18;
            Score += points; Combo += points;
        }
        else Combo = 0;
        Wheel = IEEERemainder(Wheel + Dt * (u.Handbrake ? 0 : V + spin * 12) / Radius, Tau);
        Spring(ref Pitch, ref pitchRate, Acceleration * .0031f);
        Spring(ref Roll, ref rollRate, (front + rear) * .0036f);
    }

    public void Collide(float nx, float nz)
    {
        float s = Sin(P.A), c = Cos(P.A);
        float along = nx * s - nz * c, across = nx * c + nz * s;
        float impulse = Max(0, -(V * along + Side * across)) * 1.12f;
        V += impulse * along; Side += impulse * across;
        Impact = Clamp(impulse * .072f); Yaw *= .56f;
    }

    // Four contact heights; separate road deck from the terrain under a bridge.
    public void Place(Land land, Pose p)
    {
        float center = land.FloorAt(p.X, p.Z);
        for (int i = 0; i < 4; i++)
        {
            Pose q = p.Offset((i % 2 == 0 ? -.85f : .85f), i < 2 ? 1.38f : -1.38f);
            Travel[i] = Clamp(land.FloorAt(q.X, q.Z) - center, -1, 1);
        }
        float grade = (Travel[0] + Travel[1] - Travel[2] - Travel[3]) / (2 * Wheelbase);
        float bank = (Travel[1] + Travel[3] - Travel[0] - Travel[2]) / 3.4f;
        Slope = Damp(Slope, Clamp(grade, -.85f, .85f), 25, Dt);
        Bank = Damp(Bank, Clamp(bank, -.75f, .75f), 25, Dt);
        float mean = (Travel[0] + Travel[1] + Travel[2] + Travel[3]) * .25f;
        Spring(ref Heave, ref heaveRate, Clamp(mean, -.1f, .1f));
        for (int i = 0; i < 4; i++)
            Travel[i] = Clamp(Travel[i] - Slope * (i < 2 ? 1.38f : -1.38f) - Bank * (i % 2 == 0 ? -.85f : .85f), -.14f, .14f);
        P = p with { Y = center };
    }
}
