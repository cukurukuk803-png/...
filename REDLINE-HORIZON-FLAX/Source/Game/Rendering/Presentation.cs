using System;
using FlaxEngine;
using static System.MathF;
using static Redline.Space;

namespace Redline;

internal sealed class Presentation
{
    private readonly Camera view;
    private readonly DirectionalLight sun;
    private readonly SkyLight ambient;
    private readonly EnvironmentProbe probe;
    private readonly ExponentialHeightFog mist;
    private readonly PostFxVolume fx;
    private readonly AudioSource engine, skid, rain, horn;
    private float yaw, orbit = .84f, tilt = .23f, distance = 6.7f;
    public bool Cut = true;
    public bool Night { get; private set; }
    public Presentation(Actor parent, Library lib)
    {
        view = Add<Camera>(parent, "Director");
        Camera.OverrideMainCamera = view;
        view.NearPlane = 4;
        Add<AudioListener>(view, "Driver");
        sun = Add<DirectionalLight>(parent, "Sun");
        Add<Sky>(parent, "Atmosphere").SunLight = sun;
        ambient = Add<SkyLight>(parent, "Sky capture");
        probe = Add<EnvironmentProbe>(parent, "Paint reflection");
        probe.UpdateMode = EnvironmentProbe.ProbeUpdateMode.Realtime;
        probe.Radius = 3000;
        ambient.Mode = SkyLight.Modes.RealtimeSkybox;
        mist = Add<ExponentialHeightFog>(parent, "Haze");
        mist.DirectionalInscatteringLight = sun;
        fx = Add<PostFxVolume>(parent, "Grade");
        fx.IsBounded = false;
        AudioSource Loop(string name)
        {
            var audio = Add<AudioSource>(parent, name);
            audio.Volume = 0;
            audio.Clip = lib.Sounds[name];
            audio.IsLooping = true;
            audio.Play();
            return audio;
        }
        engine = Loop("V8"); skid = Loop("Skid"); rain = Loop("Rain"); horn = Loop("Horn");
    }

    public void Quality(int index)
    {
        var q = (FlaxEngine.Quality)index;
        Graphics.AAQuality = q; Graphics.SSRQuality = q; Graphics.SSAOQuality = q;
        Graphics.VolumetricFogQuality = q; Graphics.ShadowsQuality = q; Graphics.ShadowMapsQuality = q;
        view.FarPlane = index switch { 0 => 45800, 1 => 49000, 2 => 73500, _ => 98000 };
        sun.ShadowsDistance = 7000 + index * 4500;
        sun.ContactShadowsLength = index >= 2 ? .1f : 0;
        mist.VolumetricFogEnable = index >= 2;
        probe.IsActive = index >= 2;
        var tone = fx.ToneMapping;
        tone.OverrideFlags = ToneMappingSettingsOverride.Mode;
        tone.Mode = ToneMappingMode.ACES;
        fx.ToneMapping = tone;
        var ao = fx.AmbientOcclusion;
        ao.OverrideFlags = AmbientOcclusionSettingsOverride.Enabled | AmbientOcclusionSettingsOverride.Intensity;
        ao.Enabled = index > 0; ao.Intensity = .83f; fx.AmbientOcclusion = ao;
        var bloom = fx.Bloom;
        bloom.OverrideFlags = BloomSettingsOverride.Enabled | BloomSettingsOverride.Intensity;
        bloom.Enabled = index > 0; bloom.Intensity = .13f; fx.Bloom = bloom;
        var blur = fx.MotionBlur;
        blur.OverrideFlags = MotionBlurSettingsOverride.Enabled | MotionBlurSettingsOverride.Scale;
        blur.Enabled = index >= 2; blur.Scale = .21f; fx.MotionBlur = blur;
        var reflections = fx.ScreenSpaceReflections;
        reflections.OverrideFlags = ScreenSpaceReflectionsSettingsOverride.Intensity;
        reflections.Intensity = index == 0 ? 0 : .8f; fx.ScreenSpaceReflections = reflections;
        var exposure = fx.EyeAdaptation;
        exposure.OverrideFlags = EyeAdaptationSettingsOverride.Mode;
        exposure.Mode = EyeAdaptationMode.AutomaticHistogram;
        fx.EyeAdaptation = exposure;
    }
    public void Atmosphere(Profile s, Vehicle car, bool driving, bool beep)
    {
        float phase = (s.Hour - 6) * PI / 12, altitude = Sin(phase);
        float day = Math.Clamp((altitude + .08f) * 3, 0, 1);
        Night = altitude < .12f;
        bool cloud = s.Weather is 1 or 2 or 4;
        sun.Orientation = Quaternion.Euler(6 + Max(0, altitude) * 66, phase * Degrees - 95, 0);
        sun.Brightness = (.12f + day * (2.8f + 5 * Max(0, altitude))) * (cloud ? .38f : 1);
        sun.Color = Color.Lerp(new Color(.43f, .55f, 1), Color.Lerp(new Color(1, .48f, .22f), Color.White,
            Math.Clamp(altitude * 2, 0, 1)), day);
        ambient.Brightness = .22f + 1.25f * day;
        ambient.AdditiveColor = new Color(.082f, .097f, .139f);
        mist.Position = Point(car.P);
        if (probe.IsActive) probe.Position = mist.Position + Vector3.Up * 250;
        mist.FogDensity = s.Weather switch { 4 => .18f, 2 => .077f, 1 => .043f, _ => .018f };
        mist.FogInscatteringColor = Color.Lerp(new Color(.018f, .032f, .069f), new Color(.54f, .66f, .78f), day);
        float volume = driving ? s.Volume : 0;
        engine.Pitch = Math.Clamp(car.Rpm / 2400, .33f, 3.6f);
        engine.Volume = volume * (.34f + .55f * car.Load);
        skid.Volume = volume * Math.Clamp(car.Slip * 1.4f - .19f, 0, .7f);
        rain.Volume = s.Weather == 2 ? .38f * volume : 0;
        horn.Volume = beep ? volume : 0;
    }

