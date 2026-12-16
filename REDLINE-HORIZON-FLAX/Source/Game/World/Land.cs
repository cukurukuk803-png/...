using System;
using System.Collections.Generic;
using static System.MathF;
using static Redline.Numeric;

namespace Redline;

internal readonly record struct Pose(float X, float Y, float Z, float A = 0)
{
    public Pose Offset(float right, float forward) =>
        this with { X = X + right * Cos(A) + forward * Sin(A), Z = Z + right * Sin(A) - forward * Cos(A) };
    public float Distance(Pose q) => Sqrt((X - q.X) * (X - q.X) + (Z - q.Z) * (Z - q.Z));
}

internal sealed class Road
{
    public readonly Pose[] Points;
    public readonly float Length, Width, Step;
    public Road(float width, float length, Pose[] points)
    {
        Width = width; Length = length; Points = points; Step = length / (points.Length - 1);
    }

    public Pose At(float d, float offset = 0)
    {
        float u = Clamp(d / Step, 0, Points.Length - 1);
        int i = Math.Min((int)u, Points.Length - 2);
        Pose p = Points[i], q = Points[i + 1];
        float f = u - i;
        return new Pose(p.X + (q.X - p.X) * f, p.Y + (q.Y - p.Y) * f, p.Z + (q.Z - p.Z) * f,
            p.A + IEEERemainder(q.A - p.A, Tau) * f).Offset(offset, 0);
    }

    public float Progress(Pose p, float from, float to)
    {
        float best = float.MaxValue, d = 0;
        for (int i = Math.Max(0, (int)(from / Step)); i < Points.Length && i * Step <= to; i++)
        {
            float dist = p.Distance(Points[i]);
            if (dist < best) { best = dist; d = i * Step; }
        }
        return d;
    }
}

internal enum Ground { Asphalt, Grass, Dirt, Gravel, Rock, Sand, Mud }
internal readonly record struct Contact(int Id, float D, float Distance, float Y, float Side)
{
    public float Edge => Id < 0 ? float.PositiveInfinity : Distance - Land.Roads[Id].Width * .5f;
    public bool Bridge => Id == 0 && Survey.Bridge(D);
    public bool Tunnel => Id == 0 && Survey.Tunnel(D);
}
internal enum Map { Horizon, Hills, Valley, Drift }

internal sealed class Land
{
    public static readonly string[] Regions = { "Azure Coast", "Nova City", "Redwood Ridge", "Silver Canyon", "Port Zenith", "Morrow Valley", "Pinewood Forest" };
    public static readonly string[] Names = { "Redline Horizon", "Rolling Hills Training Ground", "Mountain Valley Training", "Drift and Handling Training" };
    public readonly Map Id;
    public readonly int Half;
    public static readonly Road[] Roads;
    public static Road Spine => Roads[0];
    // 32 m cells include the shoulder blend radius. Immutable once initialized.
    private static readonly Dictionary<(int, int), List<(int road, int segment)>> Cells = new();
    private static int Cell(float x) => (int)Floor(x / 32);

    static Land()
    {
        byte[] bytes = Convert.FromBase64String(string.Concat(Survey.Data));
        int at = 0;
        float Read() { float v = BitConverter.ToSingle(bytes, at); at += 4; return v; }
        Roads = new Road[(int)Read()];
        for (int j = 0; j < Roads.Length; j++)
        {
            float w = Read(), l = Read();
            Pose[] points = new Pose[(int)Read()];
            for (int i = 0; i < points.Length; i++) points[i] = new(Read(), Read(), Read(), Read());
            Roads[j] = new Road(w, l, points);
            for (int i = 0; i < points.Length - 1; i++)
            {
                Pose p = points[i], q = points[i + 1];
                for (int x = Cell(Min(p.X, q.X) - 40); x <= Cell(Max(p.X, q.X) + 40); x++)
                    for (int z = Cell(Min(p.Z, q.Z) - 40); z <= Cell(Max(p.Z, q.Z) + 40); z++)
                    {
                        if (!Cells.TryGetValue((x, z), out var list)) Cells[(x, z)] = list = new();
                        list.Add((j, i));
                    }
            }
        }
    }

    public Land(Map id)
    {
        Id = id;
        Half = id switch { Map.Hills => 2000, Map.Valley => 2500, Map.Drift => 1250, _ => 3900 };
    }

    public static int Region(float x, float z) => z > 1480 && x > 1150 ? 1 : x > 2320 ? 0 :
        z < -1770 && x > -990 ? 2 : x < -1290 && z < 1060 ? 3 : x < -1030 && z > 1240 ? 4 : z < 470 ? 6 : 5;

