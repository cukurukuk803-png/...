using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FlaxEngine;
using static System.MathF;
using static Redline.Space;

namespace Redline;

// CPU buffers are built on a worker. Only Upload touches engine objects.
internal sealed class Batch
{
    public readonly List<Float3> Vertices = new(), Normals = new();
    public readonly List<Float2> UV = new();
    public readonly List<int> Indices = new();
    public void Quad(Float3 a, Float3 b, Float3 c, Float3 d, float u = 1, float v = 1)
    {
        int i = Vertices.Count;
        Float3 n = Float3.Normalize(Float3.Cross(b - a, c - a));
        Vertices.Add(a); Vertices.Add(b); Vertices.Add(c); Vertices.Add(d);
        for (int j = 0; j < 4; j++) Normals.Add(n);
        UV.Add(new Float2(0, 0)); UV.Add(new Float2(0, v)); UV.Add(new Float2(u, v)); UV.Add(new Float2(u, 0));
        Face(i, i + 1, i + 2, i + 3);
    }
    public void Face(int a, int b, int c, int d)
    {
        Indices.Add(a); Indices.Add(b); Indices.Add(c);
        Indices.Add(c); Indices.Add(d); Indices.Add(a);
    }
    public void Upload(Mesh mesh) => mesh.UpdateMesh(Vertices.ToArray(), Indices.ToArray(), Normals.ToArray(), null, UV.ToArray());
}

internal sealed class Patch
{
    public const int Edge = 248, N = 125;
    public readonly int X, Z;
    public readonly float[] Heights = new float[N * N];
    public readonly Dictionary<string, Batch> Groups = new();
    public readonly List<(Pose pose, Float3 size)> Barriers = new();
    public readonly List<(Pose pose, string name, Float3 scale)> Props = new();
    private readonly Land land;
    private static readonly string[] Textures = { "Road", "Grass", "Dirt", "Gravel", "Rock", "Sand", "Mud" };
    private Batch Use(string name)
    {
        if (!Groups.TryGetValue(name, out var group)) Groups.Add(name, group = new());
        return group;
    }
    public Patch(Land world, int ix, int iz, int detail)
    {
        land = world;
        X = ix * Edge; Z = iz * Edge;
        for (int j = 0; j < N; j++)
            for (int i = 0; i < N; i++)
                Heights[j * N + i] = 100 * world.Height(X + 2 * i, -Z - 2 * j);
        GroundMesh(detail);
        if (world.Id == Map.Horizon)
        {
            Roads();
            Scenery(detail);
            if (X > 1800 || Abs(Z) > 3000 || X < -3200)
                Use("Ocean").Quad(new(0, 0, 0), new(0, 0, 24800), new(24800, 0, 24800), new(24800, 0, 0));
        }
    }

