using System.Drawing;
using System.Windows.Forms;

namespace AcEsp;

internal static class Program
{
    private const int TargetHz = 60;
    private const float PlayerHeadToFeet = 19.5f;

    [STAThread]
    public static int Main()
    {
        try
        {
            ApplicationConfiguration.Initialize();
            Application.EnableVisualStyles();

            using var proc = AcProcess.Attach();
            using var overlay = new OverlayForm();
            overlay.Show();

            var frameMs = 1000 / TargetHz;
            using var timer = new System.Windows.Forms.Timer { Interval = frameMs };

            void Tick(object? _, EventArgs __)
            {
                var hwnd = AcWindow.Find();
                if (hwnd == IntPtr.Zero)
                {
                    Application.Exit();
                    return;
                }
                var bounds = AcWindow.GetClientBounds(hwnd);
                if (bounds is null) return;
                var (x, y, w, h) = bounds.Value;
                if (w <= 0 || h <= 0) return;
                overlay.SetBounds(x, y, w, h);

                Snapshot snap;
                try
                {
                    snap = GameStateReader.ReadSnapshot(proc);
                }
                catch (OffsetSanityException ex)
                {
                    MessageBox.Show(ex.Message,
                        "ac-esp: offsets don't match this binary",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                    Application.Exit();
                    return;
                }
                catch
                {
                    return; // transient
                }

                var boxes = new List<DrawBox>();
                foreach (var enemy in snap.Enemies)
                {
                    var box = BuildBox(snap, enemy, w, h);
                    if (box is not null) boxes.Add(box.Value);
                }
                overlay.SetBoxes(boxes);
            }

            timer.Tick += Tick;
            timer.Start();
            Application.Run(overlay);
            return 0;
        }
        catch (InvalidOperationException ex)
        {
            MessageBox.Show(ex.Message, "ac-esp",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
    }

    private static DrawBox? BuildBox(Snapshot snap, Player enemy, int width, int height)
    {
        if (!enemy.Alive) return null;
        var head = enemy.Pos;
        var feet = new Vec3(head.X, head.Y, head.Z - PlayerHeadToFeet);
        var sh = Projection.WorldToScreen(snap.ViewMatrix, head, width, height);
        var sf = Projection.WorldToScreen(snap.ViewMatrix, feet, width, height);
        if (sh is null || sf is null) return null;
        var (hx, hy) = sh.Value;
        var (fx, fy) = sf.Value;
        var boxH = Math.Abs(fy - hy);
        if (boxH < 4) return null;
        var boxW = boxH * 0.4f;
        var color = TeamColor(snap.Local?.Team ?? -1, enemy.Team);
        return new DrawBox(
            hx - boxW / 2, hy,
            boxW, boxH,
            color,
            $"{enemy.Name} [{enemy.Health}]");
    }

    private static Color TeamColor(int localTeam, int enemyTeam)
    {
        if (enemyTeam == localTeam) return Color.FromArgb(0, 200, 0);
        return Color.FromArgb(255, 60, 60);
    }
}
