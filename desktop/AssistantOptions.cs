using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace XiaobaDesktop
{
    // Only feature switches and the recurring quiet period. Endpoints, keys,
    // prompts and generated text never enter this file.
    internal sealed class AssistantOptions
    {
        private static readonly string FileName=Path.Combine(Profile.Home,"assistant-settings.txt");
        private string snapshot;
        internal bool Today, Build, Habits, Meetings;
        // The final v1 flag is retired. Keep it intact on unrelated edits for older installations.
        private bool legacyDiary;
        internal int StartMinute=9*60, EndMinute=10*60;
        internal bool Unavailable { get; private set; }
        internal int EnabledCount { get { return new[]{Today,Build,Habits,Meetings}.Count(b=>b); } }
        internal AssistantOptions Copy() { return (AssistantOptions)MemberwiseClone(); }

        internal static string ReadSmall(string path,int limit)
        {
            try
            {
                using (var f=File.OpenRead(path))
                using (var reader=new StreamReader(f,new UTF8Encoding(false,true),false))
                {
                    if (f.Length>limit) throw new IOException("Unexpected settings size");
                    return reader.ReadToEnd();
                }
            }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
            catch (DecoderFallbackException e) { throw new IOException("Invalid settings",e); }
        }

        internal static AssistantOptions Load()
        {
            var value=new AssistantOptions();
            try
            {
                string raw=ReadSmall(FileName,64);
                if (raw==null) return value;
                var parts=raw.Split('|');
                int a,b;
                if (parts.Length!=4 || parts[0]!="1" || !Regex.IsMatch(parts[1],@"\A[01]{5}\z") ||
                    !Int32.TryParse(parts[2],NumberStyles.None,CultureInfo.InvariantCulture,out a) ||
                    !Int32.TryParse(parts[3],NumberStyles.None,CultureInfo.InvariantCulture,out b) ||
                    a>=1440 || b>=1440 || a==b) throw new IOException();
                value.snapshot=raw;
                value.StartMinute=a;
                value.EndMinute=b;
                value.Today=parts[1][0]=='1';
                value.Build=parts[1][1]=='1';
                value.Habits=parts[1][2]=='1';
                value.Meetings=parts[1][3]=='1';
                value.legacyDiary=parts[1][4]=='1';
            }
            catch (IOException) { value.Unavailable=true; }
            catch (UnauthorizedAccessException) { value.Unavailable=true; }
            return value;
        }

        internal void Save()
        {
            if (Unavailable || StartMinute<0 || StartMinute>=1440 || EndMinute<0 || EndMinute>=1440 ||
                StartMinute==EndMinute || ReadSmall(FileName,64)!=snapshot) throw new IOException();
            string flags=String.Concat(new[]{Today,Build,Habits,Meetings,legacyDiary}.Select(b=>b?"1":"0"));
            var raw=String.Format(CultureInfo.InvariantCulture,"1|{0}|{1}|{2}",flags,StartMinute,EndMinute);
            Messages.WriteSetting(FileName,raw);
            snapshot=raw;
        }

        internal void ApplyTo(DesktopContext context)
        {
            context.SetMeetings(Meetings,StartMinute,EndMinute);
        }

        internal static bool ParseTime(string text,out int minutes)
        {
            minutes=0;
            if (text==null || !Regex.IsMatch(text,@"\A([01]?[0-9]|2[0-3]):[0-5][0-9]\z")) return false;
            var hhmm=text.Split(':');
            minutes=Int32.Parse(hhmm[0])*60+Int32.Parse(hhmm[1]);
            return true;
        }

        internal static string ClockText(int minutes)
        {
            return String.Format(CultureInfo.InvariantCulture,"{0:00}:{1:00}",minutes/60,minutes%60);
        }
    }

    internal sealed class WorkHabits
    {
        private static readonly string FileName=Path.Combine(Profile.Home,"focus-habits.txt");
        private static readonly string[] Periods={"凌晨","上午","下午","晚上"};
        private readonly int[] counts=new int[124];
        private string snapshot;
        internal bool Unavailable { get; private set; }
        internal int Rounds { get { return counts.Take(120).Sum(); } }
        internal int Usual { get { return Rounds==0 ? 0 : Array.IndexOf(counts,counts.Take(120).Max())+1; } }

        internal WorkHabits()
        {
            try
            {
                string raw=AssistantOptions.ReadSmall(FileName,1500);
                if (raw==null) return;
                var fields=raw.Split(',');
                if (fields.Length!=counts.Length) throw new IOException();
                for (int i=0;i<counts.Length;i++)
                    if (!Int32.TryParse(fields[i],NumberStyles.None,CultureInfo.InvariantCulture,out counts[i])
                        || counts[i]>1000000) throw new IOException();
                if (Rounds!=counts.Skip(120).Sum() || Rounds>1000000) throw new IOException();
                snapshot=raw;
            }
            catch (IOException) { Unavailable=true; }
            catch (UnauthorizedAccessException) { Unavailable=true; }
            if (Unavailable) Array.Clear(counts,0,counts.Length);
        }

        internal bool Add(int minutes, DateTime startedUtc)
        {
            if (Unavailable || minutes<1 || minutes>120 || Rounds>=1000000) return false;
            var next=(int[])counts.Clone();
            next[minutes-1]++;
            next[120+startedUtc.ToLocalTime().Hour/6]++;
            string value=String.Join(",",next.Select(c=>c.ToString(CultureInfo.InvariantCulture)));
            try
            {
                if (AssistantOptions.ReadSmall(FileName,1500)!=snapshot) return false;
                Messages.WriteSetting(FileName,value);
                next.CopyTo(counts,0);
                snapshot=value;
                return true;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        internal static void Delete() { File.Delete(FileName); }

        internal string Summary()
        {
            if (Unavailable) return PanelTheme.Text("统计文件暂时无法读取，已暂停写入。","Stats are unavailable. Tracking is paused.");
            if (Rounds==0) return PanelTheme.Text("完成一轮专注后，这里会显示时长和时段统计。","Complete a focus session to see your usual times here.");
            int peak=counts.Skip(120).Max();
            int period=Array.IndexOf(counts,peak,120)-120;
            if (PanelTheme.English) return Rounds+" sessions · Usually "+Usual+" min · Most often "+Period(period);
            return "共完成 "+Rounds+" 轮，最常用 "+Usual+" 分钟，"+Periods[period]+"开始的专注最多。";
        }

        private static string Period(int i)
        {
            return PanelTheme.Text(Periods[i],new[]{"00–06","06–12","12–18","18–24"}[i]);
        }

        internal string Detail()
        {
            if (Unavailable || Rounds==0) return Summary();
            return String.Join("   ·   ",Enumerable.Range(0,4).Select(i=>Period(i)+" "+counts[120+i]+PanelTheme.Text(" 轮","")))+
                "\n"+String.Join("   ·   ",Enumerable.Range(0,120).Where(i=>counts[i]>0).Select(i=>(i+1)+PanelTheme.Text(" 分钟 × "," min × ")+counts[i]));
        }
    }
}
