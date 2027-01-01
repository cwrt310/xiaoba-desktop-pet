using System;
using System.IO;
using System.Linq;
using System.Text;
using XiaobaDesktop;

internal static class ConnectionChecks
{
    private static void Check(bool ok) { if (!ok) throw new InvalidOperationException("Connection preservation failed"); }
    internal static void Run()
    {
        string exe=Path.Combine(Profile.Home,"test folder","XiaobaDesktop.exe");
        foreach (bool claude in new[]{false,true}) {
            string path=Path.Combine(Profile.Home,claude ? "settings.json" : "hooks.json");
            string other="{\"hooks\":{\"Stop\":[{\"hooks\":[{\"type\":\"command\",\"command\":\"another-tool\"}]}]},\"ui\":{\"quiet\":true}}";
            File.WriteAllText(path,other);
            var create=new ConnectionPlan(path,exe,claude,false);
            Check(create.Changes.Contains(claude ? "--claude-stop" : "--codex-stop"));
            Check(File.ReadAllText(path)==other);
            create.Apply();
            string added=File.ReadAllText(path);
            Check(added.Contains("another-tool") && added.Contains("quiet") && added.Contains("UserPromptSubmit")!=claude);
            Check(new ConnectionPlan(path,exe,claude,false).Changes.Length==0);
            added=added.Replace("{\"type\":\"command\",\"command\":","{\"command\":")
                .Replace("\",\"timeout\":10","\",\"timeout\":10,\"type\":\"command\"")
                .Replace("{\"command\":\"another-tool\"}","{\"type\":\"command\",\"command\":\"another-tool\"}");
            File.WriteAllText(path,added);
            Check(new ConnectionPlan(path,exe,claude,false).Changes.Length==0);
            var rollback=new ConnectionPlan(path,exe,claude,true);
            File.AppendAllText(path," ");
            bool stale=false; try { rollback.Apply(); } catch (IOException) { stale=true; }
            Check(stale && File.ReadAllText(path)==added+" ");
            new ConnectionPlan(path,exe,claude,true).Apply();
            Check(File.ReadAllText(path)==other);
            Check(Directory.GetFiles(Profile.Home,Path.GetFileName(path)+"*.bak").Length==2);
            foreach (var bad in new[]{"{\"hooks\":1}","{\"a\":1,\"a\":2}"}) {
                File.WriteAllText(path,bad);
                bool rejected=false;
                try { new ConnectionPlan(path,exe,claude,false).Apply(); }
                catch (FormatException) { rejected=true; }
                Check(rejected && File.ReadAllText(path)==bad);
            }
        }
        Console.WriteLine("PASS private hook previews, idempotency, conflict checks and scoped rollback");
    }
}