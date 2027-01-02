using System;
using System.Collections.Generic;

namespace XiaobaDesktop
{
    // A moment is a tiny piece of choreography, never a message or a command.
    // The second line belongs to the outcome, not to a timer after the first.
    internal sealed class DesktopMoment
    {
        // Stable repertoire numbers are persisted in place of any dialogue.
        internal readonly int Id;
        internal readonly Trait Trait;
        internal readonly string Cue;
        internal readonly SketchPage Page;
        internal readonly string Name, Opening, Ending;
        internal readonly string[] Steps;
        internal readonly Motif? Picture;
        internal readonly bool RecallTea;
        internal bool Shared { get { return Page!=null && Page.Shared; } }
        internal bool FromBook { get { return Page!=null; } }
        internal bool DayOnly
        {
            get { return Array.Exists(Steps,MindFrame.DayOnly); }
        }

        internal DesktopMoment(int id,Trait trait,string name,string opening,string ending,
            string steps,Motif? picture=null,SketchPage page=null,bool recallTea=false,string cue=null)
        {
            Name=name; Trait=trait; Opening=opening; Ending=ending;
            Steps=steps.Split(' '); Picture=picture; Page=page; RecallTea=recallTea;
            Id=id; Cue=cue;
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

        // Store only a generic tea-break cooldown for work reactions. A saved
        // story ID should not reveal whether a developer's task failed.
        private const int TeaBreak=6;
        private static readonly DesktopMoment[] everyday={
            new DesktopMoment(1,Trait.Study,"折一枚书签","刚刚那一页，我有点舍不得翻过去。","给它夹颗星，下次就从这里读。","study write postcard",Motif.Book),
            new DesktopMoment(2,Trait.Study,"猜故事结尾","你猜，故事里的小船会开去哪儿？","我偷偷改了结尾。它开到月亮上啦。","study write light"),
            new DesktopMoment(3,Trait.Study,"听雨写诗","我想给雨点写首小诗。","写完了。头两行都是滴答滴答。","rain write"),
            new DesktopMoment(4,Trait.Study,"伸个长长的懒腰","我打算再看两页。就两页。","唔，先把自己从书里拔出来。","study stretch"),
            new DesktopMoment(5,Trait.Study,"给云取名字","我给杯子上那朵云起了个名字。","叫慢慢。可它一眨眼就跑掉了。","tea write postcard",Motif.Tea),
            new DesktopMoment(TeaBreak,Trait.Close,"给你留杯茶","我去泡点茶。你忙你的呀。","这杯给你放在手边。小心烫。","stretch tea"),
            new DesktopMoment(7,Trait.Close,"挨近一点","我能在你旁边坐一会儿吗？","嗯，这个角落刚好能装下我。","groom invite rugrest"),
            new DesktopMoment(8,Trait.Close,"借一会儿肩膀","我想靠近一点点。","那我在这儿眯一会儿，醒了再陪你。","invite nap"),
            new DesktopMoment(9,Trait.Close,"一起听雨","我在想，下雨天适合做点什么。","有了。捧着热茶，陪你听一小会儿。","rain tea"),
            new DesktopMoment(10,Trait.Close,"藏一颗小星星","有一颗星星落到我手心里了。","夹在这一页，等你来翻。","light study"),
            new DesktopMoment(11,Trait.Explore,"画一片小海","要是脚下这块地毯是海呢？","那我就给它画一头小鲸鱼。","rugrest write postcard",Motif.Whale),
            new DesktopMoment(12,Trait.Explore,"给雨点排队","这些雨点落下来，像不像琴键？","我把它们排好啦。你看，像一首歌。","rain write postcard",Motif.Rain),
            new DesktopMoment(13,Trait.Explore,"追一小团光","我看见一点光，想跟过去瞧瞧。","原来是月亮躲在灯里呀。","light write postcard",Motif.Moon),
            new DesktopMoment(22,Trait.Explore,"寻找发带","咦，我的发带跑哪儿去了？","摸到了！原来一直戴着呢。","stretch groom"),
            new DesktopMoment(23,Trait.Close,"挪挪坐垫","想找个地方歇歇脚。","这块地毯软乎乎的。分你一半。","tea rugrest"),
            new DesktopMoment(24,Trait.Study,"认一个字","书里有个字，我横看竖看都不认识。","写了三遍，总算和它混熟了。","study write")
        };
        private static readonly DesktopMoment[] daylight={
            new DesktopMoment(14,Trait.Explore,"等鱼上钩","嘘，猜猜今天能钓到什么？","看这条小鱼！尾巴比我的发带还大。","fishing catch"),
            new DesktopMoment(15,Trait.Explore,"画尾巴","我想记住小鱼转弯的样子。","画着画着，尾巴变成小扇子了。","watchfish write postcard",Motif.Fish),
            new DesktopMoment(16,Trait.Close,"照看小花","我去给小花送点水。","它喝好了，这下轮到我啦。","tend tea"),
            new DesktopMoment(17,Trait.Study,"记一朵花","想把花开的样子记下来。","我在花心里偷偷放了个太阳。","tend write postcard",Motif.Daisy),
            new DesktopMoment(18,Trait.Explore,"数泡泡","我打算数数鱼吐了几个泡泡。","数到一半，忘了。干脆看鱼吧。","watchfish catch")
        };
        private static readonly DesktopMoment[] early={
            new DesktopMoment(19,Trait.Close,"早安仪式","早呀。头顶有一撮头发不肯起床。","梳过了。它决定再翘一会儿。","stretch groom"),
            new DesktopMoment(43,Trait.Study,"第一行字","早上好。今天的第一行写什么呢？","写好啦。就写了刚才那句早上好。","stretch write"),
            new DesktopMoment(44,Trait.Explore,"找早起的小鱼","去看看小鱼起床了没。","它游了两圈。我才伸完一个懒腰。","watchfish stretch")
        };
        private static readonly DesktopMoment[] afternoon={
            new DesktopMoment(45,Trait.Close,"午后的茶香","这杯茶，闻着有股小饼干的香味。","我去梦里找找，没准还有一整盒。","tea nap"),
            new DesktopMoment(46,Trait.Explore,"一朵小伞","小花的叶子，能给谁遮个凉呢？","我画了只小蜗牛，让它在底下乘凉。","tend write")
        };
        private static readonly DesktopMoment[] late={
            new DesktopMoment(20,Trait.Close,"看守夜灯","想留一盏小小的灯。","我就坐在这儿，陪你慢慢收尾。","light rugrest"),
            new DesktopMoment(21,Trait.Study,"给明天留句话","我给明天的自己留张纸条。","上面写着，醒来记得跟你说早安。","write nap"),
            new DesktopMoment(25,Trait.Explore,"影子比高","我想和影子比比谁高。","它站在灯旁边，一下就赢了。","stretch light"),
            new DesktopMoment(26,Trait.Close,"捂手","指尖凉凉的，找点暖和的。","两只手捧着杯子，刚刚好。","groom tea"),
            new DesktopMoment(27,Trait.Study,"悄悄翻页","想试试翻书能有多轻。","听见了吗？刚才连翻了两页哦。","rugrest study"),
            new DesktopMoment(28,Trait.Explore,"数窗上的星","窗上有颗星跟着我动。","凑近一看，是灯映在了窗上。","rain light"),
            new DesktopMoment(29,Trait.Close,"枕着雨声","滴答，滴答……雨点在数拍子。","我数到第七下就困啦。","rain nap"),
            new DesktopMoment(30,Trait.Study,"晚安书签","这本书也该休息了。","把月亮夹进去，给它做个好梦。","study postcard",Motif.Moon),
            new DesktopMoment(47,Trait.Study,"写给星星","想借一点灯光，给星星写封信。","信封上写，寄往窗外最高的那一颗。","light write"),
            new DesktopMoment(48,Trait.Close,"守一小会儿夜","我把小灯拨暗一点。","再守一小会儿……就一小会儿……","light nap")
        };
        private static readonly DesktopMoment[] responses={
            new DesktopMoment(33,Trait.Close,"理理刘海","刚才被你摸过的地方还痒痒的。","理好了。唔，还是翘着好玩。","stretch groom",cue:"pat"),
            new DesktopMoment(34,Trait.Study,"专注后歇一歇","这一轮专注结束啦。","我去泡了杯茶，陪你歇歇。","stretch tea",cue:"focus"),
            new DesktopMoment(35,Trait.Explore,"传星余兴","刚才那颗星，你接得好稳。","我想把它画在书签上。","light write postcard",Motif.Book,cue:"star"),
            new DesktopMoment(36,Trait.Close,"让星星歇歇","刚才那颗星落在地上了。","让它歇一会儿，我也坐坐。","stretch rugrest",cue:"miss"),
            new DesktopMoment(37,Trait.Explore,"给小鱼画像","还记得刚才你钓到的鱼吗？","尾巴摆得那么快，我差点画不及。","write postcard",Motif.Fish,cue:"catch"),
            new DesktopMoment(38,Trait.Close,"茶歇","刚才一起喝的那杯茶，香味还在。","在这里多坐一会儿吧。","groom rugrest",cue:"tea"),
            new DesktopMoment(39,Trait.Study,"把书接着读","你刚才叫我读书，我还想再看一页。","这页读完啦，书签也夹好了。","study postcard",Motif.Book,cue:"study"),
            new DesktopMoment(40,Trait.Explore,"小屋新模样","刚才你把小屋布置了一番。","我找到了一个看书的好角落。","stretch study",cue:"layout"),
            new DesktopMoment(23,Trait.Close,"收好招呼","刚才挥完手，袖子里好像多了点东西。","是你的招呼。我坐下来慢慢拆。","groom rugrest",cue:"waving"),
            new DesktopMoment(15,Trait.Explore,"学小鱼转弯","刚才看的小鱼，转弯时像个逗号。","我画了一排，怎么都游到纸边了？","write postcard",Motif.Fish,cue:"watchfish"),
            new DesktopMoment(13,Trait.Explore,"带走一点光","刚才那盏灯的光，能装进口袋吗？","我把它画成月亮。这下能带走了。","write postcard",Motif.Moon,cue:"light"),
            new DesktopMoment(16,Trait.Close,"轮到我喝水","刚给花送了水，才想起自己也渴了。","咕嘟。现在我和花都喝饱啦。","stretch tea",cue:"tend"),
            new DesktopMoment(TeaBreak,Trait.Close,"先喘口气","刚刚那次好像卡住了，没关系呀。","喝口热茶缓一缓，再来一次。","stretch tea",cue:"build_fail"),
            new DesktopMoment(TeaBreak,Trait.Study,"收工小记","刚刚那一阵忙完啦，辛苦咯。","记在小本子上，先歇一会儿吧。","write tea",cue:"work_done")
        };

        private static void Remember(Queue<string> queue,string name,int size)
        {
            queue.Enqueue(name);
            if (queue.Count>size) queue.Dequeue();
        }

        internal bool MarkSpoken(DesktopMoment scene,DateTime local,int seconds=2100)
        {
            var mind=bond.Mind;
            if (revision!=bond.Generation || (scene.Cue!=null && scene.Cue!=mind.Pending(local))) return false;
            if (scene.FromBook && (!bond.Habits.Enabled || bond.Pages.Count==0 || scene.Page!=bond.Pages[0] ||
                !mind.Rhythm.CanMention(scene.Page,local))) return false;
            if (scene.RecallTea && (!bond.Habits.Enabled || local.Date==DateTime.MinValue ||
                !bond.Habits.UsedOn(Furnishing.Tea,local.Date.AddDays(-1)))) return false;
            if (bond.Habits.Enabled)
            {
                bool recall=scene.RecallTea || (scene.FromBook && scene.Page.Day<local.Date);
                Func<bool> save=()=>mind.Rhythm.Spoke(scene.Id,local,seconds,scene.Page);
                if (!(recall ? bond.Habits.TryRecall(local,save) : save())) return false;
            }
            if (scene.Cue!=null) mind.Answer(scene.Cue,local);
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
            var frame=bond.Mind.At(local);
            bool day=frame.Daylight;
            var rhythm=bond.Mind.Rhythm;
            var pool=new List<DesktopMoment>(everyday);
            if (day) pool.AddRange(daylight);
            var periodStories=!day ? late : RoomPatterns.Period(local.Hour)==0 ? early : afternoon;
            pool.AddRange(periodStories);
            if (talking && frame.Event!=null)
                foreach (var reply in responses) if (reply.Cue==frame.Event) pool.Add(reply);

            DesktopMoment memory=null;
            if (learned && talking && lastMemory<local.Date)
            {
                bool tea=day && local.Date>DateTime.MinValue && bond.Habits.CanRecall(local) &&
                    bond.Habits.UsedOn(Furnishing.Tea,local.Date.AddDays(-1));
                bool pageReady=!bond.Pages.Unavailable && bond.Pages.Count>0 && rhythm.CanMention(bond.Pages[0],local) &&
                    (bond.Pages[0].Day==local.Date || bond.Habits.CanRecall(local));
                if (pageReady && (!tea || random.Next(2)==0))
                {
                    var page=bond.Pages[0];
                    memory=new DesktopMoment(31,Trait.Explore,"翻翻画夹",
                        "还记得《"+page.Title+"》吗？",
                        page.Shared ? "你添的那颗星，我一直留着呢。" : "趁你在，我想再拿出来看一眼。",
                        "study postcard",page.Subject,page);
                }
                else if (tea)
                    memory=new DesktopMoment(32,Trait.Close,"轮到我泡茶","昨天你喊我一起喝茶来着。","今天换我来。你那杯也泡好啦。","invite tea",recallTea:true);
                if (memory!=null) pool.Add(memory);
            }

            double total=0;
            DesktopMoment choice=null;
            foreach (var scene in pool)
            {
                if (!day && scene.DayOnly) continue;
                if (recent.Contains(scene.Name) || (talking && spoken.Contains(scene.Name)) ||
                    ((talking || recent.Count==0) && learned && rhythm.Heard(scene.Id))) continue;
                double bias=frame.Bias(scene.Trait);
                double weight=bias*bias;
                if (scene==memory) weight*=7;
                if (scene.Cue!=null) weight*=16;
                if (Array.IndexOf(periodStories,scene)>=0) weight*=day ? 2 : 1.5;
                if (scene.Steps[0]==lastStep) weight*=.08;
                foreach (string step in scene.Steps)
                    weight*=frame.Weight(step);
                total+=weight;
                if (random.NextDouble()*total<weight) choice=scene;
            }
            // At least 19 eligible at every hour, at most 4+6+6 excluded.
            Remember(recent,choice.Name,4);
            lastStep=choice.Steps[choice.Steps.Length-1];
            return choice;
        }
    }
}
