using System;
using System.Threading;
using System.Windows;

namespace DesktopTodo
{
    internal sealed partial class LanAdminWindow
    {
        private CancellationTokenSource changeCancellation;
        private bool watchingChanges, legacyChangePeer, changeNeeded, changeAuthFailed;
        private int changeFailures;
        private DateTime nextChangeAttempt;
        private int changeEpoch;
        private bool CanWatchChanges { get { return !disposed && !testDataMode && window.IsVisible && window.WindowState != WindowState.Minimized; } }
        private void StopChangeConnection()
        {
            refreshTimer.Stop();
            changeEpoch++; watchingChanges = false;
            if (changeCancellation != null) { changeCancellation.Cancel(); changeCancellation.Dispose(); changeCancellation = null; }
        }
        private void ChangeVisibility()
        {
            if (!CanWatchChanges) { StopChangeConnection(); changeNeeded = true; return; }
            nextChangeAttempt = DateTime.MinValue; changeNeeded = true; MaintainChangeConnection();
        }
        private void RetryChangesLater()
        {
            changeFailures = Math.Min(5, changeFailures + 1);
            nextChangeAttempt = DateTime.UtcNow.AddSeconds(Math.Min(30, Math.Pow(2, changeFailures)));
            ScheduleChangeCheck((nextChangeAttempt - DateTime.UtcNow).TotalSeconds);
        }
        private void ScheduleChangeCheck(double seconds)
        {
            if (!CanWatchChanges) return;
            refreshTimer.Stop(); refreshTimer.Interval = TimeSpan.FromSeconds(Math.Max(.25, seconds)); refreshTimer.Start();
        }
        private void MarkChangeFailure(string error)
        {
            changeAuthFailed = error != null && (error.Contains("管理口令不正确") || error.Contains("未开启局域网管理"));
            if (!changeAuthFailed) RetryChangesLater();
        }
        private void MaintainChangeConnection()
        {
            if (!CanWatchChanges || selectedPeer == null || String.IsNullOrWhiteSpace(code.Text) || working || watchingChanges || changeAuthFailed) return;
            if (UiDrag.IsActive) { ScheduleChangeCheck(.25); return; }
            if (DateTime.UtcNow < nextChangeAttempt) { ScheduleChangeCheck((nextChangeAttempt - DateTime.UtcNow).TotalSeconds); return; }
            if (changeNeeded || snapshot == null || legacyChangePeer)
            {
                nextChangeAttempt = DateTime.UtcNow.AddSeconds(15);
                RefreshRemote(false); return;
            }
            watchingChanges = true;
            int epoch = changeEpoch; LanPeer peer = selectedPeer; string access = code.Text.Trim(); long known = revision;
            CancellationTokenSource cancellation = new CancellationTokenSource(); changeCancellation = cancellation;
            CancellationToken token = cancellation.Token;
            ThreadPool.QueueUserWorkItem(delegate
            {
                LanResponse response;
                try
                {
                    LanRequest request = new LanRequest { Operation = "watch", AccessCode = access, KnownRevisionPlusOne = known + 1 };
                    response = SendForTest == null ? LanService.Send(peer, request, token) : SendForTest(peer, request);
                }
                catch (Exception error) { response = LanResponse.Fail("变更通知断开：" + error.Message); }
                if (token.IsCancellationRequested) return;
                Post(delegate
                {
                    if (epoch != changeEpoch || selectedPeer != peer || token.IsCancellationRequested) return;
                    watchingChanges = false; changeCancellation = null; cancellation.Dispose();
                    if (code.Text.Trim() != access) { changeNeeded = true; MaintainChangeConnection(); return; }
                    if (response == null || !response.Success)
                    {
                        // Older peers reject watch. Use authenticated revision polls
                        // only every 15s, not the old 1.2s full refresh loop.
                        if (response != null && response.Error != null && (response.Error.Contains("不支持") || response.Error.Contains("这条待办已不存在")))
                        { legacyChangePeer = true; nextChangeAttempt = DateTime.UtcNow.AddSeconds(15); ScheduleChangeCheck(15); }
                        else { changeNeeded = true; status.Text = "连接中断，正在等待重连…"; MarkChangeFailure(response == null ? null : response.Error); }
                        return;
                    }
                    if (!response.SupportsWatch) { legacyChangePeer = true; nextChangeAttempt = DateTime.UtcNow.AddSeconds(15); ScheduleChangeCheck(15); return; }
                    changeFailures = 0;
                    if (response.Revision != revision) changeNeeded = true;
                    MaintainChangeConnection();
                });
            });
        }
    }
}
