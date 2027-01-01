using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace XiaobaDesktop
{
    internal sealed partial class RoomScene
    {
        private readonly RoomStarArt starArt=new RoomStarArt();
        private readonly Random random=new Random();
        private readonly MatrixTransform jump=new MatrixTransform();
        private readonly Point shelf=new Point(126,47);
        internal readonly RoomStarScore Score=new RoomStarScore();
        internal RoomVolley Game { get; private set; }
        internal Action<string> VolleyResult;
        internal bool Playing { get { return Game!=null || queued=="play"; } }
        private Point pickedAt;
        private bool draggingStar;
        private bool newRecord;
        internal bool NewRecord { get { return newRecord; } }
        private double callX,volleyFromY;

        private void InitStar()
        {
            Children.Add(starArt);
            PutAwayStar();
            MouseLeftButtonUp+=delegate(object sender,MouseButtonEventArgs e) {
                if (Game==null || Game.Phase!=RoomVolley.Step.Held) return;
                e.Handled=true;
                MoveStar(e.GetPosition(this));
                ReturnStar();
            };
            LostMouseCapture+=delegate { if (Game!=null) Game.Drop(); };
        }

        private void PutAwayStar()
        {
            starArt.Clear();
            starArt.Frame(shelf,0,0,.72,false,false,0);
        }

        internal void EndGame()
        {
            if (!Playing) return;
            if (IsMouseCaptured) ReleaseMouseCapture();
            if (queued=="play") queued=null;
            if (Game!=null)
            {
                Game=null;
                PutAwayStar();
                origin=target=Position;
                originY=targetY=FootY;
                activity="idle";
                elapsed=walk=0;
                rest=routine.RestSeconds();
                sprite.RenderTransform=Transform.Identity;
                shadow.Opacity=1;
                DrawPet();
            }
            effects.Visibility=Visibility.Visible;
            Cursor=Cursors.Arrow;
            newRecord=false;
        }

        internal void CallTo(double x)
        {
            callX=XWithin(x);
            Act("come");
        }

        internal bool PickStar(Point point)
        {
            if (Game==null || !Game.Pick(point)) return false;
            pickedAt=point;
            draggingStar=false;
            return true;
        }

        internal void MoveStar(Point point)
        {
            if (Game==null || Game.Phase!=RoomVolley.Step.Held) return;
            if (!draggingStar && (pickedAt-point).LengthSquared<49) return;
            draggingStar=true;
            Game.Aim(point);
        }

        internal void ReturnStar()
        {
            if (Game==null || !Game.Throw(draggingStar)) return;
            if (IsMouseCaptured) ReleaseMouseCapture();
            newRecord=Game.Scored && Game.Streak>Score.Best;
            if (Game.Scored)
            {
                Score.Record(Game.Streak);
                if (VolleyResult!=null) VolleyResult("star");
            }
            starArt.Burst(Game.Star,true);
        }

        internal void TapStar()
        {
            if (Game!=null && PickStar(Game.Star)) ReturnStar();
        }

        private void DrawGame(double seconds)
        {
            var game=Game;
            var phase=game.Phase;
            game.Advance(seconds);
            shadow.Visibility=Visibility.Visible;
            bed.Visibility=pose.Visibility=Visibility.Collapsed;
            sprite.Visibility=Visibility.Visible;
            movement.X=Position=game.PetX;
            // Use the preparation beat to step back onto the playing lane.
            double enter=Math.Min(1,game.Clock/.7);
            movement.Y=(volleyFromY-269)*(1-enter*enter*(3-2*enter));
            FootY=269+movement.Y;
            var key=game.Running ? (game.Right ? "running-right" : "running-left") :
                game.Jump>=0 ? "jumping" : "idle";
            var frames=motions[key];
            if (game.Jump>=0)
            {
                int index=(int)Math.Round((frames.Frames.Length-1)*game.Jump);
                sprite.Source=Dressed(frames.Frames[index]);
                // Remove the margin reserved for the standalone window. Keep
                // the original jump poses and their registered foot positions.
                var matrix=frames.Placement(index);
                var inverse=Animation.Rest;
                inverse.Invert();
                matrix.Append(inverse);
                jump.Matrix=matrix;
                sprite.RenderTransform=jump;
                shadow.Opacity=1-.58*Math.Sin(Math.PI*game.Jump);
            }
            else
            {
                int index=game.Running ? (int)(Math.Abs(game.Distance)/170*frames.LoopLength) :
                    (int)frames.FrameAt("idle",(long)(game.Clock*1000));
                sprite.Source=Dressed(frames.Frames[index%frames.LoopLength]);
                sprite.RenderTransform=Transform.Identity;
                shadow.Opacity=1;
            }
            starArt.Frame(game.Star+new Vector(0,movement.Y),game.Angle,game.Clock,game.Scale,game.Catchable,game.Moving,game.Streak);
            if (game.Phase!=phase && (game.Phase==RoomVolley.Step.Landing || game.Phase==RoomVolley.Step.Waiting))
                starArt.Burst(game.Star,game.Phase==RoomVolley.Step.Landing);
            if (game.Phase!=phase && game.Phase==RoomVolley.Step.Waiting && VolleyResult!=null)
                VolleyResult("miss");
            Cursor=game.Phase==RoomVolley.Step.Held ? Cursors.SizeAll :
                game.Catchable && IsMouseOver && game.Hit(Mouse.GetPosition(this)) ? Cursors.Hand : Cursors.Arrow;
        }
    }

    internal sealed partial class CompanionWindow
    {
        private string playLine;
        private int playCount=-1,playBest=-1;
        private bool playSaved;

        private void InitToss()
        {
            ClickOn("RoomToss",delegate { Interact("play"); });
            ClickOn("RoomEndToss",EndToss);
            ClickOn("RoomStopToss",EndToss);
            Part<Viewbox>("RoomFrame").PreviewKeyDown+=delegate(object sender,KeyEventArgs e) {
                if (current!=PanelPage.Room || e.Key!=Key.Space || Keyboard.Modifiers!=ModifierKeys.None || interior==null || !interior.Playing ||
                    timerMenu!=TimerMenu.None) return;
                e.Handled=true;
                if (!e.IsRepeat) interior.TapStar();
            };
        }

        private void StartToss()
        {
            if (interior.Playing) { EndToss(); return; }
            interior.Act("play");
            var frame=Part<Viewbox>("RoomFrame");
            frame.Focusable=true;
            frame.Focus();
            frame.BringIntoView();
            ShowPart("RoomToss",false);
            ShowPart("RoomStopToss",true);
            SyncRoom();
            UpdateRoomLine();
        }

        private void EndToss()
        {
            if (interior==null || !interior.Playing) return;
            interior.EndGame();
            Part<Viewbox>("RoomFrame").Focusable=false;
            Part<Viewbox>("RoomFrame").IsHitTestVisible=!editingRoom;
            ShowPart("RoomGameBar",false);
            ShowPart("RoomToss",true);
            ShowPart("RoomStopToss",false);
            playLine=roomPhrase=null;
            SyncRoom();
            UpdateRoomLine();
        }

        private void TossMenu(bool showing)
        {
            if (interior==null || !interior.Playing) return;
            if (showing && interior.IsMouseCaptured) interior.ReleaseMouseCapture();
            Part<Viewbox>("RoomFrame").IsHitTestVisible=!showing;
            ShowPart("RoomGameBar",!showing);
            if (!showing && IsActive && current==PanelPage.Room) FocusRoom();
        }

        private bool smallHud;

        private void DrawTossInfo()
        {
            var g=interior.Game;
            var score=interior.Score;
            int count=g==null ? 0 : g.Streak;
            bool small=floating && Width<340;
            bool compact=floating && Width<410;
            if (compact!=smallHud)
            {
                smallHud=compact;
                var bar=Part<Border>("RoomGameBar");
                bar.Padding=compact ? new Thickness(8,2,3,2) : new Thickness(10,5,5,5);
                bar.Margin=new Thickness(3,compact ? 3 : 6,3,0);
            }
            var phase=g==null ? RoomVolley.Step.Ready : g.Phase;
            string cue=phase==RoomVolley.Step.Waiting ? (g.Last>0 ? "点星再来" : "点星星再抛") :
                phase==RoomVolley.Step.Held ? "松开抛出" :
                phase==RoomVolley.Step.Returning ? "我来接！" :
                phase==RoomVolley.Step.Landing ? (interior.NewRecord ? "新纪录！" : "接到啦！") :
                g!=null && g.Catchable ? (small ? "接星星" : "点星星或按空格") : "准备接住";
            if (playCount!=count || playBest!=score.Best || score.Saved!=playSaved)
            {
                playCount=count;
                playBest=score.Best;
                playSaved=score.Saved;
                Label("RoomScore",count+" 连击");
                Label("RoomBest",(score.Saved ? "最佳 " : "暂存 ")+score.Best);
            }
            if (cue==playLine) return;
            playLine=cue;
            ShowPart("RoomGameBar",timerMenu==TimerMenu.None);
            Label("RoomCatchCue",cue);
            string line=phase==RoomVolley.Step.Waiting ? (g.Last>0 ?
                "刚才接了 "+g.Last+" 个！点地上的星星，再来一次吧。" : "没关系，这次我抛慢一点。点星星继续吧。") :
                phase==RoomVolley.Step.Held ? "拖到你想让我去的位置，松手，我来接！" :
                phase==RoomVolley.Step.Returning ? (count>0 && count%3==0 ? "我们越来越默契啦！" : "看我的，这颗交给我。") :
                phase==RoomVolley.Step.Landing ? (interior.NewRecord ? "新纪录！这次我们接住了 "+count+" 颗。" : "接好咯，下一颗给你！") :
                "光圈亮起时点星星或按空格，也可以拖动再松手。";
            Label("RoomLine",line);
        }
    }
}
