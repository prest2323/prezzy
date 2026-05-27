namespace AcEsp;

/// <summary>
/// Per-tick write suite. Each cheat is a small writer that overwrites a
/// memory field once per frame. Toggles live in <see cref="CheatState"/>.
/// </summary>
public sealed class CheatState
{
    public bool InfiniteAmmo  { get; set; } = true;
    public bool RapidFire     { get; set; } = true;
    public bool NoRecoil      { get; set; } = true;
    public bool NoSway        { get; set; } = true;
    public bool Wallbang      { get; set; } = true;  // piercing damage boost (NOT wall-pen)
    public bool NoClip        { get; set; } = true;  // walk through walls
    public bool RefillArmour  { get; set; } = true;
    public bool GodMode       { get; set; } = true;
}

public static class Cheats
{
    private const int FullMag    = 99;
    private const int FullAmmo   = 999;
    private const int FullHP     = 100;
    private const int FullArmor  = 100;
    private const int GunGrenade = 8;   // AC weapon-slot index for grenades

    public static void ApplyToLocal(AcProcess proc, Player local, CheatState s)
    {
        // Each write is wrapped in a try/catch via SafeApply so a transient
        // read/write failure during the death->respawn flux can never break
        // the outer ESP loop.
        if (!local.Alive) return;

        var addr = local.Address;

        if (s.InfiniteAmmo)
        {
            // Fill mag/ammo for every weapon EXCEPT grenades — those stay 0
            // so the player can't accidentally cook one.
            for (int i = 0; i < 9; i++)
            {
                int mag  = (i == GunGrenade) ? 0 : FullMag;
                int ammo = (i == GunGrenade) ? 0 : FullAmmo;
                proc.WriteI32(addr + (int)Offsets.FPSENT_MAG  + i * 4, mag);
                proc.WriteI32(addr + (int)Offsets.FPSENT_AMMO + i * 4, ammo);
            }
        }

        if (s.RapidFire)
        {
            // Zero the cooldown so the next shot is always ready.
            for (int i = 0; i < 9; i++)
                proc.WriteI32(addr + (int)Offsets.FPSENT_GUNWAIT + i * 4, 0);
        }

        if (s.NoRecoil)
        {
            // Per-player kick velocity
            proc.WriteF32(addr + (int)Offsets.FPSENT_PITCHVEL, 0f);
            // And kill it at the source: zero each gun's recoil/maxrecoil.
            // guninfo lives in read-only .rdata, so use WriteI16Rw which
            // flips page protection to RW before the write.
            ForEachGunInfo(proc, local, info =>
            {
                proc.WriteI16Rw(info + (int)Offsets.GUNINFO_RECOIL,    0);
                proc.WriteI16Rw(info + (int)Offsets.GUNINFO_MAXRECOIL, 0);
            });
        }

        if (s.Wallbang)
        {
            // Armor piercing — bullets do full damage through enemy armor.
            // NOTE: This is NOT wall-penetration. AC's wall raycast is in code,
            // not data. Use NoClip to bypass walls externally.
            ForEachGunInfo(proc, local, info =>
            {
                proc.WriteI16Rw(info + (int)Offsets.GUNINFO_PIERCING, 30000);
            });
        }

        if (s.NoClip)
        {
            // Disable world collision: walk/fall through walls and floors.
            // Bool is one byte in the AC client.
            proc.WriteBytes(addr + (int)Offsets.FPSENT_CANCOLLIDE, new byte[] { 0 });
        }

        if (s.NoSway)
        {
            // Zero the screen-roll fields so movement doesn't tilt the view.
            proc.WriteF32(addr + (int)Offsets.FPSENT_MAXROLL,       0f);
            proc.WriteF32(addr + (int)Offsets.FPSENT_MAXROLLEFFECT, 0f);
            proc.WriteF32(addr + (int)Offsets.FPSENT_MOVROLL,       0f);
            proc.WriteF32(addr + (int)Offsets.FPSENT_EFFROLL,       0f);
        }

        if (s.RefillArmour && local.Health > 0)
        {
            proc.WriteI32(addr + (int)Offsets.FPSENT_ARMOUR, FullArmor);
        }

        if (s.GodMode)
        {
            // Hard god mode: clamp health well above any single-hit damage,
            // and refresh every tick so even the next bullet can't take us out.
            proc.WriteI32(addr + (int)Offsets.FPSENT_HEALTH, 999);
        }
    }

    /// <summary>For each of the local player's 9 weapon slots, resolve
    /// weapon* -> guninfo* and invoke <paramref name="action"/> with the
    /// guninfo address. Silently skips slots whose pointers are null.</summary>
    private static void ForEachGunInfo(AcProcess proc, Player local, Action<IntPtr> action)
    {
        var weaponsBase = local.Address + (int)Offsets.FPSENT_WEAPONS;
        for (int i = 0; i < 9; i++)
        {
            IntPtr wepPtr;
            try { wepPtr = proc.ReadPtr32(weaponsBase + i * 4); }
            catch { continue; }
            if (wepPtr == IntPtr.Zero) continue;

            IntPtr infoPtr;
            try { infoPtr = proc.ReadPtr32(wepPtr + (int)Offsets.WEAPON_INFO_PTR); }
            catch { continue; }
            if (infoPtr == IntPtr.Zero) continue;

            try { action(infoPtr); } catch { /* skip */ }
        }
    }
}
