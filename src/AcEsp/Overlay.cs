using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace AcEsp;

/// <summary>
/// Per-pixel-alpha layered overlay using UpdateLayeredWindow. No TransparencyKey,
/// no chroma compositing, no flicker. The form itself never renders via WinForms
/// painting — we hand a premultiplied-alpha Bitmap to Windows each frame and it
/// composites with the desktop.
/// </summary>
public sealed class OverlayForm : Form
{
    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X, Y; public POINT(int x, int y) { X = x; Y = y; } }
    [StructLayout(LayoutKind.Sequential)]
    private struct SIZE  { public int W, H; public SIZE(int w, int h) { W = w; H = h; } }
    [StructLayout(LayoutKind.Sequential)]
    private struct BLENDFUNCTION
    {
        public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat;
    }

    private const byte AC_SRC_OVER  = 0x00;
    private const byte AC_SRC_ALPHA = 0x01;
    private const uint ULW_ALPHA    = 0x02;

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UpdateLayeredWindow(
        IntPtr hwnd, IntPtr hdcDst, IntPtr pptDst, ref SIZE psize,
        IntPtr hdcSrc, ref POINT pptSrc, uint crKey,
        ref BLENDFUNCTION pblend, uint dwFlags);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr GetDC(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern IntPtr CreateCompatibleDC(IntPtr hDC);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    private static extern IntPtr SelectObject(IntPtr hdc, IntPtr hgdiobj);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteObject(IntPtr hObject);

    private List<DrawBox> _boxes = new();
    private string _statusLine = "ac-esp starting…";

    public OverlayForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        Width = 800;
        Height = 600;
    }

    protected override CreateParams CreateParams
    {
        get
        {
            const int WS_EX_LAYERED     = 0x80000;
            const int WS_EX_TRANSPARENT = 0x20;
            const int WS_EX_TOPMOST     = 0x8;
            const int WS_EX_TOOLWINDOW  = 0x80;
            const int WS_EX_NOACTIVATE  = 0x08000000;
            var cp = base.CreateParams;
            cp.ExStyle |= WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOPMOST
                          | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
            return cp;
        }
    }

    public void SetBoxes(List<DrawBox> boxes)
    {
        _boxes = boxes;
    }

    public void SetStatus(string line)
    {
        _statusLine = line;
    }

    /// <summary>Render the current frame and push it to the OS via UpdateLayeredWindow.</summary>
    public void Render()
    {
        if (!IsHandleCreated || Width <= 0 || Height <= 0) return;
        using var bmp = new Bitmap(Width, Height, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;

            // Status pill
            using (var bg = new SolidBrush(Color.FromArgb(180, 0, 0, 0)))
            using (var fg = new SolidBrush(Color.White))
            using (var statusFont = new Font(FontFamily.GenericMonospace, 10f, FontStyle.Bold))
            {
                var size = g.MeasureString(_statusLine, statusFont);
                g.FillRectangle(bg, 8, 8, size.Width + 12, size.Height + 6);
                g.DrawString(_statusLine, statusFont, fg, 14, 11);
            }

            // Boxes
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

        IntPtr screenDc = GetDC(IntPtr.Zero);
        IntPtr memDc = CreateCompatibleDC(screenDc);
        IntPtr hBmp = bmp.GetHbitmap(Color.FromArgb(0));
        IntPtr oldBmp = SelectObject(memDc, hBmp);
        try
        {
            var size = new SIZE(Width, Height);
            var srcPt = new POINT(0, 0);
            var blend = new BLENDFUNCTION
            {
                BlendOp = AC_SRC_OVER,
                BlendFlags = 0,
                SourceConstantAlpha = 255,
                AlphaFormat = AC_SRC_ALPHA,
            };
            UpdateLayeredWindow(Handle, screenDc, IntPtr.Zero, ref size,
                                 memDc, ref srcPt, 0, ref blend, ULW_ALPHA);
        }
        finally
        {
            SelectObject(memDc, oldBmp);
            DeleteObject(hBmp);
            DeleteDC(memDc);
            ReleaseDC(IntPtr.Zero, screenDc);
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
