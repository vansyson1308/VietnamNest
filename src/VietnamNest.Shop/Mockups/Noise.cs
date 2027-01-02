namespace VietnamNest.Shop.Mockups;

/// <summary>Chance that comes out the same every time, so a picture drawn twice is the same picture.</summary>
internal static class Noise
{
    /// <summary>0 to 1 for a whole-numbered place.</summary>
    public static float At(int x, int y)
    {
        var mixed = (uint)x * 374761393u + (uint)y * 668265263u;
        mixed = (mixed ^ (mixed >> 13)) * 1274126177u;
        return ((mixed ^ (mixed >> 16)) & 0xFFFF) / 65535f;
    }

    /// <summary>0 to 1, changing smoothly from one whole number to the next.</summary>
    public static float Smooth(float x, float y)
    {
        var (left, low) = ((int)MathF.Floor(x), (int)MathF.Floor(y));
        var (right, high) = (Ease(x - left), Ease(y - low));
        return float.Lerp(float.Lerp(At(left, low), At(left + 1, low), right),
            float.Lerp(At(left, low + 1), At(left + 1, low + 1), right), high);
    }

    private static float Ease(float share) => share * share * (3 - 2 * share);
}
