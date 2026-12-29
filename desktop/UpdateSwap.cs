using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace XiaobaDesktop
{
    // Run a copy of the installed app while Windows releases the original image.
    // All files stay beside that image, never in an arbitrary destination from a URL or message.
    internal sealed class UpdateSwap : IDisposable
    {
        private static readonly string Self = Assembly.GetExecutingAssembly().Location;
        private readonly string target, id, helper, backup;
        internal readonly string Stage;
        private Process worker;
        private bool committed;
        internal static string[] Restart;

        internal UpdateSwap() : this(Self, Guid.NewGuid().ToString("N")) { }

        private UpdateSwap(string file, string token)
        {
            id = token;
            target = file;
            string prefix = file + "." + token;
            Stage = prefix + ".new";
            helper = prefix + ".apply.exe";
            backup = prefix + ".bak";
        }

        // The restart token names a one-use, local startup acknowledgement.
        private string EventName { get { return @"Local\Xiaoba-Started-" + id; } }
        private static readonly string Updating = Profile.Channel + "-Updating";

        internal static bool InProgress()
        {
            EventWaitHandle current;
            if (!EventWaitHandle.TryOpenExisting(Updating, out current)) return false;
            current.Dispose();
            return true;
        }

        internal static bool IsRestart(string[] args)
        {
            Guid guid;
            return args.Length == 2 && (args[0] == "--updated" || args[0] == "--restored")
                && Guid.TryParseExact(args[1], "N", out guid);
        }

        internal static void OnLoaded()
        {
            if (Restart == null) return;
            var swap = new UpdateSwap(Self, Restart[1]);
            EventWaitHandle ready;
            if (!EventWaitHandle.TryOpenExisting(swap.EventName, out ready)) return;
            using (ready) ready.Set();
            Task.Run(delegate { RemoveWorker(swap.helper); });
        }

        private static ProcessStartInfo StartInfo(string file, string args)
        {
            return new ProcessStartInfo(file, args) { UseShellExecute = false,
                WorkingDirectory = Path.GetDirectoryName(file), CreateNoWindow = true };
        }

        internal void Prepare(string digest)
        {
            File.Copy(target, helper);
            var info = StartInfo(helper, "--apply-update");
            info.RedirectStandardInput = info.RedirectStandardOutput = true;
            worker = Process.Start(info);
            worker.StandardInput.WriteLine(Process.GetCurrentProcess().Id);
            worker.StandardInput.WriteLine(id);
            worker.StandardInput.WriteLine(digest);
            var reply = worker.StandardOutput.ReadLineAsync();
            if (!reply.Wait(15000) || reply.Result != "ready")
                throw new IOException("Update helper did not accept the staged executable.");
        }

        // No commit until the WPF shutdown has been approved. A cancelled draft prompt
        // or a broken pipe leaves the installed app untouched.
        internal void Commit()
        {
            worker.StandardInput.WriteLine("apply");
            committed = true;
        }

        public void Dispose()
        {
            if (worker != null)
            {
                try { worker.StandardInput.Close(); } catch (IOException) { }
                worker.Dispose();
            }
            if (committed) return;
            Remove(Stage);
            if (File.Exists(helper)) Task.Run(delegate { RemoveWorker(helper); });
        }

        private static void RemoveWorker(string path)
        {
            for (int i = 0; i < 120 && File.Exists(path); i++)
            {
                Thread.Sleep(250);
                Remove(path);
            }
        }

        private static void Remove(string path)
        {
            try { File.Delete(path); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private static string Hash(string path)
        {
            using (var stream = File.OpenRead(path))
                return UpdateFeed.Hash(stream);
        }

        internal static int Apply()
        {
            if (!Self.EndsWith(".apply.exe", StringComparison.OrdinalIgnoreCase) || !Console.IsInputRedirected) return 2;
            int pid;
            if (!Int32.TryParse(Console.ReadLine(), out pid)) return 2;
            string id = Console.ReadLine(), digest = Console.ReadLine();
            Guid guid;
            if (!Guid.TryParseExact(id, "N", out guid)) return 2;
            using (var parent = Process.GetProcessById(pid))
            {
                var swap = new UpdateSwap(parent.MainModule.FileName, id);
                if (!String.Equals(Self, swap.helper, StringComparison.OrdinalIgnoreCase) ||
                    Hash(Self) != Hash(swap.target)) return 2;
                using (var stage = File.OpenRead(swap.Stage))
                {
                    if (UpdateFeed.Hash(stage) != digest) return 2;
                    var next = AssemblyName.GetAssemblyName(swap.Stage);
                    var installed = Assembly.GetExecutingAssembly().GetName();
                    if (next.Name != installed.Name ||
                        !UpdateFeed.StableBinary(next, FileVersionInfo.GetVersionInfo(swap.Stage)) ||
                        !UpdateFeed.CanUpgrade(installed.Version, FileVersionInfo.GetVersionInfo(Self).ProductVersion,
                            next.Version)) return 2;
                }
                // A concurrent CLI notification can still queue mail, but must not
                // start another GUI between the parent's exit and the new window.
                bool created;
                using (var gate = new EventWaitHandle(false, EventResetMode.ManualReset, Updating, out created))
                {
                    if (!created) return 2;
                    Console.WriteLine("ready");
                    Console.Out.Flush();
                    if (Console.ReadLine() != "apply" || !parent.WaitForExit(20000)) return 2;
                    return swap.Install(digest);
                }
            }
        }

        private int Install(string digest)
        {
            try
            {
                if (Hash(Self) != Hash(target) || Hash(Stage) != digest) throw new InvalidDataException();
                for (int attempt = 0; ; attempt++)
                {
                    try { File.Replace(Stage, target, backup); break; }
                    catch (IOException)
                    {
                        if (attempt >= 12 || File.Exists(backup)) throw;
                        Thread.Sleep(250);
                    }
                }
                if (Hash(target) != digest) throw new InvalidDataException();
                bool? started = StartAndWait("--updated");
                if (!started.HasValue) return 1; // Keep the backup if startup is indeterminate.
                if (started.Value)
                {
                    Remove(backup);
                    return 0;
                }
            }
            catch (Exception) { /* Restore the previous image before trying to relaunch. */ }
            finally { Remove(Stage); }

            try
            {
                if (File.Exists(backup))
                {
                    if (File.Exists(target)) File.Replace(backup, target, null);
                    else File.Move(backup, target);
                }
                if (Hash(target) == Hash(Self) && StartAndWait("--restored") != false) return 1;
            }
            catch (Exception) { }
            MessageBox.Show("小巴未能重新启动，请打开原文件夹检查程序和备份。\n" +
                Path.GetDirectoryName(target), "小巴 · 更新未完成");
            return 1;
        }

        private bool? StartAndWait(string mode)
        {
            using (var ready = new EventWaitHandle(false, EventResetMode.ManualReset, EventName))
            using (var child = Process.Start(StartInfo(target, mode + " " + id)))
            {
                for (int i = 0; i < 120; i++)
                {
                    if (ready.WaitOne(250)) return true;
                    if (child.HasExited) return ready.WaitOne(0);
                }
                // Never replace the image of a slow, still-running process.
                if (child.HasExited) return ready.WaitOne(0);
                MessageBox.Show("暂时无法确认小巴是否已启动，已保留备份。\n" +
                    (File.Exists(backup) ? backup : target), "小巴 · 启动较慢");
                return ready.WaitOne(0) ? true : child.HasExited ? false : (bool?)null;
            }
        }
    }
}
