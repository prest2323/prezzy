using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace AcEsp;

/// <summary>
/// Transparent topmost click-through overlay window.
/// Uses TransparencyKey for chroma transparency + WS_EX_TRANSPARENT for click-through.
/// </summary>
public sealed class OverlayForm : Form
{
    private static readonly Color ChromaKey = Color.Magenta;

    public OverlayForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        BackColor = ChromaKey;
        TransparencyKey = ChromaKey;
        DoubleBuffered = true;
        SetStyle(
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint,
            true);
        UpdateStyles();
        Width = 800;
        Height = 600;
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        // Filled in OnPaint; suppressing here removes the chroma-flash between
        // background clear and our draws.
        e.Graphics.Clear(ChromaKey);
    }

    protected override CreateParams CreateParams
    {
        get
        {
            const int WS_EX_TRANSPARENT = 0x20;
            const int WS_EX_TOOLWINDOW = 0x80;
            const int WS_EX_LAYERED = 0x80000;
            const int WS_EX_TOPMOST = 0x8;
            const int WS_EX_NOACTIVATE = 0x08000000;
            var cp = base.CreateParams;
            cp.ExStyle |= WS_EX_TRANSPARENT | WS_EX_LAYERED | WS_EX_TOPMOST
                          | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
            return cp;
        }
    }

    private List<DrawBox> _boxes = new();

    public void SetBoxes(List<DrawBox> boxes)
    {
        _boxes = boxes;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        foreach (var box in _boxes)
        {
            using var pen = new Pen(box.Color, 2f);
            g.DrawRectangle(pen, box.X, box.Y, box.W, box.H);
            if (!string.IsNullOrEmpty(box.Label))
            {
                using var brush = new SolidBrush(box.Color);
                g.DrawString(box.Label, Font, brush, box.X, Math.Max(0, box.Y - 14));
            }
        }
    }
}

public readonly record struct DrawBox(float X, float Y, float W, float H, Color Color, string Label);

public static class AcWindow
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr FindWindow(string? lpClassName, string? lpWindowName);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int GetWindowTextW(IntPtr hWnd, System.Text.StringBuilder lpString, int nMaxCount);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetClientRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ClientToScreen(IntPtr hWnd, ref POINT lpPoint);

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X, Y; }

    public static IntPtr Find()
    {
        var hwnd = FindWindow(null, "AssaultCube");
        if (hwnd != IntPtr.Zero) return hwnd;

        IntPtr found = IntPtr.Zero;
        EnumWindows((h, _) =>
        {
            var sb = new System.Text.StringBuilder(256);
            GetWindowTextW(h, sb, sb.Capacity);
            if (sb.ToString().StartsWith("AssaultCube", StringComparison.OrdinalIgnoreCase))
            {
                found = h;
                return false;
            }
            return true;
        }, IntPtr.Zero);
        return found;
    }

    public static (int x, int y, int w, int h)? GetClientBounds(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return null;
        if (!GetClientRect(hwnd, out var r)) return null;
        var p = new POINT();
        if (!ClientToScreen(hwnd, ref p)) return null;
        return (p.X, p.Y, r.Right - r.Left, r.Bottom - r.Top);
    }
}
