using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace XiaobaDesktop
{
    // Coordinates are shared with RoomArt. The room is a static two-density
    // layer; only the small aquarium and character repaint on animation ticks.
    internal sealed class RoomScene : Canvas
    {
        private readonly Image background = new Image { Width=600, Height=300 };
        private readonly FishGarden tank = new FishGarden { Width=560, Height=245, IsHitTestVisible=false };
        private readonly Grid pet = new Grid { Width=100, Height=108, IsHitTestVisible=false };
        private readonly PetActivity pose = new PetActivity();
        private readonly Image sprite = new Image { Stretch=Stretch.Fill };
        private readonly TranslateTransform movement = new TranslateTransform();
        private readonly Dictionary<string,Animation> motions;
        private readonly Action<string> interact;
        private int backdrop = -1, routine;
        private double elapsed, fishTime, walk, origin, target, rest=6;
        private bool automatic, focusing;
        private string activity = "idle";
        internal int Period { get; private set; }
        internal double Position { get; private set; }
        internal bool Walking { get { return elapsed < walk; } }
        internal string Activity { get { return activity; } }
        internal bool Resting { get { return activity == "idle"; } }

        internal RoomScene(Dictionary<string,Animation> animations, Action<string> pick)
        {
            motions = animations;
            interact = pick;
            Width = 600; Height = 300;
            Clip = new RectangleGeometry(new Rect(0,0,600,300),18,18);
            UseLayoutRounding = false;
            RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.HighQuality);
            Children.Add(background);
            var bowl = new Viewbox { Child=tank, Width=126, Height=60, Stretch=Stretch.Fill, IsHitTestVisible=false };
            Children.Add(bowl);
            SetLeft(bowl,433); SetTop(bowl,66);
            var shadow = new Ellipse { Width=86, Height=13, Fill=PanelTheme.Paint("#48342257"), RenderTransform=movement };
            Children.Add(shadow);
            SetLeft(shadow,-43); SetTop(shadow,259);
            pet.Children.Add(sprite); pet.Children.Add(pose);
            var transform = new TransformGroup();
            transform.Children.Add(new ScaleTransform(1.36,1.36,50,108));
            transform.Children.Add(movement);
            pet.RenderTransform = transform;
            Children.Add(pet);
            SetLeft(pet,-50); SetTop(pet,161);
            Position=target=origin=292;
            MouseMove += delegate(object s, MouseEventArgs e) {
                Cursor = Hit(e.GetPosition(this)) == null ? Cursors.Arrow : Cursors.Hand;
            };
            MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) {
                var action = Hit(e.GetPosition(this));
                if (action==null) return;
                e.Handled=true;
                interact(action);
            };
            DrawPet();
        }

        internal string Hit(Point p)
        {
            if (new Rect(425,59,143,73).Contains(p)) return "garden";
            if (new Rect(Position-45,123,90,150).Contains(p)) return "pat";
            if (new Rect(197,120,48,53).Contains(p)) return "tea";
            if (p.X<193 && p.Y>=91 && p.Y<=264) return "study";
            if (p.X>=418 && p.Y>=142 && p.Y<=253) return "nap";
            return null;
        }

        internal void SetFish(int[] species)
        {
            tank.SetFish(species.Length==0 ? new[]{0} : species);
        }

        internal void Configure(int hour,int rug,int level,bool play,bool focus)
        {
            Period=hour<6 || hour>=19 ? 3 : hour<11 ? 0 : hour<17 ? 1 : 2;
            automatic=play;
            focusing=focus;
            var key=Period*12 + rug*4 + level;
            if (backdrop==key) return;
            var layer = new DrawingVisual();
            using (var d=layer.RenderOpen())
                d.DrawImage(RoomArt.Image(Period,rug,level),new Rect(0,0,600,300));
            var image = new RenderTargetBitmap(1200,600,192,192,PixelFormats.Pbgra32);
            image.Render(layer);
            image.Freeze();
            background.Source=image;
            backdrop=key;
        }

        internal void Act(string name)
        {
            if (name==activity && !Resting) return;
            origin = Position;
            target = name=="study" ? 146 : name=="nap" ? 475 : name=="pat" ? origin : 292;
            double distance=Math.Abs(target-origin);
            walk=distance<2 ? 0 : .5 + distance/123;
            activity=name;
            elapsed=0;
            DrawPet();
        }

        private string Next()
        {
            if (focusing) return "study";
            int turn=routine++%4;
            if (turn==1) return "invite";
            if (turn==2) return Period==3 ? "tea" : "study";
            if (turn==3) return Period==0 ? "study" : "nap";
            return Period==3 ? "nap" : Period==1 ? "study" : "tea";
        }

        internal void Advance(double seconds)
        {
            elapsed+=seconds;
            fishTime+=seconds;
            if (fishTime>=.065) { tank.Advance(fishTime); fishTime=0; }
            if (Resting)
            {
                if (automatic && elapsed>=rest) { Act(Next()); return; }
            }
            else if (elapsed>=walk+PetActivity.Duration(activity))
            {
                activity="idle";
                elapsed=walk=0;
                rest=5 + (routine*3%7);
            }
            DrawPet();
        }

        private void DrawPet()
        {
            bool animate=Walking || Resting;
            sprite.Visibility=animate ? Visibility.Visible : Visibility.Collapsed;
            pose.Visibility=animate ? Visibility.Collapsed : Visibility.Visible;
            double fraction=Walking ? elapsed/walk : 1;
            movement.X=Position=origin+(target-origin)*fraction*fraction*(3-2*fraction);
            if (!animate)
            {
                pose.SetFrame(activity,elapsed-walk,motions["idle"]);
                return;
            }
            string key=Walking ? (target>origin ? "running-right" : "running-left") : "idle";
            var animation=motions[key];
            long frame=animation.FrameAt(key,(long)(elapsed*(Walking ? 840 : 1000)));
            sprite.Source=animation.Frames[frame%animation.Frames.Length];
        }
    }
}
