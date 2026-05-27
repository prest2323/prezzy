namespace AcEsp;

public sealed class OffsetSanityException : Exception
{
    public OffsetSanityException(string message) : base(message) { }
}

public sealed record Player(
    IntPtr Address,
    string Name,
    Vec3 Origin,
    Vec3 Head,
    float Radius,
    float EyeHeight,
    float AboveEye,
    int Health,
    int Team,
    int State)
{
    public bool Alive => State == Offsets.CS_ALIVE;
}

public sealed record Snapshot(Player? Local, IReadOnlyList<Player> Enemies, Mat4 ViewMatrix);

public static class GameStateReader
{
    public static Snapshot ReadSnapshot(AcProcess proc)
    {
        var localPtr = proc.ReadPtr32(proc.ResolveModule(Offsets.LOCAL_PLAYER));
        Player? local = localPtr == IntPtr.Zero ? null : ReadPlayer(proc, localPtr);

        // No health sanity check during runtime: AC stores negative values on
        // death (health = -lastDamage), so a strict bound would crash the ESP
        // every time the player dies. Offset correctness is now validated by
        // the bots-count check and reflected in the status pill.

        // Read bots Vector struct: { data*, capacity, count }
        var vecAddr = proc.ResolveModule(Offsets.BOTS_VECTOR);
        var botsData = proc.ReadPtr32(vecAddr + (int)Offsets.VEC_DATA);
        var botsCount = proc.ReadI32(vecAddr + (int)Offsets.VEC_COUNT);
        if (botsCount < 0 || botsCount > 256)
        {
            // Truly absurd value → offsets are wrong (not a transient runtime glitch).
            throw new OffsetSanityException(
                $"bots.count={botsCount} is absurd. Check BOTS_VECTOR offset.");
        }
        if (botsCount > Offsets.NumPlayersMax)
        {
            // Plausible but above our reasonable cap — clamp, don't throw.
            botsCount = Offsets.NumPlayersMax;
        }

        var enemies = new List<Player>(botsCount);
        for (int i = 0; i < botsCount; i++)
        {
            IntPtr entPtr;
            try { entPtr = proc.ReadPtr32(botsData + i * 4); }
            catch { continue; }
            if (entPtr == IntPtr.Zero) continue;
            if (local is not null && entPtr == local.Address) continue;
            try { enemies.Add(ReadPlayer(proc, entPtr)); }
            catch { /* skip transient */ }
        }

        var view = proc.ReadMat4(proc.ResolveModule(Offsets.VIEW_MATRIX));
        return new Snapshot(local, enemies, view);
    }

    private static Player ReadPlayer(AcProcess proc, IntPtr addr)
    {
        var name = proc.ReadCString(addr + (int)Offsets.FPSENT_NAME, 16);
        var o = proc.ReadVec3(addr + (int)Offsets.FPSENT_O);
        var head = proc.ReadVec3(addr + (int)Offsets.FPSENT_HEAD);
        var radius = proc.ReadF32(addr + (int)Offsets.FPSENT_RADIUS);
        var eyeheight = proc.ReadF32(addr + (int)Offsets.FPSENT_EYEHEIGHT);
        var aboveeye = proc.ReadF32(addr + (int)Offsets.FPSENT_ABOVEEYE);
        var health = proc.ReadI32(addr + (int)Offsets.FPSENT_HEALTH);
        var team = proc.ReadI32(addr + (int)Offsets.FPSENT_TEAM);
        // state is a single byte (uchar)
        var stateBytes = proc.ReadBytes(addr + (int)Offsets.FPSENT_STATE, 1);
        var state = stateBytes[0];
        return new Player(addr, name, o, head, radius, eyeheight, aboveeye, health, team, state);
    }
}
