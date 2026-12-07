using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace DesktopTodo
{
    internal static partial class Tests
    {
        private static void CloseCategory51(TodoWindow view)
        { view.SettingsCategoryBackdrop.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonDownEvent }); }
        private static void CheckAnimations51(string fixture, string directory)
        {
            Check(UiAssets.InternalIcon.PixelWidth <= 384 && UiAssets.InternalIcon.IsFrozen && ReferenceEquals(UiAssets.InternalIcon, UiAssets.InternalIcon),
                "软件内图标按小图尺寸解码并复用冻结资源，不保留1254像素整图");
            Check(UiAssets.FloatingIcon.PixelWidth >= 512 && UiAssets.FloatingIcon.PixelWidth <= 768 && UiAssets.FloatingIcon.IsFrozen,
                "悬浮图标限制解码尺寸但保留512像素以上高清透明源");
            MarqueeLabel backgroundLabel = new MarqueeLabel { Text = new string('长', 80), Width = 80, Height = 32 };
            Window backgroundWindow = new Window { Width = 180, Height = 100, Content = backgroundLabel, ShowInTaskbar = false };
            try
            {
                backgroundWindow.Show(); AdvanceFrames(50);
                Check(((TextBlock)backgroundLabel.Child).RenderTransform.HasAnimatedProperties, "可见的长标题仍可自动滚动");
                backgroundWindow.Hide(); Pump();
                Check(!((TextBlock)backgroundLabel.Child).RenderTransform.HasAnimatedProperties, "隐藏到后台后停止长标题的无限动画时钟");
                backgroundWindow.Show(); Pump();
                Check(((TextBlock)backgroundLabel.Child).RenderTransform.HasAnimatedProperties, "从后台恢复时长标题自动恢复滚动");
            }
            finally { backgroundWindow.Close(); }
            Check(!new AppState().ReduceMotion, "减少动画默认关闭，旧数据保留轻量过渡");
            Storage storage = new Storage(Path.Combine(fixture, "motion51"));
            AppState state = new AppState { Language = "zh-CN", DesktopMode = false, HideTray = true, ReduceMotion = true };
            storage.Save(state); Check(storage.Load().ReduceMotion && state.CopyForSave(1).ReduceMotion, "减少动画通过普通保存和后台快照持久化");
            state.ReduceMotion = false;
            TodoWindow view = new TodoWindow(state); int settingsChanges = 0;
            view.SettingsChanged = delegate { settingsChanges++; };
            try
            {
                view.Window.Show(); view.InitializeNative(true, false, IntPtr.Zero); view.SettingsOpen = true;
                AdvanceFrames(20);
                FrameworkElement page = view.Control<FrameworkElement>("SettingsPanel");
                Check(page.IsVisible && page.Opacity >= .87 && (page.RenderTransform == null || page.RenderTransform.Value.IsIdentity),
                    "设置页第一帧已可读，入场只做轻微淡入");
                AdvanceFrames(110);
                Check(Math.Abs(page.Opacity - 1) < .001, "页面入场很快回到完整不透明度");
                view.OpenSettingsCategory("CustomSectionLabel"); AdvanceFrames(30);
                Border surface = view.SettingsCategoryBackdrop.Children.OfType<Border>().Single();
                Check(!surface.RenderTransform.Value.IsIdentity && surface.CacheMode == null && surface.HasAnimatedProperties &&
                    (page.RenderTransform == null || page.RenderTransform.Value.IsIdentity),
                    "新小窗使用轻微缩放与透明度，总览位置固定且没有位图缓存");
                AdvanceFrames(180); ScrollViewer appearance = view.SettingsCategoryScroll; object content = appearance.Content;
                int loaded = 0, unloaded = 0;
                ((FrameworkElement)content).Loaded += delegate { loaded++; };
                ((FrameworkElement)content).Unloaded += delegate { unloaded++; };
                int measurements = UiGlyphs.TextInkMeasurements;
                for (int i = 0; i < 8; i++) { CloseCategory51(view); AdvanceFrames(120); view.OpenSettingsCategory("CustomSectionLabel"); AdvanceFrames(150); }
                Check(ReferenceEquals(view.SettingsCategoryScroll, appearance) && ReferenceEquals(appearance.Content, content) && loaded == 0 && unloaded == 0,
                    "连续八次开关复用原页和滚动容器，内容不重新 Loaded/Unloaded");
                Check(UiGlyphs.TextInkMeasurements == measurements, "相同页面反复开关不重复计算按钮文字轮廓");
                view.OpenSettingsCategory("BasicSectionLabel"); AdvanceFrames(150); view.OpenSettingsCategory("CustomSectionLabel"); AdvanceFrames(150);
                Check(ReferenceEquals(view.SettingsCategoryScroll, appearance) && ReferenceEquals(appearance.Content, content) && loaded == 0 && unloaded == 0,
                    "跨分类返回也不重新挂载原页");
                CheckBox reduce = view.Control<CheckBox>("ReduceMotionToggle"); reduce.IsChecked = true;
                reduce.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Check(state.ReduceMotion && !view.MotionEnabled && settingsChanges == 1 && !surface.HasAnimatedProperties,
                    "减少动画开关即时取消小窗动画并走设置保存事件，不改系统开关");
                CloseCategory51(view); Check(!view.CategoryDialogOpen && view.SettingsCategoryBackdrop.Visibility == Visibility.Hidden,
                    "减少动画时立即关闭，不等动画完成，保留布局缓存");
                view.SettingsOpen = false;
                FrameworkElement main = view.Control<FrameworkElement>("MainPanel");
                Check(main.Visibility == Visibility.Visible && main.Opacity == 1 && !main.HasAnimatedProperties,
                    "减少动画时返回主页立即到位");
                view.SettingsOpen = true;
                view.OpenSettingsCategory("BasicSectionLabel"); Pump();
                Check(view.CategoryDialogOpen && !surface.HasAnimatedProperties && surface.CacheMode == null,
                    "减少动画时小窗立即显示且无位图缓存");
                CheckBox toggle = view.Control<CheckBox>("DesktopToggle"); toggle.ApplyTemplate(); toggle.IsChecked = false; toggle.IsChecked = true;
                FrameworkElement knob = (FrameworkElement)toggle.Template.FindName("Knob", toggle);
                Check(Math.Abs(knob.RenderTransform.Value.OffsetX - 14) < .01 && !knob.RenderTransform.HasAnimatedProperties,
                    "减少动画时开关直接到位，不留下动画时钟");
                view.ShowToast("减少动画测试"); Check(!view.Control<Border>("ToastSurface").HasAnimatedProperties,
                    "减少动画时短提示不播放过渡");
                view.OpenSettingsCategory("CustomSectionLabel"); reduce.IsChecked = false; reduce.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                CloseCategory51(view); view.OpenSettingsCategory("ManagementLabel"); AdvanceFrames(200);
                Check(view.CategoryDialogOpen, "关闭动画中切到其他分类，旧动画不能关掉新窗口");
                view.OpenRecentlyDeleted(); object dynamicRows = view.SettingsCategoryScroll.Content;
                CloseCategory51(view); AdvanceFrames(130); view.OpenSettingsCategory("ManagementLabel"); AdvanceFrames(160);
                Check(!ReferenceEquals(view.SettingsCategoryScroll.Content, dynamicRows) &&
                    ((StackPanel)view.SettingsCategoryScroll.Content).Children.Contains(view.Control<Button>("CheckUpdatesButton")),
                    "动态历史页关闭后释放，管理主页内容没有被替换丢失");
                view.OpenSettingsCategory("CustomSectionLabel"); AdvanceFrames(180);
                view.ExpireToastForTest();
                Render(view, Path.Combine(directory, "v151-appearance-motion.png"));
                view.Window.Width = 320; view.Window.Height = 360; state.DarkMode = true; state.Language = "en-US";
                view.RefreshImportedState(); view.SettingsOpen = true; view.OpenSettingsCategory("CustomSectionLabel"); AdvanceFrames(180);
                view.SettingsCategoryScroll.ScrollToEnd(); Pump(); Render(view, Path.Combine(directory, "v151-motion-min-dark.png"));
                Check(view.Control<CheckBox>("ReduceMotionToggle").Content.ToString() == "Reduce motion", "减少动画选项支持英文及最小窗口滚动");
            }
            finally { view.Window.Close(); }
        }
    }
}

