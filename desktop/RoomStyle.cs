using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;

namespace XiaobaDesktop
{
    // Separate from room.json. Older versions can continue recording visits.
    internal struct RoomDesign
    {
        internal int Outfit,Desk,Tank,Light,Rug;
        internal bool Rain;
        internal RoomOffsets Offsets;
        // Seven ASCII header bytes and at most seven "|-999,-999" pairs.
        internal const int MaxBytes=7+RoomBounds.Count*10;
        private const string Coordinate=@"(0|-?[1-9][0-9]{0,2})";

        internal string Encode()
        {
            if (Outfit<0 || Outfit>3 || !RoomBounds.Valid(this)) throw new ArgumentOutOfRangeException();
            bool legacy=Offsets.IsEmpty;
            string header=new string(new[]{legacy ? '1' : '2','|',(char)('0'+Outfit),(char)('0'+Desk),(char)('0'+Tank),
                (char)('0'+Light),Rain ? '1' : '0'});
            if (legacy) return header;
            var text=new StringBuilder(header,MaxBytes);
            for (int i=0;i<RoomBounds.Count;i++)
            {
                Vector v=Offsets[(Furnishing)i];
                text.AppendFormat(CultureInfo.InvariantCulture,"|{0},{1}",(int)v.X,(int)v.Y);
            }
            return text.ToString();
        }

        internal static RoomDesign Decode(string raw)
        {
            if (raw==null) return new RoomDesign();
            if (raw.Length>MaxBytes) throw new IOException("外观文件过长。");
            string[] fields=raw.Split('|');
            bool legacy=fields.Length==2 && fields[0]=="1";
            bool positioned=fields.Length==2+RoomBounds.Count && fields[0]=="2";
            if ((!legacy && !positioned) || !Regex.IsMatch(fields[1],@"\A[0-3][0-2]{3}[01]\z"))
                throw new IOException("外观文件格式不正确。");
            var value=new RoomDesign { Outfit=raw[2]-'0',Desk=raw[3]-'0',Tank=raw[4]-'0',Light=raw[5]-'0',Rain=raw[6]=='1' };
            for (int i=2;i<fields.Length;i++)
            {
                Match pair=Regex.Match(fields[i],@"\A"+Coordinate+","+Coordinate+@"\z");
                if (!pair.Success) throw new IOException("家具位置格式不正确。");
                value.Offsets[(Furnishing)(i-2)]=new Vector(
                    int.Parse(pair.Groups[1].Value,CultureInfo.InvariantCulture),
                    int.Parse(pair.Groups[2].Value,CultureInfo.InvariantCulture));
            }
            if (!RoomBounds.Valid(value)) throw new IOException("家具位置超出小屋范围。");
            return value;
        }
    }

    internal sealed class RoomStyle
    {
        private static readonly string FileName=Path.Combine(Profile.Home,"room-style.txt");
        private static string Read() { return AssistantOptions.ReadSmall(FileName,RoomDesign.MaxBytes); }
        private string baseline;
        internal RoomDesign Saved { get; private set; }
        internal bool Unavailable { get; private set; }

        internal RoomStyle()
        {
            try { baseline=Read(); Saved=RoomDesign.Decode(baseline); }
            catch (IOException) { Unavailable=true; }
            catch (UnauthorizedAccessException) { Unavailable=true; }
        }

        internal bool Save(RoomDesign value,Func<bool> commitRoom,bool reset=false)
        {
            if (Unavailable) return false;
            try
            {
                if (Read()!=baseline) return false;
                string next;
                try { next=reset ? null : value.Encode(); }
                catch (ArgumentOutOfRangeException) { return false; }
                if (next!=baseline) Write(next);
                bool committed=false;
                try { committed=commitRoom(); }
                finally
                {
                    if (!committed && next!=baseline && Read()==next) Write(baseline);
                }
                if (!committed) return false;
                baseline=next;
                value.Rug=0;
                Saved=value;
                return true;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        private static void Write(string value)
        {
            if (value==null) File.Delete(FileName);
            else Messages.WriteSetting(FileName,value);
        }
    }
}