    public void Follow(Vehicle car, Land land, int mode, float dt, float horizontal, float vertical, float zoom, bool showroom)
    {
        Pose p = car.P;
        float speed = car.Speed / 310;
        yaw = Cut ? p.A : yaw + IEEERemainder(p.A - yaw, Tau) * (1 - Exp(-11 * dt));
        Vector3 eye, target;
        float fov = 65 + speed * 14;
        if (mode >= 2 && mode <= 4)
        {
            float offset = mode == 2 ? 2.456f : mode == 3 ? .84f : .004f;
            eye = Point(p.Offset(mode == 4 ? -.38f : 0, offset)) + Vector3.Up *
                (100 * ((mode == 2 ? .46f : 1.064f) + car.Heave + (car.Slope + car.Pitch) * offset));
            target = eye + new Vector3(Sin(p.A), car.Slope + car.Pitch * .5f - .052f, Cos(p.A)) * 1200;
            fov = (mode == 4 ? 77 : 67) + speed * 14;
        }
        else
        {
            float range = mode == 1 ? 8.45f : 6.28f, high = (mode == 1 ? 3.3f : 2.25f) + speed * .36f;
            Pose facing = p with { A = yaw };
            if (mode == 5)
            {
                orbit += (horizontal * 2 + (showroom ? .15f : 0)) * dt;
                tilt = Math.Clamp(tilt + vertical * dt, -.06f, 1.4f);
                distance = Math.Clamp(distance + zoom * dt * 6, 3.6f, 24);
                facing = p with { A = p.A + orbit };
                range = distance * Cos(tilt); high = .68f + distance * Sin(tilt);
                target = Point(p) + Vector3.Up * 68;
                if (showroom) target -= new Vector3(Cos(facing.A), 0, -Sin(facing.A)) * 166;
                fov = showroom ? 48 : 54;
            }
            else
            {
                high -= car.Slope * range;
                target = Point(facing.Offset(0, 4.6f)) + Vector3.Up * (100 + 460 * car.Slope);
            }
            Pose back = facing.Offset(0, -range);
            float floor = land.FloorAt(back.X, back.Z);
            eye = Point(back with { Y = Max(floor + .42f, p.Y + high + car.Heave) });
            Vector3 pivot = Point(p) + Vector3.Up * 85;
            Vector3 arm = eye - pivot;
            if (arm.Length > 1 && Physics.RayCast(pivot, arm.Normalized, out RayCastHit hit, arm.Length))
                eye = pivot + arm.Normalized * Max(20, hit.Distance - 25);
        }
        float blend = Cut ? 1 : 1 - Exp(-(mode is >= 2 and <= 4 ? 90 : 19) * dt);
        view.Position = Vector3.Lerp(view.Position, eye, blend);
        view.Orientation = Quaternion.Slerp(view.Orientation, Quaternion.LookRotation((target - eye).Normalized), blend);
        view.FieldOfView = Numeric.Damp(view.FieldOfView, fov, 8, Cut ? 1 : dt);
        Cut = false;
    }
}
