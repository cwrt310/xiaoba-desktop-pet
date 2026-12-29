using System;
using System.IO;
using System.Net;
using System.Threading.Tasks;

namespace XiaobaDesktop
{
    // All state changes happen on the UI thread. Elapsed milliseconds are independent of clock adjustments.
    internal sealed class UpdateState
    {
        private long nextCheck = 15000;
        private Version offered;
        internal UpdateRelease Available { get; private set; }
        internal string Status { get; private set; }
        internal bool Busy { get; private set; }
        internal bool Pending { get; private set; }
        internal bool Installing { get; private set; }

        internal bool Due(bool enabled, long now) { return enabled && !Busy && now >= nextCheck; }

        internal void Configure(bool enabled, long now)
        {
            if (enabled) nextCheck = now;
            else Pending = false;
        }

        internal bool Begin(bool install)
        {
            if (Busy || (install && Available == null)) return false;
            Pending = false;
            Busy = true;
            Installing = install;
            Status = install ? "准备下载…" : "正在检查更新…";
            return true;
        }

        internal void Checked(UpdateRelease release, long now, bool remind)
        {
            Busy = false;
            Available = release;
            Status = release == null ? (Program.DisplayVersion.Contains("-preview.") ? "暂无更高的正式版，保留当前预览版" : "已是最新版") : "";
            Pending = remind && release != null && release.Version != offered;
            nextCheck = now + 24 * 60 * 60 * 1000;
        }

        internal void Seen()
        {
            Pending = false;
            if (Available != null) offered = Available.Version;
        }

        internal void Failed(string message, long now)
        {
            if (!Installing)
            {
                Available = null;
                nextCheck = now + 2 * 60 * 60 * 1000;
            }
            Busy = Installing = false;
            Status = message;
        }

        internal void Progress(int percent)
        {
            if (Installing) Status = percent == 100 ? "校验通过，准备重启…" : "正在下载 · " + percent + "%";
        }
    }

    internal sealed partial class PetWindow
    {
        private readonly UpdateState updates = new UpdateState();
        private UpdateSwap handoff;
        private string updateResult = UpdateSwap.Restart == null ? null :
            UpdateSwap.Restart[0] == "--updated" ? "已更新到 v" + Program.DisplayVersion : "更新未完成，已恢复原版";

        private void RefreshUpdate()
        {
            if (quick == null) return;
            var release = updates.Available;
            quick.RefreshUpdate(updates.Status, release == null ? null : release.Version.ToString(), updates.Busy);
        }

        private void PollUpdates(long now)
        {
            if (updates.Due(options.AutoUpdate, now)) CheckUpdate(false);
            if ((!updates.Pending && updateResult == null) || updates.Busy || reading || pressed ||
                bubble != null || recent != null || quick != null || Quiet || Focusing || context.Suppress) return;
            if (updateResult != null)
            {
                string result = updateResult;
                updateResult = null;
                ShowCard(RecentBubble.UpdateCard(result, "右键小巴，在偏好设置里查看版本。", null, Dismiss),
                    "小巴 · 更新结果", 10000);
            }
            else
            {
                updates.Seen();
                var release = updates.Available;
                var card = RecentBubble.UpdateCard("发现新版本 v" + release.Version,
                    "下载约 " + (release.Size / 1048576.0).ToString("0.#") + " MB，更新后自动重启。消息、记忆和设置会保留。",
                    delegate {
                        Dismiss();
                        if (updates.Available == release)
                        {
                            InstallUpdate();
                            OpenQuick(false);
                        }
                    }, Dismiss);
                ShowCard(card, "小巴 · 发现新版本", 25000);
            }
        }

        private async void CheckUpdate(bool manual)
        {
            if (!updates.Begin(false)) return;
            RefreshUpdate();
            try
            {
                var release = await Task.Run(() => UpdateFeed.Check(Program.Version, Program.DisplayVersion));
                if (closed) return;
                updates.Checked(release, clock.ElapsedMilliseconds, options.AutoUpdate || manual);
                if (quick != null) updates.Seen();
            }
            catch (Exception ex)
            {
                updates.Failed(ex is InvalidDataException ? "版本信息异常，请稍后重试" :
                    "暂时连不上 GitHub，请稍后重试", clock.ElapsedMilliseconds);
            }
            if (!closed) RefreshUpdate();
        }

        private async void InstallUpdate()
        {
            if (closed || !updates.Begin(true)) return;
            var release = updates.Available;
            updateResult = null;
            updates.Seen();
            RefreshUpdate();
            // The tray keeps reporting progress even if the quick menu loses focus.
            tray.Text = "小巴桌宠 · 准备更新";
            try
            {
                using (var swap = new UpdateSwap())
                {
                    IProgress<int> progress = new Progress<int>(delegate(int percent) {
                        if (closed || !updates.Installing) return;
                        updates.Progress(percent);
                        tray.Text = "小巴桌宠 · " + updates.Status;
                        RefreshUpdate();
                    });
                    await Task.Run(delegate {
                        string digest = UpdateFeed.Download(release, swap.Stage, progress.Report);
                        swap.Prepare(digest);
                    });
                    if (closed) return;
                    handoff = swap;
                    try { Close(); } // Closing first confirms any unsaved drafts.
                    finally { handoff = null; }
                    if (closed) return;
                    updates.Failed(updateResult ?? "已取消重启，草稿仍保留", clock.ElapsedMilliseconds);
                }
            }
            catch (Exception ex)
            {
                string reason = ex is UnauthorizedAccessException ? "请在可写文件夹内运行小巴" :
                    ex is InvalidDataException || ex is BadImageFormatException ? "更新包校验失败，请重新检查" :
                    ex is WebException || ex is TimeoutException ? "下载中断，请检查网络后重试" :
                    "无法准备更新，请检查空间和权限";
                updates.Failed(reason, clock.ElapsedMilliseconds);
                updateResult = reason;
            }
            if (closed) return;
            tray.Text = "小巴 · " + currentMood;
            RefreshUpdate();
        }
    }
}
