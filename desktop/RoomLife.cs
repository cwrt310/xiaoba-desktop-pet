using System;

namespace XiaobaDesktop
{
    // A short in-memory sequence. No timers, wall-clock history or visit credits.
    internal sealed class DayRoutine
    {
        private static readonly string[][] Scenes={
            new[]{"stretch","groom"},
            new[]{"study","stretch","tea"},
            new[]{"rain","tea"},
            new[]{"fishing","catch"},
            new[]{"write","nap"}
        };
        internal static readonly string[] Names={"晨起梳妆","读书小憩","窗边听雨","湖边钓鱼","夜读入眠"};
        private int scene=-1,step;
        private int last=-1,turn,quietTurn;
        private int previousPeriod=-1;
        private string recent;
        internal bool Manual { get; private set; }
        internal bool Pending { get { return scene>=0 && step+1<Scenes[scene].Length; } }
        internal bool Rain { get { return scene==2; } }
        internal string Caption { get { return scene<0 ? null : Names[scene]+"  "+(step+1)+"/"+Scenes[scene].Length; } }
        internal double Pause { get { return scene==3 ? .52 : scene==1 && step==0 ? 1.05 : .86; } }
        internal void Cancel() { scene=-1; step=0; Manual=false; }
        internal string Start(int index,bool manual)
        {
            if (index<0 || index>=Scenes.Length) throw new ArgumentOutOfRangeException("index");
            scene=last=index;
            step=0;
            Manual=manual;
            return recent=Scenes[index][0];
        }

        internal string FollowChoice(int period,string selected,Random source)
        {
            Cancel();
            if (source.Next(3)==0)
            {
                for (int i=0;i<Scenes.Length;i++)
                {
                    if (i==last || Scenes[i][0]!=selected) continue;
                    if ((i==0 && period!=0) || (i==4 && period!=3) || (i==3 && period==3)) continue;
                    return Start(i,false);
                }
            }
            return recent=selected;
        }

        internal string Continue()
        {
            return Pending ? recent=Scenes[scene][++step] : null;
        }

        internal void ChangeMode()
        {
            quietTurn=0;
            if (!Manual) Cancel();
        }

        // The weighted picker decides most individual gestures. Sequences add context
        // around an activity, e.g. at the desk or when the first rain falls.
        internal string Choose(int period,bool raining,bool focus,bool onBreak,string choice)
        {
            Cancel();
            if (focus) return ++quietTurn%4==2 ? "write" : choice;
            if (onBreak) return choice;
            if (period!=previousPeriod) { previousPeriod=period; turn=0; last=-1; }
            turn++;
            if (turn==1 && period==0) return Start(0,false);
            if (turn==1 && period==3) return Start(4,false);
            if (turn%3==1 && (period==1 || period==2) && last!=1) return Start(1,false);
            if (raining && turn%5==2 && last!=2) return Start(2,false);
            if (period!=3 && turn%8==5 && last!=3) return Start(3,false);
            if (period==3 && turn%6==4 && last!=4) return Start(4,false);
            if (turn%5==3) choice=period==0 ? "stretch" : period==3 ? "write" : "groom";
            if (choice==recent) choice=choice=="tea" ? "write" : "tea";
            return recent=choice;
        }

        internal static string Describe(string action)
        {
            switch(action)
            {
                case "stretch": return "伸懒腰";
                case "groom": return "整理头发";
                case "write": return "写笔记";
                case "rain": return "听雨";
                case "catch": return "展示小鱼";
                case "watchfish": return "看小鱼";
                case "tend": return "照看花";
                case "light": return "赏灯";
                case "rugrest": return "地毯小憩";
                default: return null;
            }
        }
    }

    internal sealed partial class RoomScene
    {
        private readonly DayRoutine dayPlan=new DayRoutine();
        private int visitPeriod=-1, visitTurn, nextVisit, nightVisit;
        internal string Chapter { get { return dayPlan.Caption; } }
        internal bool ListeningToRain { get { return dayPlan.Rain; } }
        internal bool Touring { get { return dayPlan.Manual; } }
        internal void Perform(int index)
        {
            if (Playing) EndGame();
            string first=dayPlan.Start(index,true);
            routine.Remember(first);
            RequestAction(first,true);
        }
        internal void EndRoutine()
        {
            dayPlan.Cancel();
            if (!Playing && !Resting) RequestAction("idle");
            else if (Resting) rest=elapsed+routine.RestSeconds();
        }

        private void NextGesture()
        {
            if (ContinueSketch()) return;
            if (dayPlan.Pending)
            {
                if (dayPlan.Manual || automatic) { BeginAction(dayPlan.Continue()); return; }
                dayPlan.Cancel();
            }
            if (!automatic) return;
            if (firstVisit!=null)
            {
                string key=firstVisit;
                firstVisit=null;
                BeginAction(key);
                return;
            }
            if (TryMoment()) return;
            // Count whole chapters, not their individual steps. Leave both the
            // opening chapter and the first rainy window to the shared planner.
            if (visitPeriod!=Period) { visitPeriod=Period; visitTurn=0; }
            if (!focusing && !takingBreak && ++visitTurn >= (Period==3 ? 5 : 3))
            {
                visitTurn=0;
                BeginAction(Period==3 ? RoomVisits.Night(nightVisit++) : RoomVisits.Day(nextVisit++));
                return;
            }
            BeginAction(dayPlan.Choose(Period,Rainy,focusing,takingBreak,routine.Next(Period)));
        }

        internal Action<string> Felt;

        private void CompleteGesture()
        {
            if (moment!=null && moment.Sketch!=null) FinishSketch();
            else if (Felt!=null && !EditingLayout && !focusing && !takingBreak) Felt(activity);
            if (personalChoice && moment!=null && moment.Remembering && FinishedMemory!=null)
                FinishedMemory(activity);
            if (personalChoice && moment!=null && moment.FreeChoice && automatic && !focusing && !takingBreak && FinishedVisit!=null)
            {
                int item=Array.IndexOf(RoomBounds.Actions,activity=="write" ? "study" : activity);
                if (item>=0) FinishedVisit((Furnishing)item);
            }
            if (moment==null || !moment.Butterfly || !delight.Active)
            {
                moment=null;
                personalChoice=false;
            }
            JustFinished=activity;
            activity="idle";
            elapsed=walk=0;
            origin=target=Position;
            originY=targetY=FootY;
            if (PendingSketch) rest=1.15;
            else if (dayPlan.Pending) rest=dayPlan.Pause;
            else
            {
                dayPlan.Cancel();
                rest=routine.RestSeconds();
            }
        }
    }
}
