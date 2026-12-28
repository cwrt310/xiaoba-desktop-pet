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
            var pending = chat.ConfigureAsync(Part<CheckBox>("ChatQQ").IsChecked == true,
                Part<CheckBox>("ChatWeChat").IsChecked == true, Part<CheckBox>("ChatPhone").IsChecked == true);
            UpdateChatControls();
            await pending;
            choosingChats = false;
            if (!closed) UpdateChatControls();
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
            Label("ChatStatus", displayedStatus);
            Part<TextBlock>("ChatStatus").Foreground = PanelTheme.Paint(chat.Failed ? "#87491A" : "#086B68");
            Part<Border>("ChatStatusCard").Background = PanelTheme.Paint(chat.Failed ? "#FFF4E4" : "#ECF9F8");
        }

        private void ShowUnreadDigest(Briefing report)
        {
            digestAttention = report.Attention > 0;
            var button = Part<Button>("OpenDigest");
            button.Content = digestAttention ? "查看需关注" : "查看未读";
            button.IsEnabled = report.Unread > 0 || report.Incomplete;
            Label("QuietDigest", report.Unread > 0 ? report.ReturnSummary() :
                report.Incomplete ? "部分消息暂时无法读取" : "暂无未读消息");
        }
    }
}
