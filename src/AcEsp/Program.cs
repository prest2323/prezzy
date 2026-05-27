using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace AcEsp;

internal static class Program
{
    private const int   TargetHz   = 144;
    private const float AimSmooth  = 1.0f;  // snappy: instant snap to target

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AllocConsole();

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    private const int VK_AIM     = 0x46;  // 'F' key — aimbot hold
    private const int VK_LBUTTON = 0x01;  // left mouse - fires wallbang damage write
    private const int VK_F8      = 0x77;  // god mode toggle
    private const int VK_F9      = 0x78;  // master cheats toggle

    [STAThread]
    public static int Main(string[] args)
    {
        AllocConsole();
        Console.WriteLine("=== ac-esp diagnostic console ===");
        Console.WriteLine("If the overlay flickers but you see live data below, AC reading is OK.");
        Console.WriteLine();

        try
        {
            ApplicationConfiguration.Initialize();
            Application.EnableVisualStyles();

            using var proc = AcProcess.Attach();
            Console.WriteLine($"Attached PID {proc.Pid}  module base 0x{proc.ModuleBase.ToInt64():X8}");

            if (args.Length > 0 && args[0].Equals("--diagnose", StringComparison.OrdinalIgnoreCase))
            {
                return RunDiagnose(proc);
            }

            using var overlay = new OverlayForm();
            overlay.Show();

            var frameMs = Math.Max(1, 1000 / TargetHz);
            using var timer = new System.Windows.Forms.Timer { Interval = frameMs };

            (int x, int y, int w, int h) lastBounds = (0, 0, 0, 0);
            int logTick = 0;
            var cheats = new CheatState();
            bool f9Latched = false;
            bool f8Latched = false;
            bool lmbLatched = false;
            Console.WriteLine("hotkeys: F=aimbot (hold)  F+LMB=wallbang fire  F9=master toggle  F8=god mode toggle");

            void Tick(object? _, EventArgs __)
            {
                var hwnd = AcWindow.Find();
                if (hwnd == IntPtr.Zero) { Application.Exit(); return; }
                var bounds = AcWindow.GetClientBounds(hwnd);
                if (bounds is null) return;
                var (x, y, w, h) = bounds.Value;
                if (w <= 0 || h <= 0) return;
                if ((x, y, w, h) != lastBounds)
                {
                    overlay.SetBounds(x, y, w, h);
                    lastBounds = (x, y, w, h);
                }

                Snapshot snap;
                try
                {
                    snap = GameStateReader.ReadSnapshot(proc);
                }
                catch (OffsetSanityException ex)
                {
                    timer.Stop();
                    var diagPath = SaveDiagnostic(proc, ex.Message);
                    MessageBox.Show(
                        ex.Message + "\n\nDiagnostic dump written to:\n" + diagPath,
                        "ac-esp: offset mismatch",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                    Application.Exit();
                    return;
                }
                catch { return; /* transient */ }

                var boxes = new List<DrawBox>();
                int projected = 0;
                foreach (var enemy in snap.Enemies)
                {
                    var box = BuildBox(snap, enemy, w, h);
                    if (box is not null) { boxes.Add(box.Value); projected++; }
                }
                overlay.SetBoxes(boxes);

                // Hotkey latches (toggle on key down → up cycle, not while held).
                bool f9Now = (GetAsyncKeyState(VK_F9) & 0x8000) != 0;
                bool f8Now = (GetAsyncKeyState(VK_F8) & 0x8000) != 0;
                if (f9Now && !f9Latched)
                {
                    bool any = cheats.InfiniteAmmo || cheats.RapidFire ||
                               cheats.NoRecoil || cheats.NoSway ||
                               cheats.Wallbang || cheats.NoClip ||
                               cheats.RefillArmour;
                    bool target = !any;
                    cheats.InfiniteAmmo = target;
                    cheats.RapidFire    = target;
                    cheats.NoRecoil     = target;
                    cheats.NoSway       = target;
                    cheats.Wallbang     = target;
                    cheats.NoClip       = target;
                    cheats.RefillArmour = target;
                    Console.WriteLine($"[F9] cheats {(target ? "ON" : "OFF")}");
                }
                f9Latched = f9Now;
                if (f8Now && !f8Latched)
                {
                    cheats.GodMode = !cheats.GodMode;
                    Console.WriteLine($"[F8] god mode {(cheats.GodMode ? "ON" : "OFF")}");
                }
                f8Latched = f8Now;

                // Apply per-tick cheats to local player. Swallow transient
                // exceptions so the ESP loop survives the death->respawn flux.
                if (snap.Local is not null)
                {
                    try { Cheats.ApplyToLocal(proc, snap.Local, cheats); }
                    catch { /* skip this tick's writes */ }
                }

                // Aimbot + wallbang-fire:
                //   hold F  → aim snaps to nearest enemy through walls
                //   click LMB while holding F → directly damage that enemy
                //                               (= shoot-through-walls effect)
                bool aiming  = (GetAsyncKeyState(VK_AIM)     & 0x8000) != 0;
                bool lmbDown = (GetAsyncKeyState(VK_LBUTTON) & 0x8000) != 0;
                bool lmbEdge = lmbDown && !lmbLatched;
                lmbLatched = lmbDown;

                string aimText = "off";
                if (aiming && snap.Local is not null && snap.Local.Alive)
                {
                    try
                    {
                        var aim = Aimbot.FindBestTarget(snap);
                        if (aim is not null)
                        {
                            Aimbot.Apply(proc, snap.Local, aim, AimSmooth);
                            aimText = $"-> {aim.Target.Name} d={aim.Distance:F1}";
                            if (lmbEdge)
                            {
                                int dmg = Aimbot.ReadCurrentWeaponDamage(proc, snap.Local);
                                if (dmg > 0)
                                {
                                    Aimbot.ApplyDamage(proc, aim.Target, dmg);
                                    aimText += $" -{dmg}";
                                }
                            }
                        }
                        else { aimText = "no target"; }
                    }
                    catch { aimText = "skip"; }
                }

                var localName = snap.Local?.Name ?? "?";
                var localHP = snap.Local?.Health ?? 0;
                var localState = snap.Local?.State ?? -1;
                string cheatsLine =
                    (cheats.InfiniteAmmo ? "ammo " : "") +
                    (cheats.RapidFire    ? "rapid " : "") +
                    (cheats.NoRecoil     ? "norec " : "") +
                    (cheats.NoSway       ? "nosway " : "") +
                    (cheats.Wallbang     ? "pierce " : "") +
                    (cheats.NoClip       ? "noclip " : "") +
                    (cheats.RefillArmour ? "armor " : "") +
                    (cheats.GodMode      ? "GOD" : "");
                if (string.IsNullOrWhiteSpace(cheatsLine)) cheatsLine = "off";
                var statusText = $"you={localName}[{localHP}]  " +
                                 $"enemies={snap.Enemies.Count} drawn={projected}  " +
                                 $"aim[F]={aimText}  cheats[F9/F8]={cheatsLine}";
                overlay.SetStatus("ac-esp  " + statusText);
                overlay.Render();

                // Print to console every ~20 frames (~3Hz) so it's readable.
                logTick = (logTick + 1) % 20;
                if (logTick == 0)
                {
                    Console.WriteLine(statusText);
                    foreach (var enemy in snap.Enemies.Take(5))
                    {
                        Console.WriteLine(
                            $"  enemy: {enemy.Name,-16} hp={enemy.Health,3} team={enemy.Team} " +
                            $"state={enemy.State} feet=({enemy.Origin.X,7:F1},{enemy.Origin.Y,7:F1},{enemy.Origin.Z,7:F1})");
                    }
                }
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

    private static int RunDiagnose(AcProcess proc)
    {
        var result = Diagnostics.Run(proc);
        var report = Diagnostics.FormatReport(result);
        var path = Path.Combine(Path.GetTempPath(), "ac_esp_diagnose.txt");
        File.WriteAllText(path, report);
        MessageBox.Show($"Diagnostic dump written to:\n{path}\n\n" +
                        $"Module size: 0x{result.ModuleSize:X8}\n" +
                        $"Candidate fpsent pointers found: {result.Candidates.Count}",
                        "ac-esp diagnose", MessageBoxButtons.OK, MessageBoxIcon.Information);
        return 0;
    }

    private static string SaveDiagnostic(AcProcess proc, string causeMsg)
    {
        var path = Path.Combine(Path.GetTempPath(), "ac_esp_diagnose.txt");
        try
        {
            var result = Diagnostics.Run(proc);
            var report = "Triggered by: " + causeMsg + "\n\n" + Diagnostics.FormatReport(result);
            File.WriteAllText(path, report);
        }
        catch (Exception e)
        {
            File.WriteAllText(path, "Diagnostic failed: " + e + "\nOriginal cause: " + causeMsg);
        }
        return path;
    }

    // Aspect ratio of the rendered ESP box (width = height * this). Constant so
    // the box never skews when the camera rotates; it just scales with distance.
    private const float BoxAspect = 0.4f;

    private static DrawBox? BuildBox(Snapshot snap, Player enemy, int width, int height)
    {
        if (!enemy.Alive) return null;
        // In AC, `o` is the EYE position. We project ONLY the top of the head
        // and the feet, then derive a fixed-aspect rectangle from those two
        // screen points. Projecting the side points separately would skew the
        // rectangle into a parallelogram as the camera rotates.
        var o = enemy.Origin;
        if (o.X <= -1.0f && o.Y <= -1.0f && o.Z <= -1.0f) return null;

        var topWorld    = new Vec3(o.X, o.Y, o.Z + enemy.AboveEye);
        var bottomWorld = new Vec3(o.X, o.Y, o.Z - enemy.EyeHeight);

        var st = Projection.WorldToScreen(snap.ViewMatrix, topWorld,    width, height);
        var sb = Projection.WorldToScreen(snap.ViewMatrix, bottomWorld, width, height);
        if (st is null || sb is null) return null;

        var (tx, ty) = st.Value;
        var (bx, by) = sb.Value;

        var yTop = Math.Min(ty, by);
        var yBot = Math.Max(ty, by);
        var boxH = yBot - yTop;
        if (boxH < 4) return null;

        var boxW = boxH * BoxAspect;
        var cx = (tx + bx) * 0.5f;
        var color = TeamColor(snap.Local?.Team ?? -1, enemy.Team);
        return new DrawBox(cx - boxW * 0.5f, yTop, boxW, boxH, color,
            $"{enemy.Name} [{enemy.Health}]");
    }

    private static Color TeamColor(int localTeam, int enemyTeam)
    {
        if (enemyTeam == localTeam) return Color.FromArgb(0, 200, 0);
        return Color.FromArgb(255, 60, 60);
    }
}
