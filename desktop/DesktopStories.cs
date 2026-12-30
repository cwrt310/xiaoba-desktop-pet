using System;
using System.Collections.Generic;

namespace XiaobaDesktop
{
    // A moment is a tiny piece of choreography, never a message or a command.
    // The second line belongs to the outcome, not to a timer after the first.
    internal sealed class DesktopMoment
    {
        internal readonly Trait Trait;
        internal readonly string Name, Opening, Ending;
        internal readonly string[] Steps;
        internal readonly Motif? Picture;
        internal readonly bool Shared, RecallTea, FromBook;
        internal bool DayOnly
        {
            get { return Array.Exists(Steps,s=>s=="invite" || s=="watchfish" || s=="catch" || s=="fishing" || s=="tend"); }
        }

        internal DesktopMoment(Trait trait,string name,string opening,string ending,
            string steps,Motif? picture=null,bool shared=false,bool recallTea=false,bool fromBook=false)
        {
            Name=name; Trait=trait; Opening=opening; Ending=ending;
            Steps=steps.Split(' '); Picture=picture; Shared=shared; RecallTea=recallTea; FromBook=fromBook;
        }
    }

    internal sealed class DesktopStories
    {
        private readonly RoomBond bond;
        private readonly Random random;
        private readonly Queue<string> recent=new Queue<string>(), spoken=new Queue<string>();
        private string lastStep;
        private DateTime lastMemory;
        private int revision;
        internal DesktopStories(RoomBond owner,Random source)
        {
            bond=owner; random=source;
        }

        private static readonly DesktopMoment[] everyday={
            new DesktopMoment(Trait.Study,"折一枚书签","刚刚那一页，我有点舍不得翻过去。","给它夹颗星，下次就从这里读。","study write postcard",Motif.Book),
            new DesktopMoment(Trait.Study,"猜故事结尾","你猜，故事里的小船会开去哪儿？","我偷偷改了结尾。它开到月亮上啦。","study write light"),
            new DesktopMoment(Trait.Study,"听雨写诗","我想给雨点写首小诗。","写完了。头两行都是滴答滴答。","rain write"),
            new DesktopMoment(Trait.Study,"伸个长长的懒腰","我打算再看两页。就两页。","唔，先把自己从书里拔出来。","study stretch"),
            new DesktopMoment(Trait.Study,"给云取名字","我给杯子上那朵云起了个名字。","叫慢慢。可它一眨眼就跑掉了。","tea write postcard",Motif.Tea),
            new DesktopMoment(Trait.Close,"给你留杯茶","我去泡点茶。你忙你的呀。","这杯给你放在手边。小心烫。","stretch tea"),
            new DesktopMoment(Trait.Close,"挨近一点","我能在你旁边坐一会儿吗？","嗯，这个角落刚好能装下我。","groom invite rugrest"),
            new DesktopMoment(Trait.Close,"借一会儿肩膀","我想靠近一点点。","那我在这儿眯一会儿，醒了再陪你。","invite nap"),
            new DesktopMoment(Trait.Close,"一起听雨","我在想，下雨天适合做点什么。","有了。捧着热茶，陪你听一小会儿。","rain tea"),
            new DesktopMoment(Trait.Close,"藏一颗小星星","有一颗星星落到我手心里了。","夹在这一页，等你来翻。","light study"),
            new DesktopMoment(Trait.Explore,"画一片小海","要是脚下这块地毯是海呢？","那我就给它画一头小鲸鱼。","rugrest write postcard",Motif.Whale),
            new DesktopMoment(Trait.Explore,"给雨点排队","这些雨点落下来，像不像琴键？","我把它们排好啦。你看，像一首歌。","rain write postcard",Motif.Rain),
            new DesktopMoment(Trait.Explore,"追一小团光","我看见一点光，想跟过去瞧瞧。","原来是月亮躲在灯里呀。","light write postcard",Motif.Moon)
        };
        private static readonly DesktopMoment[] daylight={
            new DesktopMoment(Trait.Explore,"等鱼上钩","嘘，猜猜今天能钓到什么？","看这条小鱼！尾巴比我的发带还大。","fishing catch"),
            new DesktopMoment(Trait.Explore,"画尾巴","我想记住小鱼转弯的样子。","画着画着，尾巴变成小扇子了。","watchfish write postcard",Motif.Fish),
            new DesktopMoment(Trait.Close,"照看小花","我去给小花送点水。","它喝好了，这下轮到我啦。","tend tea"),
            new DesktopMoment(Trait.Study,"记一朵花","想把花开的样子记下来。","我在花心里偷偷放了个太阳。","tend write postcard",Motif.Daisy),
            new DesktopMoment(Trait.Explore,"数泡泡","我打算数数鱼吐了几个泡泡。","数到一半，忘了。干脆看鱼吧。","watchfish catch")
        };
        private static readonly DesktopMoment[] early={
            new DesktopMoment(Trait.Close,"早安仪式","早呀。头顶有一撮头发不肯起床。","梳过了。它决定再翘一会儿。","stretch groom")
        };
        private static readonly DesktopMoment[] late={
            new DesktopMoment(Trait.Close,"看守夜灯","想留一盏小小的灯。","我就坐在这儿，陪你慢慢收尾。","light rugrest"),
            new DesktopMoment(Trait.Study,"给明天留句话","我给明天的自己留张纸条。","上面写着，醒来记得跟你说早安。","write nap")
        };

