using System;
using System.Collections.Generic;
using FlaxEngine;
using FlaxEngine.GUI;
using static System.MathF;

namespace Redline;

internal sealed class Dashboard : Control
{
    private readonly Horizon h;
    private readonly Dictionary<int, Float2> fingers = new();
    private static readonly Color Ink = new(.026f, .036f, .061f, .93f), Red = new(.99f, .085f, .17f),
        Muted = new(.69f, .75f, .81f), White = Color.White, Gold = new(1, .74f, .32f);
    private static readonly string[] Main = { "DRIVE", "RACE", "TIME TRIAL", "PRACTICE MAPS", "GARAGE", "SETTINGS" };
    private static readonly string[] Pause = { "RESUME", "WORLD MAP", "RESET VEHICLE", "RETURN TO SPAWN", "PHOTO MODE", "SETTINGS", "MAIN MENU" };
    private static readonly string[] Results = { "RETRY", "FREE DRIVE", "MAIN MENU" };
    private static readonly string[] Paint = { "ROSSO RED", "MIDNIGHT", "PEARL WHITE", "ELECTRIC BLUE", "TITANIUM" };
    private static readonly string[] Rim = { "GRAPHITE", "SATIN BLACK", "SILVER", "BRONZE" };
    private static readonly string[] Weather = { "CLEAR", "CLOUDY", "RAIN", "WET AFTER RAIN", "FOG" };
    private static readonly string[] Preset = { "LOW", "MEDIUM", "HIGH", "ULTRA" };
    private static readonly string[] Cameras = { "CHASE", "FAR CHASE", "BUMPER", "HOOD", "COCKPIT", "ORBIT" };
    private static readonly string[][] Spawns ={
        Land.Regions, new[]{"NORTH MEADOW","RIVER FOLD","SOUTH SLOPE"},
        new[]{"NORTH PASS","RIDGE BEND","SOUTH PASS"},new[]{"NORTH BANK","HANDLING BOWL","SOUTH BANK"}};
    private Drive Drive => h.Game;
    private Profile S => h.Settings;
    private Vehicle Car => Drive.Car;
    private float ScaleFactor => Min(Width / 1280, Height / 720);
    private float Row => Min(58, 445f / Max(1, Count));
    private float Start => Height * .5f / ScaleFactor - Row * Count * .5f + 27;
    public bool Touch { get; private set; }
    public Dashboard(Horizon game) { h = game; }
    public int Count => h.Page switch
    {
        Page.Home => 6,
        Page.Pause => 7,
        Page.Garage or Page.Results => 3,
        Page.Spawn or Page.Practice => 4,
        Page.Settings => 10,
        Page.Events or Page.Trial => 5,
        Page.Map => Drive.Event != null ? 1 : Drive.World.Id == Map.Horizon ? 8 : 4,
        _ => 0
    };
    public void Clear() => fingers.Clear();
    private static string On(bool yes) => yes ? "ON" : "OFF";
    private string Clock => $"{(int)S.Hour:00}:{(int)(S.Hour * 60) % 60:00}";
    private static string Duration(float time) => time <= 0 ? "--:--.---" : $"{(int)(time / 60):00}:{time % 60:00.000}";
    private string Label(int i) => h.Page switch
    {
        Page.Home => Main[i],
        Page.Pause => i == 3 && Drive.Event != null ? "RESTART EVENT" : Pause[i],
        Page.Practice => i == 3 ? "BACK" : Land.Names[i + 1].ToUpperInvariant(),
        Page.Spawn => i == 3 ? "BACK" : Spawns[(int)h.Selected][i],
        Page.Map => i == Count - 1 ? "BACK" : Spawns[(int)Drive.World.Id][i].ToUpperInvariant(),
        Page.Results => Results[i],
        Page.Events or Page.Trial => i == 4 ? "BACK" : Survey.Courses[i].Name.ToUpperInvariant(),
        Page.Garage => i switch { 0 => "PAINT     /    " + Paint[S.Paint], 1 => "RIMS      /    " + Rim[S.Rims], _ => "BACK" },
        Page.Settings => i switch
        {
            0 => "GRAPHICS      /    " + Preset[S.Quality],
            1 => "WEATHER      /    " + Weather[S.Weather],
            2 => "TIME      /    " + Clock,
            3 => "DAY CYCLE      /    " + On(S.Cycle),
            4 => "GEARBOX      /    " + (S.Manual ? "MANUAL" : "AUTOMATIC"),
            5 => "TRACTION      /    " + On(S.Traction),
            6 => "STABILITY      /    " + On(S.Stability),
            7 => "TELEMETRY      /    " + On(S.Telemetry),
            8 => $"AUDIO      /    {S.Volume * 100:F0}%",
            _ => "BACK"
        },
        _ => ""
    };

