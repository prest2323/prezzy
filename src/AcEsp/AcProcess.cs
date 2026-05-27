using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace AcEsp;

/// <summary>
/// Opens AssaultCube and exposes typed memory reads.
/// This is the only file that talks to OS process handles.
/// </summary>
public sealed class AcProcess : IDisposable
{
    private const uint PROCESS_VM_READ          = 0x0010;
    private const uint PROCESS_VM_WRITE         = 0x0020;
    private const uint PROCESS_VM_OPERATION     = 0x0008;
    private const uint PROCESS_QUERY_INFORMATION = 0x0400;
    private const uint LIST_MODULES_32BIT       = 0x01;

    private readonly IntPtr _handle;
    public IntPtr ModuleBase { get; }
    public int Pid { get; }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, int dwProcessId);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr hObject);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ReadProcessMemory(IntPtr hProcess, IntPtr lpBaseAddress,
        byte[] lpBuffer, int dwSize, out int lpNumberOfBytesRead);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WriteProcessMemory(IntPtr hProcess, IntPtr lpBaseAddress,
        byte[] lpBuffer, int nSize, out int lpNumberOfBytesWritten);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool VirtualProtectEx(IntPtr hProcess, IntPtr lpAddress,
        UIntPtr dwSize, uint flNewProtect, out uint lpflOldProtect);

    private const uint PAGE_EXECUTE_READWRITE = 0x40;

    [DllImport("psapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumProcessModulesEx(IntPtr hProcess, [Out] IntPtr[] lphModule,
        int cb, out int lpcbNeeded, uint dwFilterFlag);

    [DllImport("psapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern int GetModuleBaseNameW(IntPtr hProcess, IntPtr hModule,
        StringBuilder lpBaseName, int nSize);

    private AcProcess(IntPtr handle, IntPtr moduleBase, int pid)
    {
        _handle = handle;
        ModuleBase = moduleBase;
        Pid = pid;
    }

    public static AcProcess Attach()
    {
        var processes = Process.GetProcessesByName("ac_client");
        if (processes.Length == 0)
            throw new InvalidOperationException(
                "AssaultCube is not running. Launch ac_client.exe first.");
        var proc = processes[0];

        var handle = OpenProcess(
            PROCESS_VM_READ | PROCESS_VM_WRITE | PROCESS_VM_OPERATION
            | PROCESS_QUERY_INFORMATION,
            false, proc.Id);
        if (handle == IntPtr.Zero)
        {
            var err = Marshal.GetLastWin32Error();
            throw new InvalidOperationException(
                $"OpenProcess failed (Win32 error {err}). " +
                "Run this terminal as Administrator.");
        }

        var moduleBase = FindModuleBase(handle, Offsets.ModuleName);
        if (moduleBase == IntPtr.Zero)
        {
            CloseHandle(handle);
            throw new InvalidOperationException(
                $"Could not find module {Offsets.ModuleName} in process {proc.Id}.");
        }

        return new AcProcess(handle, moduleBase, proc.Id);
    }

    private static IntPtr FindModuleBase(IntPtr handle, string moduleName)
    {
        var buf = new IntPtr[1024];
        if (!EnumProcessModulesEx(handle, buf, buf.Length * IntPtr.Size, out var needed,
                LIST_MODULES_32BIT))
            return IntPtr.Zero;

        var count = needed / IntPtr.Size;
        var sb = new StringBuilder(260);
        for (int i = 0; i < count; i++)
        {
            sb.Clear();
            if (GetModuleBaseNameW(handle, buf[i], sb, sb.Capacity) > 0
                && string.Equals(sb.ToString(), moduleName, StringComparison.OrdinalIgnoreCase))
            {
                return buf[i];
            }
        }
        return IntPtr.Zero;
    }

    public bool TryReadBytes(IntPtr addr, byte[] buffer)
    {
        return ReadProcessMemory(_handle, addr, buffer, buffer.Length, out var read)
               && read == buffer.Length;
    }

    public byte[] ReadBytes(IntPtr addr, int n)
    {
        var buf = new byte[n];
        if (!TryReadBytes(addr, buf))
            throw new InvalidOperationException(
                $"ReadProcessMemory failed at 0x{addr.ToInt64():X} (size {n})");
        return buf;
    }

    public int ReadI32(IntPtr addr) => BitConverter.ToInt32(ReadBytes(addr, 4), 0);
    public uint ReadU32(IntPtr addr) => BitConverter.ToUInt32(ReadBytes(addr, 4), 0);
    public float ReadF32(IntPtr addr) => BitConverter.ToSingle(ReadBytes(addr, 4), 0);

    /// <summary>Reads a 32-bit pointer (AC is 32-bit) and returns it as IntPtr.</summary>
    public IntPtr ReadPtr32(IntPtr addr) => (IntPtr)(uint)ReadU32(addr);

    public Vec3 ReadVec3(IntPtr addr)
    {
        var b = ReadBytes(addr, 12);
        return new Vec3(
            BitConverter.ToSingle(b, 0),
            BitConverter.ToSingle(b, 4),
            BitConverter.ToSingle(b, 8));
    }

    public Mat4 ReadMat4(IntPtr addr)
    {
        var b = ReadBytes(addr, 64);
        var m = new float[16];
        for (int i = 0; i < 16; i++)
            m[i] = BitConverter.ToSingle(b, i * 4);
        return new Mat4(m);
    }

    public string ReadCString(IntPtr addr, int maxLen)
    {
        var buf = new byte[maxLen];
        if (!TryReadBytes(addr, buf)) return "";
        var nul = Array.IndexOf<byte>(buf, 0);
        var len = nul >= 0 ? nul : buf.Length;
        return Encoding.ASCII.GetString(buf, 0, len);
    }

    public bool WriteBytes(IntPtr addr, byte[] buffer)
    {
        return WriteProcessMemory(_handle, addr, buffer, buffer.Length, out var written)
               && written == buffer.Length;
    }

    public bool WriteF32(IntPtr addr, float value) =>
        WriteBytes(addr, BitConverter.GetBytes(value));

    public bool WriteI32(IntPtr addr, int value) =>
        WriteBytes(addr, BitConverter.GetBytes(value));

    public bool WriteI16(IntPtr addr, short value) =>
        WriteBytes(addr, BitConverter.GetBytes(value));

    /// <summary>
    /// WriteBytes that first flips the target page(s) to PAGE_EXECUTE_READWRITE,
    /// performs the write, then restores the previous protection. Required for
    /// writes into .rdata regions (e.g. AC's static guninfo table).
    /// </summary>
    public bool WriteBytesRw(IntPtr addr, byte[] buffer)
    {
        if (!VirtualProtectEx(_handle, addr, (UIntPtr)buffer.Length,
                PAGE_EXECUTE_READWRITE, out var oldProtect))
            return false;
        bool ok = WriteProcessMemory(_handle, addr, buffer, buffer.Length, out var written)
                  && written == buffer.Length;
        VirtualProtectEx(_handle, addr, (UIntPtr)buffer.Length, oldProtect, out _);
        return ok;
    }

    public bool WriteI16Rw(IntPtr addr, short value) =>
        WriteBytesRw(addr, BitConverter.GetBytes(value));

    public IntPtr ResolveModule(uint offset) => ModuleBase + (int)offset;

    public void Dispose()
    {
        if (_handle != IntPtr.Zero) CloseHandle(_handle);
    }
}
