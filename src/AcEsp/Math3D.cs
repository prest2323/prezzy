namespace AcEsp;

public readonly record struct Vec3(float X, float Y, float Z)
{
    public static Vec3 operator -(Vec3 a, Vec3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
}

/// <summary>
/// Row-major 4x4 matrix stored as a flat array of 16 floats.
/// Layout: m[row*4 + col]. AssaultCube exposes mvpmatrix row-major so we match.
/// </summary>
public readonly struct Mat4
{
    public readonly float[] M;

    public Mat4(float[] values)
    {
        if (values.Length != 16) throw new ArgumentException("Mat4 needs 16 values");
        M = values;
    }

    public static Mat4 Identity() => new(new float[]
    {
        1, 0, 0, 0,
        0, 1, 0, 0,
        0, 0, 1, 0,
        0, 0, 0, 1,
    });

    public (float x, float y, float z, float w) Transform(float x, float y, float z, float w)
    {
        var m = M;
        return (
            m[0]  * x + m[1]  * y + m[2]  * z + m[3]  * w,
            m[4]  * x + m[5]  * y + m[6]  * z + m[7]  * w,
            m[8]  * x + m[9]  * y + m[10] * z + m[11] * w,
            m[12] * x + m[13] * y + m[14] * z + m[15] * w);
    }
}

public static class Projection
{
    /// <summary>Project a world point to screen pixels, or null if behind camera.</summary>
    public static (float sx, float sy)? WorldToScreen(Mat4 view, Vec3 world, int width, int height)
    {
        var (cx, cy, cz, cw) = view.Transform(world.X, world.Y, world.Z, 1.0f);
        if (cw <= 0.0f) return null;
        var ndcX = cx / cw;
        var ndcY = cy / cw;
        var sx = (ndcX * 0.5f + 0.5f) * width;
        var sy = (1.0f - (ndcY * 0.5f + 0.5f)) * height;
        return (sx, sy);
    }
}