    private void GroundMesh(int detail)
    {
        // Share indexed vertices inside a material. Coarser rings reduce vertex and triangle counts.
        var lookup = new Dictionary<(Ground, int), int>();
        int Index(Batch batch, Ground surface, int i, int j)
        {
            int k = j * N + i;
            if (lookup.TryGetValue((surface, k), out int found)) return found;
            int index = batch.Vertices.Count;
            lookup.Add((surface, k), index);
            float dx = Heights[j * N + Math.Min(i + 1, N - 1)] - Heights[j * N + Math.Max(i - 1, 0)];
            float dz = Heights[Math.Min(j + 1, N - 1) * N + i] - Heights[Math.Max(j - 1, 0) * N + i];
            batch.Vertices.Add(new(i * 200, Heights[k], j * 200));
            batch.Normals.Add(Float3.Normalize(new Float3(-dx, 400, -dz)));
            batch.UV.Add(new(i * .25f, j * .25f));
            return index;
        }
        int step = detail == 0 ? 1 : detail == 1 ? 2 : 4;
        for (int j = 0; j < N - 1; j += step)
            for (int i = 0; i < N - 1; i += step)
            {
                Ground g = land.Surface(X + i * 2 + step, -Z - j * 2 - step);
                if (land.Id == Map.Horizon && g == Ground.Asphalt) g = Ground.Gravel;
                Batch b = Use(Textures[(int)g]);
                int a = Index(b, g, i, j), c = Index(b, g, i + step, j + step);
                b.Face(a, Index(b, g, i, j + step), c, Index(b, g, i + step, j));
            }
        if (step == 1) return;
        // Skirts hide LOD transitions at edges shared by different sampling rates.
        for (int i = 0; i < N - 1; i += step)
        {
            void Skirt(int x, int z, int u, int v)
            {
                Float3 a = new(x * 200, Heights[z * N + x], z * 200), b = new(u * 200, Heights[v * N + u], v * 200);
                Use("Rock").Quad(a, b, b - Float3.Up * 900, a - Float3.Up * 900);
            }
            Skirt(i, 0, i + step, 0); Skirt(i, N - 1, i + step, N - 1);
            Skirt(0, i, 0, i + step); Skirt(N - 1, i, N - 1, i + step);
        }
    }
    private Float3 Local(Pose p, float h = 0) => new((p.X - X) * 100, (p.Y + h) * 100, (-p.Z - Z) * 100);
    private void Roads()
    {
        for (int road = 0; road < Land.Roads.Length; road++)
        {
            Road r = Land.Roads[road];
            float w = r.Width / 2;
            for (int i = 0; i < r.Points.Length - 1; i++)
            {
                Pose p = r.Points[i], q = r.Points[i + 1];
                if (p.X < X || p.X >= X + Edge || -p.Z < Z || -p.Z >= Z + Edge) continue;
                float d = i * r.Step;
                bool bridge = road == 0 && Survey.Bridge(d), tunnel = road == 0 && Survey.Tunnel(d);
                void Ribbon(string m, float l, float h, float right, float top)
                {
                    float y = -road * .0016f;
                    Use(m).Quad(Local(p.Offset(l, 0), y + h), Local(q.Offset(l, 0), y + h),
                        Local(q.Offset(right, 0), y + top), Local(p.Offset(right, 0), y + top),
                        Max(.1f, Abs(right - l) / 5), 1);
                }
                Ribbon("Road", -w, 0, w, 0);
                Ribbon("Stripe", -.065f, .022f, .065f, .022f);
                if (tunnel) Ribbon("Structure", -w, 6.4f, w, 6.4f);
                if (bridge) Ribbon("Structure", -w, -.6f, w, -.6f);
                for (int s = -1; s <= 1; s += 2)
                {
                    float side = w * s;
                    Ribbon("Stripe", side - s * .48f, .021f, side - s * .3f, .021f);
                    if (w >= 8 && i % 3 == 0) Ribbon("Stripe", side * .5f - .075f, .02f, side * .5f + .075f, .02f);
                    if (!tunnel && !bridge && !(road == 0 && d > Survey.CoastSpawn - 380 && d < Survey.CoastSpawn + 3320)) continue;
                    Ribbon("Structure", side, bridge ? -.6f : 0, side, tunnel ? 6.4f : .87f);
                    Ribbon(tunnel ? "Head" : "Stripe", side - s * .04f, tunnel ? 4.8f : .82f, side - s * .04f, tunnel ? 4.95f : .89f);
                    Barriers.Add((r.At(d + r.Step * .5f, side) with { Y = (p.Y + q.Y) / 2 + .5f }, new(34, 140, 515)));
                    if (bridge && i % 6 == 0) Ribbon("Structure", side, 0, side, -30);
                    if (!tunnel && s == 1 && i % 12 == 0) Props.Add((p.Offset(side + 1, 0), "Lamp", Float3.One));
                }
            }
        }
    }
    private void Scenery(int detail)
    {
        var rng = new System.Random(unchecked(X * 15485863 + Z * 179));
        for (int n = 0; n < 135; n++)
        {
            float x = X + rng.NextSingle() * Edge, z = -Z - rng.NextSingle() * Edge;
            int zone = Land.Region(x, z);
            bool city = zone == 1 || zone == 4;
            if (city && n > 9 || !city && n > (zone == 6 ? 135 : 55)) continue;
            float y = land.Height(x, z);
            if (y < 2 || Land.Nearest(x, z).Edge < (city ? 23 : 4)) continue;
            Pose p = new(x, y, z);
            if (city)
            {
                if (Props.Exists(v => v.pose.Distance(p) < 33)) continue;
                float floors = zone == 1 ? rng.Next(4, 29) : rng.Next(1, 4);
                Props.Add((p, "Lobby", new(2, 1, 2)));
                for (int f = 0; f < (detail == 0 ? floors : 1); f++)
                    Props.Add((p with { Y = y + 4 + f * 3 }, "Level", new(2, detail == 0 ? 1 : floors, 2)));
                Barriers.Add((p with { Y = y + 6 }, new(1940, 1250, 1570)));
                continue;
            }
            float height = rng.Next(6, 19) * 100;
            Float3 origin = Local(p, -.55f);
            bool stone = zone == 3 || rng.NextDouble() < .12;
            void Ring(string mat, float a, float b, float r1, float r2)
            {
                int count = detail == 0 ? 8 : 5;
                Float3 Vertex(int k, float h, float r) => origin + new Float3(Cos(Tau * k / count) * r, h, Sin(Tau * k / count) * r);
                for (int i = 0; i < count; i++)
                    Use(mat).Quad(Vertex(i, a, r1), Vertex(i, b, r2), Vertex(i + 1, b, r2), Vertex(i + 1, a, r1));
            }
            if (stone)
            {
                Ring("Rock", 0, height * .24f, height * .23f, height * .15f);
                Ring("Rock", height * .24f, height * .32f, height * .15f, 1);
            }
            else
            {
                Ring("Bark", 0, height * .68f, 23, 12);
                for (int t = 0; t < 3; t++)
                    Ring(zone is 2 or 6 ? "Pine" : "Leaf", height * (.26f + .185f * t), height * (.74f + .15f * t), height * (.205f - .034f * t), 1);
            }
            if (detail == 0) Barriers.Add((p with { Y = y + 1 }, stone ? new(260, 290, 260) : new(36, 365, 36)));
        }
    }
}