    public static Contact Nearest(float x, float z)
    {
        float best = float.MaxValue;
        Contact hit = new(-1, 0, float.PositiveInfinity, 0, 0);
        if (Cells.TryGetValue((Cell(x), Cell(z)), out var list))
            foreach (var (id, i) in list)
            {
                Road road = Roads[id];
                Pose a = road.Points[i], b = road.Points[i + 1];
                float u = x - a.X, v = z - a.Z, dx = b.X - a.X, dz = b.Z - a.Z;
                if (u * u + v * v > 2 * best + 55) continue;
                float t = Clamp((u * dx + v * dz) / Max(.00001f, dx * dx + dz * dz), 0, 1);
                float d = (u - t * dx) * (u - t * dx) + (v - t * dz) * (v - t * dz);
                if (d >= best) continue;
                best = d;
                hit = new(id, (i + t) * road.Step, Sqrt(d), a.Y + t * (b.Y - a.Y), CopySign(Sqrt(d), v * dx - u * dz));
            }
        return hit;
    }

    private static float Smooth(float f) { f = Clamp(f, 0, 1); return f * f * (3 - 2 * f); }
    // Interpolate hashed lattice values at several wavelengths to break up repeating strata.
    private static float Value(float x, float z)
    {
        static float Corner(int i, int j)
        {
            uint h = unchecked((uint)i * 0x9E3779B1u + (uint)j * 0x85EBCA77u);
            h = unchecked((h ^ (h >> 16)) * 0x7FEB352Du);
            h = unchecked((h ^ (h >> 15)) * 0x846CA68Bu);
            return ((h ^ (h >> 16)) & 65535) / 32767.5f - 1;
        }
        int a = (int)Floor(x), b = (int)Floor(z);
        float u = Smooth(x - a), v = Smooth(z - b);
        return (1 - v) * ((1 - u) * Corner(a, b) + u * Corner(a + 1, b)) + v * ((1 - u) * Corner(a, b + 1) + u * Corner(a + 1, b + 1));
    }
    private static float Peak(float x, float z, float w) => Exp(-(x * x + z * z) / (w * w));
    private static readonly (float x, float z)[] Shoreline = {
        (2510,-2270),(2550,-1964),(2740,-1735),(2952,-1496),(3011,-1157),(2967,-793),(2964,-461),
        (2989,-241),(3016,-115),(2995,65),(2897,251),(2868,439),(2888,560),(2910,714),(2910,926),
        (2910,1170),(2950,1430),(2950,1810),(2840,2170),(2660,2510),(2390,2750),(2180,3020)
    };
    private static float Shore(float z)
    {
        if (z < -2270 || z >= 3020) return 3260;
        for (int i = 1; i < Shoreline.Length; i++)
        {
            var p = Shoreline[i - 1]; var q = Shoreline[i];
            if (z <= q.z) return p.x + (q.x - p.x) * (z - p.z) / (q.z - p.z) + (z > 1430 || z < -1580 ? 360 : 0);
        }
        return 3350;
    }
    private static float MainHeight(float x, float z, Contact r)
    {
        float drop = r.Bridge ? 30 : 0;
        if (r.Edge <= 2) return r.Y - .22f - drop;
        float relief = 2.9f * Sin(.006f * z + .003f * x) + 2.8f * Sin(.01f * x) + 7.5f * Sin(.0037f * (x + z))
            + 235 * Peak(x - 829, z + 2669, 943) + 114 * Peak(x + 1928, z + 2314, 1330) + 72 * Peak(x + 652, z + 609, 1102) + 44 * Peak(x - 1646, z + 1371, 723);
        float h = 24 + relief * (1 - Smooth((z - 1070) / 550) * Smooth((Abs(x) - 650) / 570))
            + (3.4f * Sin(.037f * x + 2 * Cos(.017f * z)) + 4.7f * Cos(.025f * z) + 1.5f * Sin(.135f * x - .079f * z) + .56f * Cos(.515f * z)) * Smooth((1450 - z) / 640);
        float side = x - Shore(z);
        if (side > 7) h -= 84 * Smooth((side - 7) / 64);
        if (side < -12 && side > -500 && z > -1600 && z < 1430)
            h += Smooth((-side - 12) / 90) * Smooth((side + 500) / 300) * (57 + 22 * Sin(z * .013f));
        if (x > 3400 || z < -3600 || z > 3550 || x < -3500) h -= 430 * Smooth((Max(Abs(x), Abs(z)) - 3500) / 450);
        return r.Edge >= 25 ? h : r.Y - .22f - drop + (h - r.Y + .22f) * Smooth((r.Edge - 2) / 23);
    }

