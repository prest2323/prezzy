namespace AcEsp;

public sealed class OffsetSanityException : Exception
{
    public OffsetSanityException(string message) : base(message) { }
}

public sealed record Player(
    IntPtr Address,
    string Name,
    Vec3 Pos,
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

        if (local is not null && !(0 <= local.Health && local.Health <= Offsets.HealthMax))
        {
            throw new OffsetSanityException(
                $"Local player health={local.Health} outside [0..{Offsets.HealthMax}]. " +
                "Offsets likely don't match this binary build.");
        }

        var numPlayers = proc.ReadI32(proc.ResolveModule(Offsets.NUM_PLAYERS));
        if (!(0 <= numPlayers && numPlayers <= Offsets.NumPlayersMax))
        {
            throw new OffsetSanityException(
                $"num_players={numPlayers} outside [0..{Offsets.NumPlayersMax}]. " +
                "Check NUM_PLAYERS / ENTITY_LIST offsets.");
        }

        var entlistPtr = proc.ReadPtr32(proc.ResolveModule(Offsets.ENTITY_LIST));
        var enemies = new List<Player>(numPlayers);
        for (int i = 0; i < numPlayers; i++)
        {
            IntPtr entPtr;
            try { entPtr = proc.ReadPtr32(entlistPtr + i * 4); }
            catch { continue; }
            if (entPtr == IntPtr.Zero) continue;
            if (local is not null && entPtr == local.Address) continue;
            try { enemies.Add(ReadPlayer(proc, entPtr)); }
            catch { /* skip transient read failure */ }
        }

        var view = proc.ReadMat4(proc.ResolveModule(Offsets.VIEW_MATRIX));
        return new Snapshot(local, enemies, view);
    }

    private static Player ReadPlayer(AcProcess proc, IntPtr addr)
    {
        var name = proc.ReadCString(addr + (int)Offsets.FPSENT_NAME, 16);
        var pos = proc.ReadVec3(addr + (int)Offsets.FPSENT_POS);
        var health = proc.ReadI32(addr + (int)Offsets.FPSENT_HEALTH);
        var team = proc.ReadI32(addr + (int)Offsets.FPSENT_TEAM);
        var state = proc.ReadI32(addr + (int)Offsets.FPSENT_STATE);
        return new Player(addr, name, pos, health, team, state);
    }
}
