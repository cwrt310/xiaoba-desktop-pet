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
        internal readonly RoomPatterns Patterns;
        internal readonly Sketchbook Pages=new Sketchbook();
        internal readonly RoomFeelings Feelings;
        internal readonly RoomPersonality Personality;
        internal readonly XiaobaMind Mind;
        private readonly Random random;
        internal int Generation { get; private set; }
        private int desktopTurns;
        // Delivery may retry after a settings change or a restart. Only learn from
        // a timer that expired under the current consent. Do not persist timestamps.
        private DateTime memorySinceUtc=DateTime.UtcNow, routineSinceUtc;

        internal RoomBond(Random source=null)
        {
            random=source ?? new Random();
            Patterns=new RoomPatterns(Habits);
            Feelings=new RoomFeelings(this,random);
            Mind=new XiaobaMind(this,random);
            Personality=new RoomPersonality(this,random);
            desktopTurns=random.Next(4,9);
        }

        internal void Experience(Trait trait, DateTime? date=null, bool allowRoutine=true)
        {
            if (!Habits.Enabled) return;
            var local=date ?? DateTime.Now;
            if (local.Kind==DateTimeKind.Utc) local=local.ToLocalTime();
            if (Nature.Observe(trait,local) && allowRoutine) Patterns.Observe(trait,local.Hour);
        }

        internal bool FocusDelivered(DateTime dueUtc)
        {
            if (!Habits.Enabled || dueUtc<memorySinceUtc) return false;
            Mind.Event("focus",dueUtc,dueUtc>=routineSinceUtc);
            return true;
        }

        internal void Interact(string key)
        {
            if (!Habits.Enabled) return;
            DateTime local=DateTime.Now;
            string action=key=="water" ? "tend" : key;
            int i=Array.IndexOf(RoomBounds.Actions,action);
            if (i>=0) Habits.Use((Furnishing)i,local);
            Mind.Event(action,local);
        }

        internal void ResetSession(bool routineOnly=false)
        {
            routineSinceUtc=DateTime.UtcNow;
            if (!routineOnly) memorySinceUtc=routineSinceUtc;
            Generation++;
            Personality.Reset();
            Feelings.Reset();
            Mind.Reset();
            desktopTurns=random.Next(4,9);
        }

        internal bool Clear()
        {
            ResetSession();
            bool habits=Habits.Clear();
            bool sketches=Pages.Clear();
            bool rhythm=Mind.Rhythm.Clear();
            bool patterns=Patterns.Clear();
            return Nature.Clear() && sketches && habits && rhythm && patterns;
        }

        internal bool DesktopButterfly(DateTime now)
        {
            if (!MindFrame.Day(now.Hour) || !Habits.CanSurprise(now) || --desktopTurns>0) return false;
            desktopTurns=random.Next(4,9);
            return Habits.TrySurprise(now);
        }

        internal string DesktopChoice(string candidate,int hour)
        {
            return Mind.DesktopAction(DateTime.Today.AddHours(hour),candidate,null);
        }
    }

    internal sealed partial class CompanionWindow
    {
        private readonly RoomBond bond;
        private bool confirmForget, confirmPatterns, memoryError;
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
            interior.VolleyResult=action=>bond.Mind.Event(action,DateTime.Now);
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
                confirmForget=confirmPatterns=false;
                bool ok=bond.Habits.SetEnabled(!bond.Habits.Enabled);
                memoryError=!ok;
                if (ok) { bond.ResetSession(); interior.DropIntention(); }
                RefreshBond();
            });
            ClickOn("PatternToggle",delegate { ChangePatterns(false); });
            ClickOn("PatternForget",delegate { confirmPatterns=true; RefreshBond(); });
            ClickOn("PatternCancel",delegate { confirmPatterns=false; RefreshBond(); });
            ClickOn("PatternConfirm",delegate { ChangePatterns(true); });
            ClickOn("BondForget",delegate { confirmPatterns=false; confirmForget=true; RefreshBond(); });
            ClickOn("BondCancel",delegate { confirmForget=false; RefreshBond(); });
            ClickOn("BondConfirm",delegate { ForgetBond(); RefreshBond(); });
        }

        private void ChangePatterns(bool clear)
        {
            confirmPatterns=false;
            var patterns=bond.Patterns;
            if (clear ? patterns.Clear() : patterns.SetEnabled(!patterns.Enabled))
            {
                bond.ResetSession(routineOnly:true);
                interior.DropIntention();
            }
            RefreshBond();
        }

        private void RefreshPatterns()
        {
            var p=bond.Patterns;
            Label("PatternState",p.Unavailable ? L("暂不可用","Unavailable") :
                p.Active ? L("已开启","On") : p.Enabled ? L("随记忆暂停","Memory paused") :
                p.HasData ? L("已暂停","Paused") : L("未开启","Off"));
            var toggle=Part<Button>("PatternToggle");
            toggle.Content=p.Enabled ? L("暂停记录","Pause routine") :
                p.HasData ? L("继续记录","Resume routine") : L("记住作息","Enable routine");
            toggle.ToolTip=p.Enabled ? L("保留分数，暂停记录和使用作息偏好。","Keep scores but stop recording and using the routine.") :
                !bond.Habits.Enabled ? L("请先继续记忆。","Resume memory first.") : null;
            toggle.IsEnabled=!p.Unavailable && (bond.Habits.Enabled || p.Enabled);
            ShowPart("PatternActions",!confirmPatterns && !confirmForget);
            ShowPart("PatternDelete",confirmPatterns);
            ShowPart("PatternForget",p.HasData);
            ShowPart("PatternScores",p.Enabled || p.HasData);
            ShowPart("PatternKey",p.Enabled || p.HasData);
            if (!p.Enabled && !p.HasData) return;
            var names=new[]{L("陪读","Study"),L("亲近","Closeness"),L("探索","Explore")};
            for (int i=0;i<3;i++)
            {
                var trait=p.Leader(i);
                Label("PatternLead"+i,trait.HasValue ? names[(int)trait.Value] : L("未定","Open"));
                Label("PatternRow"+i,String.Join("  ·  ",Enumerable.Range(0,3).Select(k=>p.Score(i,(Trait)k))));
            }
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
            confirmForget=confirmPatterns=false;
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
            bool mixed=!trait.HasValue && n.ActiveDays>=2 && !n.Unavailable;
            string interests=String.Join("、",new[]{"一起读书","靠近你","找点新鲜事"}.Where((text,i)=>n.Days((Trait)i)>0));
            RefreshSketchbook();
            RefreshPatterns();
            bool error=h.Unavailable || n.Unavailable || h.SaveFailed || n.SaveFailed || memoryError ||
                bond.Patterns.Unavailable || bond.Patterns.SaveFailed ||
                bond.Pages.Unavailable || bond.Pages.SaveFailed || bond.Mind.Rhythm.Unavailable || bond.Mind.Rhythm.SaveFailed;
            Label("BondTitle",L(PetName+"的心事",PetName+" · Personality"));
            Label("BondState",h.Unavailable ? L("暂不可用","Unavailable") : !h.Enabled ? L("记忆已暂停","Paused") :
                trait==Trait.Study ? L("安静陪读","Studious") : trait==Trait.Close ? L("喜欢亲近","Affectionate") :
                trait==Trait.Explore ? L("爱探索","Adventurous") : mixed ? L("兴趣多样","Versatile") : L("慢慢熟悉","Getting closer"));
            Label("BondVoice",!h.Enabled ? "先把这些回忆收好。等你想继续的时候，再一起写吧。" :
                trait==Trait.Study ? "你一坐下来，我也想翻开书。各自忙一会儿，偶尔抬头看看你。" :
                trait==Trait.Close ? "我发现，挨着你坐的那一会儿，连茶都好像更香一点。" :
                trait==Trait.Explore ? "每次一起玩，我都想再发现点什么。今天去哪个角落探险呢？" :
                mixed ? interests+"……这些我都喜欢。今天就看心情吧。" :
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
                L("去"+RoomBounds.Names[(int)favorite.Value]+"旁","Visit "+PanelTheme.PlaceName((int)favorite.Value)) : L("回去看看","Revisit");
            Part<Button>("BondVisit").IsEnabled=Part<Button>("BondFlutter").IsEnabled=!model.Clock.Active;
            Label("BondDays",L("相处 "+n.ActiveDays+" 天    ·    读书或专注 "+n.Days(Trait.Study)+" 天    ·    亲近 "+n.Days(Trait.Close)+
                " 天    ·    探索 "+n.Days(Trait.Explore)+" 天",n.ActiveDays+" active days  ·  Study "+n.Days(Trait.Study)+
                "  ·  Closeness "+n.Days(Trait.Close)+"  ·  Exploration "+n.Days(Trait.Explore)));
            var places=Enumerable.Range(0,RoomBounds.Count).Where(i=>h.Visits((Furnishing)i,now)+h.Count((Furnishing)i,now)>0)
                .Select(i=>PanelTheme.PlaceName(i)+" "+h.Visits((Furnishing)i,now)+"/"+h.Count((Furnishing)i,now)).ToArray();
            Label("BondPlaces",places.Length==0 ? "" : L("近 7 天（她自己去 / 你带她去）  ","Last 7 days (alone / together)  ")+String.Join("   ",places)+
                L("。每处每类每天最多记 3 次，10 秒内连点合并。",". Up to three visits per type and place each day. Repeat taps within 10 seconds count once."));
            ShowPart("BondPlaces",places.Length>0);
            Part<Button>("BondToggle").Content=h.Enabled ? L("暂停记忆","Pause learning") : L("继续记忆","Resume learning");
            Part<Button>("BondToggle").IsEnabled=!h.Unavailable;
            ShowPart("BondManage",!confirmForget);
            ShowPart("BondDelete",confirmForget);
            Part<Button>("BondForget").IsEnabled=h.HasData || n.HasData || bond.Pages.Count>0 ||
                bond.Mind.Rhythm.HasData || bond.Patterns.Enabled || bond.Patterns.HasData;
            ShowPart("BondError",error);
        }
    }
}
