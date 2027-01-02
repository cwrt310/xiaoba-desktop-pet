using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;

namespace XiaobaDesktop
{
    internal sealed partial class CompanionWindow
    {
        private ChatBridge chat;
        private bool choosingChats, digestAttention;
        private string displayedStatus;
        private string quietSummary, quietSummaryEnglish;
        private bool hasUnread;
        private void RefreshChatLanguage()
        {
            displayedStatus=null;
            UpdateChatControls();
            if (quietSummary!=null) ShowDigestSummary();
        }
        private void InitChat(ChatBridge bridge)
        {
            chat = bridge;
            foreach (var name in new[] { "ChatQQ", "ChatWeChat", "ChatPhone" })
                Part<CheckBox>(name).Click += delegate { ApplySources(); };
            ClickOn("RetryChat", ApplySources);
            ClickOn("OpenDigest", delegate { OpenMessages("", true, digestAttention); });
            ClickOn("NotificationPrivacy", delegate {
                try
                {
                    Process.Start(new ProcessStartInfo("ms-settings:privacy-notifications") { UseShellExecute = true });
                }
                catch (Win32Exception)
                {
                    MessageBox.Show(this, "请在 Windows 设置的「隐私与安全性」中打开「通知」。", "通知权限");
                }
            });
            UpdateChatControls();
        }

        private async void ApplySources()
        {
            if (choosingChats || chat.Configuring) return;
            choosingChats = true;
            try
            {
                var pending = chat.ConfigureAsync(Part<CheckBox>("ChatQQ").IsChecked == true,
                    Part<CheckBox>("ChatWeChat").IsChecked == true, Part<CheckBox>("ChatPhone").IsChecked == true);
                UpdateChatControls();
                await pending;
            }
            finally
            {
                choosingChats = false;
                if (!closed) UpdateChatControls();
            }
        }

        private void UpdateChatControls()
        {
            bool busy = choosingChats || chat.Configuring;
            var qq = Part<CheckBox>("ChatQQ");
            var wechat = Part<CheckBox>("ChatWeChat");
            var phone = Part<CheckBox>("ChatPhone");
            qq.IsEnabled = wechat.IsEnabled = !busy;
            phone.IsEnabled = chat.Enabled && !busy;
            if (!busy)
            {
                qq.IsChecked = chat.QQ;
                wechat.IsChecked = chat.WeChat;
                phone.IsChecked = chat.Phone;
            }
            ShowPart("RetryChat", !busy && chat.Failed && chat.Enabled);
            if (displayedStatus == chat.Status) return;
            displayedStatus = chat.Status;
            string english=displayedStatus;
            switch (displayedStatus)
            {
                case "尚未接入 · 开启后只接收新的系统通知": english="Disconnected. Only new system notifications will be received."; break;
                case "正在检查 Windows 通知权限…": english="Checking Windows notification permissions…"; break;
                case "正在连接 Windows 通知中心…": english="Connecting to Windows Notification Center…"; break;
                case "已断开 · 不再读取系统通知": english="Disconnected. System notifications are no longer read."; break;
                case "请在 Windows 中允许通知访问…": english="Allow notification access in Windows…"; break;
                default:
                    if (displayedStatus.StartsWith("已连接 · 通知中心现有 ",StringComparison.Ordinal))
                        english=displayedStatus.Replace("已连接 · 通知中心现有 ","Connected · ").Replace("微信","WeChat")
                            .Replace(" 条、"," · ").Replace(" 条","");
                    break;
            }
            Label("ChatStatus",L(displayedStatus,english));
            Part<TextBlock>("ChatStatus").Foreground = Tone(chat.Failed ? "Gold" : "Link");
            Part<Border>("ChatStatusCard").Background = Tone(chat.Failed ? "GoldFill" : "Soft");
        }

        private void ShowUnreadDigest(Briefing report)
        {
            digestAttention = report.Attention > 0;
            hasUnread=report.Unread > 0 || report.Incomplete;
            quietSummary=report.Unread>0 ? report.ReturnSummary() :
                report.Incomplete ? "部分消息暂时无法读取" : "暂无未读消息";
            quietSummaryEnglish=report.Unread+" unread · "+report.Failed+" failed · "+report.Waiting+" pending"+
                (report.Incomplete ? " · Some messages are unavailable" : "");
            ShowDigestSummary();
        }

        private void ShowDigestSummary()
        {
            var button = Part<Button>("OpenDigest");
            button.Content = digestAttention ? L("查看需关注","View priority") : L("查看未读","View unread");
            button.IsEnabled = hasUnread;
            Label("QuietDigest",L(quietSummary,quietSummaryEnglish));
        }
    }
}
