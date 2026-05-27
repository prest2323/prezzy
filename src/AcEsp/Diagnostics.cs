using System.Runtime.InteropServices;
using System.Text;

namespace AcEsp;

/// <summary>
/// Auto-discovers AC offsets in the live process by scanning module memory
/// for pointers to structures shaped like fpsent (the player struct).
/// Also dumps the local player struct's bytes when offsets don't validate,
/// so we can visually identify field locations.
/// </summary>
public static class Diagnostics
{
    private const int StructDumpSize = 0x500;  // playerent is 0x408; pad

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
        IntPtr LocalPtrCandidate,
        byte[]? LocalDump,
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

        // Dump the local player struct as currently configured, even if sanity failed.
        IntPtr localPtr = IntPtr.Zero;
        byte[]? localDump = null;
        try
        {
            localPtr = proc.ReadPtr32(proc.ResolveModule(Offsets.LOCAL_PLAYER));
            if (localPtr != IntPtr.Zero)
                localDump = proc.ReadBytes(localPtr, StructDumpSize);
        }
        catch { }

        // Scan whole module for pointers to fpsent-shaped structs.
        var moduleData = proc.ReadBytes(proc.ModuleBase, size);
        var candidates = new List<Candidate>();
        var pointerCache = new HashSet<uint>();

        for (int off = 0; off + 4 <= moduleData.Length; off += 4)
        {
            uint ptr = BitConverter.ToUInt32(moduleData, off);
            if (ptr < 0x00100000 || ptr >= 0x7F000000) continue;
            if (!pointerCache.Add(ptr)) continue;

            byte[] s;
            try { s = proc.ReadBytes((IntPtr)ptr, StructDumpSize); }
            catch { continue; }

            int health = SafeI32(s, (int)Offsets.FPSENT_HEALTH);
            int team   = SafeI32(s, (int)Offsets.FPSENT_TEAM);
            int state  = SafeByte(s, (int)Offsets.FPSENT_STATE);
            if (health < 0 || health > Offsets.HealthMax) continue;
            if (team   < 0 || team   > 3) continue;
            if (state  < 0 || state  > 5) continue;

            float px = SafeF32(s, (int)Offsets.FPSENT_O + 0);
            float py = SafeF32(s, (int)Offsets.FPSENT_O + 4);
            float pz = SafeF32(s, (int)Offsets.FPSENT_O + 8);
            if (!IsFinite(px) || !IsFinite(py) || !IsFinite(pz)) continue;
            if (Math.Abs(px) > 10000 || Math.Abs(py) > 10000 || Math.Abs(pz) > 10000) continue;

            string name = ReadName(s, (int)Offsets.FPSENT_NAME);
            candidates.Add(new Candidate((uint)off, (IntPtr)ptr,
                health, team, state, new Vec3(px, py, pz), name));
        }

        return new DiagnoseResult(size, localPtr, localDump, candidates);
    }

    private static int GetModuleSize(AcProcess proc)
    {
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
        var field = typeof(AcProcess).GetField("_handle",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        return (IntPtr)field!.GetValue(proc)!;
    }

    private static bool IsFinite(float f) => !float.IsNaN(f) && !float.IsInfinity(f);

    private static int SafeI32(byte[] s, int off)
    {
        if (off < 0 || off + 4 > s.Length) return int.MinValue;
        return BitConverter.ToInt32(s, off);
    }
    private static float SafeF32(byte[] s, int off)
    {
        if (off < 0 || off + 4 > s.Length) return float.NaN;
        return BitConverter.ToSingle(s, off);
    }
    private static int SafeByte(byte[] s, int off)
    {
        if (off < 0 || off >= s.Length) return -1;
        return s[off];
    }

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
        sb.AppendLine("AC ESP — offset diagnostic");
        sb.AppendLine($"Module size: 0x{r.ModuleSize:X8} ({r.ModuleSize:N0} bytes)");
        sb.AppendLine($"LOCAL_PLAYER pointer (per current offsets): 0x{r.LocalPtrCandidate.ToInt64():X8}");
        sb.AppendLine();

        if (r.LocalDump is not null)
        {
            sb.AppendLine("=== Local player struct dump (first 0x500 bytes) ===");
            sb.AppendLine("Looking for plausible int fields with value in [0..200] (likely health):");
            sb.AppendLine();
            sb.AppendLine($"{"Offset",-10}{"int32",-14}{"hex",-12}{"float",-14}as bytes (4)");
            sb.AppendLine(new string('-', 80));
            for (int off = 0; off + 4 <= r.LocalDump.Length; off += 4)
            {
                int i32 = BitConverter.ToInt32(r.LocalDump, off);
                float f32 = BitConverter.ToSingle(r.LocalDump, off);
                // Highlight likely health candidates
                bool likelyHealth = (i32 > 0 && i32 <= 200);
                bool likelyTeam   = (i32 >= 0 && i32 <= 3);
                bool likelyState  = (i32 >= 0 && i32 <= 5);
                var marker = "";
                if (likelyHealth) marker = " <- maybe HEALTH";
                else if (likelyTeam) marker = " (could be team/state)";
                else if (likelyState) marker = " (could be state)";

                // Show every 4th row and any "interesting" row
                if (likelyHealth || off % 0x20 == 0)
                {
                    sb.AppendLine(
                        $"+0x{off:X4}    " +
                        $"{i32,-14}" +
                        $"0x{i32:X8}  " +
                        $"{(IsFinite(f32) ? f32.ToString("G6") : "NaN"),-14}" +
                        $"{r.LocalDump[off]:X2} {r.LocalDump[off + 1]:X2} {r.LocalDump[off + 2]:X2} {r.LocalDump[off + 3]:X2}" +
                        marker);
                }
            }
            sb.AppendLine();
        }

        sb.AppendLine($"=== Module scan: candidates (count={r.Candidates.Count}) ===");
        if (r.Candidates.Count > 0)
        {
            sb.AppendLine($"{"Module+",-12}{"StructAddr",-14}{"HP",-5}{"Team",-6}{"State",-7}{"Pos",-32}Name");
            sb.AppendLine(new string('-', 100));
            foreach (var c in r.Candidates.OrderBy(c => c.ModuleOffset))
            {
                var pos = $"({c.Pos.X:F1},{c.Pos.Y:F1},{c.Pos.Z:F1})";
                sb.AppendLine(
                    $"0x{c.ModuleOffset:X8}  0x{c.StructAddr.ToInt64():X8}    " +
                    $"{c.Health,-5}{c.Team,-6}{c.State,-7}{pos,-32}{c.Name}");
            }
        }
        else
        {
            sb.AppendLine("(none — the within-fpsent offsets may be wrong)");
        }
        return sb.ToString();
    }
}
