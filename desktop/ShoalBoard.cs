using System;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;

namespace XiaobaDesktop
{
    // All geometry uses the same square as hit testing, even in a scaled Viewbox.
    internal sealed class ShoalBoard : FrameworkElement
    {
        private const int Side = ShoalGame.Side, Cell = 60, Start = 10, Size = Start * 2 + Cell * Side;
        private const double Duration = .46;
        private static readonly Brush Sea = Gradient("#147F95","#21356D");
        private static readonly Brush Tile = Gradient("#69FFFFFF","#26BEF3FF");
        private static readonly Brush Active = Gradient("#FFFEF0","#FFDE8C");
        private static readonly Brush Glow = PanelTheme.Paint("#71FFF4");
        private static readonly Brush Amber = PanelTheme.Paint("#FFDF7D");
        private static readonly Brush Mist = PanelTheme.Paint("#45FFFFFF");
        private static readonly Pen Edge = Stroke(Mist,1);
        private static readonly Pen Ring = Stroke(Amber,2.5);
        private static readonly Pen Outline = Stroke(Brushes.White,2);
        private readonly Action<int> select;
        private readonly bool[] marked = new bool[Side*Side];
        private readonly int[] initialRows = new int[Side*Side];
        private readonly DrawingImage[] art = new DrawingImage[LakeBook.Species];
        private ShoalGame game;
        private int cursor = -1, tapped, kind;
        private bool keyboard, sweep, prompt;
        private double time = Duration;
        private FormattedText points;

        private static Brush Gradient(string light,string dark)
        {
            var b = new LinearGradientBrush(((SolidColorBrush)PanelTheme.Paint(light)).Color,
                ((SolidColorBrush)PanelTheme.Paint(dark)).Color, 80);
            b.Freeze();
            return b;
        }

        private static Pen Stroke(Brush brush, double width)
        {
            var p = new Pen(brush,width);
            p.Freeze();
            return p;
        }

        internal ShoalBoard(Action<int> choose)
        {
            Width = Height = Size;
            Focusable = true;
            Clip = new RectangleGeometry(new Rect(0,0,Size,Size),18,18);
            select = choose;
            for (int i = 0; i < art.Length; i++) art[i] = LakeFish.Image(i);
            AutomationProperties.SetHelpText(this,"方向键选择，空格或回车消除。上下左右至少两条同类鱼相连。");
            LostKeyboardFocus += delegate { if (keyboard) Highlight(-1,false); };
        }

        internal bool Animating { get { return time < Duration; } }

        internal void Bind(ShoalGame state)
        {
            game = state;
            time = Duration;
            Highlight(-1,false);
        }

        internal void AnimateDrop(int index,int species)
        {
            tapped = index;
            kind = species;
            for (int col=0; col<Side; col++)
            {
                int newCount = 0;
                for (int i=col;i<initialRows.Length;i+=Side)
                    if (game.Origins[i] < 0) newCount++;
                for (int i=col;i<initialRows.Length;i+=Side)
                    initialRows[i] = game.Origins[i] < 0 ? i/Side - newCount : game.Origins[i]/Side;
            }
            points = new FormattedText("+" + game.LastPoints,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Segoe UI"),FontStyles.Normal,FontWeights.Bold,FontStretches.Normal),19,Brushes.White,
                VisualTreeHelper.GetDpi(this).PixelsPerDip);
            time = 0;
            Highlight(-1,keyboard);
        }

        internal void Advance(double dt)
        {
            if (!Animating) return;
            time = Math.Min(Duration,time + Math.Min(dt,.1));
            if (!Animating && !game.Finished)
            {
                if (keyboard) Highlight(tapped,true);
                else if (IsMouseOver) Highlight(Index(Mouse.GetPosition(this)),false);
            }
            InvalidateVisual();
        }

        private static int Index(Point p)
        {
            double x = p.X-Start, y = p.Y-Start;
            if (x<0 || x>=Cell*Side || y<0 || y>=Cell*Side) return -1;
            return (int)y/Cell*Side+(int)x/Cell;
        }

        private void Highlight(int i,bool key)
        {
            keyboard = key;
            cursor = i;
            prompt = false;
            Array.Clear(marked,0,marked.Length);
            var group = game.Group(i);
            foreach (int k in group) marked[k]=true;
            sweep = group.Length >= ShoalGame.SweepSize;
            Cursor = group.Length>0 ? Cursors.Hand : Cursors.Arrow;
            AutomationProperties.SetName(this,i<0 ? "鱼群派对棋盘" :
                (i/Side+1)+" 行 "+(i%Side+1)+" 列 "+LakeBook.Names[game.Cells[i]]+
                (group.Length>0 ? " 相连 "+group.Length+" 条" : " 未相连"));
            InvalidateVisual();
        }

