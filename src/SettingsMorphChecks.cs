using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace DesktopTodo
{
    public sealed partial class TodoWindow
    {
        internal static int CheckSettingsMorph(string directory)
        {
            Directory.CreateDirectory(directory);
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            var report = new StringBuilder();
            TodoWindow view = null;
            Action<bool, string> check = delegate(bool passed, string description)
            {
                report.AppendLine((passed ? "PASS " : "FAIL ") + description);
                if (!passed) throw new InvalidOperationException(description);
            };
            try
            {
                var state = new AppState { DesktopMode = false, Language = "zh-CN", Width = 410, Height = 630, StartOnSecondaryOnly = true };
                var group = new TodoGroup { Name = "本周计划" };
                state.Groups.Add(group);
                state.Add("整理桌面文件").GroupId = group.Id;
                view = new TodoWindow(state);
                view.GetStartup = delegate { return true; };
                view.Window.Show(); view.InitializeNative(true, false, IntPtr.Zero);
                view.CheckGroupFoldAlignment(check);
                view.CheckCompletedReveal(directory, check);
                view.CheckCategoryExpansionDestination(check);
                view.CheckInterruptedExpansion(check);
                view.CheckPageAndButtons(directory, check);
                view.CheckSettingsPageSurface(directory, check);
                view.Window.UpdateLayout();
                PumpMorphUntil(delegate { return view.Control<FrameworkElement>("SettingsPanel").Opacity >= .999; }, 1000);
                Button appearance = view.settingsCategoryButtons["CustomSectionLabel"];
                appearance.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left) { RoutedEvent = Mouse.PreviewMouseDownEvent });
                appearance.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                view.CheckSettingsCategoryEntrance(directory, check);
                var choices = view.Control<UniformGrid>("ThemeGrid").Children.Cast<RadioButton>().ToArray();
                check(choices.Length == 7 && choices.All(choice => {
                    var content = (FrameworkElement)choice.Template.FindName("ThemeChoiceContent", choice);
                    Rect bounds = content.TransformToVisual(choice).TransformBounds(new Rect(content.RenderSize));
                    return bounds.Width > 0 && Math.Abs(bounds.Left + bounds.Width / 2 - choice.ActualWidth / 2) < 1 &&
                        ((FrameworkElement)choice.Template.FindName("Ring", choice)).IsVisible == (choice.IsChecked == true) &&
                        ((FrameworkElement)choice.Template.FindName("SelectedTick", choice)).IsVisible == (choice.IsChecked == true);
                }), "All seven swatches are centered and only the active swatch shows a ring and check.");
                SaveMorphFrame(view.Window, directory, "palette.png");

                view.settingsCategoryCloseButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                check(view.settingsCategoryClosing && view.CategoryDialogOpen &&
                    PumpMorphUntil(delegate { return view.settingsCategorySurface.Opacity < .88 && view.CategoryDialogOpen; }, 240) &&
                    view.settingsCategoryShade.Opacity < SettingsShadeOpacity && !view.settingsCategorySurface.IsHitTestVisible,
                    "Close fades the dialog and shade before removing them from the overview.");
                double opacity = view.settingsCategorySurface.Opacity;
                double shade = view.settingsCategoryShade.Opacity;
                Rect source = appearance.TransformToVisual(view.settingsCategoryLayer).TransformBounds(new Rect(appearance.RenderSize));
                check(view.TryReopenSettingsCategory(new Point(source.X + 5, source.Y + 5)) &&
                    Math.Abs(view.settingsCategorySurface.Opacity - opacity) < .02 &&
                    Math.Abs(view.settingsCategoryShade.Opacity - shade) < .02 && !view.settingsCategoryClosing,
                    "Reopening during close continues from the current opacity of both layers.");
                check(PumpMorphUntil(delegate { return !view.settingsCategorySurface.HasAnimatedProperties; }, 1000) && view.CategoryDialogOpen,
                    "An obsolete close cannot dismiss the reopened dialog.");
                view.CloseSettingsCategory();
                check(PumpMorphUntil(delegate { return !view.CategoryDialogOpen; }, 1000) &&
                    !view.settingsCategoryShade.HasAnimatedProperties && !view.settingsCategorySurface.HasAnimatedProperties,
                    "A normal close removes the dialog and clears both clocks.");
                appearance.ApplyTemplate();
                var focusSurface = (Border)appearance.Template.FindName("Surface", appearance);
                var outline = ((Grid)VisualTreeHelper.GetParent(focusSurface)).Children.OfType<InputOutline>().Single();
                view.Window.UpdateLayout();
                check(appearance.IsKeyboardFocused && !outline.IsVisible, "Closing after a pointer click restores focus without leaving a box.");
                SaveMorphFrame(view.Window, directory, "no-pointer-outline.png");
                FocusCues.SetKeyboard(view.Window, true);
                view.Window.UpdateLayout();
                check(appearance.IsKeyboardFocused && outline.IsVisible && outline.BorderThickness == new Thickness(1.55) &&
                    outline.InkBounds.Width > 0 && Math.Abs(outline.InkBounds.Left - (outline.ActualWidth - outline.InkBounds.Right)) < .001 &&
                    Math.Abs(outline.InkBounds.Top - (outline.ActualHeight - outline.InkBounds.Bottom)) < .001,
                    "The selected category draws one thicker inset outline with equal edges.");
                SaveMorphFrame(view.Window, directory, "focus-outline.png");

                view.Window.Width = 320; view.Window.Height = 360; view.Window.UpdateLayout();
                view.State.DarkMode = true; view.ApplyTheme();
                view.settingsCategoryButtons["BasicSectionLabel"].RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                check(PumpMorphUntil(delegate { return !view.settingsCategorySurface.HasAnimatedProperties; }, 1000) &&
                    view.CategoryDialogOpen && view.settingsCategorySurface.RenderTransform.Value.IsIdentity,
                    "The small dark card settles on a stable centered dialog.");
                SaveMorphFrame(view.Window, directory, "04-small-dark.png");
                view.CheckAdvancedReveal(directory, check);

                view.CloseSettingsCategory();
                view.State.ReduceMotion = true; view.ApplyMotionPreference();
                appearance.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                check(!view.settingsCategorySurface.HasAnimatedProperties && view.CategoryDialogOpen && view.settingsCategoryShade.Opacity == SettingsShadeOpacity,
                    "Reduce motion completes an interrupted close and opens the next panel immediately.");
                view.CloseSettingsCategory();
                check(!view.settingsCategorySurface.HasAnimatedProperties && !view.CategoryDialogOpen, "Reduce motion closes the panel immediately.");
                return 0;
            }
            catch (Exception error) { report.AppendLine(error.ToString()); return 1; }
            finally
            {
                if (view != null) view.Window.Close();
                app.Shutdown();
                File.WriteAllText(Path.Combine(directory, "result.txt"), report.ToString(), Encoding.UTF8);
            }
        }

        private void CheckGroupFoldAlignment(Action<bool, string> check)
        {
            for (int i = 0; i < 2; i++)
            {
                Window.UpdateLayout();
                string name = i == 0 ? "折叠分组" : "展开分组";
                Button fold = TestVisuals<Button>(Control<PendingGroupPanel>("PendingList"))
                    .First(button => System.Windows.Automation.AutomationProperties.GetName(button).StartsWith(name + "：", StringComparison.Ordinal));
                var glyph = (Grid)fold.Content;
                var arrow = (System.Windows.Shapes.Path)glyph.Children[0];
                Rect ink = arrow.TransformToVisual(fold).TransformBounds(arrow.Data.Bounds);
                check(Math.Abs(ink.X + ink.Width / 2 - fold.ActualWidth / 2) < .8 &&
                    Math.Abs(ink.Y + ink.Height / 2 - fold.ActualHeight / 2) < .8,
                    name + "箭头在按钮底框内水平和垂直居中。");
                fold.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            }
        }

        private void CheckSettingsCategoryEntrance(string directory, Action<bool, string> check)
        {
            Grid overview = Control<Grid>("SettingsPanel");
            Point overviewOrigin = overview.TranslatePoint(new Point(), settingsCategoryLayer);
            Size overviewSize = overview.RenderSize;
            var scale = (ScaleTransform)((TransformGroup)settingsCategorySurface.RenderTransform).Children[0];
            var offset = (TranslateTransform)((TransformGroup)settingsCategorySurface.RenderTransform).Children[1];
            check(settingsCategorySurface.Opacity == 0 && settingsCategoryShade.Opacity == 0 &&
                scale.ScaleX == .97 && scale.ScaleY == .97 && offset.Y == 8 &&
                settingsCategorySurface.RenderTransformOrigin == new Point(.5, .5),
                "The modal starts at zero opacity, 97 percent scale and an eight DIP downward offset.");
            Window.UpdateLayout();
            Size dialogSize = settingsCategorySurface.RenderSize;
            check(PumpMorphUntil(delegate { return settingsCategorySurface.Opacity > .18 && settingsCategorySurface.Opacity < .98; }, 700) &&
                settingsCategoryShade.Opacity > 0 && settingsCategoryShade.Opacity < .45 &&
                settingsCategoryShade.Effect == null && settingsCategorySurface.RenderSize == dialogSize,
                "Native clocks fade and transform the visible dialog and shade without changing its layout.");
            SaveMorphFrame(Window, directory, "01-dialog-fade-in.png");
            check(PumpMorphUntil(delegate { return !settingsCategorySurface.HasAnimatedProperties; }, 1000) && CategoryDialogOpen &&
                settingsCategorySurface.Opacity == 1 && settingsCategoryShade.Opacity == .45 &&
                settingsCategorySurface.RenderTransform.Value.IsIdentity && settingsCategorySurface.RenderSize == dialogSize &&
                settingsCategorySurface.CacheMode == null && overview.RenderSize == overviewSize &&
                overview.TranslatePoint(new Point(), settingsCategoryLayer) == overviewOrigin && overview.Opacity == 1,
                "The centered dialog reaches full opacity over a 45 percent shade while the settings page stays fixed.");
            Rect final = settingsCategorySurface.TransformToVisual(settingsCategoryLayer).TransformBounds(new Rect(dialogSize));
            check(Math.Abs(final.Left + final.Width / 2 - settingsCategoryLayer.ActualWidth / 2) < 1 &&
                Math.Abs(final.Top + final.Height / 2 - settingsCategoryLayer.ActualHeight / 2) < 1 &&
                final.Width > 0,
                "The modal settles in the center of its settings window.");
            SaveMorphFrame(Window, directory, "03-open.png");
        }

        private void CheckCategoryExpansionDestination(Action<bool, string> check)
        {
            SettingsOpen = true;
            Window.UpdateLayout();
            var sizes = new StringBuilder();
            bool matched = true;
            foreach (string key in new[] { "CustomSectionLabel", "BasicSectionLabel", "LanSectionLabel", "ManagementLabel", "BasicSectionLabel" })
            {
                settingsCategoryButtons[key].RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Window.UpdateLayout();
                Size initial = settingsCategorySurface.RenderSize;
                bool settled = PumpMorphUntil(delegate { return !settingsCategorySurface.HasAnimatedProperties; }, 1000);
                Size final = settingsCategorySurface.RenderSize;
                sizes.AppendFormat(" {0} height {1:F1} -> {2:F1}.", key, initial.Height, final.Height);
                matched &= settled && initial == final && final.Width > 0 && final.Height > 0;
                CloseSettingsCategory(false);
            }
            SettingsOpen = false;
            check(matched, "First and repeated category opens use a stable dialog size." + sizes);
        }

        private void CheckInterruptedExpansion(Action<bool, string> check)
        {
            Window.UpdateLayout();
            var frames = new StringBuilder();
            Grid pageHost = Control<Grid>("CardContent");
            Control<Button>("MenuButton").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            bool pageSmooth = CheckExpansionFrames("menu", pageHost, pageHost.ActualHeight, delegate { return settingsSurfaceClip; }, frames);
            SettingsOpen = false;
            check(pageSmooth, "An interrupted settings page expansion still shows intermediate frames." + frames);
        }

        private static bool CheckExpansionFrames(string name, FrameworkElement host, double fullHeight,
            Func<RectangleGeometry> currentClip, StringBuilder frames)
        {
            if (fullHeight <= 0 || !PumpMorphUntil(delegate
            {
                RectangleGeometry clip = currentClip();
                return clip != null && clip.Rect.Height >= fullHeight * .54;
            }, 700))
            {
                frames.Append(" " + name + " never reached the middle of its expansion.");
                return false;
            }
            double before = currentClip().Rect.Height / fullHeight;
            double next = double.NaN;
            double lastClipped = before;
            int sizeChanges = 0;
            SizeChangedEventHandler recordSize = delegate { sizeChanges++; };
            EventHandler recordFrame = delegate
            {
                RectangleGeometry clip = currentClip();
                double height = clip == null ? 1 : clip.Rect.Height / fullHeight;
                if (clip != null) lastClipped = height;
                if (Double.IsNaN(next) && height != before) next = height;
            };
            CompositionTarget.Rendering += recordFrame;
            host.SizeChanged += recordSize;
            bool settled;
            try
            {
                // The UI thread misses a short run of presentation callbacks.
                Thread.Sleep(175);
                settled = PumpMorphUntil(delegate { return currentClip() == null; }, 850);
            }
            finally { CompositionTarget.Rendering -= recordFrame; host.SizeChanged -= recordSize; }
            frames.AppendFormat(" {0} revealed height {1:P0} -> {2:P0}, last clipped frame {3:P0}, host resizes {4}.",
                name, before, next, lastClipped, sizeChanges);
            return settled && before < .85 && next > before && next < .97 && next - before <= .20 &&
                Math.Abs(lastClipped - 1) < .03;
        }

        private void CheckPageAndButtons(string directory, Action<bool, string> check)
        {
            Button menu = Control<Button>("MenuButton"), back = Control<Button>("SettingsBack");
            Grid host = Control<Grid>("CardContent");
            Window.UpdateLayout();
            var layer = AdornerLayer.GetAdornerLayer(menu);
            menu.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
                { RoutedEvent = UIElement.PreviewMouseLeftButtonDownEvent });
            check(layer != null && PumpMorphUntil(delegate
            {
                Adorner[] adorners = layer.GetAdorners(menu);
                return adorners != null && adorners[0].Opacity > .09;
            }, 500) && menu.RenderTransform.Value.IsIdentity, "Icon buttons animate a press shade without scaling their glyphs.");
            menu.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
                { RoutedEvent = UIElement.PreviewMouseLeftButtonUpEvent });
            check(PumpMorphUntil(delegate { return layer.GetAdorners(menu) == null; }, 500), "The icon's press shade is released after mouse-up.");

            Button lockButton = Control<Button>("LockButton"), search = Control<Button>("SearchButton"), add = Control<Button>("AddButton");
            bool locked = State.Locked;
            lockButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            check(State.Locked != locked && CheckClickShade(lockButton), "The normal lock click both toggles state and leaves a visible press pulse.");
            search.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            check(SearchOpen && CheckClickShade(search), "The normal search click both opens search and leaves a visible press pulse.");
            search.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Input.Text = "测试新增";
            add.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            check(State.Pending.Any(item => item.Text == "测试新增") && CheckClickShade(add), "The normal add click shows feedback and inserts the new task.");
            CheckTaskCircle(check);

            menu.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            PageMorph opened = settingsPageMorph;
            check(opened != null && opened.Opening && opened.Frame.Bounds == menu.TransformToVisual(host).TransformBounds(new Rect(menu.RenderSize)),
                "The menu button opens the actual settings page from its own filled surface.");
            check(Control<TextBlock>("CustomSectionLabel").Text == "外观" &&
                Control<TextBlock>("ManagementLabel").Text == "数据与管理",
                "Settings labels are already correct in the first frame, before refreshing system information.");
            Rect prior = opened.At(0).Bounds, destination = opened.At(1).Bounds;
            bool monotonic = true;
            for (int i = 1; i <= 40; i++)
            {
                Rect frame = opened.At(i / 40.0).Bounds;
                monotonic &= frame.Width >= prior.Width && frame.Height >= prior.Height && frame.Width <= destination.Width && frame.Height <= destination.Height;
                prior = frame;
            }
            check(monotonic, "Opening the settings page reaches its final size monotonically with no rebound.");
            check(PumpMorphUntil(delegate { return opened.Frame.Header > .30 && opened.Frame.List < .2; }, 700),
                "The title and back button lead the settings list.");
            check(Control<Grid>("MainPanel").Opacity == 1,
                "The solid moving surface covers the home page without a full-page opacity blend.");
            SaveMorphFrame(Window, directory, "page-expanding.png");
            check(PumpMorphUntil(delegate { return settingsPageMorph == null; }, 1000) && SettingsOpen &&
                Control<Grid>("MainPanel").Visibility == Visibility.Collapsed && Control<Grid>("SettingsPanel").Clip == null &&
                Control<Border>("SettingsPageSurface").Clip == null,
                "Once open, settings is fully interactive and both temporary clips are released.");
            SaveMorphFrame(Window, directory, "page-open.png");

            Transform original = back.RenderTransform;
            AdornerLayer textButtonLayer = AdornerLayer.GetAdornerLayer(back);
            ButtonPressFeedback.Apply(back, true, true);
            check(CheckClickShade(back) && ReferenceEquals(back.RenderTransform, original), "Text buttons animate the inset press shade while their text stays fixed.");
            ButtonPressFeedback.Apply(back, false, true);
            check(PumpMorphUntil(delegate { return textButtonLayer.GetAdorners(back) == null; }, 500), "The text button's press shade clears on release.");

            back.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            PageMorph closing = settingsPageMorph;
            check(closing != null && !closing.Opening && Control<Grid>("MainPanel").IsHitTestVisible &&
                closing.At(1).Bounds == menu.TransformToVisual(host).TransformBounds(new Rect(menu.RenderSize)),
                "Returning to the home view shrinks settings toward the menu button.");
            check(PumpMorphUntil(delegate { return closing.Frame.List < .86; }, 700), "The settings list fades before the page finishes closing.");
            PageFrame interrupted = closing.Frame;
            menu.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            check(settingsPageMorph != null && settingsPageMorph.Opening && settingsPageMorph.Frame.Bounds == interrupted.Bounds &&
                settingsPageMorph.Frame.List == interrupted.List && settingsPageMorph.Frame.Color == interrupted.Color,
                "Rapid reopen continues from the current page size, color and fade.");
            check(PumpMorphUntil(delegate { return settingsPageMorph == null; }, 1000) && SettingsOpen,
                "Reopening settles on the settings page.");

            State.ReduceMotion = true; ApplyMotionPreference();
            back.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            check(!SettingsOpen && settingsPageMorph == null, "Reduce motion returns home without a page transition.");
            ButtonPressFeedback.Apply(menu, true, false);
            check(layer.GetAdorners(menu) == null, "Reduce motion leaves the icon's native instant feedback.");
            menu.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            check(SettingsOpen && settingsPageMorph == null, "Reduce motion opens settings immediately.");
            State.ReduceMotion = false; ApplyMotionPreference();
        }

        private static bool CheckClickShade(Button button)
        {
            var layer = AdornerLayer.GetAdornerLayer(button);
            return layer != null && PumpMorphUntil(delegate
            {
                Adorner[] adorners = layer.GetAdorners(button);
                return adorners != null && adorners.Any(adorner => adorner.Opacity > .17);
            }, 450);
        }

        private void CheckSettingsPageSurface(string directory, Action<bool, string> check)
        {
            Grid host = Control<Grid>("CardContent");
            Border card = Control<Border>("Card");
            SettingsOpen = false;
            Window.UpdateLayout();
            PumpMorphUntil(delegate { return Control<Grid>("MainPanel").Opacity >= .999; }, 300);
            Brush original = card.Background;
            // A distinct desktop-style gradient separates the home material
            // from the solid theme color at a quiet point on the card.
            Brush glass = new LinearGradientBrush(Color.FromRgb(99, 156, 192), Color.FromRgb(198, 224, 214), 55);
            card.Background = glass;
            Wallpaper.SetMaterial();
            Point probe = new Point(host.ActualWidth * .58, host.ActualHeight * .72);
            Point pixel = host.TranslatePoint(probe, Window);
            // Keep the sample away from the moving clip's antialiased edge.
            var probeArea = new Rect(probe, probe);
            probeArea.Inflate(2, 2);
            try
            {
                Color resting = Colors.Transparent;
                check(PumpMorphUntil(delegate
                {
                    resting = ReadMorphPixel(Window, pixel);
                    return resting.A > 0 && resting.R < 225 && resting.G < 235;
                }, 500), "The resting glass material has reached the renderer.");
                Control<Button>("MenuButton").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                bool reached = PumpMorphUntil(delegate { return settingsPageMorph != null && settingsPageMorph.Frame.Bounds.Contains(probeArea); }, 700);
                Color opening = ReadMorphPixel(Window, pixel);
                check(reached && ReferenceEquals(card.Background, glass) && !SameMorphPixel(resting, opening) &&
                    SameMorphPixel(settingsPageMorph.Frame.Color, opening),
                    "The painted setting surface covers the glass as it expands (" + resting + " -> " + opening + ").");
                SaveMorphFrame(Window, directory, "solid-page-expanding.png");
                Color solid = ((SolidColorBrush)Window.Resources["SettingsPageBrush"]).Color;
                check(PumpMorphUntil(delegate { return settingsPageMorph == null; }, 900) && SettingsOpen &&
                    SameMorphPixel(solid, ReadMorphPixel(Window, pixel)), "The settled settings page uses the solid theme color.");
                Control<Button>("SettingsBack").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                check(settingsPageMorph != null && settingsPageMorph.Frame.Bounds.Contains(probe) &&
                    SameMorphPixel(solid, ReadMorphPixel(Window, pixel)), "The return starts with the same solid settings surface.");
                check(PumpMorphUntil(delegate { return settingsPageMorph == null; }, 900) && !SettingsOpen &&
                    SameMorphPixel(resting, ReadMorphPixel(Window, pixel)), "The home glass returns as the settings surface recedes.");
            }
            finally { card.Background = original; Wallpaper.SetMaterial(); }
            Control<Button>("MenuButton").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            check(PumpMorphUntil(delegate { return settingsPageMorph == null; }, 900) &&
                SameMorphPixel(((SolidColorBrush)Window.Resources["SettingsPageBrush"]).Color, ReadMorphPixel(Window, pixel)),
                "The theme-specific settings color also covers the solid home card with glass off.");
            SettingsOpen = true;
        }

        private static Color ReadMorphPixel(Window window, Point point)
        {
            var bitmap = new RenderTargetBitmap((int)Math.Ceiling(window.ActualWidth), (int)Math.Ceiling(window.ActualHeight), 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(window);
            byte[] pixel = new byte[4]; bitmap.CopyPixels(new Int32Rect((int)point.X, (int)point.Y, 1, 1), pixel, 4, 0);
            return Color.FromArgb(pixel[3], pixel[2], pixel[1], pixel[0]);
        }

        private static bool SameMorphPixel(Color first, Color second)
        { return Math.Abs(first.A - second.A) + Math.Abs(first.R - second.R) + Math.Abs(first.G - second.G) + Math.Abs(first.B - second.B) <= 4; }

        private void CheckTaskCircle(Action<bool, string> check)
        {
            var item = State.Pending.First(todo => todo.Text == "整理桌面文件");
            Grid row = TestVisuals<Grid>(Control<PendingGroupPanel>("PendingList")).First(element => ReferenceEquals(element.Tag, item));
            CheckBox circle = row.Children.OfType<CheckBox>().Single();
            // The real ToggleButton click path changes IsChecked and then raises Click.
            typeof(ToggleButton).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(circle, null);
            var tick = (System.Windows.Shapes.Path)circle.Template.FindName("Tick", circle);
            check(item.IsCompleted && taskCheckMotions.ContainsKey(row) && row.IsVisible && tick.Opacity == 0,
                "The real task click saves completion immediately and retains a visible row for the check animation.");
            check(PumpMorphUntil(delegate { return tick.Opacity >= .999 && row.Opacity >= .999 && row.IsVisible; }, 600),
                "The checkmark fully appears while the completed row is still opaque.");
            var hold = Stopwatch.StartNew();
            check(PumpMorphUntil(delegate { return row.Opacity < .99 && row.IsVisible; }, 500) && hold.ElapsedMilliseconds >= 45,
                "The fully checked row remains visible for " + hold.ElapsedMilliseconds + " ms before fading.");
            check(PumpMorphUntil(delegate { return taskCheckMotions.Count == 0 && !row.IsVisible; }, 700),
                "The completed row moves out of the pending list after the animation.");
        }

        private void CheckCompletedReveal(string directory, Action<bool, string> check)
        {
            for (int i = 0; i < 8; i++) State.Toggle(State.Add("已完成动画测试 " + i));
            Refresh();
            Window.UpdateLayout();
            Expander section = Control<Expander>("CompletedSection");
            var header = (ToggleButton)section.Template.FindName("HeaderToggle", section);
            Grid dock = Control<Grid>("CompletedDock"), area = Control<Grid>("TaskArea");
            StackPanel rows = Control<StackPanel>("CompletedList");
            Func<double> headerY = delegate { return header.TranslatePoint(new Point(), area).Y; };
            Func<double> dockBottom = delegate { return dock.TranslatePoint(new Point(0, dock.ActualHeight), area).Y; };
            double initialY = headerY(), bottom = dockBottom();
            double pendingHeight = completedPendingScroll.ActualHeight;
            MethodInfo click = typeof(ToggleButton).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic);
            click.Invoke(header, null);
            header.Focus();
            var headerSurface = (Border)header.Template.FindName("CompletedHeaderSurface", header);
            var headerArrow = (System.Windows.Shapes.Path)header.Template.FindName("Arrow", header);
            check(header.IsKeyboardFocused && ((SolidColorBrush)headerSurface.BorderBrush).Color.A == 0 &&
                ((SolidColorBrush)headerSurface.Background).Color.A == 0 && headerArrow.StrokeThickness == 2,
                "Focused completed header highlights only the arrow, without a full-row frame.");
            int initialCount = rows.Children.OfType<Grid>().Count();
            check(section.IsExpanded && completedOffset != null && completedReveal.Fraction == 1 &&
                Math.Abs(completedOffset.Y - completedReveal.ActualHeight) < .01 && initialCount > 0 && initialCount < 8,
                "The actual completed header prepares the first screen while the new layout is visually folded.");
            check(PumpMorphUntil(delegate { return completedOffset != null && completedOffset.Y < completedReveal.ActualHeight * .76; }, 700) &&
                initialY - headerY() > 8 && Math.Abs(dockBottom() - bottom) < 1 &&
                Math.Abs(completedPendingScroll.ActualHeight - pendingHeight) < .75 && completedPendingClip != null,
                "The completed rows reveal upward with a fixed pending viewport and anchored dock.");
            SaveMorphFrame(Window, directory, "completed-opening.png");
            double beforeReverse = completedOffset.Y;
            click.Invoke(header, null);
            check(!section.IsExpanded && completedOffset != null && Math.Abs(completedOffset.Y - beforeReverse) < .15 &&
                rows.Children.OfType<Grid>().Count() == initialCount,
                "Clicking again reverses the visible height and keeps the rows until close finishes.");
            click.Invoke(header, null);
            check(section.IsExpanded && PumpMorphUntil(delegate { return completedOffset == null && rows.Children.Count == 8; }, 900)
                && completedReveal.Fraction == 1 && Math.Abs(dockBottom() - bottom) < 1 && completedPendingScroll.Clip == null,
                "An immediate reopen finishes at full height, restores clipping, and completes the first history page.");
            click.Invoke(header, null);
            State.ReduceMotion = true; ApplyMotionPreference();
            check(completedReveal.Visibility == Visibility.Collapsed && rows.Children.Count == 0 &&
                completedOffset == null, "Reduce motion finishes closing and releases the completed rows.");
            click.Invoke(header, null);
            check(completedReveal.Fraction == 1 && completedOffset == null && rows.Children.Count == 8,
                "Completed history opens immediately with reduce motion.");
            click.Invoke(header, null);
            State.ReduceMotion = false; ApplyMotionPreference();
        }

        private void CheckAdvancedReveal(string directory, Action<bool, string> check)
        {
            Button button = advancedButtons.First(control => control.IsVisible);
            var parent = (StackPanel)VisualTreeHelper.GetParent(button);
            var reveal = (SectionReveal)parent.Children[parent.Children.IndexOf(button) + 1];
            var content = (StackPanel)reveal.Child;
            double startScroll = settingsCategoryScroll.VerticalOffset;
            double dialogHeight = settingsCategorySurface.ActualHeight;
            button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Window.UpdateLayout();
            check(reveal.IsOpening && reveal.ActualHeight < 2 && Math.Abs(settingsCategorySurface.ActualHeight - dialogHeight) < 1,
                "Advanced settings start at zero visible height without jumping to the fully expanded dialog size.");
            check(PumpMorphUntil(delegate { return reveal.ActualHeight > 18 && reveal.ActualHeight < 85; }, 700) &&
                reveal.ActualHeight < content.ActualHeight && reveal.ClipToBounds && content.Opacity == 1,
                "The visible height grows downward while the controls keep their natural size.");
            check(PumpMorphUntil(delegate { return reveal.IsOpening && settingsCategoryScroll.VerticalOffset > startScroll + 8; }, 700),
                "In a small window the new rows scroll into view while they are still unfolding.");
            SaveMorphFrame(Window, directory, "advanced-expanding.png");
            check(PumpMorphUntil(delegate { return reveal.IsExpanded && !reveal.HasAnimatedProperties; }, 700) && content.ActualHeight > 50,
                "The expanded advanced controls settle at their natural height and remain scrollable.");
            CheckSecondaryToggleVisual(check);
            button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            check(reveal.IsClosing && PumpMorphUntil(delegate { return reveal.Visibility == Visibility.Collapsed; }, 700),
                "A second click smoothly collapses the advanced controls to zero height.");
            button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            check(PumpMorphUntil(delegate { return reveal.Fraction > .1 && reveal.Fraction < .7; }, 700),
                "The advanced settings can be opened again.");
            double beforeReverse = reveal.Fraction;
            button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            check(reveal.IsClosing && Math.Abs(reveal.Fraction - beforeReverse) < .01,
                "Rapid clicks reverse advanced settings from their current visible height.");
            button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            State.ReduceMotion = true; ApplyMotionPreference();
            check(reveal.IsExpanded && reveal.Fraction == 1 && !reveal.HasAnimatedProperties,
                "Reduce motion settles the reopened advanced settings immediately.");
            State.ReduceMotion = false; ApplyMotionPreference();
            CheckSecondaryToggleVisual(check);
        }

        private void CheckSecondaryToggleVisual(Action<bool, string> check)
        {
            CheckBox toggle = Control<CheckBox>("SecondaryStartupToggle");
            var knob = (FrameworkElement)toggle.Template.FindName("Knob", toggle);
            var track = (UIElement)toggle.Template.FindName("ActiveTrack", toggle);
            check(toggle.IsChecked == true && knob != null && track != null &&
                Math.Abs(knob.RenderTransform.Value.OffsetX - 14) < .01 && track.Opacity == 1,
                "The initially hidden startup toggle displays the saved on state (checked=" + toggle.IsChecked +
                ", knob=" + (knob == null ? -1 : knob.RenderTransform.Value.OffsetX) +
                ", track=" + (track == null ? -1 : track.Opacity) + ").");
        }

        private static System.Collections.Generic.IEnumerable<T> TestVisuals<T>(DependencyObject root) where T : DependencyObject
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(root, i);
                if (child is T) yield return (T)child;
                foreach (T descendant in TestVisuals<T>(child)) yield return descendant;
            }
        }

        private static bool PumpMorphUntil(Func<bool> condition, int timeout)
        {
            var clock = Stopwatch.StartNew();
            while (clock.ElapsedMilliseconds < timeout)
            {
                if (condition()) return true;
                var frame = new DispatcherFrame();
                Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(delegate { frame.Continue = false; }));
                Dispatcher.PushFrame(frame);
                Thread.Sleep(4);
            }
            return condition();
        }

        private static void SaveMorphFrame(Window window, string directory, string fileName)
        {
            var bitmap = new RenderTargetBitmap((int)Math.Ceiling(window.ActualWidth * 1.5),
                (int)Math.Ceiling(window.ActualHeight * 1.5), 144, 144, PixelFormats.Pbgra32);
            bitmap.Render(window);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (FileStream file = File.Create(Path.Combine(directory, fileName))) encoder.Save(file);
        }
    }
}

