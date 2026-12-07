using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Resources;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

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
            var unified = new FontFamily("Microsoft YaHei UI");
            foreach (double dpi in new[] { 1.25, 1.75 })
            foreach (FontWeight weight in new[] { FontWeights.Normal, FontWeights.Medium, FontWeights.SemiBold })
            {
                Check(SameGlyphMetrics("核对 BOM 012345 / 09:48", UiTypography.InterfaceFamily, unified, dpi, weight),
                    "混排的中文、英数使用同一套微软雅黑 UI 字形，缩放比例=" + dpi + "，字重=" + weight);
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

        private static bool SameGlyphMetrics(string text, FontFamily actual, FontFamily expected, double dpi, FontWeight weight)
        {
            Func<FontFamily, Rect> ink = delegate(FontFamily family)
            {
                var formatted = new FormattedText(text, CultureInfo.GetCultureInfo("zh-CN"), FlowDirection.LeftToRight,
                    new Typeface(family, FontStyles.Normal, weight, FontStretches.Normal), 14, Brushes.Black, dpi);
                return formatted.BuildGeometry(new Point()).Bounds;
            };
            Rect a = ink(actual), b = ink(expected);
            return !a.IsEmpty && !b.IsEmpty && Math.Abs(a.X - b.X) < .02 && Math.Abs(a.Y - b.Y) < .02 && Math.Abs(a.Width - b.Width) < .02 &&
                Math.Abs(a.Height - b.Height) < .02;
        }
    }
}
