using System;

namespace XiaobaDesktop
{
    // A single, short-lived plan. Only the owner of the desktop animation
    // timeline can start or finish a step. This never trains the pet.
    internal sealed class DesktopIntent
    {
        private readonly Random random;
        private string action, follow, previous;
        private long due, expires, nextPat;
        private int generation;
        internal bool Active { get { return action!=null; } }
        internal bool Playing { get; private set; }
        internal bool AfterFocus { get; private set; }

        internal DesktopIntent(Random source) { random=source; }

        // Reuse the existing hover and menu status. Never open a speech bubble.
        internal string Thought
        {
            get
            {
                if (!Playing) return null;
                switch (action)
                {
                    case "study": return "再陪你读一页";
                    case "write": return AfterFocus ? "这一轮，记一笔" : "记下喜欢的句子";
                    case "invite": return AfterFocus ? "忙完啦？" : "再挨近一点点";
                    case "tea": return "给你留了一杯";
                    case "stretch": return "一起伸个懒腰";
                    case "fishing": return "嘘，浮漂动了吗？";
                    case "catch": return "快看，小鱼！";
                    case "rain": return "手心接住一滴雨";
                    case "groom": return "把头发理一理";
                    case "nap": return "再眯一小会儿";
                    default: return null;
                }
            }
        }

        internal void Cancel()
        {
            action=follow=null;
            Playing=AfterFocus=false;
        }

        private static bool Night(int hour) { return hour<6 || hour>=19; }

        // Return true only when an animation owned by this plan needs stopping.
        // A cancelled idea waiting behind a notice must leave the notice alone.
        internal bool Interrupt(long now,int version,bool allowed,int hour)
        {
            bool reset=version!=generation;
            if (reset) { generation=version; previous=null; nextPat=0; }
            bool lively=action=="fishing" || action=="catch" || action=="invite";
            if (!Active || (!reset && allowed && now<expires && !(lively && Night(hour)))) return false;
            bool stop=Playing;
            Cancel();
            return stop;
        }

        internal void Respond(long now,Trait? trait,int hour,bool focus)
        {
            if (Active || !trait.HasValue || (!focus && now<nextPat)) return;
            // A flurry of pats is one opportunity, even if she stays put.
            nextPat=now+random.Next(45000,75001);
            if (random.Next(100)>=(focus ? 85 : 68)) return;

            bool night=Night(hour);
            string first,alternate;
            if (trait==Trait.Study)
            {
                first=focus ? "write" : "study";
                alternate=focus ? "stretch" : "write";
            }
            else if (trait==Trait.Close)
            {
                // The focus summary already comes with tea.
                first=night ? "groom" : "invite";
                alternate=focus ? "stretch" : "tea";
            }
            else
            {
                first=night ? "stretch" : "fishing";
                alternate=focus ? "rain" : "groom";
            }
            action=random.Next(4)==0 ? alternate : first;
            if (action==previous && random.Next(3)!=0) action=action==first ? alternate : first;
            if (action=="fishing") follow="catch";
            else if (random.Next(3)!=0)
            {
                if (action=="study") follow="write";
                if (action=="write") follow=night ? "nap" : "stretch";
                if (action=="invite") follow=focus ? "stretch" : "tea";
                if (action=="rain" && night) follow="nap";
            }
            AfterFocus=focus;
            due=now+(focus ? random.Next(10000,16001) : random.Next(6000,11001));
            expires=due+(focus ? 30000 : 12000);
        }

        // A spontaneous trip outside the normal two-step fishing chapter.
        // Use the visual souvenir only. A player's click still owns the score.
        internal void Fishing(long now,Trait? trait,int hour)
        {
            if (Active || trait!=Trait.Explore || Night(hour) || random.Next(4)==0) return;
            action="fishing";
            follow="catch";
            due=now;
            expires=now+2000;
        }

        internal string Take(long now)
        {
            if (!Active || Playing || now<due || now>=expires) return null;
            Playing=true;
            previous=action;
            expires=now+12000;
            return action;
        }

        internal void Finish(long now)
        {
            if (!Playing) return;
            if (follow==null || now>=expires) { Cancel(); return; }
            action=follow;
            follow=null;
            Playing=AfterFocus=false;
            due=now+random.Next(550,1301);
            expires=due+4000;
        }
    }
}
