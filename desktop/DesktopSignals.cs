using System;
using System.Runtime.InteropServices;
using System.Security;

namespace XiaobaDesktop
{
    // A point-in-time snapshot for this session. Never retain an input timestamp.
    internal sealed class DesktopSignals
    {
        internal bool Locked, Presenting, Fullscreen, Busy;
        internal bool NotificationKnown, IdleKnown;
        internal int IdleSeconds;

        internal bool CanNotify
        {
            get { return NotificationKnown && !Locked && !Presenting && !Fullscreen && !Busy; }
        }

        internal string Description
        {
            get
            {
                string status = !NotificationKnown ? "桌面状态未知" :
                    Locked ? "锁屏或离开" : Presenting ? "演示中" :
                    Fullscreen ? "全屏中" : Busy ? "系统忙碌或静默" : "桌面可用";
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

        // Keep the other signal usable if the shell or an individual entry point is unavailable.
        private static T TryRead<T>(Func<T> read)
        {
            try { return read(); }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
            catch (BadImageFormatException) { }
            catch (SecurityException) { }
            return default(T);
        }

        internal static DesktopSignals Sample()
        {
            uint? last = TryRead(ReadLastInput);
            uint now = unchecked((uint)Environment.TickCount);
            return FromReadings(last, now, (int)TryRead(ReadShellState));
        }

        internal static DesktopSignals FromReadings(uint? last, uint now, int shellState)
        {
            var result = new DesktopSignals();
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
