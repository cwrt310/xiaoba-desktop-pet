using System;
using System.IO;
using System.Web.Script.Serialization;
using XiaobaDesktop;
using Map=System.Collections.Generic.Dictionary<string,object>;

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
            var json=new JavaScriptSerializer();
            string program=exe.Replace('\\','/');
            string command="\""+program+"\" "+(claude ? "--claude-stop" : "--codex-stop");
            // Model the two supported formats without relying on field order.
            var stop=(Map)json.DeserializeObject(added);
            var events=(Map)stop["hooks"];
            var groups=(object[])events["Stop"];
            Check(groups.Length==2);
            var group=(Map)groups[1];
            var hook=(Map)((object[])group["hooks"])[0];
            Check((string)hook["command"]==(claude ? program : command) && (string)hook["type"]=="command");
            if (claude) {
                var args=(object[])hook["args"];
                Check(args.Length==1 && (string)args[0]=="--claude-stop");
            } else Check(!hook.ContainsKey("args"));
            Check(new ConnectionPlan(path,exe,claude,false).Changes.Length==0);
            group["hooks"]=new object[]{claude ? (object)new { timeout=10,command=program,args=new[]{"--claude-stop"},type="command" }
                : new { timeout=10,command=command,type="command" }};
            added=json.Serialize(stop);
            File.WriteAllText(path,added);
            Check(new ConnectionPlan(path,exe,claude,false).Changes.Length==0);
            var rollback=new ConnectionPlan(path,exe,claude,true);
            File.AppendAllText(path," ");
            bool stale=false; try { rollback.Apply(); } catch (IOException) { stale=true; }
            Check(stale && File.ReadAllText(path)==added+" ");
            new ConnectionPlan(path,exe,claude,true).Apply();
            Check(File.ReadAllText(path)==other);
            Check(Directory.GetFiles(Profile.Home,Path.GetFileName(path)+"*.bak").Length==2);
            string bang=Path.Combine(Profile.Home,"中文 ! test","XiaobaDesktop.exe");
            if (!claude) {
                bool rejectedShell=false;
                try { new ConnectionPlan(path,bang,false,false); } catch (IOException) { rejectedShell=true; }
                Check(rejectedShell && File.ReadAllText(path)==other);
            }
            if (claude) {
                new ConnectionPlan(path,bang,true,false).Apply();
                Check(File.ReadAllText(path).Contains(bang.Replace('\\','/')) &&
                    new ConnectionPlan(path,bang,true,false).Changes.Length==0);
                new ConnectionPlan(path,bang,true,true).Apply();
                Check(File.ReadAllText(path)==other);
                var shell=new { hooks=new[]{new {type="command", command=command, timeout=10}} };
                foreach (var before in new[]{new object[]{shell,groups[0]}, new object[]{group,groups[0],shell,group}}) {
                    string original=json.Serialize(new {hooks=new {Stop=before}});
                    File.WriteAllText(path,original);
                    var upgrade=new ConnectionPlan(path,exe,true,false);
                    Check(upgrade.Changes.Contains("--claude-stop") && File.ReadAllText(path)==original);
                    upgrade.Apply();
                    string result=File.ReadAllText(path);
                    Check(result.Contains("\"args\":[\"--claude-stop\"]") &&
                        result.IndexOf("--claude-stop",StringComparison.Ordinal)<result.IndexOf("another-tool",StringComparison.Ordinal));
                    Check(new ConnectionPlan(path,exe,true,false).Changes.Length==0);
                    File.WriteAllText(path,original);
                    new ConnectionPlan(path,exe,true,true).Apply();
                    Check(File.ReadAllText(path)==json.Serialize(new {hooks=new {Stop=new[]{groups[0]}}}));
                }
                string custom=added.Replace("\"timeout\":10","\"timeout\":25");
                File.WriteAllText(path,custom);
                foreach (bool remove in new[]{true,false}) {
                    bool refused=false;
                    try { new ConnectionPlan(path,exe,true,remove).Apply(); } catch (IOException) { refused=true; }
                    Check(refused && File.ReadAllText(path)==custom);
                }
            }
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
