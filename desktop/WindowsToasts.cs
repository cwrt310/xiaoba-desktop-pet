using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using Windows.Foundation;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

namespace XiaobaDesktop
{
    // Only source, id and time leave this adapter. Never change the Windows notification center.
    internal sealed class WindowsToasts
    {
        private const string PhoneLinkId = "Microsoft.YourPhone_8wekyb3d8bbwe!App";
        private const string Denied = "请在 Windows 隐私设置中允许访问通知。";
        private const string Unsupported = "当前 Windows 环境不支持访问通知中心。";

        private static string ChatName(string name, StringComparison comparison = StringComparison.OrdinalIgnoreCase)
        {
            if (String.Equals(name, "QQ", comparison)) return "QQ";
            if (name == "微信" || String.Equals(name, "Weixin", comparison) ||
                String.Equals(name, "WeChat", comparison)) return "微信";
            return null;
        }

        internal static string Identify(string appId, string displayName, string phoneAppName)
        {
            if (String.Equals(appId, PhoneLinkId, StringComparison.OrdinalIgnoreCase))
                return ChatName(phoneAppName, StringComparison.Ordinal);
            if (String.Equals(appId, "Tencent.QQ", StringComparison.OrdinalIgnoreCase)) return "QQ";
            if (String.Equals(appId, "Tencent.WeChat", StringComparison.OrdinalIgnoreCase) ||
                String.Equals(appId, "Tencent.Weixin", StringComparison.OrdinalIgnoreCase)) return "微信";
            return ChatName(appId) ?? (displayName == "腾讯QQ" ? "QQ" : ChatName(displayName));
        }

        // The inbox Framework compiler uses separate Windows.*.winmd references.
        // Adapt the WinRT completion callback without blocking the WPF dispatcher.
        private static Task<T> Complete<T>(IAsyncOperation<T> operation)
        {
            var result = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            operation.Completed = (op, status) =>
            {
                try { result.TrySetResult(op.GetResults()); }
                catch (Exception ex) { result.TrySetException(ex); }
            };
            return result.Task;
        }

        private static string Failure(Exception ex)
        {
            if (ex is UnauthorizedAccessException) return Denied;
            if (ex is TypeLoadException || ex is MissingMethodException || ex is NotSupportedException ||
                ex.HResult == unchecked((int)0x80040154) || ex.HResult == unchecked((int)0x80073D54) ||
                ex.HResult == unchecked((int)0x80070490)) return Unsupported;
            return "暂时无法访问 Windows 通知中心，请重试。";
        }

        private static async Task<string> RequestOnDispatcherAsync()
        {
            var status = await Complete(UserNotificationListener.Current.RequestAccessAsync());
            if (status == UserNotificationListenerAccessStatus.Allowed) return null;
            return status == UserNotificationListenerAccessStatus.Denied ? Denied : "尚未授权访问 Windows 通知。";
        }

        internal async Task<string> RequestAsync()
        {
            var app = Application.Current;
            if (app == null || !app.Dispatcher.CheckAccess()) return "请从小巴窗口开启通知访问。";
            // Keep WinRT type loading inside the error boundary on older Windows versions.
            try { return await RequestOnDispatcherAsync(); }
            catch (Exception ex) { return Failure(ex); }
        }

        private static string Source(UserNotification item, bool phoneLink)
        {
            var app = item.AppInfo;
            if (app == null) return null;
            string id = app.AppUserModelId;
            if (String.Equals(id, PhoneLinkId, StringComparison.OrdinalIgnoreCase))
            {
                // The forwarding option permits only the first element (the mobile app name).
                if (!phoneLink) return null;
                var notification = item.Notification;
                var visual = notification == null ? null : notification.Visual;
                if (visual == null) return null;
                var binding = visual.GetBinding(KnownNotificationBindings.ToastGeneric);
                if (binding == null) return null;
                var elements = binding.GetTextElements();
                return elements.Count == 0 ? null : Identify(id, null, elements[0].Text);
            }
            string source = Identify(id, null, null);
            if (source != null) return source;
            var display = app.DisplayInfo;
            return display == null ? null : Identify(id, display.DisplayName, null);
        }

        private static async Task<List<ChatToast>> ReadAsync(bool phoneLink)
        {
            var listener = UserNotificationListener.Current;
            if (listener.GetAccessStatus() != UserNotificationListenerAccessStatus.Allowed)
                throw new UnauthorizedAccessException();
            var items = await Complete(listener.GetNotificationsAsync(NotificationKinds.Toast));
            // A revoked grant can produce an empty snapshot. Do not imply dismissals.
            if (listener.GetAccessStatus() != UserNotificationListenerAccessStatus.Allowed)
                throw new UnauthorizedAccessException();
            var snapshot = new List<ChatToast>();
            foreach (var item in items)
            {
                try
                {
                    string source = Source(item, phoneLink);
                    if (source != null)
                        snapshot.Add(new ChatToast { Source = source, Id = item.Id, CreatedUtc = item.CreationTime.UtcDateTime });
                }
                // An individual toast can disappear or lose its AppInfo while being inspected.
                catch (COMException) { }
                catch (InvalidOperationException) { }
                catch (ArgumentException) { }
            }
            return snapshot;
        }

        internal async Task<List<ChatToast>> SnapshotAsync(bool phoneLink)
        {
            try { return await Task.Run(() => ReadAsync(phoneLink)); }
            catch (Exception ex) { throw new InvalidOperationException(Failure(ex)); }
        }
    }
}
