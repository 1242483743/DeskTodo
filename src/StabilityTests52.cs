using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;

namespace DesktopTodo
{
    internal static partial class Tests
    {
        // Explicit QA entry point only. No personal data, real LAN listeners,
        // startup changes, forced collections or working-set trimming.
        internal static int RunStability52(string directory, int durationSeconds)
        {
            Directory.CreateDirectory(directory);
            string fixture = Path.Combine(directory, "stability-" + Guid.NewGuid().ToString("N"));
            StringBuilder result = new StringBuilder();
            Application app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            Window host = new Window { Width = 1100, Height = 900, ShowInTaskbar = false };
            IntPtr previous = Native.TestSurface; Controller controller = null;
            Action<string> log = delegate(string message)
            { result.AppendLine(message); File.WriteAllText(Path.Combine(directory, "stability-report.txt"), result.ToString(), Encoding.UTF8); };
            try
            {
                host.Show(); Native.TestSurface = new WindowInteropHelper(host).Handle;
                AppState state = new AppState { Language = "zh-CN", DesktopMode = false, HideTray = true, Width = 480, Height = 740 };
                for (int i = 0; i < 1500; i++) state.Add("长期稳定性演示 " + i + (i % 29 == 0 ? "\n" + new string('长', 45) : ""));
                controller = new Controller(app, new Storage(fixture), state, false); controller.Start(); AdvanceFrames(400);
                log("Version=" + typeof(Tests).Assembly.GetName().Version + "; duration_seconds=" + durationSeconds + "; tasks=1500; isolated controller, saves, mode rebuilds, settings and scrolling; no forced GC/trim.");
                Stopwatch clock = Stopwatch.StartNew(); int cycles = 0, samples = 0, rebuilds = 0;
                long warmPrivate = 0, warmHandles = 0; DateTime nextSample = DateTime.UtcNow;
                while (clock.Elapsed.TotalSeconds < durationSeconds)
                {
                    TodoWindow view = controller.CurrentUi;
                    ScrollViewer scroll = view.Control<ScrollViewer>("PendingScroll");
                    scroll.ScrollToVerticalOffset((cycles % 11) * scroll.ScrollableHeight / 10); AdvanceFrames(100);
                    if (cycles % 8 == 0)
                    {
                        view.SettingsOpen = true;
                        view.OpenSettingsCategory(new[] { "BasicSectionLabel", "CustomSectionLabel", "LanSectionLabel", "ManagementLabel" }[(cycles / 8) % 4]);
                        AdvanceFrames(150); view.SettingsOpen = false; AdvanceFrames(100);
                    }
                    if (cycles % 24 == 0) { controller.Hide(); AdvanceFrames(100); controller.Show(); AdvanceFrames(80); }
                    if (cycles % 50 == 0) { state.Items[0].Text = "持久化演示 " + cycles; view.NotifyChanged(); view.Refresh(); }
                    if (cycles > 0 && cycles % 120 == 0) { state.DesktopMode = !state.DesktopMode; controller.SwitchMode(); rebuilds++; AdvanceFrames(180); }
                    view = controller.CurrentUi;
                    if (view.RealizedPendingRows > 120) throw new Exception("Offscreen row controls exceeded viewport bound: " + view.RealizedPendingRows);
                    if (DateTime.UtcNow >= nextSample)
                    {
                        Process process = Process.GetCurrentProcess(); process.Refresh();
                        if (clock.Elapsed.TotalSeconds >= 30 && warmPrivate == 0) { warmPrivate = process.PrivateMemorySize64; warmHandles = process.HandleCount; }
                        log(String.Format(System.Globalization.CultureInfo.InvariantCulture,
                            "sample seconds={0:F1}; cycles={1}; rebuilds={2}; realized={3}; working_set_MiB={4:F2}; private_commit_MiB={5:F2}; managed_allocated_MiB={6:F2}; handles={7}; cpu_seconds={8:F2}",
                            clock.Elapsed.TotalSeconds, cycles, rebuilds, view.RealizedPendingRows, process.WorkingSet64 / 1048576.0,
                            process.PrivateMemorySize64 / 1048576.0, GC.GetTotalMemory(false) / 1048576.0, process.HandleCount, process.TotalProcessorTime.TotalSeconds));
                        nextSample = DateTime.UtcNow.AddSeconds(30); samples++;
                    }
                    cycles++;
                }
                Process final = Process.GetCurrentProcess(); final.Refresh();
                if (warmPrivate > 0 && final.PrivateMemorySize64 - warmPrivate > 96 * 1048576L) throw new Exception("Private commit growth exceeds 96MiB after warmup; inspect samples.");
                if (warmHandles > 0 && final.HandleCount - warmHandles > 120) throw new Exception("Handle growth exceeds 120 after warmup; inspect samples.");
                log("PASS bounded short soak: cycles=" + cycles + "; samples=" + samples + "; rebuilds=" + rebuilds + ". This is a finite soak, not proof of no long-term leak or display FPS.");
                return 0;
            }
            catch (Exception error) { log("FAIL " + error); return 1; }
            finally
            {
                if (controller != null) { controller.Dispose(); controller.CurrentUi.Window.Close(); }
                Native.TestSurface = previous; host.Close(); app.Shutdown();
            }
        }
    }
}
