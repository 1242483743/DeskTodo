using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace DesktopTodo
{
    internal static class UpdateDownload
    {
        internal const long MaximumInstallerBytes = 64 * 1024 * 1024;
        private const string DownloadRoot = "https://gitee.com/mmmmatt/desk-todo/releases/download/";

        internal static string ExpectedHash(string text, string filename)
        {
            string found = null;
            foreach (string line in text.Split('\n'))
            {
                Match match = Regex.Match(line.Trim(), @"^([a-fA-F0-9]{64})\s+\*?(.+)$");
                if (!match.Success || match.Groups[2].Value != filename) continue;
                if (found != null) throw new InvalidDataException("安装包校验记录重复。");
                found = match.Groups[1].Value.ToUpperInvariant();
            }
            if (found == null) throw new InvalidDataException("发行版缺少安装包的 SHA-256 校验记录。");
            return found;
        }

        internal static void VerifyInstaller(string path, string expectedHash, Version version)
        {
            using (FileStream file = File.OpenRead(path))
            using (SHA256 sha = SHA256.Create())
            {
                if (file.Length < 2 || file.Length > MaximumInstallerBytes || file.ReadByte() != 'M' || file.ReadByte() != 'Z')
                    throw new InvalidDataException("下载内容不是有效的 Windows 安装包。");
                file.Position = 0;
                string actual = BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "");
                if (!String.Equals(actual, expectedHash, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("安装包校验失败，请重新下载。");
            }
            FileVersionInfo info = FileVersionInfo.GetVersionInfo(path);
            Version actualVersion = new Version(info.FileMajorPart, info.FileMinorPart, Math.Max(0, info.FileBuildPart), Math.Max(0, info.FilePrivatePart));
            if (actualVersion != version) throw new InvalidDataException("安装包版本与发行版信息不一致。");
        }

        private static void Transfer(string url, Stream destination, long limit, CancellationToken token, Action<long, long> progress)
        {
            token.ThrowIfCancellationRequested();
            HttpWebRequest request = (HttpWebRequest)WebRequest.Create(url);
            request.UserAgent = "DeskTodo-Updater";
            request.Timeout = 15000; request.ReadWriteTimeout = 15000;
            using (token.Register(request.Abort))
            {
                try
                {
                    using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
                    {
                        Uri final = response.ResponseUri;
                        if (final.Scheme != "https" || final.Port != 443 || final.UserInfo.Length != 0 ||
                            (final.Host != "gitee.com" && final.Host != "foruda.gitee.com"))
                            throw new InvalidDataException("更新下载跳转到了未认可的地址。");
                        if (response.ContentLength > limit) throw new InvalidDataException("更新文件超过大小限制。");
                        using (Stream source = response.GetResponseStream())
                        {
                            byte[] buffer = new byte[32768]; long total = 0; int count;
                            while ((count = source.Read(buffer, 0, buffer.Length)) > 0)
                            {
                                token.ThrowIfCancellationRequested();
                                total += count;
                                if (total > limit) throw new InvalidDataException("更新文件超过大小限制。");
                                destination.Write(buffer, 0, count);
                                if (progress != null) progress(total, response.ContentLength);
                            }
                            if (response.ContentLength >= 0 && total != response.ContentLength)
                                throw new InvalidDataException("更新文件下载不完整。");
                        }
                    }
                }
                catch (WebException)
                {
                    token.ThrowIfCancellationRequested();
                    throw;
                }
            }
        }

        internal static string Fetch(ReleaseInfo release, string directory, CancellationToken token, Action<long, long> progress)
        {
            if (release == null || release.Version == null) throw new InvalidDataException("更新版本无效。");
            string filename = "DeskTodo-Setup-" + release.Tag + ".exe";
            string root = DownloadRoot + release.Tag + "/";
            string expected;
            using (MemoryStream checksum = new MemoryStream())
            {
                Transfer(root + "SHA256SUMS.txt", checksum, 128 * 1024, token, null);
                expected = ExpectedHash(Encoding.UTF8.GetString(checksum.ToArray()), filename);
            }
            Directory.CreateDirectory(directory);
            string partial = Path.Combine(directory, filename + ".part");
            string final = Path.Combine(directory, filename);
            try
            {
                using (FileStream output = new FileStream(partial, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    Transfer(root + filename, output, MaximumInstallerBytes, token, progress);
                token.ThrowIfCancellationRequested();
                VerifyInstaller(partial, expected, release.Version);
                token.ThrowIfCancellationRequested();
                File.Move(partial, final);
                return final;
            }
            finally { if (File.Exists(partial)) File.Delete(partial); }
        }
    }

    public sealed partial class TodoWindow
    {
        internal Func<string, bool> InstallUpdate;
        internal Func<ReleaseInfo, string, CancellationToken, Action<long, long>, string> FetchInstaller = UpdateDownload.Fetch;
        private CancellationTokenSource updateDownloadCancellation;

        private void CancelUpdateDownload()
        {
            if (updateDownloadCancellation != null) updateDownloadCancellation.Cancel();
        }

        private async void DownloadUpdate(ReleaseInfo release)
        {
            if (updateDownloadCancellation != null) return;
            if (release.Version < new Version(1, 57, 0, 0))
            {
                ShowNotice(L("更新包暂不可用", "Update unavailable"), L("此发行版的安装器不支持自动更新，请等待 v1.57 或更新版本发布。", "Automatic updating requires an installer from v1.57 or later."));
                return;
            }
            ShowConfirmation(L("正在下载 ", "Downloading ") + release.Tag,
                L("正在连接下载源…", "Connecting…"), L("取消下载", "Cancel download"), delegate { });
            Control<Button>("ConfirmCancelButton").Visibility = Visibility.Collapsed;
            CancellationTokenSource cancellation = new CancellationTokenSource();
            updateDownloadCancellation = cancellation;
            EventHandler closed = delegate { cancellation.Cancel(); };
            Window.Closed += closed;
            updateChecking = true; updateButton.IsEnabled = false;
            Stopwatch progressClock = Stopwatch.StartNew();
            string directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "DesktopTodo", "updates", release.Tag + "-" + Guid.NewGuid().ToString("N"));
            try
            {
                string installer = await Task.Run(delegate
                {
                    return FetchInstaller(release, directory, cancellation.Token, delegate(long received, long total)
                    {
                        if (progressClock.ElapsedMilliseconds < 120) return;
                        progressClock.Restart();
                        string progress = total > 0 ? (100.0 * received / total).ToString("0", CultureInfo.InvariantCulture) + "% · " : "";
                        progress += (received / 1048576.0).ToString("0.0", CultureInfo.InvariantCulture) + " MB";
                        if (total > 0) progress += " / " + (total / 1048576.0).ToString("0.0", CultureInfo.InvariantCulture) + " MB";
                        if (Window.Dispatcher.HasShutdownStarted) return;
                        Window.Dispatcher.BeginInvoke(new Action(delegate
                        {
                            if (!featureWindowClosed && updateDownloadCancellation == cancellation && !cancellation.IsCancellationRequested)
                                Control<TextBlock>("ConfirmBody").Text = progress + L("\n下载完成后将自动校验、保存并更新。", "\nThe installer will be verified, then your tasks saved before updating.");
                        }));
                    });
                });
                cancellation.Token.ThrowIfCancellationRequested();
                updateDownloadCancellation = null;
                if (featureWindowClosed) return;
                CloseOverlay();
                if (InstallUpdate == null || !InstallUpdate(installer))
                    throw new IOException(L("无法完成保存或启动安装，请重试。", "Could not save or start the installer. Please retry."));
            }
            catch (OperationCanceledException)
            {
                if (!featureWindowClosed) ShowToast(L("已取消更新下载", "Update download cancelled"));
            }
            catch (Exception error)
            {
                updateDownloadCancellation = null;
                if (!featureWindowClosed)
                    ShowConfirmation(L("更新未完成", "Update not completed"), error.Message, L("重试", "Retry"), delegate { DownloadUpdate(release); });
            }
            finally
            {
                if (updateDownloadCancellation == cancellation) updateDownloadCancellation = null;
                Window.Closed -= closed;
                cancellation.Dispose();
                updateChecking = false;
                if (!featureWindowClosed) updateButton.IsEnabled = true;
            }
        }
    }
}