    private void Rect(float x, float y, float w, float height, Color c)
    {
        float s = ScaleFactor;
        Render2D.FillRectangle(new Rectangle(x * s, y * s, w * s, height * s), c);
    }
    private void Text(string value, float x, float y, float size, Color c, float width = 700)
    {
        float s = ScaleFactor;
        var font = size > 26 ? Style.Current.FontTitle : Style.Current.FontMedium;
        Render2D.DrawText(font, value, new Rectangle(x * s, y * s, width * s, size * s * 1.6f), c, scale: size * s / Max(1, font.Height));
    }
    private void Line(float x, float y, float a, float b, Color c, float thickness = 2)
    {
        float s = ScaleFactor;
        Render2D.DrawLine(new Float2(x * s, y * s), new Float2(a * s, b * s), c, thickness * s);
    }

    public override void Draw()
    {
        if (Width <= 0 || Height <= 0) return;
        float s = ScaleFactor, w = Width / s, bottom = Height / s;
        if (h.Page is Page.Loading or Page.Failed || !h.Ready)
        {
            Rect(0, 0, w, bottom, Ink);
            if (h.Cover && h.Cover.IsLoaded) Render2D.DrawTexture(h.Cover, new Rectangle(0, 0, Width, Height), new Color(.32f, .32f, .34f));
            Text("REDLINE   /   HORIZON", 62, bottom - 161, 45, White);
            Text(h.Page is Page.Loading or Page.Failed ? h.Message : $"STREAMING     {h.SectorCount} / 9", 64, bottom - 91, 21, White, 1130);
            Rect(64, bottom - 44, Max(45, h.SectorCount * 84), 5, Red);
            return;
        }
        if (h.Page == Page.Photo)
        {
            if (!h.Clean) { Rect(32, bottom - 82, 890, 50, Ink); Text("PHOTO    /    J L  ORBIT      I K  TILT      U O  ZOOM      H  HIDE      P  RETURN", 49, bottom - 70, 19, White); }
            return;
        }
        if (h.Page == Page.Drive) { Hud(w, bottom); return; }
        Rect(0, 0, w, bottom, new Color(.012f, .02f, .04f, h.Page is Page.Garage or Page.Home ? .08f : .46f));
        Rect(0, 0, 558, bottom, new Color(.019f, .029f, .045f, .82f));
        for (int i = 0; i < 3; i++) Line(62 + i * 15, 75, 76 + i * 15, 44, Red, 8);
        Text("REDLINE", 125, 37, 38, White); Text("HORIZON", 301, 37, 38, Red);
        string heading = h.Page switch
        {
            Page.Home => "OPEN WORLD    /    VANTA R1",
            Page.Garage => "GARAGE    /    VANTA R1    /    670 HP",
            Page.Trial => "TIME TRIAL",
            Page.Events => "RACE    /    8 DRIVERS",
            Page.Practice => "PRACTICE MAPS",
            Page.Spawn => "SELECT SPAWN",
            Page.Map => Drive.Event == null ? "FAST TRAVEL" : "EVENT MAP",
            _ => h.Page.ToString().ToUpperInvariant()
        };
        Text(heading, 62, Start - 40, 19, Muted);
        for (int i = 0; i < Count; i++)
        {
            bool active = h.Cursor == i;
            float y = Start + i * Row;
            Rect(58, y, 458, Row - 5, active ? Red : Ink);
            Text(Label(i), 80, y + (Row - 30) / 2, 21, active ? White : Muted, 420);
            if (active) Text(">", 482, y + (Row - 30) / 2, 21, White);
        }
        Text("UP / DOWN     SELECT     ENTER     CONFIRM     ESC     BACK", 60, bottom - 51, 15, Muted);
        Text(Clock + "     /     " + Weather[S.Weather], w - 270, bottom - 52, 19, White);
        if (h.Page is Page.Map or Page.Practice or Page.Spawn or Page.Events or Page.Trial)
        {
            Map id = h.Page switch { Page.Map => Drive.World.Id, Page.Practice => (Map)Math.Min(3, h.Cursor + 1), Page.Spawn => h.Selected, _ => Map.Horizon };
            var land = new Land(id);
            float x = w - 639, y = (bottom - 502) * .5f;
            Rect(x - 16, y - 57, 534, 612, Ink);
            Text(Land.Names[(int)id].ToUpperInvariant(), x, y - 40, 23, White);
            Chart(land, x, y, 502, false);
            string info = $"{land.Half * .002f:0.#} x {land.Half * .002f:0.#} KM    /    FREE DRIVE";
            if ((h.Page is Page.Trial or Page.Events) && h.Cursor < 4)
            {
                var c = Survey.Courses[h.Cursor];
                info = $"{(c.Finish - c.Start) * .001f:F2} KM     /     {c.Count} GATES     /     BEST   " + Duration(S.Times[10 * h.Cursor + (h.Page == Page.Trial ? 5 : 0)]);
            }
            Text(info, x, y + 515, 18, Muted);
        }
        if (h.Page == Page.Results)
        {
            var race = Drive.Event;
            Rect(w - 625, 176, 510, 357, Ink);
            Text(race.Course.Name.ToUpperInvariant(), w - 585, 211, 31, White);
            Text($"P{race.Rank}    /    {Duration(race.Time)}", w - 585, 266, 42, Gold);
            int start = 10 * race.Index + (race.Grid.Length == 0 ? 5 : 0);
            for (int i = 0; i < 5; i++) Text($"0{i + 1}       {Duration(S.Times[start + i])}", w - 582, 346 + i * 29, 19, Muted);
        }
    }
    private void Chart(Land land, float x, float y, float size, bool mini)
    {
        float s = ScaleFactor, k = size / (mini ? 800 : land.Half * 2);
        float cx = x + size / 2 - (mini ? Car.P.X * k : 0), cy = y + size / 2 - (mini ? Car.P.Z * k : 0);
        var clip = new Rectangle(x * s, y * s, size * s, size * s);
        Render2D.PushClip(ref clip);
        Rect(x, y, size, size, Ink);
        float half = land.Half * k;
        Render2D.DrawTexture(h.Chart(land.Id), new Rectangle((cx - half) * s, (cy - half) * s, 2 * half * s, 2 * half * s));
        void Pin(Pose p, Color c, float r) => Rect(cx + p.X * k - r, cy + p.Z * k - r, 2 * r, 2 * r, c);
        if (land.Id == Map.Horizon)
        {
            foreach (var r in Land.Roads)
            {
                int stride = mini ? 4 : 12;
                for (int i = 0; i < r.Points.Length - 1; i += stride)
                {
                    Pose p = r.Points[i], q = r.Points[Math.Min(i + stride, r.Points.Length - 1)];
                    if (mini && (Abs(p.X - Car.P.X) > 455 || Abs(p.Z - Car.P.Z) > 455)) continue;
                    Line(cx + p.X * k, cy + p.Z * k, cx + q.X * k, cy + q.Z * k, White, mini ? 2 : 1.4f);
                }
            }
            Course? route = h.Page is Page.Events or Page.Trial && h.Cursor < 4 ? Survey.Courses[h.Cursor] : Drive.Event?.Course;
            if (route.HasValue)
            {
                var c = route.Value;
                for (float d = c.Start; d < c.Finish; d += 25)
                {
                    Pose a = Land.Spine.At(d), b = Land.Spine.At(Min(d + 25, c.Finish));
                    Line(cx + a.X * k, cy + a.Z * k, cx + b.X * k, cy + b.Z * k, Red, 3);
                }
                Pin(Land.Spine.At(c.Start), White, 5);
                Pin(Land.Spine.At(c.Finish), Gold, 5);
            }
        }
        if (!mini)
            for (int i = 0; i < (land.Id == Map.Horizon ? 7 : 3); i++)
            {
                bool chosen = h.Page is Page.Spawn or Page.Map && h.Cursor == i;
                Pin(land.Spawn(i), chosen ? Gold : White, chosen ? 7 : 3);
            }
        if (h.Page is Page.Map or Page.Drive)
        {
            if (Drive.Event != null) Pin(Drive.Event.Marker, Gold, 5);
            Pin(Car.P, Red, 6);
            float px = cx + Car.P.X * k, py = cy + Car.P.Z * k;
            Line(px, py, px + Sin(Car.P.A) * 16, py - Cos(Car.P.A) * 16, White, 3);
        }
        Render2D.PopClip();
    }
    private void Hud(float w, float b)
    {
        if (S.Weather == 2)
            for (int i = 0; i < 125; i++)
            {
                float x = i * 133.1f % w, drop = (i * 791.3f + Drive.Clock * 1200) % b;
                Line(x, drop, x - 4, drop + 17, new Color(.7f, .8f, 1, .3f), 1);
            }
        Rect(32, 31, 411, 55, Ink); Rect(32, 31, 5, 55, Red);
        string region = Drive.World.Id == Map.Horizon ? Land.Regions[Land.Region(Car.P.X, Car.P.Z)] : Land.Names[(int)Drive.World.Id];
        Text(region.ToUpperInvariant(), 51, 45, 21, White);
        Rect(w - 241, 31, 206, 55, Ink);
        Text("CAM     MAP     II", w - 224, 47, 19, White);
        float baseY = Touch ? 110 : b - 234;
        Rect(32, baseY, 204, 204, Ink); Chart(Drive.World, 39, baseY + 7, 190, true);
        float y = Touch ? 110 : b - 194;
        Rect(w - 332, y, 300, 163, Ink);
        Text($"{Car.Speed:000}", w - 316, y + 5, 70, White);
        Text("KM/H", w - 126, y + 22, 19, Muted);
        Text(Car.Gear < 0 ? "R" : (S.Manual ? "M" : "D") + Car.Gear, w - 125, y + 48, 29, Red);
        Rect(w - 310, y + 97, 250, 5, Muted); Rect(w - 310, y + 97, 250 * Car.Rpm / 8600, 5, Red);
        Text($"{Car.Rpm:0} RPM    /    {Abs(Car.Angle) * Space.Degrees:0} DEG", w - 311, y + 116, 21, White);
        if (S.Telemetry)
            Text($"{Car.Surface.ToString().ToUpperInvariant()}    /    {Cameras[S.Camera]}    /    DRIFT {Car.Score:0}", w - 332, y - 32, 18, White);
        if (Drive.Event is Race r)
        {
            Rect(w / 2 - 245, 31, 490, 57, Ink);
            Text($"P{r.Rank}     {r.Next} / {r.Course.Count}     {Duration(r.Time)}     {Car.P.Distance(r.Marker):0} M", w / 2 - 220, 46, 22, White);
            if (r.Time < 0) Text($"{Ceiling(-r.Time)}", w / 2 - 23, b * .36f, 82, White);
            if (r.Missed) Text("MISSED GATE   /   R TO RECOVER", w / 2 - 174, 112, 24, Gold);
        }
        if (h.Toast > 0) Text(h.Message, w / 2 - 140, 165, 23, Gold);
        if (h.Diagnostics) Text($"{1 / Max(.0001f, h.FrameTime):0} FPS   {h.SectorCount} SECTORS   X {Car.P.X:0}   Z {Car.P.Z:0}   GRADE {Car.Slope:P0}", 35, 90, 18, White);
        if (!Touch) return;
        string[] controls = { "<", ">", "SLIDE", "BRAKE", "GAS" };
        for (int i = 0; i < 5; i++)
        {
            float x = i < 2 ? i * w * .15f : w * (.55f + (i - 2) * .15f);
            Rect(x + 7, b - 147, w * .15f - 14, 139, i == 4 ? Red : Ink);
            Text(controls[i], x + 36, b - 94, 26, White);
        }
    }
    private bool Press(Float2 pt)
    {
        float x = pt.X / ScaleFactor, y = pt.Y / ScaleFactor;
        if (h.Page == Page.Drive && y < 94 && x > Width / ScaleFactor - 241)
        {
            float right = Width / ScaleFactor - x;
            if (right > 164) h.CameraNext(); else h.Open(right > 92 ? Page.Map : Page.Pause);
            return true;
        }
        if (h.Page == Page.Photo) { h.Back(); return true; }
        if (Count > 0 && x >= 58 && x <= 516 && y >= Start && y < Start + Row * Count)
        { h.Pick((int)((y - Start) / Row)); return true; }
        return false;
    }
    public override bool OnMouseDown(Float2 location, MouseButton button) => Press(location);
    public override bool OnTouchDown(Float2 location, int id)
    {
        Touch = true;
        if (!Press(location)) fingers[id] = location;
        return true;
    }
    public override void OnTouchMove(Float2 location, int id) { if (fingers.ContainsKey(id)) fingers[id] = location; }
    public override bool OnTouchUp(Float2 location, int id) => fingers.Remove(id);
    public override void OnTouchLeave(int id) => fingers.Remove(id);
    public override void OnTouchLeave() => Clear();
    public Pedals Pedals()
    {
        float steer = 0, gas = 0, brake = 0; bool slide = false;
        foreach (var pt in fingers.Values)
        {
            if (pt.Y < Height - 147 * ScaleFactor) continue;
            float x = pt.X / Width;
            if (x < .3f) steer = x < .15f ? -1 : 1;
            else if (x > .85f) gas = 1;
            else if (x > .7f) brake = 1;
            else if (x > .55f) slide = true;
        }
        return new(gas, brake, steer, slide);
    }
}