internal sealed class StreamWorld : IDisposable
{
    private sealed class Tile
    {
        public Actor Root;
        public StaticModel Visual;
        public int RoadSlot = -1, Detail;
        public void Release()
        {
            var model = Visual.Model;
            Root.IsActive = false;
            FlaxEngine.Object.Destroy(Root);
            // Pending mesh uploads can still be in the graphics queue when changing maps.
            FlaxEngine.Object.Destroy(model, .65f);
        }
    }
    private readonly Dictionary<(int x, int z), Tile> tiles = new();
    private readonly Library library;
    private readonly Actor parent;
    private readonly Land land;
    private readonly List<(int x, int z)> expired = new();
    private Task<Patch> worker;
    private (int x, int z) pending;
    private int pendingDetail;
    private bool wet;
    public StreamWorld(Actor actor, Library lib, Land map)
    {
        parent = actor; library = lib; land = map;
    }
    public int Count => tiles.Count;
    public bool Pump(Pose p, int quality, bool rain)
    {
        int x = (int)Floor(p.X / Patch.Edge), z = (int)Floor(-p.Z / Patch.Edge);
        int radius = quality switch { 0 => 2, 1 => 2, 2 => 3, _ => 4 };
        if (wet != rain)
        {
            wet = rain;
            foreach (var t in tiles.Values)
                if (t.RoadSlot >= 0) t.Visual.SetMaterial(t.RoadSlot, library.Materials[wet ? "RainRoad" : "Road"]);
        }
        expired.Clear();
        foreach (var key in tiles.Keys)
            if (Math.Abs(key.x - x) > radius || Math.Abs(key.z - z) > radius) expired.Add(key);
        foreach (var key in expired) { tiles[key].Release(); tiles.Remove(key); }
        if (worker != null && worker.IsCompleted)
        {
            var result = worker.GetAwaiter().GetResult();
            worker = null;
            if (Math.Abs(pending.x - x) <= radius && Math.Abs(pending.z - z) <= radius)
            {
                if (tiles.Remove(pending, out var previous)) previous.Release();
                tiles[pending] = Upload(result, pendingDetail);
            }
        }
        int closest = int.MaxValue;
        bool ready = true;
        for (int j = -radius; j <= radius; j++)
            for (int i = -radius; i <= radius; i++)
            {
                int d = Math.Max(Math.Abs(i), Math.Abs(j));
                int detail = d <= 1 ? 0 : d <= 2 && quality > 0 ? 1 : 2;
                if (tiles.TryGetValue((x + i, z + j), out var t))
                {
                    if (t.Detail == detail || t.Detail < detail && d <= 2) continue;
                }
                if (d <= 1) ready = false;
                if (worker != null || i * i + j * j >= closest) continue;
                closest = i * i + j * j;
                pending = (x + i, z + j); pendingDetail = detail;
            }
        if (worker == null && closest != int.MaxValue)
        {
            var key = pending; int level = pendingDetail;
            worker = Task.Run(() => new Patch(land, key.x, key.z, level));
        }
        return ready;
    }

