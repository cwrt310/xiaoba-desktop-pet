using System;
using System.Windows;

namespace XiaobaDesktop
{
    // Integer offsets from the selected artwork, in the 600 x 300 room's coordinates.
    // This is part of the portable save format. Keep the order stable.
    internal enum Furnishing { Desk, Bed, Plant, Tank, Lamp, Rug, Tea }

    internal struct RoomOffsets
    {
        // Individual fields give drafts, saved layouts and every undo entry value semantics.
        private Vector desk,bed,plant,tank,lamp,rug,tea;
        internal Vector this[Furnishing item]
        {
            get
            {
                switch(item)
                {
                    case Furnishing.Desk: return desk;
                    case Furnishing.Bed: return bed;
                    case Furnishing.Plant: return plant;
                    case Furnishing.Tank: return tank;
                    case Furnishing.Lamp: return lamp;
                    case Furnishing.Rug: return rug;
                    case Furnishing.Tea: return tea;
                    default: throw new ArgumentOutOfRangeException("item");
                }
            }
            set
            {
                switch(item)
                {
                    case Furnishing.Desk: desk=value; break;
                    case Furnishing.Bed: bed=value; break;
                    case Furnishing.Plant: plant=value; break;
                    case Furnishing.Tank: tank=value; break;
                    case Furnishing.Lamp: lamp=value; break;
                    case Furnishing.Rug: rug=value; break;
                    case Furnishing.Tea: tea=value; break;
                    default: throw new ArgumentOutOfRangeException("item");
                }
            }
        }
        internal bool IsEmpty
        {
            get { for (int i=0;i<RoomBounds.Count;i++) if (this[(Furnishing)i]!=default(Vector)) return false; return true; }
        }
    }

    internal static class RoomBounds
    {
        internal const int Count=7;
        internal static readonly string[] Names={"书桌","小床","盆栽","鱼缸","吊灯","地毯","茶杯"};
        internal static readonly string[] Actions={"study","nap","tend","watchfish","light","rugrest","tea"};
        internal static readonly string[] Verbs={"读书","小睡","浇花","看鱼","赏灯","休息","喝茶"};

        private static Rect Range(int x1,int x2,int y1,int y2)
        {
            return new Rect(x1,y1,x2-x1,y2-y1);
        }

        // Keep the base on the floor, the cable on the ceiling, and the tank on the wall.
        private static Rect Limits(RoomDesign d,Furnishing item)
        {
            switch(item)
            {
                case Furnishing.Desk: return d.Desk==0 ? Range(0,407,-36,23) :
                    d.Desk==1 ? Range(0,448,-36,23) : Range(-36,397,-36,23);
                case Furnishing.Bed: return Range(-407,0,-35,23);
                case Furnishing.Plant: return Range(-350,155,-39,34);
                case Furnishing.Tank: return d.Tank==0 ? Range(-420,28,-60,66) :
                    d.Tank==1 ? Range(-420,28,-3,123) : Range(0,492,-12,128);
                case Furnishing.Lamp: return d.Light==0 ? Range(-560,0,-32,80) :
                    d.Light==1 ? Range(-103,445,-68,48) : Range(-158,174,-23,86);
                case Furnishing.Rug: return Range(-164,180,-54,0);
                case Furnishing.Tea: return Range(-194,350,-98,91);
                default: throw new ArgumentOutOfRangeException("item");
            }
        }

        internal static Vector Clamp(RoomDesign design,Furnishing item,Vector offset)
        {
            Rect r=Limits(design,item);
            return new Vector(Math.Max(r.Left,Math.Min(r.Right,Math.Round(offset.X))),
                Math.Max(r.Top,Math.Min(r.Bottom,Math.Round(offset.Y))));
        }

        internal static bool Valid(RoomDesign design)
        {
            if (design.Desk<0 || design.Desk>2 || design.Tank<0 || design.Tank>2 || design.Light<0 || design.Light>2)
                return false;
            for (int i=0;i<Count;i++)
            {
                Furnishing item=(Furnishing)i;
                Vector v=design.Offsets[item];
                if (!Limits(design,item).Contains(v.X,v.Y) || v.X!=Math.Truncate(v.X) || v.Y!=Math.Truncate(v.Y)) return false;
            }
            return true;
        }

        internal static Rect Box(RoomDesign d,Furnishing item)
        {
            Rect b;
            switch(item)
            {
                case Furnishing.Desk:
                    b=Rect.Transform(new Rect(-4,97,195,169),RoomFurniture.Table(d.Desk));
                    break;
                case Furnishing.Bed: b=new Rect(410,144,190,102); break;
                case Furnishing.Plant: b=new Rect(355,147,85,110); break;
                case Furnishing.Tank:
                    b=RoomFurniture.Aquarium(d.Tank);
                    b.Inflate(5,3); b.Height+=10;
                    break;
                case Furnishing.Lamp:
                    b=d.Light==0 ? new Rect(562,43,38,46) :
                        d.Light==1 ? new Rect(106,77,46,38) : new Rect(160,33,264,50);
                    break;
                case Furnishing.Rug: b=new Rect(166,232,252,68); break;
                case Furnishing.Tea: b=new Rect(199,124,48,42); break;
                default: throw new ArgumentOutOfRangeException("item");
            }
            b.Offset(d.Offsets[item]);
            return b;
        }

        internal static bool Contains(RoomDesign d,Furnishing item,Point p)
        {
            Rect r=Box(d,item);
            if (!r.Contains(p)) return false;
            if (item==Furnishing.Lamp && d.Light==2) return p.X<=r.Left+36 || p.X>=r.Right-36;
            if (item==Furnishing.Rug)
            {
                double x=(p.X-r.X-r.Width/2)/126,y=(p.Y-r.Y-r.Height/2)/34;
                return x*x+y*y<=1.05;
            }
            return true;
        }

        // An overlap warning is advisory. A cup can sit on a desk and a rug under a bed.
        internal static bool Crowded(RoomDesign d,Furnishing item)
        {
            if (item!=Furnishing.Desk && item!=Furnishing.Bed && item!=Furnishing.Plant) return false;
            var box=Box(d,item);
            for (int i=0;i<=2;i++)
            {
                if (i==(int)item) continue;
                var other=Box(d,(Furnishing)i);
                var overlap=Rect.Intersect(box,other);
                if (!overlap.IsEmpty && overlap.Width*overlap.Height>.49*Math.Min(box.Width*box.Height,other.Width*other.Height))
                    return true;
            }
            return false;
        }
    }
}
