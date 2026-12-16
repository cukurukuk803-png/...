using System;
using System.IO;
using System.Text.Json;
using FlaxEngine;

namespace Redline;

internal sealed class Profile
{
    public int Quality = 1, Weather, Camera, Paint, Rims;
    public float Hour = 15.25f, Volume = .55f, BestDrift;
    public bool Cycle, Manual, Traction = true, Stability = true, Telemetry = true;
    public float[] Times = new float[40];
    public bool[] Discovered = new bool[7];
    public float[] Traps = new float[3];
    public float Wet => Weather == 2 ? 1 : Weather == 3 ? .75f : 0;
    private static string FileName => Path.Combine(Globals.ProductLocalFolder, "redline-horizon-v1.json");
    private static readonly JsonSerializerOptions Json = new() { IncludeFields = true };
    public static Profile Load()
    {
        try
        {
            if (File.Exists(FileName))
            {
                var s = JsonSerializer.Deserialize<Profile>(File.ReadAllText(FileName), Json);
                if (s is
                    {
                        Times.Length: 40, Discovered.Length: 7, Traps.Length: 3, Quality: >= 0 and < 4, Weather: >= 0 and < 5,
                        Camera: >= 0 and < 6, Paint: >= 0 and < 5, Rims: >= 0 and < 4
                    }) return s;
            }
        }
        catch (Exception ex) { Debug.LogWarning(ex.Message); }
        return new Profile();
    }
    public void Record(Race race)
    {
        int start = race.Index * 10 + (race.Grid.Length == 0 ? 5 : 0);
        float value = race.Time;
        for (int i = start; i < start + 5; i++)
            if (Times[i] == 0 || Times[i] > value) (Times[i], value) = (value, Times[i]);
        Save();
    }
    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Globals.ProductLocalFolder);
            File.WriteAllText(FileName + ".tmp", JsonSerializer.Serialize(this, Json));
            File.Move(FileName + ".tmp", FileName, true);
        }
        catch (Exception ex) { Debug.LogWarning(ex.Message); }
    }
}
