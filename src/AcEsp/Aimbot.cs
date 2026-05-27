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

    /// <summary>
    /// Write the desired aim with a smoothing factor in [0..1]:
    ///   newRot = currentRot + (targetRot - currentRot) * smooth
    /// 1.0 = instant snap, 0.2 ≈ humanlike, 0.1 = lazy. Yaw wraparound
    /// (e.g. -179 → +180) is handled by shortest-arc interpolation.
    /// </summary>
    public static void Apply(AcProcess proc, Player local, AimResult aim, float smooth = 1f)
    {
        var rotAddr = local.Address + (int)Offsets.FPSENT_ROTATION;
        if (smooth >= 0.999f)
        {
            proc.WriteF32(rotAddr + 0, aim.Yaw);
            proc.WriteF32(rotAddr + 4, aim.Pitch);
            return;
        }
        var curYaw   = proc.ReadF32(rotAddr + 0);
        var curPitch = proc.ReadF32(rotAddr + 4);
        var newYaw   = LerpAngle(curYaw,   aim.Yaw,   smooth);
        var newPitch = curPitch + (aim.Pitch - curPitch) * smooth;
        proc.WriteF32(rotAddr + 0, newYaw);
        proc.WriteF32(rotAddr + 4, newPitch);
    }

    /// <summary>Shortest-arc lerp for yaw in degrees (handles -180/+180 wrap).</summary>
    private static float LerpAngle(float from, float to, float t)
    {
        var delta = ((to - from + 540f) % 360f) - 180f;
        return from + delta * t;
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

    /// <summary>Read the damage stat of the local player's currently-selected weapon.</summary>
    public static int ReadCurrentWeaponDamage(AcProcess proc, Player local)
    {
        try
        {
            var gunIdx = proc.ReadI32(local.Address + (int)Offsets.FPSENT_GUNSELECT);
            if (gunIdx < 0 || gunIdx > 8) return 0;
            var wepPtr = proc.ReadPtr32(local.Address + (int)Offsets.FPSENT_WEAPONS + gunIdx * 4);
            if (wepPtr == IntPtr.Zero) return 0;
            var infoPtr = proc.ReadPtr32(wepPtr + (int)Offsets.WEAPON_INFO_PTR);
            if (infoPtr == IntPtr.Zero) return 0;
            var dmgBytes = proc.ReadBytes(infoPtr + (int)Offsets.GUNINFO_DAMAGE, 2);
            return BitConverter.ToInt16(dmgBytes, 0);
        }
        catch { return 0; }
    }

    /// <summary>Subtract damage from target's health field (wallbang-fire).</summary>
    public static void ApplyDamage(AcProcess proc, Player target, int damage)
    {
        if (damage <= 0) return;
        try
        {
            var current = proc.ReadI32(target.Address + (int)Offsets.FPSENT_HEALTH);
            var next = Math.Max(0, current - damage);
            proc.WriteI32(target.Address + (int)Offsets.FPSENT_HEALTH, next);
        }
        catch { /* skip */ }
    }
}