    // A winding glacial trough separates two ridges. The pass follows contours on the eastern face.
    private static float River(float z) => 340 * Sin(z * .0022f) + 90 * Sin(z * .0043f);
    private static float Pass(float z) => River(z) + 680 + 340 * Sin(z * .009f);
    private static float Loop(float x, float z) =>
        Sqrt(x * x + .002f + 1.55f * z * z) - 720 - 102 * Sin(3 * Atan2(z, x));
    public float Height(float x, float z)
    {
        float folds = Sin(.027f * x + Sin(z * .023f)) * Cos(.035f * z) + .21f * Sin(.108f * x + .084f * z);
        switch (Id)
        {
            case Map.Hills:
                x += 83 * Value(x / 500, z / 435);
                z += 61 * Value(z / 348, x / 490);
                float stream = z - 220 * Sin(.005f * x);
                return 105 + 36 * Sin(.0041f * x + .0026f * z) + 23 * Cos(.007f * z + Sin(.006f * x))
                    + 10 * Sin(.014f * x) * Cos(.011f * z) - 30 * Exp(-stream * stream / 33000) + 1.7f * folds + 12 * Value(x / 169, z / 190);
            case Map.Valley:
                float lateral = x - Pass(z);
                float influence = 1 - Smooth((Abs(lateral) - 10) / 64);
                float side = x - River(z) - influence * lateral * .92f;
                float rise = Smooth((Abs(side) - 95) / 1900);
                float ridge = 510 + 127 * Sin(.0037f * z + Sign(side)) + 34 * Value(x / 160, z / 176);
                float blend = Smooth((Abs(x - Pass(z)) - 8) / 24);
                return 75 + .014f * z + 22 * Sin(.002f * z) + rise * ridge +
                    blend * (2 + 8 * rise) * folds + .25f * Sin(.09f * z);
            case Map.Drift:
                float d = Loop(x, z);
                float bank = (1 - Smooth((Abs(d) - 34) / 57)) * .085f * d;
                return 60 + 13 * Sin(x * .004f) + 8 * Cos(.008f * z + .002f * x) + bank +
                    (.07f + Smooth((Abs(d) - 45) / 44)) * folds;
            default: return MainHeight(x, z, Nearest(x, z));
        }
    }
    public Ground Surface(float x, float z)
    {
        if (Id == Map.Horizon)
        {
            Contact r = Nearest(x, z);
            if (r.Edge <= 0) return Ground.Asphalt;
            if (r.Edge < 2.5f) return Ground.Gravel;
            if (x > Shore(z)) return Ground.Sand;
            if (Region(x, z) == 3) return Ground.Rock;
        }
        if (Id == Map.Valley)
        {
            if (Abs(x - Pass(z)) < 9) return Ground.Gravel;
            if (Abs(x - River(z)) > 860) return Ground.Rock;
        }
        if (Id == Map.Drift)
        {
            if (Abs(Loop(x, z)) < 40 || x * x + z * z < 87000) return Ground.Asphalt;
            return x + 80 * Sin(.018f * z) > 0 ? Ground.Gravel : Ground.Dirt;
        }
        float band = 1.79f * Value(x / 167, z / 153) + .76f * Value(z / 67, x / 56) + .34f * Value(x / 23, z / 27);
        return band > 1.63f ? Ground.Rock : band > 1.25f ? Ground.Gravel : band < -1.62f ? Ground.Mud : band < -.76f ? Ground.Dirt : Ground.Grass;
    }
    public float FloorAt(float x, float z)
    {
        if (Id != Map.Horizon) return Height(x, z);
        Contact r = Nearest(x, z);
        return r.Edge <= 0 ? r.Y : MainHeight(x, z, r);
    }
    public Pose Spawn(int index)
    {
        if (Id == Map.Horizon)
        {
            var (road, d) = Survey.Spots[index];
            return Roads[road].At(d, 2.1f);
        }
        float z = (index - 1) * Half * .56f;
        float x = Id switch { Map.Valley => Pass(z), Map.Drift => 0, _ => -z * .53f };
        float a = Id == Map.Valley ? Atan2(Pass(z - 1) - Pass(z + 1), 2) : Id == Map.Drift ? PI * .5f : 0;
        if (Id == Map.Drift) z = index == 0 ? -822 / 1.245f : index == 2 ? 618 / 1.245f : 0;
        return new(x, Height(x, z), z, a);
    }
}
