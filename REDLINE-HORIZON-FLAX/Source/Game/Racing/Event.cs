using System;
using static System.MathF;
using static Redline.Numeric;
namespace Redline;

internal readonly record struct Course(string Name, float Start, float Finish, int Count)
{
    public float Gate(int i) => Start + (i + 1) * (Finish - Start) / Count;
}
internal sealed class Driver
{
    public int Road;
    public float D, Speed, Lane, Target, Direction = 1;
    public Pose Pose => Land.Roads[Road].At(D, Lane) with { A = Land.Roads[Road].At(D).A + (Direction < 0 ? PI : 0) };
}
internal sealed class Race
{
    public readonly int Index;
    public readonly Course Course;
    public readonly Driver[] Grid;
    public int Next, Rank;
    public float Time = -3, Progress;
    public bool Missed;
    public bool Finished => Next == Course.Count;
    public Pose Marker => Land.Spine.At(Course.Gate(Math.Min(Next, Course.Count - 1)));
    public Pose Start => Land.Spine.At(Course.Start, 5.8f);
    public Race(int index, bool solo)
    {
        Index = index; Course = Survey.Courses[index];
        Progress = Course.Start;
        Grid = new Driver[solo ? 0 : 7]; Rank = Grid.Length + 1;
        for (int i = 0; i < Grid.Length; i++)
        {
            float lane = i % 2 == 0 ? 2.01f : 5.8f;
            Grid[i] = new Driver { D = Course.Start + 8 + i / 2 * 9, Target = lane, Lane = lane };
        }
    }
    public Pose Recover()
    {
        float gate = Course.Gate(Next);
        Progress = Missed ? gate - 24 : Clamp(Progress - 5, Next == 0 ? Course.Start : Course.Gate(Next - 1) + 1, gate - 8);
        Missed = false;
        return Land.Spine.At(Progress, 5.7f);
    }

    public void Tick(Pose p, float dt)
    {
        if (Finished) return;
        Time += dt;
        if (Time < 0) return;
        Road road = Land.Spine;
        float gate = Course.Gate(Next);
        Progress = road.Progress(p, gate - 400, gate + 210);
        Rank = 1;
        for (int i = 0; i < Grid.Length; i++)
        {
            Driver bot = Grid[i];
            float skill = .88f + i * .027f;
            float curvature = Abs(IEEERemainder(road.At(bot.D + 56 * skill).A - road.At(bot.D).A, Tau)) / 56;
            float target = Min((49 + 10 * (skill - .95f)) * skill, Sqrt(9.76f * skill / Max(.0001f, curvature))) + Clamp((Progress - bot.D) * .005f, -2, 2);
            foreach (var other in Grid)
                if (other.D > bot.D && other.D - bot.D < 18 && Abs(bot.Lane - other.Lane) < 2.14f)
                {
                    target = Min(target, other.Speed - 1);
                    if (other.D - bot.D > 7) bot.Target = bot.Lane > 4 ? 2 : 5.9f;
                }
            if (Progress > bot.D && bot.Pose.Distance(p) < 15) bot.Target = Land.Nearest(p.X, p.Z).Side > 4 ? 2 : 5.9f;
            bot.Lane = Damp(bot.Lane, bot.Target, 1.7f, dt);
            bot.Speed = Max(0, bot.Speed + Clamp(target - bot.Speed, -9.2f, 7.6f * skill) * dt);
            bot.D += bot.Speed * dt;
            if (bot.D > Progress) Rank++;
        }
        Pose m = Marker;
        float distance = p.Distance(m);
        Missed = Progress > gate + 13 || distance > 467;
        if (distance < 11.8f && (p.X - m.X) * Sin(m.A) - (p.Z - m.Z) * Cos(m.A) > -1.35f)
        { Next++; Missed = false; }
    }
}
internal sealed class Traffic
{
    public readonly Driver[] Cars;
    private readonly Random random = new(1183);
    public Traffic(int count)
    {
        Cars = new Driver[count];
        for (int i = 0; i < count; i++) Cars[i] = new Driver { D = -1 };
    }
    public void Tick(Pose p, float dt, float clock)
    {
        Contact near = Land.Nearest(p.X, p.Z);
        foreach (var car in Cars)
        {
            if (car.D < 0 || car.D > Land.Roads[car.Road].Length || car.Pose.Distance(p) > 480)
            {
                if (near.Id < 0) { car.D = -1; continue; }
                car.Road = near.Id;
                car.D = near.D + random.Next(70, 435) * (random.Next(2) * 2 - 1);
                car.Direction = random.Next(2) * 2 - 1;
                car.Lane = car.Direction * Land.Roads[near.Id].Width * (random.Next(2) == 0 || Land.Roads[near.Id].Width < 17 ? .13f : .32f);
                car.Target = random.Next(13, 29); car.Speed = car.Target;
                if (car.D < 0 || car.D > Land.Roads[car.Road].Length || car.Pose.Distance(p) < 45 ||
                   Array.Exists(Cars, c => c != car && c.D >= 0 && c.Pose.Distance(car.Pose) < 14))
                { car.D = -1; continue; }
            }
            float target = car.Target;
            foreach (var other in Cars)
            {
                float d = (other.D - car.D) * car.Direction;
                if (other.Road == car.Road && Abs(other.Lane - car.Lane) < 2 && d > 0 && d < 34)
                    target = Min(target, Max(0, (d - 7) * .9f));
            }
            if (car.Road >= 11)
            {
                ReadOnlySpan<int> signals = [1430, 1810, 2170, 2510];
                for (int j = 0; j < signals.Length; j++)
                {
                    float gap = (signals[j] - car.Pose.Z) * car.Direction;
                    if (gap > 0 && ((int)(clock / 7) + j) % 2 == 1) target = Min(target, Max(0, (gap - 11) * .75f));
                }
            }
            car.Speed += Clamp(target - car.Speed, -8, 3) * dt;
            car.D += car.Speed * dt * car.Direction;
        }
    }
}
