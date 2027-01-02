using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Web.Script.Serialization;

namespace XiaobaDesktop
{
    // User scope only. No hook is installed by startup, detection, or an upgrade.
    // A stale preview cannot overwrite a file edited by the developer.
    internal sealed class ConnectionPlan
    {
        internal readonly string PathName, Changes;
        private readonly byte[] original;
        private readonly string edited;
        private static readonly UTF8Encoding Strict=new UTF8Encoding(false,true);
        private const int Limit=512*1024;
        private static JavaScriptSerializer Json() { return new JavaScriptSerializer { MaxJsonLength=Limit,RecursionLimit=32 }; }

        internal static ConnectionPlan ForUser(bool claude,bool remove,string exe)
        {
            string home=Environment.GetEnvironmentVariable(claude ? "CLAUDE_CONFIG_DIR" : "CODEX_HOME");
            if (String.IsNullOrWhiteSpace(home))
                home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),claude ? ".claude" : ".codex");
            if (!Path.IsPathRooted(home) || home.StartsWith(@"\\",StringComparison.Ordinal)) throw new IOException();
            return new ConnectionPlan(Path.Combine(home,claude ? "settings.json" : "hooks.json"),exe,claude,remove);
        }
        private static byte[] Read(string path)
        {
            try {
                using (var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)) {
                    if (f.Length>Limit || (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0) throw new IOException();
                    using (var reader=new BinaryReader(f)) return reader.ReadBytes((int)f.Length);
                }
            } catch (FileNotFoundException) { return null; }
              catch (DirectoryNotFoundException) { return null; }
        }
        internal ConnectionPlan(string path,string exe,bool claude,bool remove)
        {
            PathName=Path.GetFullPath(path);
            original=Read(PathName);
            string raw=original==null ? "{}" : Strict.GetString(original).TrimStart('\uFEFF');
            // Only the shell form can treat ! in an otherwise valid path as expansion.
            if (!raw.TrimStart().StartsWith("{",StringComparison.Ordinal) || !Path.IsPathRooted(exe) ||
                exe.IndexOfAny(new[]{ '"','\r','\n','%','$','\x60' })>=0 ||
                (!claude && exe.IndexOf('!')>=0)) throw new IOException();
            var json=Json();
            var root=json.DeserializeObject(raw) as Dictionary<string,object>;
            if (root==null) throw new FormatException();
            // Refuse any value that the Framework serializer would silently coerce
            // (dates, duplicate properties or non-canonical numeric literals).
            if (!Equivalent(raw,json.Serialize(root))) throw new FormatException();
            object entry;
            if (!root.TryGetValue("hooks",out entry)) root["hooks"]=entry=new Dictionary<string,object>();
            var all=entry as Dictionary<string,object>;
            if (all==null) throw new FormatException();
            var summary=new StringBuilder();
            foreach (string name in claude ? new[]{"Stop"} : new[]{"Stop","UserPromptSubmit"}) {
                string flag=claude ? "--claude-stop" : name=="Stop" ? "--codex-stop" : "--codex-continue";
                string program=exe.Replace('\\','/');
                string command="\""+program+"\" "+flag;
                // Claude can run this .exe directly. A quoted shell command that
                // works under Git Bash is not necessarily valid in PowerShell.
                var shell=new Dictionary<string,object>{{"type","command"},{"command",command},{"timeout",10}};
                var hook=claude ? new Dictionary<string,object>{{"type","command"},{"command",program},{"args",new[]{flag}},{"timeout",10}} : shell;
                var group=new Dictionary<string,object>{{"hooks",new[]{hook}}};
                if (!all.TryGetValue(name,out entry)) entry=new object[0];
                var previous=entry as object[];
                if (previous==null) throw new FormatException();
                var items=new List<object>();
                int matches=0;
                bool converted=false;
                foreach (object item in previous) {
                    bool exact=SameGroup(item,hook,json);
                    if (exact || (claude && SameGroup(item,shell,json))) {
                        if (!remove && matches==0) items.Add(group);
                        matches++;
                        converted|=!exact;
                        continue;
                    }
                    if (json.Serialize(item).IndexOf(flag,StringComparison.OrdinalIgnoreCase)>=0)
                        throw new IOException("Existing customized command.");
                    items.Add(item);
                }
                if (remove ? matches==0 : matches==1 && !converted) continue;
                if (!remove && matches==0) items.Add(group);
                if (items.Count==0) all.Remove(name); else all[name]=items.ToArray();
                summary.AppendLine((remove ? "− " : matches==0 ? "+ " : "↻ ")+name+"   "+command);
            }
            Changes=summary.ToString();
            if (all.Count==0) root.Remove("hooks");
            edited=json.Serialize(root);
            if (Strict.GetByteCount(edited)>Limit) throw new IOException();
        }
        private static bool SameGroup(object item,Dictionary<string,object> expected,JavaScriptSerializer json)
        {
            var group=item as Dictionary<string,object>;
            object children;
            if (group==null || group.Count!=1 || !group.TryGetValue("hooks",out children)) return false;
            var hooks=children as object[];
            if (hooks==null || hooks.Length!=1) return false;
            var actual=hooks[0] as Dictionary<string,object>;
            return actual!=null && actual.Count==expected.Count &&
                expected.All(pair=>actual.ContainsKey(pair.Key) && json.Serialize(actual[pair.Key])==json.Serialize(pair.Value));
        }
        private static bool Equivalent(string a,string b)
        {
            // Compare all tokens, including the order of properties, with decoded
            // string escapes. Ignore only insignificant JSON whitespace.
            var json=Json();
            int i=0,j=0;
            while (true) {
                while (i<a.Length && Char.IsWhiteSpace(a[i])) i++;
                if (i==a.Length || j==b.Length) return i==a.Length && j==b.Length;
                if (a[i]!=b[j]) return false;
                if (a[i]!='"') { i++; j++; continue; }
                if (ReadString(a,ref i,json)!=ReadString(b,ref j,json)) return false;
            }
        }
        private static string ReadString(string s,ref int pos,JavaScriptSerializer json)
        {
            int start=pos++;
            while (pos<s.Length) {
                char c=s[pos++];
                if (c=='"') return json.Deserialize<string>(s.Substring(start,pos-start));
                if (c=='\\') pos++;
            }
            throw new FormatException();
        }
        internal void Apply()
        {
            if (String.IsNullOrEmpty(Changes)) return;
            string dir=Path.GetDirectoryName(PathName);
            Directory.CreateDirectory(dir);
            if ((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0) throw new IOException();
            string id=Guid.NewGuid().ToString("N");
            string tmp=PathName+".xiaoba-"+id+".tmp",bak=PathName+".xiaoba-"+id+".bak";
            try {
                using (var file=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                using (var w=new StreamWriter(file,Strict)) w.Write(edited);
                if (original==null) File.Move(tmp,PathName);
                else {
                    var current=Read(PathName);
                    if (current==null || !current.SequenceEqual(original)) throw new IOException();
                    File.Replace(tmp,PathName,bak);
                }
                var check=Read(PathName);
                if (check==null || !check.SequenceEqual(Strict.GetBytes(edited))) throw new IOException();
            } finally { if (File.Exists(tmp)) File.Delete(tmp); }
        }
    }
}
