using System;
using System.Threading;
using System.Threading.Tasks;

namespace DesktopTodo
{
    // Authenticated long-lived change notification on the existing TCP port.
    // No reverse connection or new firewall rule is required. A heartbeat carries
    // only the revision; unchanged waits never allocate the task snapshot.
    internal sealed partial class LanService
    {
        internal const int WatchHeartbeatMilliseconds = 15000;
        private readonly object changeGate = new object();
        private TaskCompletionSource<int> nextChange = NewSignal();
        private int watchers;
        internal int WatcherCount { get { return Volatile.Read(ref watchers); } }
        private static TaskCompletionSource<int> NewSignal()
        { return new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously); }
        internal void PublishChange()
        {
            TaskCompletionSource<int> signal;
            lock (changeGate) { signal = nextChange; nextChange = NewSignal(); }
            signal.TrySetResult(0);
        }
        private async Task<LanResponse> Watch(LanRequest request)
        {
            if (Interlocked.Increment(ref watchers) > 16)
            { Interlocked.Decrement(ref watchers); return LanResponse.Fail("变更通知连接过多，请稍后重试。"); }
            try
            {
                Task signal; lock (changeGate) signal = nextChange.Task;
                LanResponse response = requestHandler(request);
                if (response == null || !response.Success || !response.SupportsWatch) return response ?? LanResponse.Fail("没有收到响应。");
                if (request.KnownRevisionPlusOne > 0 && response.Revision == request.KnownRevisionPlusOne - 1)
                {
                    if (!disposed)
                        using (CancellationTokenSource heartbeat = new CancellationTokenSource())
                        {
                            await Task.WhenAny(signal, Task.Delay(WatchHeartbeatMilliseconds, heartbeat.Token)).ConfigureAwait(false);
                            heartbeat.Cancel();
                        }
                    if (disposed) return LanResponse.Fail("局域网共享已关闭。");
                    // Credentials can be revoked while waiting. Reauthenticate
                    // before disclosing even the current revision.
                    response = requestHandler(request);
                }
                return response;
            }
            finally { Interlocked.Decrement(ref watchers); }
        }
    }
}