        private static void Remember(Queue<string> queue,string name,int size)
        {
            queue.Enqueue(name);
            if (queue.Count>size) queue.Dequeue();
        }

        internal bool MarkSpoken(DesktopMoment scene,DateTime local)
        {
            if (scene.RecallTea && !bond.Habits.TryRecall(local)) return false;
            if (scene.RecallTea || scene.FromBook) lastMemory=local.Date;
            Remember(spoken,scene.Name,6);
            return true;
        }

        // Nothing the pet does by herself earns player credit or trains a trait.
        internal DesktopMoment Choose(DateTime local,bool talking)
        {
            if (revision!=bond.Generation)
            {
                revision=bond.Generation;
                recent.Clear(); spoken.Clear();
                lastStep=null; lastMemory=DateTime.MinValue;
            }
            bool learned=bond.Habits.Enabled;
            bool day=local.Hour>=6 && local.Hour<19;
            var pool=new List<DesktopMoment>(everyday);
            if (day) pool.AddRange(daylight);
            if (day && local.Hour<11) pool.AddRange(early);
            if (!day) pool.AddRange(late);

            DesktopMoment memory=null;
            if (learned && talking && lastMemory<local.Date)
            {
                bool tea=day && bond.Habits.CanRecall(local) && bond.Habits.UsedOn(Furnishing.Tea,local.Date.AddDays(-1));
                bool pageReady=!bond.Pages.Unavailable && bond.Pages.Count>0 && bond.Pages[0].Day<=local.Date;
                if (pageReady && (!tea || random.Next(2)==0))
                {
                    var page=bond.Pages[0];
                    memory=new DesktopMoment(Trait.Explore,"翻翻画夹",
                        "还记得《"+page.Title+"》吗？",
                        page.Shared ? "你添的那颗星，我一直留着呢。" : "趁你在，我想再拿出来看一眼。",
                        "study postcard",page.Subject,page.Shared,fromBook:true);
                }
                else if (tea)
                    memory=new DesktopMoment(Trait.Close,"轮到我泡茶","昨天你喊我一起喝茶来着。","今天换我来。你那杯也泡好啦。","invite tea",recallTea:true);
                if (memory!=null) pool.Add(memory);
            }

            Furnishing? favorite=learned ? bond.Habits.Favorite(local) : null;
            string spot=favorite.HasValue ? RoomBounds.Actions[(int)favorite.Value] : null;
            var mood=learned ? bond.Feelings.At(local) : Feeling.Calm;
            double total=0;
            DesktopMoment choice=null;
            foreach (var scene in pool)
            {
                if (!day && scene.DayOnly) continue;
                if (recent.Contains(scene.Name) || (talking && spoken.Contains(scene.Name))) continue;
                double bias=learned ? bond.Nature.Bias(scene.Trait) : 1;
                double weight=bias*bias;
                if (scene==memory) weight*=12;
                if (scene==early[0] || Array.IndexOf(late,scene)>=0) weight*=3;
                if (scene.Steps[0]==lastStep) weight*=.08;
                if (spot!=null && Array.IndexOf(scene.Steps,spot)>=0) weight*=2;
                foreach (string step in scene.Steps)
                    weight*=RoomFeelings.Weight(mood,step);
                total+=weight;
                if (random.NextDouble()*total<weight) choice=scene;
            }
            // At least 13 eligible stories even at night, at most 10 excluded.
            Remember(recent,choice.Name,4);
            lastStep=choice.Steps[choice.Steps.Length-1];
            return choice;
        }
    }
}
