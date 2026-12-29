using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace XiaobaDesktop
{
    // A single owner shared by the desktop sprite and every re-opened room.
    internal sealed class RoomBond
    {
        internal readonly RoomHabits Habits=new RoomHabits();
        internal readonly RoomNature Nature=new RoomNature();
        internal readonly Sketchbook Pages=new Sketchbook();
        internal readonly RoomFeelings Feelings;
        internal readonly RoomPersonality Personality;
        private readonly Random random;
        internal int Generation { get; private set; }
        private string lastSuggestion;
        private int desktopTurns;

        internal RoomBond(Random source=null)
        {
            random=source ?? new Random();
            Personality=new RoomPersonality(Habits,Nature,random);
            Feelings=new RoomFeelings(this,random);
            desktopTurns=random.Next(4,9);
        }

        internal void Experience(Trait trait, DateTime? date=null)
        {
            if (Habits.Enabled) Nature.Observe(trait,date ?? DateTime.Now);
        }

        internal void Interact(string key)
        {
            if (!Habits.Enabled) return;
            int i=Array.IndexOf(RoomBounds.Actions,key=="water" ? "tend" : key);
            if (i>=0) Habits.Use((Furnishing)i,DateTime.Now);
            if (key=="pat" || key=="tea") Experience(Trait.Close);
            if (key=="study") Experience(Trait.Study);
        }

        internal void ResetSession()
        {
            Generation++;
            Personality.Reset();
            Feelings.Reset();
            lastSuggestion=null;
            desktopTurns=random.Next(4,9);
        }

        internal bool Clear()
        {
            ResetSession();
            bool habits=Habits.Clear();
            bool sketches=Pages.Clear();
            return Nature.Clear() && sketches && habits;
        }

        internal bool DesktopButterfly(DateTime now)
        {
            if (now.Hour<6 || now.Hour>=19 || !Habits.CanSurprise(now) || --desktopTurns>0) return false;
            desktopTurns=random.Next(4,9);
            return Habits.TrySurprise(now);
        }

        internal string DesktopChoice(string candidate,int hour)
        {
            if (!Habits.Enabled) return candidate;
            var trait=Nature.Strongest;
            if (trait.HasValue && random.NextDouble()<(Nature.Bias(trait.Value)-1)*.34)
            {
                bool night=hour<6 || hour>=19;
                bool alternate=random.Next(2)==0;
                string suggestion=trait==Trait.Study ? (alternate ? "study" : "write") :
                    trait==Trait.Close ? (alternate && !night ? "invite" : "tea") :
                    (alternate && !night ? "fishing" : "stretch");
                if (suggestion!=lastSuggestion) candidate=suggestion;
            }
            return lastSuggestion=candidate;
        }
    }

    internal sealed partial class CompanionWindow
    {
        private readonly RoomBond bond;
        private bool confirmForget, memoryError;
        private int butterflyPreview;
        private RoomMoment revisit;

        internal bool RoomVisible { get { return roomLive && !editingRoom && !readingDiary; } }

        private bool CanAct()
        {
            return !editingRoom && !readingDiary && !model.Clock.Active && !context.Locked &&
                context.Options.Automatic && !context.Suppress && roomQuiet<=DateTime.UtcNow;
        }

        internal bool CelebrateFocus()
        {
            if (!RoomVisible || model.Clock.Active || context.Suppress || context.Locked || roomQuiet>DateTime.UtcNow ||
                interior.Playing || interior.DraggingFurniture ||
                interior.WaterPending || interior.PreviewSeconds>0) return false;
            interior.CelebrateEffort();
            if (interior.DelightActive) bond.Feelings.Notice("award",DateTime.Now);
            return interior.DelightActive;
        }

        private void ConnectBond()
        {
            ConnectSketches();
            interior.Closeness=()=>bond.Habits.Enabled ? bond.Nature.Bias(Trait.Close) : 1;
            interior.PickMoment=last=>CanAct() && timerMenu==TimerMenu.None && !roomStyle.Unavailable
                ? bond.Personality.Next(DateTime.Now,last,roomStyle.Saved.Rain,interior.ActualStage,bond.Feelings) : null;
            interior.Interrupted=m=>bond.Personality.LeaveBookmark(m,DateTime.Now);
            interior.FinishedMemory=key=>{
                if (CanAct()) bond.Personality.FinishMemory(key,DateTime.Now);
            };
            interior.FinishedVisit=item=>{
                if (CanAct()) bond.Habits.AddVisit(item,DateTime.Now);
            };
            interior.ChoseRug=item=>bond.Habits.Use(item,DateTime.Now);
        }

        private bool ShowThought()
        {
            bool active=interior.SharingMoment && !interior.Playing && !readingDiary && !editingRoom &&
                !interior.WaterPending && interior.PreviewSeconds==0 && timerMenu==TimerMenu.None;
            string line=active ? interior.Thought : null;
            bool bubble=floating && line!=null;
            if (bubble!=whisperVisible)
            {
                ShowPart("RoomWhisper",bubble);
                whisperVisible=bubble;
                if (bubble) Label("WhisperLine",line);
            }
            if (!active) return false;
            // Silence is intentional. Use a stage direction instead of another call for attention.
            if (line==null)
            {
                string a=interior.Activity;
                if (quietActivity==a && roomPhrase==quietDescription) return true;
                int i=Array.IndexOf(RoomBounds.Actions,a);
                string name=i>=0 ? RoomBounds.Verbs[i] : DayRoutine.Describe(a) ??
                    (a=="fishing" ? "钓鱼" : "陪你");
                quietActivity=a;
                quietDescription=line=a=="invite" ? PetName+"挨着你坐下了。" : PetName+"在静静地"+name+"。";
            }
            if (roomPhrase!=line)
            {
                roomPhrase=line;
                Label("RoomLine",line);
                if (bubble) Label("WhisperLine",line);
            }
            return true;
        }
        private bool whisperVisible;
        private string quietActivity,quietDescription;

        private void InitBond()
        {
            InitSketches();
            ClickOn("RoomThoughts",delegate {
                pageIndex=0;
                if (!readingDiary) ShowDiary();
                Part<Border>("BondPage").BringIntoView();
            });
            ClickOn("BondVisit",delegate { PreviewMoment(revisit); });
            ClickOn("BondFlutter",delegate { PreviewMoment(RoomPersonality.Butterfly(butterflyPreview++)); });
            ClickOn("BondToggle",delegate {
                confirmForget=false;
                bool ok=bond.Habits.SetEnabled(!bond.Habits.Enabled);
                memoryError=!ok;
                if (ok) { bond.ResetSession(); interior.DropIntention(); }
                RefreshBond();
            });
            ClickOn("BondForget",delegate { confirmForget=true; RefreshBond(); });
            ClickOn("BondCancel",delegate { confirmForget=false; RefreshBond(); });
            ClickOn("BondConfirm",delegate { ForgetBond(); RefreshBond(); });
        }

        private void PreviewMoment(RoomMoment next)
        {
            if (next==null || !readingDiary || model.Clock.Active) return;
            ShowDiary();
            interior.ShowMoment(next);
            UpdateRoomLine();
            Part<Viewbox>("RoomFrame").BringIntoView();
        }

        private bool ForgetBond()
        {
            confirmForget=false;
            revisit=null;
            interior.DropIntention();
            memoryError=!bond.Clear();
            return !memoryError;
        }

        private bool bondClockActive;
        private void RefreshBond()
        {
            bondClockActive=model.Clock.Active;
            var h=bond.Habits;
            var n=bond.Nature;
            var now=DateTime.Now;
            var favorite=h.Favorite(now);
            var trait=n.Strongest;
            RefreshSketchbook();
            bool error=h.Unavailable || n.Unavailable || h.SaveFailed || n.SaveFailed || memoryError ||
                bond.Pages.Unavailable || bond.Pages.SaveFailed;
            Label("BondTitle",PetName+"的心事");
            Label("BondState",h.Unavailable ? "暂不可用" : !h.Enabled ? "记忆已暂停" :
                trait==Trait.Study ? "安静陪读" : trait==Trait.Close ? "喜欢亲近" :
                trait==Trait.Explore ? "爱探索" : "慢慢熟悉");
            Label("BondVoice",!h.Enabled ? "先把这些回忆收好。等你想继续的时候，再一起写吧。" :
                trait==Trait.Study ? "你一坐下来，我也想翻开书。各自忙一会儿，偶尔抬头看看你。" :
                trait==Trait.Close ? "我发现，挨着你坐的那一会儿，连茶都好像更香一点。" :
                trait==Trait.Explore ? "每次一起玩，我都想再发现点什么。今天去哪个角落探险呢？" :
                "我喜欢收集小小的星光。以后我们会一起养成什么习惯呢？");
            ShowPart("BondLike",favorite.HasValue);
            Label("BondLike",favorite.HasValue ? RoomPersonality.Preference(favorite.Value) : "");
            Label("BondChange",h.Latest==null ? "" : RoomPersonality.Changes(h.Latest,now));
            ShowPart("BondChange",h.Latest!=null);
            Label("BondOlder",h.Previous==null ? "" : RoomPersonality.Changes(h.Previous,now));
            ShowPart("BondOlder",h.Previous!=null);
            revisit=!h.Enabled ? null : favorite.HasValue ? RoomPersonality.Favorite(favorite.Value) :
                h.Latest!=null ? RoomPersonality.Recall(h.Latest,now,null) : null;
            ShowPart("BondVisit",revisit!=null);
            Part<Button>("BondVisit").Content=favorite.HasValue ?
                "去"+RoomBounds.Names[(int)favorite.Value]+"旁" : "回去看看";
            Part<Button>("BondVisit").IsEnabled=Part<Button>("BondFlutter").IsEnabled=!model.Clock.Active;
            Label("BondDays","一起读书或专注 "+n.Days(Trait.Study)+" 天    ·    亲近 "+n.Days(Trait.Close)+
                " 天    ·    探索 "+n.Days(Trait.Explore)+" 天");
            var places=Enumerable.Range(0,RoomBounds.Count).Where(i=>h.Visits((Furnishing)i,now)+h.Count((Furnishing)i,now)>0)
                .Select(i=>RoomBounds.Names[i]+" "+h.Visits((Furnishing)i,now)+"/"+h.Count((Furnishing)i,now)).ToArray();
            Label("BondPlaces",places.Length==0 ? "" : "近 7 天（她自己去 / 你带她去）  "+String.Join("   ",places)+"。每处每类每天最多记 3 次，10 秒内连点合并。");
            ShowPart("BondPlaces",places.Length>0);
            Part<Button>("BondToggle").Content=h.Enabled ? "暂停记忆" : "继续记忆";
            Part<Button>("BondToggle").IsEnabled=!h.Unavailable;
            ShowPart("BondManage",!confirmForget);
            ShowPart("BondDelete",confirmForget);
            Part<Button>("BondForget").IsEnabled=h.HasData || n.HasData || bond.Pages.Count>0;
            ShowPart("BondError",error);
        }
    }
}
