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
    public bool RefillArmour  { get; set; } = true;
    public bool GodMode       { get; set; } = false; // off by default — keeps gameplay tense
}

public static class Cheats
{
    private const int FullMag   = 99;
    private const int FullAmmo  = 999;
    private const int FullHP    = 100;
    private const int FullArmor = 100;

    public static void ApplyToLocal(AcProcess proc, Player local, CheatState s)
    {
        if (!local.Alive) return; // don't poke dead/spawning structs

        var addr = local.Address;

        if (s.InfiniteAmmo)
        {
            // Fill all 9 mag and reserve-ammo slots so weapon-switch keeps full.
            for (int i = 0; i < 9; i++)
            {
                proc.WriteI32(addr + (int)Offsets.FPSENT_MAG  + i * 4, FullMag);
                proc.WriteI32(addr + (int)Offsets.FPSENT_AMMO + i * 4, FullAmmo);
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
            proc.WriteF32(addr + (int)Offsets.FPSENT_PITCHVEL, 0f);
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

        if (s.GodMode && local.Health > 0 && local.Health < FullHP)
        {
            proc.WriteI32(addr + (int)Offsets.FPSENT_HEALTH, FullHP);
        }
    }
}