    private Tile Upload(Patch data, int detail)
    {
        var root = Add<EmptyActor>(parent, $"Sector {data.X} {data.Z}");
        root.Position = new Vector3(data.X * 100, 0, data.Z * 100);
        // Native heightfield handles collision. A matching indexed surface supports
        // the glTF PBR materials without depending on an external terrain shader.
        if (detail == 0)
        {
            var ground = new Terrain { Name = "Heightfield", DrawModes = 0, Layer = 1 };
            ground.Setup(4, 31);
            var coord = new Int2(0, 0);
            ground.AddPatch(ref coord);
            if (ground.SetupPatchHeightMap(ref coord, data.Heights, null, true)) throw new InvalidOperationException("Heightfield cook failed");
            ground.Parent = root;
            ground.LocalPosition = Vector3.Zero;
            ground.LocalScale = new Float3(2, 1, 2);
        }
        var model = Content.CreateVirtualAsset<Model>();
        if (model.SetupLODs(new[] { data.Groups.Count })) throw new InvalidOperationException("Model allocation failed");
        model.SetupMaterialSlots(data.Groups.Count);
        var t = new Tile { Root = root, Detail = detail };
        int k = 0;
        var meshes = model.LODs[0].Meshes;
        var slots = model.MaterialSlots;
        foreach (var pair in data.Groups)
        {
            if (pair.Key == "Road") t.RoadSlot = k;
            slots[k].Material = library.Materials[wet && pair.Key == "Road" ? "RainRoad" : pair.Key];
            meshes[k].MaterialSlotIndex = k;
            pair.Value.Upload(meshes[k++]);
        }
        t.Visual = Add<StaticModel>(root, "Surface");
        t.Visual.Model = model;
        foreach (var (pose, name, scale) in data.Props)
        {
            var prop = library.Show(root, name);
            prop.Position = Point(pose); prop.Orientation = Heading(pose); prop.LocalScale = scale;
        }
        if (detail == 0)
            foreach (var (pose, size) in data.Barriers)
            {
                var box = Add<BoxCollider>(root, "Obstacle");
                box.Position = Point(pose); box.Orientation = Heading(pose); box.Size = size;
            }
        return t;
    }
    public void Dispose()
    {
        foreach (var t in tiles.Values) t.Release();
        tiles.Clear();
    }
}
