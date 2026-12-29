using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace XiaobaDesktop
{
    internal sealed partial class CompanionWindow
    {
        private static readonly int[] Dates={1,3,7,14,30,100,365};
        private static readonly string[] Chapters={"初次见面","送你一颗心","桃花结","书架下的小鲸","湖畔留影","百日来信","相伴回忆录"};
        private static string RibbonFile { get { return Path.Combine(Profile.Home,"room-ribbon.txt"); } }
        private bool albumOpen,ribbonOn;
        private int selectedDay;

        private void InitAlbum()
        {
            try { ribbonOn=AssistantOptions.ReadSmall(RibbonFile,1)=="1"; }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            var row=Part<System.Windows.Controls.Primitives.UniformGrid>("AlbumDates");
            foreach(int d in Dates)
            {
                int day=d;
                var tab=new Button { Content=day.ToString(),Margin=new Thickness(2,0,2,0),Padding=new Thickness(0),
                    ToolTip="相伴 "+day+" 天 · "+Chapters[Array.IndexOf(Dates,day)] };
                AutomationProperties.SetName(tab,tab.ToolTip.ToString());
                tab.Click+=delegate { SelectPhoto(day); };
                row.Children.Add(tab);
            }
            ClickOn("AlbumToggle",ToggleAlbum);
            ClickOn("VisitAlbum",ToggleAlbum);
            ClickOn("TransferInfo",delegate {
                bool show=Part<Border>("TransferHelp").Visibility!=Visibility.Visible;
                ShowPart("TransferHelp",show);
                if (!show) return;
                bool installed=File.Exists(TransferTool);
                ShowPart("TransferLocate",installed);
                Label("TransferGuide",(installed ? "先定位迁移工具。" : "先在预览版 ZIP 的 Windows 目录找到 Transfer-Xiaoba.ps1。")+
                    "从托盘退出小巴后，右键脚本选「使用 PowerShell 运行」。在原电脑选「是」导出，再在新电脑选「否」恢复。\n"+
                    "只导入自己的 .xiaoba 文件。包含昵称和小屋记录，不含消息、待办、长期记忆和密钥。请妥善保管。");
            });
            ClickOn("TransferLocate",delegate {
                try
                {
                    if (File.Exists(TransferTool))
                    {
                        var explorer=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe");
                        System.Diagnostics.Process.Start(explorer,"/select,\""+TransferTool+"\"");
                        return;
                    }
                }
                catch (System.ComponentModel.Win32Exception) { }
                Label("TransferGuide","请到预览版 ZIP 的 Windows 目录查找 Transfer-Xiaoba.ps1。");
            });
            ClickOn("AlbumBack",HideAlbum);
            ClickOn("AlbumSave",ExportCard);
            ClickOn("AlbumGreet",delegate {
                if (!albumOpen || room.TotalDays<3) return;
                ShowDiary();
                interior.Greet();
                UpdateRoomLine();
            });
            ClickOn("AlbumRibbon",delegate {
                if (!albumOpen || room.TotalDays<7) return;
                if (!SaveRibbon(!ribbonOn)) { Label("AlbumHint","发带偏好没有保存，请稍后再试。"); return; }
                ShowDiary();
            });
        }

        private static string TransferTool
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Transfer-Xiaoba.ps1"); }
        }

        private void ToggleAlbum()
        {
            if (editingRoom || room==null || room.Unavailable || room.TotalDays==0) return;
            if (albumOpen) { HideAlbum(); return; }
            if (!readingDiary) ShowDiary();
            albumOpen=true;
            selectedDay=Dates.Last(d=>d<=room.TotalDays);
            RefreshAlbum();
            Part<ScrollViewer>("RoomView").ScrollToTop();
        }

        private bool SaveRibbon(bool show)
        {
            try
            {
                if (resetRoom) File.Delete(RibbonFile);
                else Messages.WriteSetting(RibbonFile,show ? "1" : "0");
                ribbonOn=show;
                interior.ShowRibbon(show);
                return true;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        private void HideAlbum()
        {
            if (!albumOpen) return;
            albumOpen=false;
            Part<Image>("AlbumPhoto").Source=null;
            RefreshAlbum();
            Part<ScrollViewer>("RoomView").ScrollToTop();
        }

        private void RefreshAlbum()
        {
            Label("RoomDays","相伴 "+room.TotalDays+" 天"+(albumOpen ? "  ‹" : "  ›"));
            Label("RoomTitle",albumOpen ? "成长相册" : readingDiary ? "相伴日记" : PetName+"的小屋");
            var toggle=Part<Button>("AlbumToggle");
            int n=Dates.Count(d=>d<=room.TotalDays);
            toggle.IsEnabled=n>0 && !room.Unavailable;
            toggle.Content=albumOpen ? "收起相册" : "成长相册  "+n+" / "+Dates.Length;
            Label("NextVisit",n==Dates.Length ? "七张来信都收好啦。想念哪一天，就回来翻翻。" :
                "再来 "+(Dates[n]-room.TotalDays)+" 天解锁「"+Chapters[n]+"」。不用连续到访。");
            ShowPart("Album",albumOpen);
            ShowPart("DiaryIntro",!albumOpen);
            ShowPart("BondPage",!albumOpen);
            ShowPart("RoomEntries",!albumOpen);
            ShowPart("DiaryFoot",!albumOpen);
            if (albumOpen) SelectPhoto(selectedDay);
        }

        private void SelectPhoto(int day)
        {
            int index=Array.IndexOf(Dates,day);
            if (!albumOpen || index<0 || room.Unavailable || day>room.TotalDays) return;
            var summary=room.Through(day);
            if (summary==null) return;
            selectedDay=day;
            Label("AlbumTitle","第 "+day+" 天  ·  "+Chapters[index]);
            var buttons=Part<System.Windows.Controls.Primitives.UniformGrid>("AlbumDates").Children;
            for(int i=0;i<Dates.Length;i++)
            {
                var b=(Button)buttons[i];
                b.IsEnabled=Dates[i]<=room.TotalDays;
                b.Background=i==index ? PanelTheme.Paint("#3F56C8") : PanelTheme.Paint("#ECEFFD");
                b.Foreground=i==index ? Brushes.White : PanelTheme.Paint("#425BA4");
                AutomationProperties.SetItemStatus(b,!b.IsEnabled ? "未解锁" : i==index ? "当前照片" : "已解锁");
            }
            var photo=Part<Image>("AlbumPhoto");
            photo.Source=RoomPostcard.Draw(PetName,day,room.StartDate.Value,summary.Date,summary.Stars,
                summary.FocusDays,PlaySprites["idle"].Frames[0]);
            AutomationProperties.SetName(photo,PetName+"的第 "+day+" 天纪念照，"+summary.Date.ToString("yyyy 年 M 月 d 日")+
                "，"+summary.Stars+" 颗星光，专注 "+summary.FocusDays+" 天。");
            Label("AlbumStory",AlbumLetter(summary));
            ShowPart("AlbumGreet",room.TotalDays>=3);
            ShowPart("AlbumRibbon",room.TotalDays>=7);
            Part<Button>("AlbumRibbon").Content=ribbonOn ? "摘下发带" : "戴上发带";
            Label("AlbumHint","图片含昵称、日期和累计数字。只在你点保存时导出到所选位置。");
        }

        internal static string AlbumLetter(RoomJournal.VisitSummary visit)
        {
            string[] events={
                "你摸摸我的头","我们在窗边喝茶","我陪你专注","我们在鱼群派对摘到了星星"
            };
            int[] counts={visit.PatDays,visit.TeaDays,visit.FocusDays,visit.PuzzleDays};
            if (visit.Days>=100)
            {
                var highlights=Enumerable.Range(0,4).Where(i=>counts[i]>0).OrderByDescending(i=>counts[i])
                    .Select(i=>"有 "+counts[i]+" 天，"+events[i]+"。");
                string note=visit.Days>=365 ? "把这 365 天的星光串起来，够从书桌一直挂到湖边了。" :
                    "相伴一百天了，我想给你写封信。";
                return note+"\n"+String.Concat(highlights)+(visit.Days>=365 ?
                    "下次见面，想不想一起翻翻第一张照片？" : "忙的时候不用特意来，想起我时推开门就好。");
            }
            if (visit.Days==30) return "我把这三十天攒下的星光放进了照片里。"+(visit.FocusDays>0 ?
                "其中有 "+visit.FocusDays+" 天，我陪你安静地做完了自己的事。" : "你来看看我，就是很好的事。");
            if (visit.Days==14) return "我在书架下面挂了一只小鲸。以后你看书，它就陪你在字里行间游泳。";
            if (visit.Days==7) return "把一朵桃花系在头发上，春天就能多留一会儿了。";
            if (visit.Days==3) return "我学会了一个特别的招呼。点一下，让我做给你看。";
            return "第一次推开门的日子记在这儿了。想怎么叫我？在小屋的「装扮」里给我起个名字吧。";
        }

        private void ExportCard()
        {
            var photo=Part<Image>("AlbumPhoto").Source as BitmapSource;
            if (!albumOpen || photo==null) return;
            var save=new SaveFileDialog { FileName="Xiaoba-Day-"+selectedDay+".png",AddExtension=true,
                DefaultExt=".png",Filter="PNG 图片 (*.png)|*.png",Title="另存纪念照",OverwritePrompt=false };
            try
            {
                if (save.ShowDialog(this)!=true) return;
                if (!String.Equals(Path.GetExtension(save.FileName),".png",StringComparison.OrdinalIgnoreCase))
                { Label("AlbumHint","请选择 .png 文件名。"); return; }
                SavePostcard(photo,save.FileName);
                Label("AlbumHint","已保存到 "+save.FileName);
            }
            catch (IOException) { Label("AlbumHint","无法保存。请换一个新文件名，已有文件不会被覆盖。"); }
            catch (UnauthorizedAccessException) { Label("AlbumHint","这个位置不能写入，请换个文件夹。"); }
        }

        internal static void SavePostcard(BitmapSource photo,string file)
        {
            var png=new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(photo));
            using(var data=new MemoryStream())
            {
                png.Save(data);
                using(var stream=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                    data.WriteTo(stream);
            }
        }
    }
}
