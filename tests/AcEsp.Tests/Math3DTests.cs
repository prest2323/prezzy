using AcEsp;
using Xunit;

namespace AcEsp.Tests;

public class Math3DTests
{
    private const float Eps = 1e-5f;

    [Fact]
    public void Vec3_Subtract()
    {
        var a = new Vec3(1.0f, 2.0f, 3.0f);
        var b = new Vec3(0.5f, 1.0f, 1.5f);
        var r = a - b;
        Assert.Equal(0.5f, r.X, Eps);
        Assert.Equal(1.0f, r.Y, Eps);
        Assert.Equal(1.5f, r.Z, Eps);
    }

    [Fact]
    public void Mat4_Identity_IsPassthrough()
    {
        var m = Mat4.Identity();
        var (x, y, z, w) = m.Transform(2.0f, 3.0f, 4.0f, 1.0f);
        Assert.Equal(2.0f, x, Eps);
        Assert.Equal(3.0f, y, Eps);
        Assert.Equal(4.0f, z, Eps);
        Assert.Equal(1.0f, w, Eps);
    }

    [Fact]
    public void WorldToScreen_BehindCamera_ReturnsNull()
    {
        var m = new Mat4(new float[]
        {
            1, 0, 0, 0,
            0, 1, 0, 0,
            0, 0, 1, 0,
            0, 0, 0, -1,
        });
        Assert.Null(Projection.WorldToScreen(m, new Vec3(0, 0, 0), 1920, 1080));
    }

    [Fact]
    public void WorldToScreen_CenterMapsToScreenCenter()
    {
        var m = Mat4.Identity();
        var result = Projection.WorldToScreen(m, new Vec3(0, 0, 0), 1920, 1080);
        Assert.NotNull(result);
        Assert.Equal(960.0f, result!.Value.sx, Eps);
        Assert.Equal(540.0f, result!.Value.sy, Eps);
    }

    [Fact]
    public void WorldToScreen_TopRightNdcMapsToTopRightScreen()
    {
        var m = new Mat4(new float[]
        {
            1, 0, 0, 0,
            0, 1, 0, 0,
            0, 0, 1, 0,
            0, 0, 0, 1,
        });
        var result = Projection.WorldToScreen(m, new Vec3(1, 1, 0), 1920, 1080);
        Assert.NotNull(result);
        Assert.Equal(1920.0f, result!.Value.sx, Eps);
        Assert.Equal(0.0f, result!.Value.sy, Eps);
    }
}
