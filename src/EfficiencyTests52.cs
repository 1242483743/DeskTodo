using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using System.Reflection;

namespace DesktopTodo
{
    internal static partial class Tests
    {
        private static void CheckEfficiency52(Application app, string fixture, string directory)
        {
            DateTime now = DateTime.UtcNow;
            AppState reminders = new AppState();
            for (int i = 0; i < 800; i++)
            {
                TodoItem item = reminders.Add("调度演示 " + i); item.CreatedAt = now.AddMinutes(i % 11).Ticks;
                item.SortOrder = i % 17; item.Pinned = i % 7 == 0;
                if (i % 3 == 0) { item.ReminderIntervalMinutes = 1; item.LastIntervalReminderAt = now.AddMinutes(-2).Ticks; }
                if (i % 5 == 0) item.CompletedAt = now.Ticks;
                if (i % 11 == 0) item.Deleted = true;
            }
            foreach (string sort in new[] { "Ascending", "Descending", "Manual" })
            {
                reminders.PendingSort = sort; ReminderDue due;
                TodoItem expected = reminders.Pending.FirstOrDefault(i => ReminderScheduler.Due(i, now.ToLocalTime(), now).Any);
                Check(ReferenceEquals(expected, ReminderScheduler.FirstDue(reminders, now.ToLocalTime(), now, out due)) && due.Any,
                    "无整表排序提醒扫描保留同时到期的" + sort + "顺序");
            }
            foreach (TodoItem item in reminders.Items) { item.ReminderIntervalMinutes = 0; item.ReminderSnoozeUntil = 0; }
            ReminderDue noDue;
            Check(ReminderScheduler.FirstDue(reminders, now.ToLocalTime(), now, out noDue) == null && !noDue.Any, "无提醒的历史事项不会产生到期候选");
            CheckQuietStatus52(app, fixture, directory);
            CheckViewport52(fixture, directory);
            CheckRemoteViewport52(fixture);
            CheckChangeProtocol52();
            CheckAdminChanges52(fixture);
        }
        private static void CheckQuietStatus52(Application app, string fixture, string directory)
        {
            Window host = new Window { Width = 1000, Height = 850, ShowInTaskbar = false };
            IntPtr previous = Native.TestSurface; Controller controller = null;
            try
            {
                host.Show(); Native.TestSurface = new WindowInteropHelper(host).Handle;
                AppState state = new AppState { Language = "zh-CN", DesktopMode = false, HideTray = true };
                state.Add("安静保存演示");
                controller = new Controller(app, new Storage(Path.Combine(fixture, "quiet52")), state, true);
                controller.Start(); AdvanceFrames(100); TodoWindow view = controller.CurrentUi;
                int before = view.StatusRefreshes;
                for (int i = 0; i < 12; i++) controller.Tick();
                Check(before == view.StatusRefreshes, "十二次无变化维护不刷新界面状态，仍保留维护和提醒检查");
                view.IsSaved = true; view.IsSavePending = false; view.RefreshStatus();
                Check(((FrameworkElement)view.Control<TextBlock>("StatusLabel").Parent).Visibility == Visibility.Collapsed,
                    "正常保存时隐藏常驻自动保存文字和圆点，保留进度数字");
                view.IsSaved = false; view.IsSavePending = true; view.RefreshStatus();
                Check(((FrameworkElement)view.Control<TextBlock>("StatusLabel").Parent).Visibility == Visibility.Collapsed,
                    "短暂后台保存不反复闪现提示");
                view.IsSavePending = false; view.SaveError = "QA 模拟写入被拒绝"; view.RefreshStatus();
                Check(view.Control<TextBlock>("StatusLabel").Text.Contains("保存失败") &&
                    ((FrameworkElement)view.Control<TextBlock>("StatusLabel").Parent).Visibility == Visibility.Visible,
                    "保存失败持续显示未落盘警告，不因正常提示精简而掩盖错误");
                Render(view, Path.Combine(directory, "v152-save-error.png"));
                view.Window.Hide(); before = view.StatusRefreshes;
                view.IsSaved = true; view.RefreshStatus(); controller.Tick();
                Check(view.StatusRefreshes == before, "窗口隐藏时推迟不可见状态控件更新");
                view.Window.Show(); Pump();
                Check(view.StatusRefreshes > before && ((FrameworkElement)view.Control<TextBlock>("StatusLabel").Parent).Visibility == Visibility.Collapsed,
                    "恢复窗口后立即反映保存成功，不保留旧警告");
                Render(view, Path.Combine(directory, "v152-quiet-footer.png"));
            }
            finally
            {
                if (controller != null) { controller.Dispose(); controller.CurrentUi.Window.Close(); }
                Native.TestSurface = previous; host.Close();
            }
        }
        private static void CheckViewport52(string fixture, string directory)
        {
            AppState state = new AppState { Language = "zh-CN", DesktopMode = false, Locked = false, Width = 480, Height = 740 };
            TodoGroup a = new TodoGroup { Id = "a52", Name = "第一组", SortOrder = 0 }, b = new TodoGroup { Id = "b52", Name = "第二组", SortOrder = 1 }, c = new TodoGroup { Id = "c52", Name = "批量组", SortOrder = 2 };
            state.Groups.Add(a); state.Groups.Add(b); state.Groups.Add(c);
            for (int i = 0; i < 600; i++) state.Add("按需显示演示 " + i + (i % 19 == 0 ? "\n" + new string('长', 36) : ""), i == 0 ? a.Id : i == 1 ? b.Id : c.Id);
            TodoWindow view = new TodoWindow(state);
            try
            {
                view.Window.Show(); view.InitializeNative(true, false, IntPtr.Zero); AdvanceFrames(250);
                StackPanel panel = view.Control<StackPanel>("PendingList"); ScrollViewer scroll = view.Control<ScrollViewer>("PendingScroll");
                ViewportTaskRow[] slots = panel.Children.OfType<ViewportTaskRow>().ToArray();
                Check(slots.Length == 600 && view.RealizedPendingRows > 0 && view.RealizedPendingRows < 80,
                    "600条待办保留轻量位置，只创建视口附近的完整控件");
                Check(slots[0].Body != null && slots[599].Body == null, "屏外尾部未提前创建复选框和菜单");
                double height = slots[0].ActualHeight; slots[0].Recycle(); view.Window.UpdateLayout();
                Check(Math.Abs(slots[0].ActualHeight - height) < .5, "回收多行事项保留准确占位高度，不压缩滚动布局");
                slots[0].Realize(); AdvanceFrames(60);
                Point start = slots[0].TranslatePoint(new Point(65, 18), panel), target = slots[1].TranslatePoint(new Point(65, slots[1].ActualHeight - 2), panel);
                TodoItem moving = (TodoItem)slots[0].Tag;
                view.BeginTaskDragForTest(slots[0], start); view.EndTaskDragForTest(target, true); AdvanceFrames(140);
                Check(moving.GroupId == b.Id && state.Items.Count == 600, "按需加载行沿用主页拖放，可跨组移动且不丢事项");
                scroll.ScrollToEnd(); AdvanceFrames(250);
                ViewportTaskRow tail = panel.Children.OfType<ViewportTaskRow>().Last();
                Check(tail.Body != null && view.RealizedPendingRows < 80, "滚动到底部按需显示尾项并回收顶部完整控件");
                view.Window.Width = 360; view.Window.Height = 600; AdvanceFrames(200);
                Check(view.RealizedPendingRows > 0 && view.RealizedPendingRows < 80, "窄窗口重测多行高度，控件数量仍受视口约束");
                view.Control<TextBox>("SearchInput").Text = "按需显示演示 599"; view.ApplySearch(); AdvanceFrames(160);
                ViewportTaskRow match = panel.Children.OfType<ViewportTaskRow>().Single();
                Check(match.Body != null && ((TodoItem)match.Tag).Text.Contains("599"), "搜索覆盖未创建控件的尾项");
                CheckBox check = match.Body.Children.OfType<CheckBox>().Single(); check.IsChecked = true; check.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); Pump();
                Check(state.Items.Last().IsCompleted, "滚出后重新创建的行勾选仍操作正确数据");
                view.Control<TextBox>("SearchInput").Clear(); view.ApplySearch(); AdvanceFrames(160);
                Render(view, Path.Combine(directory, "v152-viewport.png"));
            }
            finally { view.Window.Close(); }
        }
        private static void CheckChangeProtocol52()
        {
            long revision = 0; bool permitted = true; int snapshots = 0;
            using (LanService service = new LanService(delegate { return new LanPeer { DisplayName = "QA" }; }, delegate(LanRequest request)
            {
                if (!permitted || request.AccessCode != "QA52CODE") return LanResponse.Fail("管理口令不正确。");
                if (request.Operation == "watch") return new LanResponse { Success = true, SupportsWatch = true, Revision = Interlocked.Read(ref revision) };
                Interlocked.Increment(ref snapshots); return new LanResponse { Success = true, Snapshot = new LanSnapshot { Revision = Interlocked.Read(ref revision) } };
            }, null, 0))
            {
                LanPeer peer = new LanPeer { Address = "127.0.0.1", Port = service.Port };
                Check(!LanService.Send(peer, new LanRequest { Operation = "watch", AccessCode = "wrong" }).Success, "变更通知先验证管理口令，不泄露版本");
                LanResponse[] replies = new LanResponse[2]; ManualResetEvent[] completed = { new ManualResetEvent(false), new ManualResetEvent(false) };
                for (int i = 0; i < 2; i++) { int index = i; ThreadPool.QueueUserWorkItem(delegate
                { replies[index] = LanService.Send(peer, new LanRequest { Operation = "watch", AccessCode = "QA52CODE", KnownRevisionPlusOne = 1 }); completed[index].Set(); }); }
                Check(PumpUntil(delegate { return service.WatcherCount == 2; }, 3000), "两位管理员可同时等待变更通知");
                AdvanceFrames(220);
                Check(!completed[0].WaitOne(0) && !completed[1].WaitOne(0) && snapshots == 0, "没有修改时保持等待，不反复查询或生成待办快照");
                Interlocked.Increment(ref revision); service.PublishChange();
                Check(PumpUntil(delegate { return completed.All(e => e.WaitOne(0)); }, 2500) && replies.All(r => r.Success && r.Revision == 1 && r.Snapshot == null),
                    "一次修改同时唤醒两位管理员，只发送变更版本通知");
                Check(LanService.Send(peer, new LanRequest { Operation = "snapshot", AccessCode = "QA52CODE" }).Snapshot.Revision == 1,
                    "管理员收到通知后仍通过已鉴权快照补同步");
                ManualResetEvent revoked = new ManualResetEvent(false); LanResponse revokedReply = null;
                ThreadPool.QueueUserWorkItem(delegate { revokedReply = LanService.Send(peer, new LanRequest { Operation = "watch", AccessCode = "QA52CODE", KnownRevisionPlusOne = 2 }); revoked.Set(); });
                Check(PumpUntil(delegate { return service.WatcherCount == 1; }, 3000), "第二轮订阅建立，无快速空转");
                permitted = false; service.PublishChange();
                Check(PumpUntil(delegate { return revoked.WaitOne(0); }, 2500) && !revokedReply.Success, "等待期间口令被撤销，唤醒后重新鉴权并拒绝通知");
                permitted = true;
                ManualResetEvent heartbeat = new ManualResetEvent(false); LanResponse heartbeatReply = null;
                ThreadPool.QueueUserWorkItem(delegate { heartbeatReply = LanService.Send(peer, new LanRequest { Operation = "watch", AccessCode = "QA52CODE", KnownRevisionPlusOne = 2 }); heartbeat.Set(); });
                Check(PumpUntil(delegate { return heartbeat.WaitOne(0); }, LanService.WatchHeartbeatMilliseconds + 4000) && heartbeatReply.Success && heartbeatReply.Revision == 1 && snapshots == 1,
                    "低频心跳只返回版本，不返回或重建未变化清单");
                foreach (ManualResetEvent item in completed) item.Dispose(); revoked.Dispose(); heartbeat.Dispose();
            }
        }
        private static void CheckRemoteViewport52(string fixture)
        {
            using (LanAdminWindow admin = new LanAdminWindow(new AppState { Language = "zh-CN" }, Path.Combine(fixture, "large-admin52")))
            {
                admin.LoadPeersForTest(new[] { new LanPeer { InstanceId = "large52", DisplayName = "大清单演示" } }, true);
                admin.UserList.SelectedIndex = 0;
                LanSnapshot snapshot = new LanSnapshot { Revision = 1 };
                snapshot.Groups.Add(new LanGroupInfo { Id = "remote52", Name = "远程组" });
                for (int i = 0; i < 600; i++) snapshot.Tasks.Add(new LanTaskInfo { Id = "remote" + i, Text = "远程按需显示 " + i, GroupId = "remote52", CreatedAt = DateTime.UtcNow.Ticks + i });
                admin.ApplySnapshotForTest(snapshot); admin.Window.Show(); AdvanceFrames(200);
                ViewportTaskRow[] slots = admin.PendingRows.Children.OfType<ViewportTaskRow>().ToArray();
                Check(slots.Length == 600 && slots.Count(r => r.Body != null) > 0 && slots.Count(r => r.Body != null) < 100,
                    "管理员600条远程事项也只创建视口附近完整控件");
                Grid heading = admin.PendingRows.Children.OfType<Grid>().First(r => !(r.Tag is LanTaskInfo));
                LanSnapshot next = LanJson.Read<LanSnapshot>(LanJson.Write(snapshot)); next.Revision = 2; next.Tasks[20].Text += " 修改";
                int unloads = 0; slots[0].Unloaded += delegate { unloads++; };
                admin.ApplySnapshotForTest(next); AdvanceFrames(80);
                Check(ReferenceEquals(heading, admin.PendingRows.Children.OfType<Grid>().First(r => !(r.Tag is LanTaskInfo))) &&
                    admin.PendingRows.Children.Contains(slots[0]) && unloads == 0,
                    "远程一条修改只替换变化行，未变化分组标题及事项不卸载");
                DependencyObject node = admin.PendingRows;
                while (node != null && !(node is ScrollViewer)) node = VisualTreeHelper.GetParent(node);
                ((ScrollViewer)node).ScrollToEnd(); AdvanceFrames(200);
                Check(admin.PendingRows.Children.OfType<ViewportTaskRow>().Last().Body != null && slots[0].Body == null,
                    "远程滚动尾部可用，顶部控件回收但数据仍保留");
            }
        }
        private static void CheckAdminChanges52(string fixture)
        {
            AppState state = new AppState { Language = "zh-CN" };
            using (LanAdminWindow admin = new LanAdminWindow(state, Path.Combine(fixture, "watch-admin52")))
            {
                LanPeer peer = new LanPeer { Address = "127.0.0.1", Port = 1, InstanceId = "notify52", DisplayName = "通知演示", Version = "1.52" };
                int snapshots = 0, watches = 0, failNext = 0; long revision = 1;
                admin.SendForTest = delegate(LanPeer target, LanRequest request)
                {
                    if (request.Operation == "watch") { Interlocked.Increment(ref watches); Thread.Sleep(300); if (Interlocked.Exchange(ref failNext, 0) == 1) return LanResponse.Fail("模拟连接中断"); return new LanResponse { Success = true, SupportsWatch = true, Revision = Interlocked.Read(ref revision) }; }
                    Interlocked.Increment(ref snapshots); return new LanResponse { Success = true, Snapshot = new LanSnapshot { Revision = Interlocked.Read(ref revision) } };
                };
                admin.LoadPeersForTest(new[] { peer }); admin.UserList.SelectedIndex = 0; admin.CodeInput.Text = "QA52CODE"; admin.Window.Show();
                admin.ConnectButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Check(PumpUntil(delegate { return Volatile.Read(ref snapshots) == 1 && Volatile.Read(ref watches) > 0; }, 3000), "新版管理员初次同步后进入通知等待");
                AdvanceFrames(700); Check(snapshots == 1, "无变化的通知心跳不反复刷新快照或界面");
                DispatcherTimer retry = (DispatcherTimer)typeof(LanAdminWindow).GetField("refreshTimer", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(admin);
                Check(!retry.IsEnabled, "健康通知连接没有每秒刷新计时器，只等待网络变更");
                Interlocked.Increment(ref revision);
                Check(PumpUntil(delegate { return Volatile.Read(ref snapshots) >= 2; }, 3000), "通知版本改变才获取新快照");
                int beforeFailure = snapshots; Interlocked.Exchange(ref failNext, 1);
                Check(PumpUntil(delegate { return Volatile.Read(ref snapshots) > beforeFailure; }, 5000), "通知断线退避重连后补同步，没有遗失离线期间变化");
                admin.Window.WindowState = WindowState.Minimized; AdvanceFrames(350); int stopped = watches;
                AdvanceFrames(650); Check(stopped == watches, "最小化管理员停止订阅与后台刷新");
                int beforeRestore = snapshots; admin.Window.WindowState = WindowState.Normal;
                Check(PumpUntil(delegate { return Volatile.Read(ref snapshots) > beforeRestore; }, 3000), "恢复管理员先补同步，避免错过最小化期间的修改");
            }
            using (LanAdminWindow legacy = new LanAdminWindow(state, Path.Combine(fixture, "legacy-admin52")))
            {
                int watches = 0, reads = 0;
                legacy.SendForTest = delegate(LanPeer target, LanRequest request)
                { if (request.Operation == "watch") Interlocked.Increment(ref watches); Interlocked.Increment(ref reads); return new LanResponse { Success = true, Snapshot = new LanSnapshot { Revision = 1 } }; };
                legacy.LoadPeersForTest(new[] { new LanPeer { InstanceId = "legacy52", DisplayName = "旧版演示", Version = "1.51" } });
                legacy.UserList.SelectedIndex = 0; legacy.CodeInput.Text = "QA52CODE"; legacy.Window.Show();
                legacy.ConnectButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Check(PumpUntil(delegate { return Volatile.Read(ref reads) == 1; }, 3000), "旧版对端仍能先读取清单");
                AdvanceFrames(450);
                DispatcherTimer retry = (DispatcherTimer)typeof(LanAdminWindow).GetField("refreshTimer", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(legacy);
                Check(watches == 0 && reads == 1 && retry.IsEnabled && retry.Interval.TotalSeconds >= 10, "旧版兼容回退低频检查，不发送不支持的通知请求或高频空转");
            }
        }
    }
}
