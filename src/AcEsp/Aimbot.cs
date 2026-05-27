namespace AcEsp;

/// <summary>
/// Aim helper. Picks the nearest alive enemy and writes the yaw/pitch
/// rotation that would point the local player at that enemy.
///
/// CalcAngle math credit: Rake / h4nsbr1x via GuidedHacking, ported from
/// the kotae4/lab-esp-and-aimbot reference. AC convention:
///   yaw   in degrees, 0 = +Y, increases clockwise (right-hand turn)
///   pitch in degrees, positive = look up
/// </summary>
public static class Aimbot
{
    private const float PI = (float)Math.PI;
    private const float Rad2Deg = 180.0f / PI;

    public sealed record AimResult(Player Target, float Yaw, float Pitch, float Distance);

    public static AimResult? FindBestTarget(Snapshot snap)
    {
        var me = snap.Local;
        if (me is null || !me.Alive) return null;

        Player? best = null;
        float bestSq = float.MaxValue;
        foreach (var e in snap.Enemies)
        {
            if (!e.Alive) continue;
            if (e.Team == me.Team) continue;            // skip teammates
            if (IsSentinel(e.Origin)) continue;          // skip unspawned
            var sq = SquaredDist(me.Origin, e.Origin);
            if (sq < bestSq) { bestSq = sq; best = e; }
        }
        if (best is null) return null;
        var (yaw, pitch) = CalcAngle(me.Origin, best.Origin);
        return new AimResult(best, yaw, pitch, (float)Math.Sqrt(bestSq));
    }

    /// <summary>Computes (yaw, pitch) in AC's degrees so the player looks from src toward dst.</summary>
    public static (float yaw, float pitch) CalcAngle(Vec3 src, Vec3 dst)
    {
        var dx = dst.X - src.X;
        var dy = dst.Y - src.Y;
        var dz = dst.Z - src.Z;
        var dist = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
        var yaw   = -(float)Math.Atan2(dx, dy) / PI * 180.0f + 180.0f;
        var pitch = dist > 0.0001f
            ? (float)Math.Asin(dz / dist) * Rad2Deg
            : 0f;
        return (yaw, pitch);
    }

    public static void Apply(AcProcess proc, Player local, AimResult aim)
    {
        var rotAddr = local.Address + (int)Offsets.FPSENT_ROTATION;
        proc.WriteF32(rotAddr + 0, aim.Yaw);   // rotation.x = yaw
        proc.WriteF32(rotAddr + 4, aim.Pitch); // rotation.y = pitch
        // rotation.z (roll) left alone
    }

    private static bool IsSentinel(Vec3 v) =>
        v.X <= -1.0f && v.Y <= -1.0f && v.Z <= -1.0f;

    private static float SquaredDist(Vec3 a, Vec3 b)
    {
        var dx = a.X - b.X;
        var dy = a.Y - b.Y;
        var dz = a.Z - b.Z;
        return dx * dx + dy * dy + dz * dz;
    }
}
