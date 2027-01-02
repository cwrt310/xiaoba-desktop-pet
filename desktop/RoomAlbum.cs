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
        private static readonly int[] Dates={1,3,7,14,30,60,100,365};
        private static readonly string[] Chapters={"初次见面","送你一颗心","桃花结","书架下的小鲸","湖畔留影","月亮船","百日来信","相伴回忆录"};
        private static readonly string[] EnglishChapters={"First meeting","A heart for you","Peach ribbon","A little whale","By the lake","Moon boat","A hundred days","Our year"};
        private static string ChapterName(int i) { return L(Chapters[i],EnglishChapters[i]); }
        private static string RibbonFile { get { return Path.Combine(Profile.Home,"room-ribbon.txt"); } }
        private bool albumOpen,ribbonOn;
        private int selectedDay,albumMemory;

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
                    ToolTip=L("相伴 "+day+" 天","Day "+day)+" · "+ChapterName(Array.IndexOf(Dates,day)) };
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
                Label("TransferGuide",L((installed ? "先定位迁移工具。" : "先在预览版 ZIP 的 Windows 目录找到 Transfer-Xiaoba.ps1。")+
                    "从托盘退出小巴后，右键脚本选「使用 PowerShell 运行」。在原电脑选「是」导出，再在新电脑选「否」恢复。\n"+
                    "只导入自己的 .xiaoba 文件。含昵称和小屋记录。性格、互动习惯和画夹需在两端另选，不含消息、待办、长期记忆和密钥。文件未加密。",
                    (installed ? "Locate the transfer tool. " : "Find Transfer-Xiaoba.ps1 in the Windows folder of the preview ZIP. ")+
                    "Quit Xiaoba from the system tray. Right-click the script and choose Run with PowerShell. Choose Yes to export on the old PC and No to restore on the new PC.\n"+
                    "Only import your own .xiaoba files. They include your nickname and room records. Opt in on both PCs for traits, habits and sketches. Messages, tasks, long-term memory and keys are excluded. Files are unencrypted."));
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
                Label("TransferGuide",L("请到预览版 ZIP 的 Windows 目录查找 Transfer-Xiaoba.ps1。","Find Transfer-Xiaoba.ps1 in the Windows folder of the preview ZIP."));
            });
            ClickOn("AlbumBack",HideAlbum);
            ClickOn("AlbumSave",ExportCard);
            InitShowcase();
            ClickOn("AlbumMemory",delegate {
                if (albumOpen && previewItem==Souvenir.None) SelectPhoto(selectedDay,true);
            });
            ClickOn("AlbumGreet",delegate {
                if (!albumOpen || room.TotalDays<3) return;
                ShowDiary();
                interior.Greet();
                UpdateRoomLine();
            });
            ClickOn("AlbumRibbon",delegate {
                if (!albumOpen || room.TotalDays<7) return;
                if (!SaveRibbon(!ribbonOn)) { Label("AlbumHint",L("发带偏好没有保存，请稍后再试。","Could not save your ribbon choice. Try again.")); return; }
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
            albumMemory=0;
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
            CloseShowcase();
            Part<Image>("AlbumPhoto").Source=null;
            RefreshAlbum();
            Part<ScrollViewer>("RoomView").ScrollToTop();
        }

        private void RefreshAlbum()
        {
            Label("RoomDays",L("相伴 "+room.TotalDays+" 天",room.TotalDays+(room.TotalDays==1 ? " day" : " days"))+(albumOpen ? "  ‹" : "  ›"));
            Label("RoomTitle",albumOpen ? L("成长相册","Album") : readingDiary ? L("相伴日记","Journal") : L(PetName+"的小屋",PetName+" · Room"));
            var toggle=Part<Button>("AlbumToggle");
            int n=Dates.Count(d=>d<=room.TotalDays);
            toggle.IsEnabled=n>0 && !room.Unavailable;
            toggle.Content=albumOpen ? L("收起相册","Close album") : L("成长相册  ","Album  ")+n+" / "+Dates.Length;
            Label("NextVisit",n==Dates.Length ? L("来信都收好啦。想念哪一天，就回来翻翻。","All milestones are in your album.") :
                L("再来 "+(Dates[n]-room.TotalDays)+" 天解锁「"+Chapters[n]+"」。不用连续到访。",
                    (Dates[n]-room.TotalDays)+" more visit days to unlock “"+EnglishChapters[n]+"”. Visits can be on any days."));
            ShowPart("Album",albumOpen);
            ShowPart("DiaryIntro",!albumOpen);
            ShowPart("BondPage",!albumOpen);
            ShowPart("RoomEntries",!albumOpen);
            ShowPart("DiaryFoot",!albumOpen);
            if (!albumOpen) return;
            if (previewItem!=Souvenir.None) PreviewGift(previewItem);
            else SelectPhoto(selectedDay);
        }

        private void SelectPhoto(int day,bool nextMemory=false)
        {
            int index=Array.IndexOf(Dates,day);
            if (!albumOpen || previewItem!=Souvenir.None || index<0 || room.Unavailable || day>room.TotalDays) return;
            var summary=room.Through(day);
            if (summary==null) return;
            if (day!=selectedDay) albumMemory=0;
            selectedDay=day;
            Label("AlbumTitle",L("第 "+day+" 天","Day "+day)+"  ·  "+ChapterName(index));
            Part<Button>("AlbumShowcase").Content=L("纪念品预览","Souvenirs");
            var buttons=Part<System.Windows.Controls.Primitives.UniformGrid>("AlbumDates").Children;
            for(int i=0;i<Dates.Length;i++)
            {
                var b=(Button)buttons[i];
                b.IsEnabled=Dates[i]<=room.TotalDays;
                b.ToolTip=L("相伴 "+Dates[i]+" 天","Day "+Dates[i])+" · "+ChapterName(i);
                AutomationProperties.SetName(b,b.ToolTip.ToString());
                b.Background=Tone(i==index ? "Accent" : "Soft");
                b.Foreground=i==index ? Brushes.White : Tone("Link");
                AutomationProperties.SetItemStatus(b,!b.IsEnabled ? L("未解锁","Locked") : i==index ? L("当前照片","Selected") : L("已解锁","Unlocked"));
            }
            // Every topic is backed by credits through this photo's day. The
            // original postcard remains available as the final, neutral page.
            int[] topics=day==30 || day==60 || day==100 ?
                RoomJournal.VisitSummary.Activities.Where(bit=>summary.Count(bit)>0)
                    .OrderByDescending(summary.Count).Concat(new[]{0}).ToArray() : new[]{0};
            albumMemory=(albumMemory+(nextMemory ? 1 : 0))%topics.Length;
            int topic=topics[albumMemory];
            ShowPart("AlbumMemory",topics.Length>1);
            Part<Button>("AlbumMemory").Content=L("换段回忆","Next memory")+"  "+(albumMemory+1)+"/"+topics.Length;
            var photo=Part<Image>("AlbumPhoto");
            photo.Source=RoomPostcard.Draw(PetName,day,room.StartDate.Value,summary.Date,summary.Stars,
                summary.FocusDays,PlaySprites["idle"].Frames[0],topic);
            AutomationProperties.SetName(photo,L(PetName+"的第 "+day+" 天纪念照，"+summary.Date.ToString("yyyy 年 M 月 d 日")+
                "，"+summary.Stars+" 颗星光，专注 "+summary.FocusDays+" 天。",
                PetName+" · Day "+day+" · "+summary.Date.ToString("yyyy-MM-dd")+" · "+summary.Stars+" stars · "+summary.FocusDays+" focus days"));
            Label("AlbumStory",topic==0 ? AlbumLetter(summary) : MemoryLetter(summary,topic));
            ShowPart("AlbumGreet",room.TotalDays>=3);
            ShowPart("AlbumRibbon",room.TotalDays>=7);
            Part<Button>("AlbumRibbon").Content=ribbonOn ? L("摘下发带","Remove ribbon") : L("戴上发带","Wear ribbon");
            Label("AlbumHint",L("保存的图片含昵称、日期、累计数字和当前邮戳，不含信的正文。","Saving includes the nickname, dates, totals and selected postmark. The letter stays here."));
        }

        internal static string AlbumLetter(RoomJournal.VisitSummary visit)
        {
            string met=MemoryDate(visit.Met);
            if (visit.Stars==visit.Days)
            {
                if (visit.Days==30) return L("从 "+met+" 初遇那天起，每次见面我都收下一颗星。第三十颗刚好能串起一只风铃。",
                    "I’ve saved a star for every day together since we met on "+met+". Thirty is just enough to make a chime.");
                if (visit.Days==60) return L("我把初遇的日子写在了纸船里，"+met+"。想靠岸的时候，窗台就是我们的码头。",
                    "I wrote the date we met, "+met+", inside the paper boat. Our windowsill can be its little harbor.");
                if (visit.Days==100) return L("百日来信 · "+met+"，我收到了第一颗星。今天的星冠上有一颗蓝色的小珠子，里面藏着那一天的光。忙的时候不用特意来。",
                    "A hundred days · My first star dates back to "+met+". The blue pearl on my crown holds its light. Come by whenever you like.");
            }
            if (visit.Days>=100)
            {
                string[] events=PanelTheme.English ?
                    new[]{"you patted my head","we shared tea","I kept you company as you focused","we won stars in the shoal party"} :
                    new[]{"你摸摸我的头","我们在窗边喝茶","我陪你专注","我们在鱼群派对摘到了星星"};
                int[] counts={visit.PatDays,visit.TeaDays,visit.FocusDays,visit.PuzzleDays};
                var highlights=Enumerable.Range(0,4).Where(i=>counts[i]>0).OrderByDescending(i=>counts[i])
                    .Select(i=>L("有 "+counts[i]+" 天，"+events[i]+"。","On "+counts[i]+(counts[i]==1 ? " day, " : " days, ")+events[i]+". "));
                string note=visit.Days>=365 ? L("把这 365 天的星光串起来，够从书桌一直挂到湖边了。","We’ve gathered 365 days of stars. That’s enough to reach from my desk to the lake.") :
                    L("相伴一百天了，我想给你写封信。","A hundred days together. I wanted to write you a letter.");
                return note+"\n"+String.Concat(highlights)+(visit.Days>=365 ?
                    L("下次见面，想不想一起翻翻第一张照片？","Let’s look back at that first photo next time.") :
                    L("忙的时候不用特意来，想起我时推开门就好。","There’s no rush to visit. Come by whenever you like."));
            }
            if (visit.Days==60) return L("小鲸说，想去湖上看月亮。我就折了一条小船。你来了，我们就出发。","The whale wanted to see the moon on the lake, so I folded a boat. We can set off whenever you like.");
            if (visit.Days==30) return L("我把这三十天攒下的星光放进了照片里。"+(visit.FocusDays>0 ?
                "其中有 "+visit.FocusDays+" 天，我陪你安静地做完了自己的事。" : "你来看看我，就是很好的事。"),
                "I tucked thirty days of starlight into this photo. I’m glad you stopped by.");
            if (visit.Days==14) return L("我在书架下面挂了一只小鲸。以后你看书，它就陪你在字里行间游泳。","I hung a little whale under the shelf. It can swim between the lines as you read.");
            if (visit.Days==7) return L("把一朵桃花系在头发上，春天就能多留一会儿了。","I can keep spring a little longer with a peach blossom in my hair.");
            if (visit.Days==3) return L("我学会了一个特别的招呼。点一下，让我做给你看。","I learned a special greeting. Tap the heart button and I’ll show you.");
            return L("第一次推开门的日子记在这儿了。想怎么叫我？在小屋的「装扮」里给我起个名字吧。","Here’s the day we met. Pick a nickname for me under Style in the room.");
        }

        private void ExportCard()
        {
            var photo=Part<Image>("AlbumPhoto").Source as BitmapSource;
            if (!albumOpen || previewItem!=Souvenir.None || photo==null) return;
            var save=new SaveFileDialog { FileName="Xiaoba-Day-"+selectedDay+".png",AddExtension=true,
                DefaultExt=".png",Filter=L("PNG 图片 (*.png)|*.png","PNG image (*.png)|*.png"),Title=L("另存纪念照","Save a keepsake"),OverwritePrompt=false };
            try
            {
                if (save.ShowDialog(this)!=true) return;
                if (!String.Equals(Path.GetExtension(save.FileName),".png",StringComparison.OrdinalIgnoreCase))
                { Label("AlbumHint",L("请选择 .png 文件名。","Choose a .png filename.")); return; }
                SavePostcard(photo,save.FileName);
                Label("AlbumHint",L("已保存到 ","Saved to ")+save.FileName);
            }
            catch (IOException) { Label("AlbumHint",L("无法保存。请换一个新文件名，已有文件不会被覆盖。","Could not save. Choose a new filename. Existing files are never overwritten.")); }
            catch (UnauthorizedAccessException) { Label("AlbumHint",L("这个位置不能写入，请换个文件夹。","Cannot write here. Choose another folder.")); }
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
