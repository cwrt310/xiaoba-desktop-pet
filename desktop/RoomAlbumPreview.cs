using System;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace XiaobaDesktop
{
    internal sealed partial class CompanionWindow
    {
        private readonly RoomSouvenirs souvenirs=new RoomSouvenirs();
        private Souvenir previewItem;

        private static string MemoryDate(DateTime date)
        {
            return date.ToString(L("yyyy 年 M 月 d 日","MMM d, yyyy"),CultureInfo.InvariantCulture);
        }

        internal static string MemoryLetter(RoomJournal.VisitSummary visit,int topic)
        {
            int count=visit.Count(topic);
            if (count==0) return AlbumLetter(visit);
            string first=MemoryDate(visit.First(topic));
            string times=count+L(" 天",count==1 ? " day" : " days");
            if (visit.Days==60)
            {
                string last=MemoryDate(visit.Latest(topic));
                string detail=topic==RoomDay.PatBit ? L("你伸手摸了摸我的头","you patted my head") :
                    topic==RoomDay.TeaBit ? L("我们一起喝了茶","we had tea") :
                    topic==RoomDay.FocusBit ? L("我陪你专注了一会儿","we spent some time focusing") :
                    L("我们在鱼群派对摘到了星星","we won a star at the shoal party");
                return L("翻到 "+last+" 那一页，"+detail+"。我想把这一页折成小船，载着我们去湖心捞月亮。",
                    "I found the page for "+last+", when "+detail+". Let’s fold it into a boat and fish for the moon.");
            }
            string memory;
            switch (topic)
            {
                case RoomDay.PatBit:
                    memory=L(first+"，你第一次摸了摸我的头。到拍照这天，有 "+times+" 收到这样的问候啦。",
                        "My first head pat was on "+first+". By the day of this photo, you’d patted my head on "+times+"."); break;
                case RoomDay.TeaBit:
                    memory=L("还记得 "+first+" 的第一杯茶吗？这 "+visit.Days+" 天里，有 "+times+" 我们一起喝了茶。",
                        "Remember our first cup on "+first+"? We’ve shared tea on "+times+" out of "+visit.Days+"."); break;
                case RoomDay.FocusBit:
                    memory=L("从 "+first+" 第一次陪你专注，到这张照片拍下时，我们已有 "+times+" 一起安静做事。",
                        "Our first focus session was on "+first+". By the time of this photo we’d worked quietly together on "+times+"."); break;
                default:
                    memory=L("鱼群派对的第一颗星，记在 "+first+"。数一数，有 "+times+" 我们一起摘到了星星。",
                        "Our first shoal star is dated "+first+". We’ve collected stars together on "+times+"."); break;
            }
            if (visit.Days==30) return memory+L("我把这些日子串成了窗边的风铃。"," I strung those days onto a wind chime.");
            return L("百日来信 · ","Day 100 · ")+memory+L("那天的光，我悄悄藏进了星冠。"," I tucked a little light from that first day into my crown.");
        }

        private static string GiftName(Souvenir item)
        {
            return item==Souvenir.Chime ? L("星愿风铃","Wind chime") :
                item==Souvenir.Boat ? L("月亮船","Moon boat") : L("百日星冠","Star crown");
        }

        private void InitShowcase()
        {
            var row=Part<UniformGrid>("AlbumGifts");
            foreach (var item in RoomSouvenirs.Items)
            {
                var gift=item;
                var tab=new Button { Margin=new Thickness(2,0,2,0),Padding=new Thickness(0) };
                tab.Click+=delegate { if (previewItem!=Souvenir.None) PreviewGift(gift); };
                row.Children.Add(tab);
            }
            ClickOn("AlbumShowcase",delegate {
                if (!albumOpen || room.Unavailable) return;
                if (previewItem!=Souvenir.None)
                {
                    CloseShowcase();
                    SelectPhoto(selectedDay);
                    return;
                }
                ShowPart("AlbumPreview",true);
                foreach (string name in new[]{"AlbumPhoto","AlbumDates","AlbumSave","AlbumActions"}) ShowPart(name,false);
                PreviewGift(selectedDay>=100 ? Souvenir.Crown : selectedDay>=60 ? Souvenir.Boat : Souvenir.Chime);
            });
            ClickOn("AlbumApply",delegate {
                if (!albumOpen || room.Unavailable || previewItem==Souvenir.None ||
                    room.TotalDays<RoomSouvenirs.Day(previewItem)) return;
                if (!souvenirs.Toggle(previewItem,room.TotalDays))
                {
                    Label("AlbumHint",L("未能保存，原有布置已保留。请重新打开面板再试。","Could not save. Your previous decor is unchanged. Reopen the panel to retry."));
                    return;
                }
                ShowDiary();
            });
        }

        private void CloseShowcase()
        {
            if (previewItem==Souvenir.None) return;
            previewItem=Souvenir.None;
            Part<Viewbox>("AlbumRoom").Child=null;
            ShowPart("AlbumPreview",false);
            ShowPart("AlbumApply",false);
            foreach (string name in new[]{"AlbumPhoto","AlbumDates","AlbumSave","AlbumActions"}) ShowPart(name,true);
        }

        private void PreviewGift(Souvenir item)
        {
            if (!albumOpen || room.Unavailable) return;
            previewItem=item;
            Label("AlbumTitle",L("小屋纪念品 · 预览","Room souvenirs · Preview"));
            Part<Button>("AlbumShowcase").Content=L("返回照片","Back to photo");
            var buttons=Part<UniformGrid>("AlbumGifts").Children;
            var shown=souvenirs.Visible(room.TotalDays);
            for (int i=0;i<RoomSouvenirs.Items.Length;i++)
            {
                var gift=RoomSouvenirs.Items[i];
                var button=(Button)buttons[i];
                int day=RoomSouvenirs.Day(gift);
                button.Content=((shown&gift)!=0 ? "✓ " : "")+L(day+" 天","Day "+day)+" · "+GiftName(gift);
                button.Background=Tone(gift==item ? "Accent" : "Soft");
                button.Foreground=gift==item ? Brushes.White : Tone("Link");
                AutomationProperties.SetItemStatus(button,(gift==item ? L("预览中，","Previewing, ") : "")+
                    (room.TotalDays<day ? L("未解锁","Locked") : (shown&gift)!=0 ? L("使用中","In use") : L("已解锁","Unlocked")));
            }
            var frame=Part<Viewbox>("AlbumRoom");
            interior.PreviewSouvenirs(frame,souvenirs,item,room.Rug,room.Level,room.Growth);
            AutomationProperties.SetName(frame,GiftName(item)+L("预览"," preview"));
            Label("AlbumStory",item==Souvenir.Chime ? L("窗户左边挂着一串玻璃风铃。风吹过时，星星就落在纸条上。","A glass chime hangs on the left. A star has landed on its paper tail.") :
                item==Souvenir.Boat ? L("一弯月亮托着纸船，停在窗台右边。纸鹤低头就能看见它。","A crescent cradles a paper boat on the right side of the windowsill.") :
                L(PetName+"在星冠上镶了一颗湖蓝色的珠子。可以和桃花结一起戴，小睡和传星时会摘下。","The crown has a lake-blue pearl. It goes with the ribbon and rests during naps and star toss."));
            int threshold=RoomSouvenirs.Day(item);
            bool locked=room.TotalDays<threshold;
            ShowPart("AlbumApply",!locked && !souvenirs.Unavailable);
            Part<Button>("AlbumApply").Content=(shown&item)!=0 ?
                (item==Souvenir.Crown ? L("摘下星冠","Take off crown") : L("收起","Put away ")+GiftName(item)) :
                (item==Souvenir.Chime ? L("挂上风铃","Hang chime") : item==Souvenir.Boat ? L("摆上月亮船","Place boat") : L("戴上星冠","Wear crown"));
            Label("AlbumHint",souvenirs.Unavailable ? L("无法读取 room-souvenir.txt，已保留原件。","Cannot read room-souvenir.txt. The original has been preserved.") :
                locked ? L("相伴 "+threshold+" 天即可使用，不用连续到访。预览不会改变进度或布置。",
                    "Available after "+threshold+" days together. Gaps are fine. Previewing leaves your progress and decor unchanged.") :
                L("只在小屋显示。可随时收起，往日的回忆都会保留。","Shown in the room only. Putting it away keeps every memory."));
        }
    }
}
