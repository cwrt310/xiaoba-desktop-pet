using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows;
using XiaobaDesktop;

internal static class RoomStyleChecks
{
    private static void Check(bool ok,string why)
    {
        if (!ok) throw new InvalidOperationException(why);
        Console.WriteLine("PASS "+why);
    }

    internal static void Run(string output)
    {
        Check(Profile.Home==Environment.GetEnvironmentVariable("XIAOBA_TEST_PROFILE") &&
            !Directory.EnumerateFileSystemEntries(Profile.Home).Any(),"isolated room style");
        string path=Path.Combine(Profile.Home,"room-style.txt");
        const string original="1|32221";
        const string moved="2|32221|-36,-36|-407,23|155,-39|492,128|174,86|-164,-54|350,91";
        File.WriteAllText(path,original);
        var style=new RoomStyle();
        var draft=style.Saved;
        Check(!style.Unavailable && draft.Offsets.IsEmpty && draft.Encode()==original,"preview.6 style round trip");
        draft.Offsets[Furnishing.Desk]=new Vector(-36,-36);
        draft.Offsets[Furnishing.Bed]=new Vector(-407,23);
        draft.Offsets[Furnishing.Plant]=new Vector(155,-39);
        draft.Offsets[Furnishing.Tank]=new Vector(492,128);
        draft.Offsets[Furnishing.Lamp]=new Vector(174,86);
        draft.Offsets[Furnishing.Rug]=new Vector(-164,-54);
        draft.Offsets[Furnishing.Tea]=new Vector(350,91);
        var culture=Thread.CurrentThread.CurrentCulture;
        try
        {
            var local=(CultureInfo)culture.Clone();
            local.NumberFormat.NegativeSign="~";
            Thread.CurrentThread.CurrentCulture=local;
            Check(style.Saved.Offsets.IsEmpty && draft.Encode()==moved && RoomDesign.Decode(moved).Equals(draft),
                "independent drafts and stable signed coordinates across locales");
        }
        finally { Thread.CurrentThread.CurrentCulture=culture; }
        draft.Rug=2;
        Check(!style.Save(draft,()=>false) && File.ReadAllText(path)==original,"rollback to legacy style");
        Check(style.Save(draft,()=>true) && File.ReadAllBytes(path).SequenceEqual(Encoding.ASCII.GetBytes(moved)),
            "all seven offsets saved without BOM");
        var saved=new RoomStyle().Saved;
        Check(saved.Rug==0 && saved.Offsets.Equals(draft.Offsets),"rug artwork stays in journal while rug position reloads");
        Check(!style.Save(new RoomDesign(),()=>false,true) && File.ReadAllText(path)==moved,
            "failed reset restores moved furniture");
        foreach (double x in new[]{0.5,double.NaN,double.NegativeInfinity,398.0})
        {
            draft.Offsets[Furnishing.Desk]=new Vector(x,0);
            Check(!style.Save(draft,()=>{ throw new InvalidOperationException(); }) && File.ReadAllText(path)==moved,
                "reject invalid draft before journal commit");
        }
        saved.Offsets=default(RoomOffsets);
        Check(style.Save(saved,()=>true) && File.ReadAllText(path)==original,"returning all items writes legacy bytes");
        foreach (string raw in new[]{"2|00000|407,23|0,-35|-350,34|-420,-60|-560,80|180,0|-194,-98",
            "2|11110|448,-36|0,0|0,0|28,123|445,-68|0,0|0,0"})
            Check(RoomDesign.Decode(raw).Encode()==raw,"preset-specific boundary coordinates");
        foreach (var bad in new[]{moved.Substring(0,moved.LastIndexOf('|')),moved+"|0,0",moved+"\n",
            "\ufeff"+moved,moved.Replace("2|","1|"),moved.Replace("32221","30221"),
            moved.Replace("32221","32121"),moved.Replace("32221","32201"),moved.Replace("-407","-408"),
            moved.Replace("-39","-40"),moved.Replace("-54","1"),moved.Replace("350","351"),
            moved.Replace("91","-0"),moved.Replace("91","+1"),moved.Replace("91","01"),
            moved.Replace("91","1.5"),moved.Replace("91"," 1"),new string('0',RoomDesign.MaxBytes+1)})
        {
            File.WriteAllText(path,bad);
            var invalid=new RoomStyle();
            Check(invalid.Unavailable && !invalid.Save(saved,()=>true) &&
                File.ReadAllBytes(path).SequenceEqual(Encoding.UTF8.GetBytes(bad)),"invalid layout preserved");
        }
    }
}
