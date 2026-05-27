using System.Runtime.InteropServices;
using System.Text;

namespace AcEsp;

/// <summary>
/// Auto-discovers AC offsets in the live process by scanning module memory
/// for pointers to structures shaped like fpsent (the player struct).
///
/// Heuristic: a real fpsent has
///   +0x110 health in [0..200]
///   +0x118 team in [0..3]
///   +0x11C state in [0..5]
///   +0x004 position = three finite floats with |x|,|y|,|z| < 10000
/// and `player1` is a module-resident pointer to such a struct.
///
/// We scan every 4-byte-aligned dword in the module, deref each that looks
/// like a userspace pointer, score the deref'd memory as an fpsent, and
/// report all candidates.
/// </summary>
public static class Diagnostics
{
    public sealed record Candidate(
        uint ModuleOffset,
        IntPtr StructAddr,
        int Health,
        int Team,
        int State,
        Vec3 Pos,
        string Name);

    public sealed record DiagnoseResult(
        int ModuleSize,
        IReadOnlyList<Candidate> Candidates);

    [DllImport("psapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetModuleInformation(IntPtr hProcess, IntPtr hModule,
        out ModuleInfo lpmodinfo, uint cb);

    [StructLayout(LayoutKind.Sequential)]
    private struct ModuleInfo
    {
        public IntPtr lpBaseOfDll;
        public uint SizeOfImage;
        public IntPtr EntryPoint;
    }

    [DllImport("psapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumProcessModulesEx(IntPtr hProcess, [Out] IntPtr[] lphModule,
        int cb, out int lpcbNeeded, uint dwFilterFlag);

    public static DiagnoseResult Run(AcProcess proc)
    {
        var size = GetModuleSize(proc);
        var moduleData = proc.ReadBytes(proc.ModuleBase, size);

        var candidates = new List<Candidate>();
        long baseLong = proc.ModuleBase.ToInt64();
        var pointerCache = new HashSet<uint>();

        for (int off = 0; off + 4 <= moduleData.Length; off += 4)
        {
            uint ptr = BitConverter.ToUInt32(moduleData, off);
            if (ptr < 0x00100000 || ptr >= 0x7F000000) continue;
            if (!pointerCache.Add(ptr)) continue;

            byte[] s;
            try { s = proc.ReadBytes((IntPtr)ptr, 0x220); }
            catch { continue; }

            int health = BitConverter.ToInt32(s, (int)Offsets.FPSENT_HEALTH);
            int team   = BitConverter.ToInt32(s, (int)Offsets.FPSENT_TEAM);
            int state  = s[(int)Offsets.FPSENT_STATE];
            if (health < 0 || health > Offsets.HealthMax) continue;
            if (team   < 0 || team   > 3) continue;
            if (state  < 0 || state  > 5) continue;

            float px = BitConverter.ToSingle(s, (int)Offsets.FPSENT_O + 0);
            float py = BitConverter.ToSingle(s, (int)Offsets.FPSENT_O + 4);
            float pz = BitConverter.ToSingle(s, (int)Offsets.FPSENT_O + 8);
            if (!IsFinite(px) || !IsFinite(py) || !IsFinite(pz)) continue;
            if (Math.Abs(px) > 10000 || Math.Abs(py) > 10000 || Math.Abs(pz) > 10000) continue;

            string name = ReadName(s, (int)Offsets.FPSENT_NAME);

            candidates.Add(new Candidate(
                (uint)off,
                (IntPtr)ptr,
                health, team, state,
                new Vec3(px, py, pz),
                name));
        }

        return new DiagnoseResult(size, candidates);
    }

    private static int GetModuleSize(AcProcess proc)
    {
        // Re-enumerate modules to get the handle for ac_client.exe
        var handles = new IntPtr[1024];
        IntPtr procHandle = GetProcessHandle(proc);
        const uint LIST_MODULES_32BIT = 0x01;
        if (!EnumProcessModulesEx(procHandle, handles, handles.Length * IntPtr.Size,
                out var needed, LIST_MODULES_32BIT))
            throw new InvalidOperationException("EnumProcessModulesEx failed");
        var count = needed / IntPtr.Size;
        for (int i = 0; i < count; i++)
        {
            if (handles[i] == proc.ModuleBase)
            {
                if (!GetModuleInformation(procHandle, handles[i], out var mi,
                        (uint)Marshal.SizeOf<ModuleInfo>()))
                    throw new InvalidOperationException("GetModuleInformation failed");
                return (int)mi.SizeOfImage;
            }
        }
        throw new InvalidOperationException("AC module handle not found in re-enum");
    }

    private static IntPtr GetProcessHandle(AcProcess proc)
    {
        // AcProcess stores its handle privately; reflect it out.
        var field = typeof(AcProcess).GetField("_handle",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        return (IntPtr)field!.GetValue(proc)!;
    }

    private static bool IsFinite(float f) => !float.IsNaN(f) && !float.IsInfinity(f);

    private static string ReadName(byte[] s, int off)
    {
        if (off >= s.Length) return "";
        int end = off;
        while (end < s.Length && end - off < 16 && s[end] != 0) end++;
        return Encoding.ASCII.GetString(s, off, end - off);
    }

    public static string FormatReport(DiagnoseResult r)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"AC ESP — offset diagnostic");
        sb.AppendLine($"Module size: 0x{r.ModuleSize:X8} ({r.ModuleSize:N0} bytes)");
        sb.AppendLine($"Candidates (pointers in module data to fpsent-shaped structs): {r.Candidates.Count}");
        sb.AppendLine();
        sb.AppendLine($"{"Module+",-12}{"StructAddr",-14}{"HP",-5}{"Team",-6}{"State",-7}{"Pos",-32}Name");
        sb.AppendLine(new string('-', 100));
        foreach (var c in r.Candidates.OrderBy(c => c.ModuleOffset))
        {
            var pos = $"({c.Pos.X:F1},{c.Pos.Y:F1},{c.Pos.Z:F1})";
            sb.AppendLine(
                $"0x{c.ModuleOffset:X8}  0x{c.StructAddr.ToInt64():X8}    "
                + $"{c.Health,-5}{c.Team,-6}{c.State,-7}{pos,-32}{c.Name}");
        }
        sb.AppendLine();
        sb.AppendLine("If exactly one candidate has a non-empty Name matching your in-game name,");
        sb.AppendLine("that ModuleOffset is your LOCAL_PLAYER value. Update Offsets.cs:LOCAL_PLAYER.");
        return sb.ToString();
    }
}
