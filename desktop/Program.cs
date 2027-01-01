using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;

[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
[assembly: AssemblyVersion("2.0.0.0")]
[assembly: AssemblyFileVersion("2.0.0.0")]
[assembly: AssemblyInformationalVersion("2.0.0-preview.12")]
[assembly: AssemblyTitle("小巴桌宠 · Xiaoba Desktop Pet")]
[assembly: AssemblyProduct("Xiaoba Desktop Pet")]
[assembly: AssemblyDescription("Windows 桌面宠物与 Codex 消息提醒助手")]

namespace XiaobaDesktop
{
    internal static class Program
    {
        private static readonly string Instance = Profile.Channel;
        internal static readonly Version Version = new Version(Assembly.GetExecutingAssembly().GetName().Version.ToString(3));
        internal static readonly string DisplayVersion = ReleaseName();
        private static string ReleaseName()
        {
            var info = Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>();
            return info == null ? Version.ToString(3) : info.InformationalVersion;
        }
        internal static readonly Dictionary<string, string> Actions = new Dictionary<string, string> {
            { "waving", "挥挥手" }, { "jumping", "跳一跳" }, { "fishing", "钓鱼" }, { "nap", "打个盹" },
            { "pat", "摸摸头" }, { "invite", "探头打招呼" },
            { "study", "读一会儿书" }, { "tea", "喝口热茶" },
            { "stretch", "伸懒腰" }, { "groom", "整理头发" }, { "write", "写笔记" },
            { "rain", "听雨" }, { "catch", "展示小鱼" },
            { "running", "专心工作" }, { "waiting", "等一等" }, { "review", "检查成果" },
            { "failed", "有点委屈" }, { "running-left", "向左跑" }, { "running-right", "向右跑" }, { "idle", "休息" }
        };

        [StructLayout(LayoutKind.Sequential)]
        private struct StartupInfo
        {
            public int cb;
            public IntPtr reserved, desktop, title;
            public int x, y, width, height, xChars, yChars, fill, flags;
            public short show, reservedBytes;
            public IntPtr reservedData, stdin, stdout, stderr;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ProcessInfo
        {
            public IntPtr process, thread;
            public int processId, threadId;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CreateProcess(string file, StringBuilder commandLine, IntPtr processAttributes,
            IntPtr threadAttributes, bool inheritHandles, uint flags, IntPtr environment, string cwd,
            ref StartupInfo startup, out ProcessInfo process);

        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr handle);

        private static void Launch(string arguments)
        {
            // Framework Process.Start may keep redirected hook pipes alive for the entire GUI session.
            string file = Assembly.GetExecutingAssembly().Location;
            var startup = new StartupInfo { cb = Marshal.SizeOf(typeof(StartupInfo)) };
            ProcessInfo child;
            var command = new StringBuilder("\"" + file + "\" " + arguments);
            if (!CreateProcess(file, command, IntPtr.Zero, IntPtr.Zero, false, 0, IntPtr.Zero,
                Path.GetDirectoryName(file), ref startup, out child))
                throw new Win32Exception(Marshal.GetLastWin32Error());
            CloseHandle(child.thread);
            CloseHandle(child.process);
        }

        [STAThread]
        public static int Main(string[] args)
        {
            try
            {
                if (args.Length == 1 && args[0] == "--version")
                {
                    Console.WriteLine(DisplayVersion);
                    return 0;
                }
                if (args.Length == 1 && args[0] == "--apply-update") return UpdateSwap.Apply();
                if (args.Length == 1 && (args[0] == "--codex-continue" || args[0] == "--github-read"))
                    using (var input = Console.OpenStandardInput()) return SourceRead.Run(args[0], input);
                if (args.Length == 2 && UpdateSwap.IsRestart(args)) {
                    UpdateSwap.Restart = args;
                    args = new string[0];
                }
                bool openCenter = args.Length == 1 && args[0] == "--messages";
                bool openCompanion = args.Length == 1 && args[0] == "--companion";
                bool openLake = args.Length == 1 && args[0] == "--lake";
                bool playroom = args.Length == 1 && args[0] == "--playroom";
                bool openRoom = args.Length == 1 && args[0] == "--room";
                bool codexStop = args.Length == 1 && args[0] == "--codex-stop";
                bool claudeStop = args.Length == 1 && args[0] == "--claude-stop";
                bool json = args.Length == 1 && args[0] == "--notify-json";
                bool play = args.Length == 2 && (args[0] == "--play" || args[0] == "--start-with");
                if (play && !Actions.ContainsKey(args[1])) return 2;
                if (play && args[0] == "--play")
                {
                    EventWaitHandle signal;
                    if (EventWaitHandle.TryOpenExisting(Instance + "-Play-" + args[1], out signal))
                    {
                        using (signal) signal.Set();
                    }
                    else Launch("--start-with " + args[1]);
                    return 0;
                }
                if (args.Length > 0 && !openCenter && !openCompanion && !openLake && !playroom && !openRoom && !play)
                {
                    Notice n;
                    bool buildResult = args[0] == "--build-result";
                    if (buildResult) n = BuildNotice.Parse(args);
                    else if (claudeStop)
                    {
                        // Accept only a completed turn. Invalid hook events do not block the terminal.
                        bool oversized;
                        Dictionary<string,object> fields;
                        using (var input=Console.OpenStandardInput()) fields=Messages.ReadFields(input,1024*1024,out oversized);
                        object kind;
                        if (fields==null || !fields.TryGetValue("hook_event_name",out kind) || kind as string!="Stop") {
                            Console.WriteLine("{}");
                            return 0;
                        }
                        n=new Notice {source="Claude Code",title="Claude Code 已回答",text="回到终端继续对话。",state="review"};
                    }
                    else if (json || codexStop)
                    {
                        using (var input = Console.OpenStandardInput()) n = Messages.FromInput(input, codexStop);
                    }
                    else
                    {
                        if (args.Length < 4 || args[0] != "--notify") return 2;
                        int fields = args.Length;
                        string url = null;
                        if (fields >= 6 && args[fields - 2] == "--url") { url = args[fields - 1]; fields -= 2; }
                        if (fields != 4 && fields != 5) return 2;
                        n = new Notice { source = args[1], title = args[2], text = args[3],
                            state = fields == 5 ? args[4] : "review", url = url };
                    }
                    if (n == null || !n.Valid()) return 2;
                    if (buildResult && !AssistantOptions.Load().Build) return 0;
                    bool wake = Messages.Send(n);
                    // The notification is durable even if the GUI is just starting.
                    if (wake && !UpdateSwap.InProgress()) using (var mutex = new Mutex(false, Instance))
                    {
                        bool absent;
                        try { absent = mutex.WaitOne(0); }
                        catch (AbandonedMutexException) { absent = true; }
                        if (absent)
                        {
                            mutex.ReleaseMutex();
                            Launch("");
                        }
                    }
                    if (codexStop || claudeStop) Console.WriteLine("{}");
                    return 0;
                }

                if (UpdateSwap.Restart == null && UpdateSwap.InProgress()) return 0;
                using (var mutex = new Mutex(false, Instance))
                using (var recall = new EventWaitHandle(false, EventResetMode.AutoReset, Instance + "-Recall"))
                using (var center = new EventWaitHandle(false, EventResetMode.AutoReset, Instance + "-Messages"))
                using (var companion = new EventWaitHandle(false, EventResetMode.AutoReset, Instance + "-Companion"))
                using (var lake = new EventWaitHandle(false, EventResetMode.AutoReset, Instance + "-Lake"))
                using (var room = new EventWaitHandle(false, EventResetMode.AutoReset, Instance + "-Playroom"))
                using (var cottage = new EventWaitHandle(false, EventResetMode.AutoReset, Instance + "-Room"))
                {
                    var signals = new Dictionary<string, EventWaitHandle>();
                    try
                    {
                        foreach (string name in Actions.Keys)
                            signals[name] = new EventWaitHandle(false, EventResetMode.AutoReset, Instance + "-Play-" + name);
                        bool primary;
                        try { primary = mutex.WaitOne(0); }
                        catch (AbandonedMutexException) { primary = true; }
                        if (openCenter) center.Set();
                        if (openCompanion) companion.Set();
                        if (openLake) lake.Set();
                        if (playroom) room.Set();
                        if (openRoom) cottage.Set();
                        if (play) signals[args[1]].Set();
                        if (!primary) { if (!openCenter && !openCompanion && !openLake && !playroom && !openRoom && !play) recall.Set(); return 0; }
                        try
                        {
                            Directory.CreateDirectory(Messages.Inbox);
                            var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
                            return app.Run(new PetWindow(recall, center, companion, lake, room, cottage, signals));
                        }
                        finally { mutex.ReleaseMutex(); }
                    }
                    finally { foreach (var signal in signals.Values) signal.Dispose(); }
                }
            }
            catch (Exception ex)
            {
                if (args.Length == 0 && UpdateSwap.Restart == null) MessageBox.Show(ex.Message, "小巴桌宠");
                return 1;
            }
        }
    }
}
