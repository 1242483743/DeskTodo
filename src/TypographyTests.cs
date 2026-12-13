using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Resources;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DesktopTodo
{
    internal static partial class Tests
    {
        internal static int CheckTypographyLayout(string directory)
        {
            Directory.CreateDirectory(directory);
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            try
            {
                CheckTypography(directory);
                CheckInkAlignment43(directory);
                report.AppendLine("All " + passed + " typography and ink checks passed.");
                return 0;
            }
            catch (Exception error) { report.AppendLine(error.ToString()); return 1; }
            finally
            {
                File.WriteAllText(Path.Combine(directory, "typography-report.txt"), report.ToString());
                app.Shutdown();
            }
        }

        private static void CheckTypography(string directory)
        {
            Check(!HasPackagedFonts(), "正式程序未内嵌字体文件");
            var chinese = new FontFamily("Microsoft YaHei UI");
            var latin = new FontFamily("Segoe UI");
            foreach (double dpi in new[] { 1.25, 1.75 })
            foreach (FontWeight weight in new[] { FontWeights.Normal, FontWeights.Medium, FontWeights.SemiBold })
            {
                GlyphTypeface chineseFace, latinFace;
                bool resolved = new Typeface(chinese, FontStyles.Normal, weight, FontStretches.Normal).TryGetGlyphTypeface(out chineseFace) &
                    new Typeface(latin, FontStyles.Normal, weight, FontStretches.Normal).TryGetGlyphTypeface(out latinFace);
                var label = new TextBlock { Text = "核对 BOM 102.5", FontFamily = UiTypography.InterfaceFamily, FontSize = 14, FontWeight = weight };
                VisualTreeHelper.SetRootDpi(label, new DpiScale(dpi, dpi));
                var size = new Size(250, 36);
                label.Measure(size); label.Arrange(new Rect(size));
                var raster = new RenderTargetBitmap((int)(size.Width * dpi), (int)(size.Height * dpi), 96 * dpi, 96 * dpi, PixelFormats.Pbgra32);
                raster.Render(label);
                var faces = DrawnFontUris(VisualTreeHelper.GetDrawing(label)).Distinct().ToArray();
                Check(resolved && faces.Contains(chineseFace.FontUri) && faces.Contains(latinFace.FontUri) && faces.Length == 2,
                    "混排字形使用微软雅黑 UI 和 Segoe UI，缩放比例=" + dpi + "，字重=" + weight +
                    "，实际字形文件=" + String.Join(", ", faces.Select(uri => uri.Segments.Last())));
            }

            var state = new AppState { Language = "zh-CN", DesktopMode = false, Locked = false, Width = 320, Height = 470,
                HideItemTimes = false, ShowItemDates = true, ReduceMotion = true };
            var group = new TodoGroup { Name = "项目交付 · Project A" };
            state.Groups.Add(group);
            var item = state.Add("核对 BOM v2.4 与图纸尺寸 102.5 mm，确认中英文混排的长待办在窄窗口内自然换行。");
            item.GroupId = group.Id;
            var view = new TodoWindow(state);
            try
            {
                view.Window.Show(); view.InitializeNative(true, false, IntPtr.Zero); view.Window.UpdateLayout();
                Pump();
                var labels = VisualDescendants<TextBlock>(view.Control<StackPanel>("PendingList")).ToArray();
                TextBlock body = labels.Single(label => label.Text == item.Text);
                TextBlock clock = labels.Single(label => Object.Equals(label.Tag, "ItemTime"));
                TextBlock heading = labels.Single(label => label.Text == group.Name);
                Check(body.FontFamily == view.Window.FontFamily && body.FontSize == UiTypography.TaskSize &&
                    body.ActualHeight > body.LineHeight && clock.FontSize == UiTypography.TaskTimeSize && clock.ActualWidth > 0 &&
                    ((Grid)body.Parent).ContextMenu.FontSize == body.FontSize,
                    "窄窗口的长待办正常换行，菜单字号匹配正文，时间保留独立列");
                Check(heading.FontSize > clock.FontSize && heading.FontSize < body.FontSize &&
                    view.Control<TextBlock>("InputHint").FontSize == view.Input.FontSize && view.Control<TextBox>("SearchInput").FontSize == view.Input.FontSize,
                    "分组、正文、时间字号层次清晰，添加和搜索共用输入字号");
                RenderLaidOutWindow(view.Window, Path.Combine(directory, "typography-home.png"));

                view.SettingsOpen = true; view.Window.UpdateLayout();
                var page = view.Control<FrameworkElement>("SettingsPanel");
                TextBlock category = VisualDescendants<TextBlock>(page).First(label => label.Text == "外观");
                Check(category.FontFamily == view.Window.FontFamily && category.FontSize == 14 && category.FontWeight == FontWeights.Medium &&
                    view.Control<TextBlock>("SettingsTitle").FontSize > category.FontSize,
                    "较窄设置页的分类按钮使用统一字重并继承新字体");
                RenderLaidOutWindow(view.Window, Path.Combine(directory, "typography-settings.png"));
                view.OpenSettingsCategory("CustomSectionLabel"); Pump();
                Check(view.CategoryDialogOpen && view.SettingsCategoryScroll.IsVisible && view.SettingsCategoryScroll.ActualHeight > 0,
                    "窄窗口的外观设置仍可展开并滚动");
                RenderLaidOutWindow(view.Window, Path.Combine(directory, "typography-appearance.png"));
            }
            finally { view.Window.Close(); }
        }

        private static bool HasPackagedFonts()
        {
            Assembly assembly = typeof(UiTypography).Assembly;
            foreach (string name in assembly.GetManifestResourceNames())
            {
                if (!name.EndsWith(".g.resources", StringComparison.OrdinalIgnoreCase)) continue;
                using (var reader = new ResourceReader(assembly.GetManifestResourceStream(name)))
                {
                    var entries = reader.GetEnumerator();
                    while (entries.MoveNext())
                    {
                        string extension = Path.GetExtension((string)entries.Key).ToLowerInvariant();
                        if (extension == ".otf" || extension == ".ttf" || extension == ".ttc") return true;
                    }
                }
            }
            return false;
        }

        private static System.Collections.Generic.IEnumerable<Uri> DrawnFontUris(Drawing drawing)
        {
            var run = drawing as GlyphRunDrawing;
            if (run != null) yield return run.GlyphRun.GlyphTypeface.FontUri;
            var group = drawing as DrawingGroup;
            if (group == null) yield break;
            foreach (Drawing child in group.Children)
                foreach (Uri face in DrawnFontUris(child)) yield return face;
        }
    }
}
