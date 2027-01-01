using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security;

namespace XiaobaDesktop
{
    // A point-in-time snapshot for this session. Never retain an input timestamp.
    internal sealed class DesktopSignals
    {
        internal bool Locked, Presenting, Fullscreen, Busy;
        internal bool WindowsFocus;
        internal int? ToastMode;
        internal bool NotificationKnown, IdleKnown;
        internal int IdleSeconds;

        internal bool CanNotify
        {
            get { return NotificationKnown && !Locked && !Presenting && !Fullscreen && !Busy &&
                !WindowsFocus && ToastMode.GetValueOrDefault() == 0; }
        }

        internal string Description
        {
            get
            {
                string status = Locked ? "锁屏或离开" : Presenting ? "演示中" :
                    Fullscreen ? "全屏中" : WindowsFocus ? "Windows 专注中" :
                    ToastMode == 1 ? "Windows 仅允许优先通知" :
                    ToastMode == 2 ? "Windows 仅允许闹钟" :
                    ToastMode.GetValueOrDefault() != 0 ? "Windows 已限制通知" :
                    !NotificationKnown ? "桌面状态未知" : Busy ? "系统忙碌或静默" : "桌面可用";
                return status + " · " + (IdleKnown ? "空闲 " + IdleSeconds + " 秒" : "空闲时长未知");
            }
        }

        // QUERY_USER_NOTIFICATION_STATE from shellapi.h. Only 5 explicitly allows notifications.
        private enum ShellState
        {
            Unknown = 0, NotPresent = 1, Busy = 2, D3DFullscreen = 3,
            Presentation = 4, AcceptsNotifications = 5, QuietTime = 6, App = 7
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct LastInputInfo
        {
            internal uint Size, Time;
        }

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("user32.dll", ExactSpelling = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetLastInputInfo(ref LastInputInfo info);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("shell32.dll", ExactSpelling = true)]
        private static extern int SHQueryUserNotificationState(out ShellState state);

        private static uint? ReadLastInput()
        {
            var info = new LastInputInfo { Size = (uint)Marshal.SizeOf(typeof(LastInputInfo)) };
            return GetLastInputInfo(ref info) ? info.Time : (uint?)null;
        }

        private static ShellState ReadShellState()
        {
            ShellState state;
            return SHQueryUserNotificationState(out state) == 0 ? state : ShellState.Unknown;
        }

        // The .NET Framework build also runs on Windows versions without these WinRT APIs.
        // Resolve only metadata lazily. Never subscribe, request notification access or read history.
        private static readonly Lazy<Type> FocusManager = new Lazy<Type>(() =>
            Type.GetType("Windows.UI.Shell.FocusSessionManager, Windows.UI, ContentType=WindowsRuntime", false));
        private static readonly Lazy<Type> ToastManager = new Lazy<Type>(() =>
            Type.GetType("Windows.UI.Notifications.ToastNotificationManager, Windows.UI, ContentType=WindowsRuntime", false));

        internal static int? ReadPolicy(Lazy<Type> managerType, string property)
        {
            return TryRead<int?>(delegate {
                Type manager = managerType.Value;
                if (manager == null) return null;
                var factory = manager.GetMethod("GetDefault", Type.EmptyTypes);
                if (factory == null) return null;
                var value = factory.ReturnType.GetProperty(property);
                if (value == null) return null;
                if (property == "IsFocusActive")
                {
                    var supported = manager.GetProperty("IsSupported");
                    if (supported == null || !(bool)supported.GetValue(null, null)) return null;
                }
                var instance = factory.Invoke(null, null);
                return instance == null ? (int?)null : Convert.ToInt32(value.GetValue(instance, null));
            });
        }

        // Keep the other signal usable if the shell or an individual entry point is unavailable.
        private static T TryRead<T>(Func<T> read)
        {
            try { return read(); }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
            catch (BadImageFormatException) { }
            catch (SecurityException) { }
            catch (FileNotFoundException) { }
            catch (FileLoadException) { }
            catch (TypeLoadException) { }
            catch (NotSupportedException) { }
            catch (MemberAccessException) { }
            catch (TargetInvocationException) { }
            catch (COMException) { }
            return default(T);
        }

        internal static DesktopSignals Sample() { return Sample(true,true); }

        internal static DesktopSignals Sample(bool system,bool idle)
        {
            uint? last = idle ? TryRead(ReadLastInput) : null;
            uint now = unchecked((uint)Environment.TickCount);
            if (!system) return FromReadings(last,now,(int)ShellState.AcceptsNotifications);
            // Focus sessions and restricted toast delivery can each be active independently.
            return FromReadings(last, now, (int)TryRead(ReadShellState),
                ReadPolicy(FocusManager, "IsFocusActive") == 1, ReadPolicy(ToastManager, "NotificationMode"));
        }

        internal static DesktopSignals FromReadings(uint? last, uint now, int shellState,
            bool windowsFocus = false, int? toastMode = null)
        {
            var result = new DesktopSignals { WindowsFocus = windowsFocus, ToastMode = toastMode };
            // Both clocks wrap every 2^32 ms. A delta past half a cycle is ambiguous
            // with a future timestamp (e.g. synthetic input), so don't infer absence.
            uint elapsed = unchecked(now - last.GetValueOrDefault());
            if (last.HasValue && elapsed <= Int32.MaxValue)
            {
                result.IdleKnown = true;
                result.IdleSeconds = (int)(elapsed / 1000);
            }

            switch ((ShellState)shellState)
            {
                // NotPresent also covers a screen saver or an inactive switched session.
                case ShellState.NotPresent: result.Locked = true; break;
                case ShellState.D3DFullscreen: result.Fullscreen = true; break;
                case ShellState.Presentation: result.Presenting = true; break;
                case ShellState.Busy: // May be fullscreen or a presentation; don't guess which.
                case ShellState.QuietTime:
                case ShellState.App: result.Busy = true; break;
                case ShellState.AcceptsNotifications: break;
                default: return result;
            }
            result.NotificationKnown = true;
            return result;
        }
    }
}
