using System;
using System.Windows;
using System.Windows.Media;

namespace XiaobaDesktop
{
    // The backdrop, the live fish and pointer picking share these room coordinates.
    internal static class RoomFurniture
    {
        internal const double TendDistance=104;
        internal const double WaterContact=2.10;

        internal static Rect Aquarium(int slot)
        {
            if (slot == 1) return new Rect(433, 9, 126, 60);
            if (slot == 2) return new Rect(7, 18, 94, 47);
            return new Rect(433, 66, 126, 60);
        }

        internal static Matrix Table(int slot)
        {
            // Mirror the small desk so its drawers open into the room.
            if (slot == 1) return new Matrix(-.76, 0, 0, .9, 146, 24);
            if (slot == 2) return new Matrix(.82, 0, 0, .9, 43, 24);
            return Matrix.Identity;
        }
    }

    internal sealed partial class RoomScene
    {
        private int deskSlot, aquariumSlot, pendantSlot;
        internal bool Rainy { get; private set; }
        private RoomDesign arrangement;
        private double originY=269,targetY=269;
        internal double FootY { get; private set; }
        internal double StudyX { get { return SeatX("study"); } }
        internal RoomDesign Arrangement { get { return arrangement; } }
        private string firstVisit;
        internal void VisitAfterMove(Furnishing item)
        {
            if (!Resting || !automatic || focusing || takingBreak) return;
            firstVisit=RoomBounds.Actions[(int)item];
            rest=elapsed+1.6;
        }

        private Vector Shift(Furnishing item) { return arrangement.Offsets[item]; }
        private double PotX { get { return 397+Shift(Furnishing.Plant).X; } }
        private bool MirrorTending { get { return PotX < RoomFurniture.TendDistance+56; } }
        private static double XWithin(double x) { return Math.Max(55,Math.Min(545,x)); }

        internal double SeatX(string action)
        {
            switch (action)
            {
                case "study": case "write":
                    return XWithin((deskSlot==1 ? 84 : deskSlot==2 ? 167 : 146)+Shift(Furnishing.Desk).X);
                case "nap": return 475+Shift(Furnishing.Bed).X;
                case "tea": return XWithin(235+Shift(Furnishing.Tea).X);
                case "watchfish":
                    var glass=RoomFurniture.Aquarium(aquariumSlot);
                    double middle=glass.X+glass.Width*.5+Shift(Furnishing.Tank).X;
                    double side=Math.Max(0,Math.Min(1,(glass.Bottom+Shift(Furnishing.Tank).Y-138)/35));
                    return XWithin(middle+(middle<300 ? 86 : -86)*side);
                case "light": return XWithin((pendantSlot==0 ? 557 : pendantSlot==1 ? 129 : 292)+Shift(Furnishing.Lamp).X);
                case "tend": return PotX+(MirrorTending ? RoomFurniture.TendDistance : -RoomFurniture.TendDistance);
                case "rugrest": return 292+Shift(Furnishing.Rug).X;
                case "rain": return 281;
                case "fishing": return 345;
                case "come": return callX;
                case "invite": return 292+Shift(Furnishing.Rug).X;
                default: return Position;
            }
        }

        internal double SeatY(string action)
        {
            switch (action)
            {
                case "study": case "write": return 269+Shift(Furnishing.Desk).Y;
                case "nap": return 269+Shift(Furnishing.Bed).Y;
                case "tea": return Math.Max(220,Math.Min(283,269+Shift(Furnishing.Tea).Y*.53));
                case "tend": return Math.Min(288,245+Shift(Furnishing.Plant).Y);
                case "watchfish": return Math.Max(226,Math.Min(285,
                    154+RoomFurniture.Aquarium(aquariumSlot).Bottom+Shift(Furnishing.Tank).Y));
                case "light": return 252+Shift(Furnishing.Lamp).Y*.40;
                case "come": case "invite": case "rugrest": return 269+Shift(Furnishing.Rug).Y;
                case "rain": case "fishing": return 269;
                default: return FootY;
            }
        }

