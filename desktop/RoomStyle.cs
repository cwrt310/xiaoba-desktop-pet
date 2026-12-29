using System;
using System.IO;

namespace XiaobaDesktop
{
    // Separate from room.json. Older versions can continue recording visits.
    internal struct RoomDesign
    {
        internal int Outfit,Desk,Tank,Light,Rug;
        internal bool Rain;

        internal string Encode()
        {
            if (Outfit<0 || Outfit>3 || Desk<0 || Desk>2 || Tank<0 || Tank>2 || Light<0 || Light>2)
                throw new ArgumentOutOfRangeException();
            return new string(new[]{'1','|',(char)('0'+Outfit),(char)('0'+Desk),(char)('0'+Tank),
                (char)('0'+Light),Rain ? '1' : '0'});
        }

        internal static RoomDesign Decode(string raw)
        {
            if (raw==null) return new RoomDesign();
            if (raw.Length!=7 || !System.Text.RegularExpressions.Regex.IsMatch(raw,@"\A1\|[0-3][0-2]{3}[01]\z"))
                throw new IOException("外观文件格式不正确。");
            return new RoomDesign { Outfit=raw[2]-'0',Desk=raw[3]-'0',Tank=raw[4]-'0',Light=raw[5]-'0',Rain=raw[6]=='1' };
        }
    }

    internal sealed class RoomStyle
    {
        private static readonly string FileName=Path.Combine(Profile.Home,"room-style.txt");
        private static string Read() { return AssistantOptions.ReadSmall(FileName,7); }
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
                string next=reset ? null : value.Encode();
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
