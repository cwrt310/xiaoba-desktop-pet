using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace XiaobaDesktop
{
    // A line belongs to a specific gesture, not to the next turn of a random timer.
    internal sealed class RoomMoment
    {
        internal readonly string Action,Line,Response;
        internal readonly bool Butterfly,FreeChoice,Remembering;
        internal readonly RoomSketch Sketch;
        internal RoomMoment(string action,string line,string response,bool butterfly=false,bool freeChoice=true,bool remembering=false,RoomSketch sketch=null)
        {
            Action=action; Line=line; Response=response; Butterfly=butterfly; Remembering=remembering;
            Sketch=sketch;
            FreeChoice=freeChoice && !butterfly && !remembering && sketch==null;
        }
    }

    internal sealed class RoomPersonality
    {
        private static readonly string[] Likes={
            "我最喜欢这张书桌。你写一行，我也写一行。",
            "还是这张床最舒服。给你留了半个枕头。",
            "我想再看看窗边花。叶子上能藏住一颗小太阳。",
            "我又来数小鱼了。它们游得比我数得快！",
            "这盏灯像颗小星星。再多看一眼就走。",
            "我把地毯最软的那块留给你了。",
            "我喜欢和你喝茶。先吹一吹，再碰杯。"
        };
        private static readonly string[] CloseUps={
            "这页的空白正好够画一颗星。",
            "嘘……再眯一小会儿。",
            "慢一点浇，水珠就不会跑掉了。",
            "这回换我陪小鱼看你啦。",
            "我试着把光捧在手心里。",
            "坐这儿刚好看得到你。",
            "留了一口，等你忙完。"
        };
        private static readonly string[] NewPlace={
            "让我试试，坐这儿看书怎么样。",
            "我先来试一试枕头。",
            "还记得这盆花吗？我来给它浇点水。",
            "我来看看小鱼适应了没有。",
            "让我看看光落在了哪里。",
            "让我来试试这个角落。",
            "我来替你试试茶温。"
        };
        private readonly RoomHabits habits;
        private readonly Random random;
        // Only complete unscripted visits count. Being sent to a chair, or
        // walking towards one and getting interrupted, is not a preference.
        private readonly XiaobaMind mind;
        private readonly System.Collections.Generic.Queue<string> recentLines=new System.Collections.Generic.Queue<string>();
        private string interrupted,lastChoice,priorChoice;
        private DateTime resumeBy, lastTurn;
        private int turns, surpriseAt, lastTalk=-4, lastNap, lastGreeting=-5;
        private bool raining;
        private int weatherSeen=-1;
        private bool followedUp;
        private string reflection;
        private DateTime reflectBy;
        private int recallAt;
        internal RoomPersonality(RoomBond owner,Random rng)
        {
            habits=owner.Habits; mind=owner.Mind; random=rng;
            Reset();
        }

        internal void LeaveBookmark(RoomMoment current,DateTime now)
        {
            string action=current.Action;
            if (action!="study" && action!="write" && action!="watchfish" && action!="tend") return;
            interrupted=action;
            resumeBy=now.AddMinutes(2);
        }

        internal void Reset()
        {
            lastTurn=DateTime.MinValue;
            reflection=interrupted=lastChoice=priorChoice=null;
            recentLines.Clear();
            recallAt=random.Next(2,5);
            lastTalk=-4; lastGreeting=-5; turns=lastNap=0;
            followedUp=raining=false; weatherSeen=-1;
            surpriseAt=random.Next(4,8);
        }
        internal static string Preference(Furnishing item) { return Likes[(int)item]; }

        internal static RoomMoment Favorite(Furnishing item,int turn=0)
        {
            int n=(int)item;
            return new RoomMoment(RoomBounds.Actions[n],turn%2==0 ? Likes[n] : CloseUps[n],
                turn%2==0 ? CloseUps[n] : Likes[n]);
        }

        internal static string When(RoomChange change,DateTime today)
        {
            return change.Date==today.Date ? "今天" : (today.Date-change.Date).Days==1 ?
                "昨天" : change.Date.ToString("M 月 d 日");
        }

        internal static string Changes(RoomChange change,DateTime today)
        {
            var pieces=change.Items.Select(item=>RoomBounds.Names[(int)item]+
                (change.Moved(item) ? (change.Restyled(item) ? "换了位置和样式" : "挪了位置") : "换了样式")).ToList();
            if (change.WeatherChanged) pieces.Add(change.Rain ? "窗外换成了雨景" : "窗外放晴了");
            return When(change,today)+"，"+String.Join("，",pieces)+"。";
        }

        internal static RoomMoment Recall(RoomChange change,DateTime now,Furnishing? favorite)
        {
            var m=RememberedVisit(change,now,favorite);
            return new RoomMoment(m.Action,m.Line,m.Response,remembering:true);
        }

        private static RoomMoment RememberedVisit(RoomChange change,DateTime now,Furnishing? favorite)
        {
            var items=change.Items;
            string when=When(change,now);
            if (items.Length==0)
                return change.Rain ? new RoomMoment("rain",when+"你给窗外挂上了雨帘。","今天也一起听会儿雨吧。") :
                    new RoomMoment("stretch",when+"你让窗外放晴了。","伸个懒腰，再陪你一会儿。");
            var item=favorite.HasValue && items.Contains(favorite.Value) ? favorite.Value : items[0];
            int n=(int)item;
            string line=when+"你给"+RoomBounds.Names[n]+(change.Moved(item) ? "换了个位置。" : "换了新样子。");
            return new RoomMoment(RoomBounds.Actions[n],line,NewPlace[n]);
        }

        // These cues deliberately refer only to an input that actually happened.
        // A completed recording of time alone cannot imply a specific conversation.
        private RoomMoment SharedYesterday(DateTime now,bool daylight)
        {
            if (turns<recallAt || !habits.CanRecall(now)) return null;
            var day=now.Date.AddDays(-1);
            var choices=new System.Collections.Generic.List<RoomMoment>();
            if (habits.UsedOn(Furnishing.Desk,day))
                choices.Add(new RoomMoment("study","昨天你叫我读的那本书，还在桌上。","翻到这里了。今天想接着看两页。",remembering:true));
            if (habits.UsedOn(Furnishing.Tea,day))
                choices.Add(new RoomMoment("tea","昨天你喊我喝茶。今天换我泡。","你的那杯，我放在手边了。",remembering:true));
            if (daylight && habits.UsedOn(Furnishing.Tank,day))
                choices.Add(new RoomMoment("watchfish","昨天你叫我去看鱼。","今天想看看，它们还记不记得我。",remembering:true));
            if (daylight && habits.UsedOn(Furnishing.Plant,day))
                choices.Add(new RoomMoment("tend","昨天你让我来浇花。","我想再看看叶尖那滴水。",remembering:true));
            choices.RemoveAll(c=>c.Action==lastChoice);
            return choices.Count>0 && habits.TryRecall(now) ? choices[random.Next(choices.Count)] : null;
        }

        // Only finishing the remembered visit can seed an intention. Discard it
        // if another interaction or a long absence changes the context.
        internal void FinishMemory(string action,DateTime now)
        {
            reflection=action;
            reflectBy=now.AddMinutes(2);
        }

        private RoomMoment AfterMemory(DateTime now,string previous,bool daylight)
        {
            var a=reflection;
            reflection=null;
            if (a==null || a!=previous || now>reflectBy || now<reflectBy.AddMinutes(-2)) return null;
            var trait=mind.Preference(now);
            if (trait==Trait.Study)
                return new RoomMoment("write",a=="watchfish" ? "尾巴像一把小扇子，趁还记得画下来。" :
                    "等一下，想给这一刻留张小纸条。","写在书页的空白处，下次翻开就能看到。",freeChoice:false);
            if (trait==Trait.Close)
                return a=="tea" ? new RoomMoment("rugrest","茶还烫，来这儿坐坐吧。","凉一点就能喝啦。",freeChoice:false) :
                    new RoomMoment("tea","刚才想起你了。","我多泡了一杯茶，等你忙完。",freeChoice:false);
            if (trait==Trait.Explore)
                return daylight && a!="watchfish" ?
                    new RoomMoment("watchfish","从这里能看见鱼缸里闪了一下。","原来是小鱼翻了个身！",freeChoice:false) :
                    a=="light" ? new RoomMoment("rugrest","要是把灯光铺在地毯上……","嗯，像踩在月亮上。",freeChoice:false) :
                    new RoomMoment("light","我想去找找那颗最亮的星星。","找到啦。原来是小屋的灯。",freeChoice:false);
            return null;
        }

        internal static RoomMoment Butterfly(int variation)
        {
            switch (variation%3)
            {
                case 0: return new RoomMoment("waving","嘘，蝴蝶来了。","看，它绕着我飞了一圈！",true);
                case 1: return new RoomMoment("rugrest","我在地毯上给你留了个位置。","咦，蝴蝶先坐下了。",true);
                default: return new RoomMoment("watchfish","鱼缸边来了个新朋友。","一个在水里游，一个在空中飞。",true);
            }
        }

        private static RoomMoment ByTime(RoomMoment choice,DateTime now,bool rain)
        {
            string action=choice.Action;
            if (!MindFrame.Day(now.Hour))
            {
                if (action=="light") return new RoomMoment(action,"我去把小灯调暗一点。","这样，窗外的星星也看得清了。");
                if (action=="study") return new RoomMoment(action,"想找段故事，读给枕头听。","才读了两行，我先打了个哈欠。");
                if (action=="rugrest") return new RoomMoment(action,"地毯上空了个位置。","坐在这里，连影子也能歇一歇。");
            }
            else if (RoomPatterns.Period(now.Hour)==0)
            {
                if (action=="tend") return new RoomMoment(action,"早呀，小花。今天想喝多少水？","叶子晃了一下。那就再来一滴。");
                if (action=="study") return new RoomMoment(action,"早上翻书，纸张还是凉的。","读到这里，手心捂热了这一页。");
                if (action=="tea") return new RoomMoment(action,"把早晨装进小茶杯里。","吹一吹，杯口就起雾了。");
            }
            else
            {
                if (action=="tea") return new RoomMoment(action,"下午茶还缺点什么呢？","想到了，缺一个坐在旁边的你。");
                if (action=="watchfish") return new RoomMoment(action,"我去看小鱼午睡。","它睁着眼睛。到底睡着没有呀？");
                if (action=="write") return new RoomMoment(action,rain ? "来给午后的雨画张地图。" : "我想描下花盆的影子。",
                    rain ? "第一站是屋檐，下一站是窗台。" : "刚描完这边，那边又挪了一点点。");
            }
            return choice;
        }

        // Fixed identity: a curious stargazer who saves a seat for you.
        // Temperament changes the odds, never locks out another activity.
        private RoomMoment Choose(DateTime now,string previous,bool rain,int growth,MindFrame frame)
        {
            bool night=!frame.Daylight;
            double study=frame.Bias(Trait.Study), close=frame.Bias(Trait.Close), explore=frame.Bias(Trait.Explore);
            var favorite=frame.Place;
            bool tired=turns-lastNap>=6;
            var candidates=new System.Collections.Generic.List<RoomMoment>();
            var weights=new System.Collections.Generic.List<double>();
            double sum=0;
            Action<double,RoomMoment> add=(weight,option)=>{
                string a=option.Action;
                if (weight<=0 || a==previous || a==lastChoice) return;
                weight*=frame.Weight(a);
                if (a==priorChoice) weight*=.22;
                candidates.Add(option);
                weights.Add(weight); sum+=weight;
            };
            if (!night)
            {
                add(13*explore,new RoomMoment("watchfish","刚才那条鱼，是不是又绕回来了？","数到第三圈，我也跟着转晕了。"));
                add((growth==3 ? 5 : 10)*explore,new RoomMoment("tend","我去看看那盆花。",growth==3 ?
                    "今天的花开得真热闹。" : "水慢慢渗进去了。等它自己长吧。"));
                add(9*study,new RoomMoment("write","我想把刚才那朵云画下来。","画着画着，怎么有点像条鱼？"));
                if (turns-lastGreeting>=4)
                    add(14*close,new RoomMoment("invite","我能挨着你坐一会儿吗？","嗯，就待在这儿。"));
                if (now.Hour>=11) add(4*explore,new RoomMoment("fishing","去湖边等一会儿吧。","先不出声，浮标刚动了一下。"));
            }
            if (rain) add((night ? 6 : 15)*study,new RoomMoment("rain","窗外的雨又密了一点。","大滴，小滴……像有人在敲窗。"));
            add((now.Hour>=17 || night ? 14 : 3)*explore,new RoomMoment("light","我想去看看那盏小灯。","它很像一颗不肯睡的星星。"));
            add((night ? 6 : 15)*study,new RoomMoment("study","我也去翻几页书。","看到喜欢的句子，就把书角折起来。"));
            add((night ? 4 : 10)*close,new RoomMoment("tea","我泡了茶，你的那杯放在旁边。","你慢慢忙，我先尝一口。"));
            add((night ? 19 : 7)*close,new RoomMoment("rugrest","坐到地毯上，看看你在忙什么。","这里真暖和。"));
            add(night ? 32 : tired ? 18 : 3,new RoomMoment("nap","眼睛好像有点睁不开了。","我趴一会儿。"));
            double draw=random.NextDouble()*sum;
            int i=0;
            while (i<weights.Count-1 && (draw-=weights[i])>=0) i++;
            var picked=candidates[i];
            if (favorite.HasValue && picked.Action==RoomBounds.Actions[(int)favorite.Value] && random.Next(3)!=0)
                picked=Favorite(favorite.Value,random.Next(2));
            else if (recentLines.Contains(picked.Line) || random.Next(2)==0)
                picked=ByTime(picked,now,rain);
            return picked;
        }

        private RoomMoment CommitChoice(RoomMoment choice,bool talk)
        {
            priorChoice=lastChoice;
            lastChoice=choice.Action;
            if (lastChoice=="nap" || lastChoice=="rugrest") lastNap=turns;
            if (lastChoice=="invite") lastGreeting=turns;
            if (talk && (choice.Remembering || choice.Butterfly || choice.Sketch!=null || !recentLines.Contains(choice.Line)))
            {
                lastTalk=turns;
                recentLines.Enqueue(choice.Line);
                if (recentLines.Count>4) recentLines.Dequeue();
                return choice;
            }
            return new RoomMoment(choice.Action,null,null,freeChoice:choice.FreeChoice);
        }

        // A response belongs to the real interaction that prompted it. The
        // other surface can still see the mood, but cannot repeat the answer.
        private RoomMoment Respond(DateTime now,string previous)
        {
            string key=mind.Pending(now);
            RoomMoment moment;
            switch (key)
            {
                case "pat": moment=new RoomMoment("groom","刚才你摸过的那撮头发又翘起来了。","好啦，给它梳个小弯。",freeChoice:false); break;
                case "tea": moment=new RoomMoment("rugrest","刚才的茶还暖着手心。","让我在这儿再坐一会儿。",freeChoice:false); break;
                case "study": moment=new RoomMoment("write","刚读到一句喜欢的话。","我抄下来，夹在书里。",freeChoice:false); break;
                case "waving": moment=new RoomMoment("stretch","刚才挥手，只动了这一边。","另一边也伸一伸。齐啦！",freeChoice:false); break;
                case "watchfish": moment=new RoomMoment("write","刚才那条鱼，转弯时像个逗号。","加上尾巴，就能游起来啦。",freeChoice:false); break;
                case "tend": moment=new RoomMoment("tea","照顾完小花，轮到我喝水了。","我喝一口，它也喝一口。",freeChoice:false); break;
                case "light": moment=new RoomMoment("study","刚才那盏灯，照到书页上了。","借它的光再看两行。",freeChoice:false); break;
                case "layout": moment=new RoomMoment("rugrest","小屋换了样子。","坐在这里，正好看个遍。",freeChoice:false); break;
                case "star": moment=new RoomMoment("light","还记得刚才传的星星吗？","灯里也藏了一颗，正好凑一对。",freeChoice:false); break;
                case "miss": moment=new RoomMoment("rugrest","星星在地毯上歇脚呢。","我也坐一会儿。下回咱们慢慢抛。",freeChoice:false); break;
                case "catch": moment=new RoomMoment("write","你钓到的那条鱼，尾巴一晃一晃的。","我用笔尖也试了试。",freeChoice:false); break;
                case "focus": moment=new RoomMoment("stretch","专注完这一轮，手臂有点酸。","伸个懒腰，好多啦。",freeChoice:false); break;
                case "sketch": moment=new RoomMoment("study","刚收好的那一页，我又翻开了。","你添的那颗星，亮得很。",freeChoice:false); break;
                case "build_fail": moment=new RoomMoment("tea","刚刚那次卡住了，先别着急。","我泡了杯热茶，歇一口气再来。",freeChoice:false); break;
                case "work_done": moment=new RoomMoment("write","刚才那一阵总算收尾啦。","我记在小本子上，给你留颗星。",freeChoice:false); break;
                default: return null;
            }
            if (moment.Action==previous || moment.Action==lastChoice || recentLines.Contains(moment.Line)) return null;
            return mind.Answer(key,now) ? moment : null;
        }

        internal RoomMoment Next(DateTime now,string previous,bool rain,int growth,RoomFeelings feelings=null)
        {
            if (!habits.Enabled || habits.Unavailable) return null;
            turns++;
            bool continuous=now.Date==lastTurn.Date && now>=lastTurn && now-lastTurn<=TimeSpan.FromMinutes(2);
            lastTurn=now;
            bool daylight=MindFrame.Day(now.Hour);
            bool freshRain=rain && !raining;
            raining=rain;
            var yesterday=habits.Yesterday(now);
            if (yesterday!=null && habits.Latest.Date==yesterday.Date &&
                (daylight || !yesterday.Items.Any(x=>x==Furnishing.Plant || x==Furnishing.Tank)) &&
                habits.CanRecall(now) && habits.TryRecall(now))
                return CommitChoice(Recall(yesterday,now,habits.Favorite(now)),true);
            if (interrupted!=null)
            {
                string a=interrupted;
                interrupted=null;
                if (a!=previous && now<=resumeBy && now>=resumeBy.AddMinutes(-2) && (daylight || a=="study" || a=="write"))
                    return CommitChoice(new RoomMoment(a,
                        a=="watchfish" ? "刚才数到哪条鱼了？我再去看看。" :
                        a=="tend" ? "刚才的花还没照看完呢。" : "刚才那一页，我还夹着书签呢。",
                        a=="watchfish" ? "找到了，就是绕圈的那条。" :
                        a=="tend" ? "这下每片叶子都喝到水了。" : "接着刚才的地方看下去吧。"),true);
            }
            var plan=AfterMemory(now,previous,daylight);
            if (plan!=null)
            {
                followedUp=true;
                return CommitChoice(plan,true);
            }
            if (freshRain && weatherSeen!=now.Date.DayOfYear && previous!="rain")
            {
                weatherSeen=now.Date.DayOfYear;
                return CommitChoice(new RoomMoment("rain","下雨了。让我去窗边待一会儿。","你听，雨点落在窗台上。"),true);
            }
            if (turns-lastTalk>=2 && yesterday==null)
            {
                var shared=SharedYesterday(now,daylight);
                if (shared!=null) return CommitChoice(shared,true);
            }
            if (turns-lastTalk>=(daylight ? 2 : 3))
            {
                var reply=Respond(now,previous);
                if (reply!=null) return CommitChoice(reply,true);
            }
            if (feelings!=null && (turns==1 || turns-lastTalk>=2))
            {
                var idea=feelings.Think(now,rain,true,previous,present:true);
                if (idea!=null) return CommitChoice(idea.Observe(),true);
            }
            if (turns>=surpriseAt && daylight && habits.CanSurprise(now))
            {
                surpriseAt=turns+random.Next(4,8);
                if (habits.TrySurprise(now)) return CommitChoice(Butterfly(random.Next(3)),true);
            }
            // Small unfinished threads have a chance to carry into the next
            // quiet moment. Never chain them into a loop.
            if (continuous && !followedUp && previous==lastChoice && random.NextDouble()<.58)
            {
                RoomMoment after=null;
                if (previous=="study" || previous=="write")
                    after=new RoomMoment("stretch","书签放好了，我先伸个懒腰。","肩膀松好多了。");
                if (previous=="rain" || previous=="nap")
                    after=new RoomMoment("tea","想捧点热的暖暖手。","这杯的热气刚好。");
                if (daylight && previous=="watchfish")
                    after=new RoomMoment("write","等一下，我想画下刚才那条鱼。","尾巴画得有点大，不过挺像的。");
                if (previous=="tea")
                    after=new RoomMoment("rugrest","等茶凉一点，去地毯上坐坐。","在这里，连脚尖都是暖的。");
                if (!daylight && previous=="light")
                    after=new RoomMoment("nap","小灯留给你。","我先去和枕头说声晚安。");
                if (daylight && previous=="tend")
                    after=new RoomMoment("watchfish","花喝过水了。小鱼会口渴吗？","过去问了问，它只吐了个泡泡。");
                if (after!=null && after.Action!=priorChoice)
                {
                    followedUp=true;
                    return CommitChoice(after,turns-lastTalk>=(daylight ? 2 : 3));
                }
            }
            followedUp=false;
            // Keep ordinary routines such as grooming and morning stretches.
            if (turns>1 && random.NextDouble()<.32) return null;
            var frame=mind.At(now);
            var choice=Choose(now,previous,rain,growth,frame);
            var temperament=mind.Preference(now);
            double talk=temperament==Trait.Study ? .38 : temperament==Trait.Close ? .82 : .62;
            return CommitChoice(choice,lastTalk+(daylight ? 2 : 3)<=turns && random.NextDouble()<talk);
        }
    }

    internal sealed partial class RoomScene
    {
        internal Func<string,RoomMoment> PickMoment;
        internal Action<Furnishing> ChoseRug, FinishedVisit;
        internal Action<RoomMoment> Interrupted;
        internal Action<string> FinishedMemory;
        private bool personalChoice;
        private RoomMoment moment,requestedMoment;
        private readonly RoomDelight delight=new RoomDelight();
        private bool butterflyLaunched;
        internal bool DelightActive { get { return delight.Active; } }
        internal bool SharingMoment { get { return moment!=null; } }
        internal string Thought { get { return moment==null ? null :
            Walking || elapsed-walk<1.55 ? moment.Line : moment.Response; } }

        internal void ShowMoment(RoomMoment next)
        {
            if (next==null || Playing) return;
            if (next.Sketch!=null)
            {
                waterPending=false;
                EndFlowerPreview();
            }
            dayPlan.Cancel();
            RequestAction(next.Action,true);
            if (queued!=null) requestedMoment=next;
            else { moment=next; PlaceDelight(); }
        }

        internal void ClearMoment()
        {
            personalChoice=false;
            ClearSketch();
            moment=requestedMoment=null;
            butterflyLaunched=false;
            if (delight.Active) delight.Stop();
        }

        private bool TryMoment()
        {
            if (PickMoment==null || focusing || takingBreak || heldPiece.HasValue ||
                EditingLayout || WaterPending || PreviewSeconds>0 || delight.Active) return false;
            RoomMoment next=PickMoment(JustFinished);
            if (next==null) return false;
            BeginAction(next.Action);
            moment=next;
            personalChoice=true;
            PlaceDelight();
            return true;
        }

        internal void EndCelebration()
        {
            if (delight.Celebrating) delight.Stop();
        }

        internal void CelebrateEffort()
        {
            if (Playing || EditingLayout || heldPiece.HasValue || focusing || takingBreak || dayPlan.Manual) return;
            ClearMoment();
            if (Resting && !dayPlan.Pending) BeginAction(visitDays>=3 ? "greet" : "waving");
            delight.Begin(true);
            PlaceDelight();
        }

        private void PlaceDelight()
        {
            if (moment!=null && moment.Butterfly && !butterflyLaunched && !Walking)
            {
                delight.Begin(false);
                butterflyLaunched=true;
            }
            if (!delight.Active) return;
            SetLeft(delight,Position-100);
            SetTop(delight,FootY-180);
        }
    }
}