        internal void SetFurniture(int desk,int tankSlot,int light,bool rain)
        {
            SetFurniture(new RoomDesign {Desk=desk,Tank=tankSlot,Light=light,Rain=rain});
        }

        internal void SetFurniture(RoomDesign design)
        {
            if (DraggingFurniture) return;
            bool redraw=deskSlot!=design.Desk || aquariumSlot!=design.Tank || pendantSlot!=design.Light || Rainy!=design.Rain;
            bool reposition=!arrangement.Offsets.Equals(design.Offsets);
            double oldX=SeatX(activity),oldY=SeatY(activity);
            arrangement=design;
            if (!redraw && !reposition) return;
            deskSlot=design.Desk;
            aquariumSlot=design.Tank;
            pendantSlot=design.Light;
            Rainy=weather.Rainy=design.Rain;
            if (redraw) backdrop=-1;
            ApplyOffsets(design.Offsets);
            if (Playing || Resting || queued!=null || (SeatX(activity)==oldX && SeatY(activity)==oldY)) return;
            if (Walking) BeginAction(activity);
            else RequestAction(activity,true);
        }

        private readonly TranslateTransform potMove=new TranslateTransform(), quiltMove=new TranslateTransform();
        private void ApplyOffsets(RoomOffsets offsets)
        {
            MoveLayers(offsets);
            Vector plant=offsets[Furnishing.Plant], quilt=offsets[Furnishing.Bed], tankOffset=offsets[Furnishing.Tank];
            potMove.X=plant.X; potMove.Y=plant.Y;
            quiltMove.X=quilt.X; quiltMove.Y=quilt.Y;
            Rect glass=RoomFurniture.Aquarium(aquariumSlot);
            SetLeft(bowl,glass.Left+tankOffset.X);
            SetTop(bowl,glass.Top+tankOffset.Y);
            if (aquariumSlot==2)
            {
                if (!(bowl.RenderTransform is ScaleTransform))
                    bowl.RenderTransform=new ScaleTransform(glass.Width/bowl.Width,glass.Height/bowl.Height);
            }
            else bowl.RenderTransform=Transform.Identity;
            DrawGuide();
        }

        internal bool HitTank(Point p)
        {
            var glass=RoomFurniture.Aquarium(aquariumSlot);
            return new Rect(glass.X-8,glass.Y-7,glass.Width+17,glass.Height+13).Contains(p-Shift(Furnishing.Tank));
        }

        internal bool HitDesk(Point p)
        {
            p-=Shift(Furnishing.Desk);
            if (deskSlot==0) return p.X>=-5 && p.X<193 && p.Y>=91 && p.Y<=264;
            Matrix inverse=RoomFurniture.Table(deskSlot);
            inverse.Invert();
            return new Rect(-6,96,199,172).Contains(inverse.Transform(p));
        }

        private double WalkProgress(double fraction)
        {
            if (fraction>=1) return 1;
            // Integrate smoothstep velocity over a short push-off and brake.
            // Longer crossings cruise at a steady pace between those ramps.
            double ramp=Math.Min(.42,.32/walk);
            double edge=Math.Min(fraction,1-fraction);
            double t=edge/ramp;
            double area=edge<ramp ? ramp*t*t*t*(1-.5*t) : edge-.5*ramp;
            double progress=area/(1-ramp);
            return fraction<=.5 ? progress : 1-progress;
        }

        private double UpdateFeet(double fraction)
        {
            // Follow the foreground lane between distant pieces. The feet and
            // the pose sample the same progress even along a curved approach.
            double progress=WalkProgress(fraction);
            movement.X=Position=origin+(target-origin)*progress;
            double y=originY+(targetY-originY)*progress;
            double bend=Math.Min(1,Math.Abs(target-origin)/225);
            y+=Math.Max(0,284-y)*bend*4*progress*(1-progress);
            FootY=y;
            movement.Y=y-269;
            return progress;
        }
    }
}
