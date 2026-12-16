using System;
namespace Redline;

internal static class Numeric
{
    public static float Clamp(float x, float min = 0, float max = 1) => Math.Clamp(x, min, max);
    public static float Damp(float a, float b, float rate, float dt) => a + (b - a) * (1 - MathF.Exp(-rate * dt));
}
