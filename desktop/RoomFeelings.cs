using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace XiaobaDesktop
{
    internal enum Feeling { Calm, Curious, Bashful, Drowsy, Thrilled, Absorbed }

    // Feelings last for a few turns, not for days. No ticking thread or saved score.
    internal sealed class RoomFeelings
    {
        private readonly Random random;
        private readonly RoomBond bond;
        private Feeling recent;
        private DateTime changed, lastIdea;
        private int quietTurns;
        private Motif? lastSubject;

        internal RoomFeelings(RoomBond owner,Random source)
        {
            bond=owner; random=source;
        }

        internal void Reset()
        {
            changed=lastIdea=DateTime.MinValue;
            recent=Feeling.Calm;
            lastSubject=null;
            quietTurns=0;
        }

        internal Feeling At(DateTime now)
        {
            if (!bond.Habits.Enabled) return Feeling.Calm;
            double age=(now-changed).TotalSeconds;
            bool sameSession=changed.Date==now.Date && age>=0 && age<240;
            if (sameSession && age<75)
            {
                if (recent==Feeling.Thrilled && age>30) return Feeling.Curious;
                if (recent==Feeling.Bashful && age>25) return Feeling.Calm;
                return recent;
            }
            if (now.Hour>=22 || now.Hour<6 || (sameSession && quietTurns>=5)) return Feeling.Drowsy;
            return Feeling.Calm;
        }

        internal void Notice(string action,DateTime now)
        {
            if (!bond.Habits.Enabled) return;
            if (changed>now || now.Date!=changed.Date || now-changed>=TimeSpan.FromMinutes(4) ||
                action=="nap" || action=="rugrest" || action=="tea") quietTurns=0;
            else if (action=="study" || action=="write" || action=="tend" || action=="watchfish" || action=="light")
                quietTurns=Math.Min(5,quietTurns+1);
            if (action=="pat") recent=Feeling.Bashful;
            else if (action=="star" || action=="award" || action=="catch" || action=="sketch" || action=="focus" || action=="work_done")
                recent=Feeling.Thrilled;
            else if (action=="watchfish" || action=="tend" || action=="light" || action=="layout")
                recent=Feeling.Curious;
            else if (action=="study" || action=="write") recent=quietTurns>=4 ? Feeling.Drowsy : Feeling.Absorbed;
            else if (action=="nap" || action=="tea" || action=="rugrest" || action=="miss" || action=="build_fail") recent=Feeling.Calm;
            else return;
            changed=now;
        }

        internal static double Weight(Feeling mood,string action)
        {
            switch(mood)
            {
                case Feeling.Bashful: return action=="tea" || action=="rugrest" ? 2.1 : action=="invite" ? .1 : 1;
                case Feeling.Curious: return action=="watchfish" || action=="tend" || action=="light" ? 1.65 : 1;
                case Feeling.Thrilled: return action=="invite" || action=="fishing" ? 2 : 1;
                case Feeling.Drowsy: return action=="nap" || action=="rugrest" ? 2.4 : .85;
                case Feeling.Absorbed: return action=="study" || action=="write" || action=="rain" ? 1.75 : 1;
                default: return 1;
            }
        }

        internal RoomSketch Think(DateTime now,bool rain,bool automatic,string previous,bool present=false)
        {
            var book=bond.Pages;
            if (!bond.Habits.Enabled || book.Unavailable) return null;
            if (automatic && (!book.CanAdd(now) || (now-lastIdea).TotalMinutes<12)) return null;
            var frame=bond.Mind.At(now);
            bool night=!frame.Daylight;
            double study=frame.Bias(Trait.Study), close=frame.Bias(Trait.Close), explore=frame.Bias(Trait.Explore);
            double[] weights={explore, .8*explore, close, study, explore, 1.7*study, close};
            double total=0;
            for (int i=0;i<weights.Length;i++)
            {
                var subject=(Motif)i;
                string action=RoomSketch.Activities[i];
                if ((!rain && subject==Motif.Rain) || (night && (subject==Motif.Fish || subject==Motif.Daisy)) ||
                    (book.Count>0 && book[0].Subject==subject) || lastSubject==subject) weights[i]=0;
                if (action==previous) weights[i]*=.18;
                if (subject==Motif.Moon && night) weights[i]*=1.8;
                for (int j=1;j<book.Count;j++) if (book[j].Subject==subject) weights[i]*=.45;
                weights[i]*=frame.Weight(action);
                total+=weights[i];
            }
            int index=0;
            double sample=random.NextDouble()*total;
            while (index<weights.Length-1 && (sample-=weights[index])>=0) index++;
            lastIdea=now;
            lastSubject=(Motif)index;
            string line=night ? "睡前还想画一张小画。" :
                frame.Mood==Feeling.Bashful ? "别偷看呀，等我画完再给你。" :
                "我想把今天的小屋画下来。";
            // A suggestion can be inspected without starting it. Only a
            // committed room turn may spend a cross-surface recall.
            if (automatic && book.Count>0 && book[0].Day<now.Date && bond.Habits.CanRecall(now) &&
                bond.Mind.Rhythm.CanMention(book[0],now) && (!present ||
                bond.Habits.TryRecall(now,()=>bond.Mind.Rhythm.Mention(book[0],now))))
            {
                var page=book[0];
                line=page.Shared ? "昨天你给《"+page.Title+"》添的星星，我还留着。" :
                    "昨天画了《"+page.Title+"》，今天换个题材吧。";
            }
            return new RoomSketch((Motif)index,now,automatic,line);
        }

        internal bool Valid(RoomSketch trip,DateTime now)
        {
            return bond.Habits.Enabled && trip.Fresh(now);
        }

        internal void Finish(RoomSketch trip,DateTime now)
        {
            if (!Valid(trip,now)) return;
            if (bond.Pages.CanAdd(now))
            {
                trip.Stored=bond.Pages.Add(new SketchPage(now,trip.Subject,trip.Shared));
                trip.Failed=!trip.Stored;
            }
            if (trip.Stored && trip.Shared) bond.Mind.Event("sketch",now);
            else Notice(trip.Shared ? "star" : "write",now);
        }
    }
    internal sealed partial class CompanionWindow
    {
        private int pageIndex,shownMood=-2;
        private RoomSketch displayedDrawing;
        private bool starVisible, sharedStar, smallPaper;
        private string drawingCaption;

        private void ConnectSketches()
        {
            interior.MayContinue=trip=>bond.Feelings.Valid(trip,DateTime.Now) &&
                !model.Clock.Active && !context.Locked && !editingRoom &&
                (!trip.Automatic || (CanAct() && timerMenu==TimerMenu.None));
            interior.SketchFinished=trip=>bond.Feelings.Finish(trip,DateTime.Now);
            interior.Felt=key=>bond.Mind.Finished(key,DateTime.Now);
        }

        private void InitSketches()
        {
            ClickOn("SketchPrevious",delegate { pageIndex--; RefreshSketchbook(); });
            ClickOn("SketchNext",delegate { pageIndex++; RefreshSketchbook(); });
            ClickOn("SketchStart",delegate {
                if (model.Clock.Active || !readingDiary || !bond.Habits.Enabled || context.Locked) return;
                var trip=bond.Feelings.Think(DateTime.Now,roomStyle.Saved.Rain,false,interior.JustFinished);
                if (trip!=null) PreviewMoment(trip.Observe());
            });
            ClickOn("AddSketchStar",delegate {
                interior.ExpireSketch(DateTime.Now);
                if (!interior.CanJoin || !interior.MayContinue(interior.Painting)) { UpdateRoomLine(); return; }
                interior.Painting.Shared=true;
                UpdateRoomLine();
            });
        }

        private void RefreshSketchbook()
        {
            var pages=bond.Pages;
            bool enabled=bond.Habits.Enabled && !pages.Unavailable;
            bool canAdd=pages.CanAdd(DateTime.Today);
            var draw=Part<Button>("SketchStart");
            draw.IsEnabled=enabled && !model.Clock.Active && !context.Locked;
            draw.Content=canAdd ? L("让小巴画一张","Draw a picture") : L("再画一张预览","Preview another");
            ShowPart("SketchStart",enabled);
            ShowPart("SketchShelf",enabled || pages.Count>0);
            ShowPart("StoredPicture",pages.Count>0);
            ShowPart("SketchPages",pages.Count>1);
            if (pages.Count==0)
            {
                pageIndex=0;
                Part<Image>("StoredPicture").Source=null;
                Label("SketchName",L("小巴的画夹","Sketchbook"));
                Label("SketchNote",L("她会自己找灵感。每天收好第一幅，留下最近七幅。","The first sketch each day goes here. The latest seven are kept."));
                return;
            }
            pageIndex=(pageIndex+pages.Count)%pages.Count;
            var page=pages[pageIndex];
            Part<Image>("StoredPicture").Source=RoomSketchArt.Get(page.Subject,page.Shared);
            Label("SketchIndex",(pageIndex+1)+" / "+pages.Count);
            Label("SketchName",L("画夹  ·  "+page.Title,"Sketchbook"));
            Label("SketchNote",L(page.Day.ToString("M 月 d 日")+(page.Shared ? "    你添了颗星，我画了剩下的。" : "    小巴独自画的一页。"),page.Day.ToString("MM/dd")+(page.Shared ? " · Together" : " · By Xiaoba")));
        }

        private void HideSketchOverlay()
        {
            displayedDrawing=null;
            starVisible=false;
            ShowPart("SketchPaper",false);
            ShowPart("AddSketchStar",false);
        }

        private void ShowFeeling(RoomSketch active,RoomSketch done)
        {
            if (editingRoom || readingDiary || floating) return;
            int mood=!bond.Habits.Enabled || interior.Playing || model.Clock.Active || context.Suppress ||
                roomQuiet>DateTime.UtcNow ? -1 :
                (int)(active!=null ? (interior.WithPencil ? Feeling.Absorbed : Feeling.Curious) :
                done!=null ? (done.Shared ? Feeling.Thrilled : Feeling.Calm) : bond.Feelings.At(DateTime.Now));
            if (shownMood==mood) return;
            shownMood=mood;
            var b=Part<Button>("RoomThoughts");
            b.Content=mood<0 ? L("心事","Thoughts") :
                L(XiaobaMind.MoodName((Feeling)mood)+" · 心事",((Feeling)mood).ToString()+" · Mood");
            var tone=mood==(int)Feeling.Bashful ? "Danger" : mood==(int)Feeling.Thrilled ? "Gold" :
                mood==(int)Feeling.Curious ? "Link" : "Violet";
            b.Background=Tone(tone=="Link" ? "Soft" : tone+"Fill");
            b.Foreground=Tone(tone);
        }

        private bool showingResult,drawingShared;
        private int lastInk=-1;
        // Sweep the colours into view in broad overlapping strokes. The nib
        // follows the same path as the mask, using the room animation clock.
        private void RevealDrawing(double progress)
        {
            int frame=(int)(progress*180);
            if (frame==lastInk) return;
            lastInk=frame;
            var image=Part<Image>("FinishedPicture");
            var nib=Part<Canvas>("SketchNib");
            var card=Part<Border>("SketchPaper");
            card.Opacity=Math.Min(1,progress*12);
            if (frame==180)
            {
                image.OpacityMask=null;
                nib.Visibility=Visibility.Collapsed;
                return;
            }
            var path=new StreamGeometry();
            var tip=new Point(13,7);
            double distance=progress*6;
            using (var c=path.Open())
            {
                c.BeginFigure(tip,false,false);
                for (int i=0;i<=Math.Floor(distance);i++)
                {
                    double f=Math.Min(1,distance-i);
                    double across=(1-Math.Cos(f*Math.PI))*.5;
                    tip=new Point(13+126*(i%2==0 ? across : 1-across),7+14.6*(i+f)+1.4*Math.Sin(f*2*Math.PI));
                    c.LineTo(tip,true,true);
                }
            }
            path.Freeze();
            var pen=new Pen(Brushes.White,32){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
            var brush=new DrawingBrush(new GeometryDrawing(null,pen,path)) {
                ViewboxUnits=BrushMappingMode.Absolute, Viewbox=new Rect(0,0,152,100)
            };
            brush.Freeze();
            image.OpacityMask=brush;
            nib.Visibility=Visibility.Visible;
            var shift=(TranslateTransform)nib.RenderTransform;
            if (shift.IsFrozen) nib.RenderTransform=shift=new TranslateTransform();
            shift.X=tip.X;
            shift.Y=tip.Y;
        }

        private bool ShowSketch()
        {
            bool visible=!readingDiary && !editingRoom && !interior.Playing && timerMenu==TimerMenu.None &&
                !model.Clock.Active && !context.Locked && interior.PreviewSeconds==0 && !interior.WaterPending;
            var active=visible ? interior.Painting : null;
            var done=visible ? interior.Drawing : null;
            ShowFeeling(active,done);
            bool offer=active!=null && !floating;
            if (offer!=starVisible || (offer && sharedStar!=active.Shared))
            {
                starVisible=offer;
                ShowPart("AddSketchStar",offer);
                if (offer)
                {
                    sharedStar=active.Shared;
                    var button=Part<Button>("AddSketchStar");
                    button.Content=sharedStar ? L("★  添好啦","★ Added") : L("☆  添颗星","☆ Add star");
                    button.IsHitTestVisible=button.Focusable=!sharedStar;
                    button.Background=PanelTheme.Paint(sharedStar ? "#FFDEA1" : "#FFF4CE");
                }
            }
            double progress=interior.SketchProgress;
            var page=done ?? (!floating && progress>0 ? active : null);
            if (page!=displayedDrawing || (page!=null &&
                (smallPaper!=floating || showingResult!=(done!=null) || drawingShared!=page.Shared)))
            {
                displayedDrawing=page;
                showingResult=done!=null;
                smallPaper=floating;
                lastInk=-1;
                ShowPart("SketchPaper",page!=null);
                if (page!=null)
                {
                    drawingShared=page.Shared;
                    var card=Part<Border>("SketchPaper");
                    card.HorizontalAlignment=interior.Position>300 ? HorizontalAlignment.Left : HorizontalAlignment.Right;
                    var picture=Part<Image>("FinishedPicture");
                    picture.Source=RoomSketchArt.Get(page.Subject,page.Shared);
                    picture.Width=floating ? 94 : 152;
                    picture.Height=floating ? 62 : 100;
                    Label("SketchTitle",done!=null ? done.Title : "小巴在画画…");
                    if (done!=null)
                    {
                        if (whisperVisible) { ShowPart("RoomWhisper",false); whisperVisible=false; }
                        drawingCaption=done.Failed ? "画好啦，但这次没能存进画夹。" :
                            done.Stored ? (done.Shared ? "这颗星是你画的。我们把它收进画夹啦！" :
                            "画好啦！我把《"+done.Title+"》夹在心事里了。") :
                            "给你看这一张。画夹里还留着今天的第一幅。";
                    }
                }
            }
            if (page!=null) RevealDrawing(done!=null ? 1 : progress);
            string caption=done!=null ? drawingCaption : active!=null && !interior.SharingMoment ?
                "有主意了，去找支笔。" : null;
            if (caption==null) return false;
            if (roomPhrase!=caption) Label("RoomLine",roomPhrase=caption);
            return true;
        }
    }
}