        internal void Hint()
        {
            if (game.Finished || Animating) return;
            Focus();
            Highlight(game.Hint(),true);
            prompt = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (Animating || game.Finished) return;
            int i = Index(e.GetPosition(this));
            if (prompt && (i<0 || !marked[i])) return;
            if (i!=cursor || keyboard) Highlight(i,false);
        }

        protected override void OnMouseLeave(MouseEventArgs e)
        {
            base.OnMouseLeave(e);
            if (!keyboard && !Animating) Highlight(-1,false);
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);
            e.Handled = true;
            int i = Index(e.GetPosition(this));
            if (i<0 || Animating || game.Finished) return;
            Focus();
            Highlight(i,false);
            select(i);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (Keyboard.Modifiers != ModifierKeys.None) return;
            int i = Math.Max(0,cursor);
            bool enter = false;
            switch (e.Key)
            {
                case Key.Left: if (i%Side>0) i--; break;
                case Key.Right: if (i%Side<Side-1) i++; break;
                case Key.Up: if (i>=Side) i-=Side; break;
                case Key.Down: if (i<Side*(Side-1)) i+=Side; break;
                case Key.Enter: case Key.Space: enter = true; break;
                default: base.OnKeyDown(e); return;
            }
            e.Handled = true;
            if (Animating || game.Finished) return;
            bool wasSelected = cursor >= 0;
            Highlight(i,true);
            if (enter && !e.IsRepeat && wasSelected) select(i);
        }

        private static double X(int i) { return Start+(i%Side+.5)*Cell; }
        private static double Y(int i) { return Start+(i/Side+.5)*Cell; }

        private void Fish(DrawingContext d,int id,double x,double y,double size)
        {
            d.DrawImage(art[id],new Rect(x-size/2,y-size*.36,size,size*.72));
        }

        protected override void OnRender(DrawingContext d)
        {
            d.DrawRoundedRectangle(Sea,null,new Rect(0,0,Size,Size),18,18);
            if (game == null) return;
            for (int i=0;i<marked.Length;i++)
            {
                bool highlight = marked[i];
                bool bonus = sweep && game.Cells[i] == game.Cells[cursor];
                double x=X(i), y=Y(i);
                d.DrawRoundedRectangle(highlight ? Active : Tile, highlight ? Outline : bonus ? Ring : Edge,
                    new Rect(x-27,y-27,54,54),13,13);
                if (highlight && i%Side>0 && marked[i-1]) d.DrawRectangle(Amber,null,new Rect(x-34,y-7,8,14));
                if (highlight && i>=Side && marked[i-Side]) d.DrawRectangle(Amber,null,new Rect(x-7,y-34,14,8));
                if ((keyboard || !highlight) && cursor==i)
                    d.DrawRoundedRectangle(null,Outline,new Rect(x-24,y-24,48,48),11,11);
            }
            for (int i=0;i<marked.Length;i++)
            {
                double y=Y(i);
                if (Animating)
                {
                    double a = Math.Max(0,Math.Min(1,(time-.12-.011*(i%Side))/.28));
                    double fall = a<.8 ? Math.Pow(a/.8,2) : 1+Math.Sin((a-.8)*Math.PI*5)*.032;
                    y -= (i/Side-initialRows[i])*Cell*(1-fall);
                }
                Fish(d,game.Cells[i],X(i),y,marked[i] ? 53 : 47);
            }
            if (!Animating) return;
            double t = time/Duration;
            d.PushOpacity(1-t*t);
            foreach (int i in game.Cleared)
            {
                double x=X(i),y=Y(i);
                if (t<.36) Fish(d,kind,x,y,47*(1-Math.Pow(t/.36,2)));
                for (int k=0;k<6;k++)
                {
                    double angle = i*.67+k*Math.PI/3, r = 9+29*t;
                    double size = (k%2==0 ? 4 : 2.6)*(1-t);
                    d.DrawEllipse(k%2==0 ? Glow : Amber,null,
                        new Point(x+Math.Cos(angle)*r,y+Math.Sin(angle)*r-12*t),size,size);
                }
            }
            double cx=X(tapped),cy=Math.Max(19,Y(tapped)-9-30*t);
            d.DrawRoundedRectangle(Sea,Outline,new Rect(cx-29,cy-15,58,30),13,13);
            d.DrawText(points,new Point(cx-points.Width/2,cy-points.Height/2));
            d.Pop();
        }
    }
}
