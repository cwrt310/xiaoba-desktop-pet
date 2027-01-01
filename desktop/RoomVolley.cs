using System;
using System.Windows;

namespace XiaobaDesktop
{
    // Room coordinates only. A paused room never consumes the catch window.
    internal sealed class RoomVolley
    {
        internal enum Step { Ready, Flying, Waiting, Held, Returning, Landing }
        internal Step Phase { get; private set; }
        internal Point Star { get; private set; }
        internal double PetX { get; private set; }
        internal double Clock { get; private set; }
        internal double Angle { get; private set; }
        internal int Streak { get; private set; }
        internal int Last { get; private set; }
        // Streak can survive lost pointer capture. Only an airborne catch
        // earns credit, even at the score cap or upon resuming from the floor.
        internal bool Scored { get; private set; }
        internal bool Catchable { get { return Phase==Step.Waiting || (Phase==Step.Flying && age>=.22); } }
        internal bool Moving { get { return Phase==Step.Flying || Phase==Step.Returning; } }
        internal double Distance { get { return PetX-startX; } }
        internal bool Right { get { return end.X>=startX; } }
        internal double Jump
        {
            get
            {
                if (Phase==Step.Landing) return .5+.5*age/Land;
                if (Phase==Step.Returning && age>=duration-Land) return .5*(1-(duration-age)/Land);
                return -1;
            }
        }
        internal bool Running { get { return Phase==Step.Returning && age<duration-Land && Math.Abs(end.X-startX)>10; } }
        internal double Scale
        {
            get
            {
                if (Phase==Step.Ready) return .8+.1*Math.Sin(age*5);
                if (Phase==Step.Flying) return .8+.4*Ease(age/.42);
                if (Phase==Step.Held || Phase==Step.Waiting) return 1.2;
                if (Phase==Step.Returning) return 1.2-.43*Ease(age/duration);
                return .77;
            }
        }

        private const double Land=.44;
        private double startX,age,duration,arc,spin,spinFrom;
        private Point start,end;
        private readonly Random random;
        private bool inTime;
        private int assists;

        internal RoomVolley(double x,Random rng)
        {
            random=rng;
            startX=PetX=x;
            Star=new Point(x,205);
        }

        private static double Ease(double t)
        {
            t=Math.Max(0,Math.Min(1,t));
            return t*t*(3-2*t);
        }

        private void Toss()
        {
            start=Star;
            end=new Point(PetX<300 ? 410+random.Next(101) : 90+random.Next(101),256);
            // Keep the whole catch ring below the HUD even in a 288 px room.
            arc=88+random.Next(21);
            // Give a player who needs a little more time a longer, lower toss.
            duration=2.6-.085*Math.Min(9,Streak)+.28*assists;
            arc-=assists*6;
            spinFrom=Angle;
            spin=Math.Sign(end.X-start.X)*Math.PI*2;
            age=0;
            Phase=Step.Flying;
        }

        internal bool Hit(Point point)
        {
            return Catchable && (Star-point).LengthSquared<=40*40;
        }

        internal bool Pick(Point point)
        {
            if (!Hit(point)) return false;
            inTime=Phase==Step.Flying;
            Scored=false;
            Phase=Step.Held;
            age=0;
            return true;
        }

        internal void Aim(Point point)
        {
            if (Phase==Step.Held)
                Star=new Point(Math.Max(34,Math.Min(566,point.X)),Math.Max(96,Math.Min(258,point.Y)));
        }

        // Losing pointer capture never counts as a throw or costs a streak.
        internal void Drop()
        {
            if (Phase!=Step.Held) return;
            Phase=Step.Waiting;
            age=0;
            end=new Point(Star.X,256);
            Star=end;
        }

        internal bool Throw(bool aimed)
        {
            if (Phase!=Step.Held) return false;
            Scored=inTime;
            if (Scored)
            {
                Streak=Math.Min(999,Streak+1);
                if (assists>0) assists--;
            }
            Last=0;
            start=Star;
            startX=PetX;
            double direction=PetX<300 ? 1 : -1;
            double x=aimed ? Star.X : PetX+direction*(88+random.Next(83));
            end=new Point(Math.Max(76,Math.Min(524,x)),190);
            duration=.97+Math.Abs(end.X-startX)/184;
            arc=Math.Max(18,Math.Min(109,(start.Y+end.Y)*.5-112));
            spinFrom=Angle;
            spin=(end.X>=start.X ? 1 : -1)*Math.PI*2;
            age=0;
            Phase=Step.Returning;
            return true;
        }

        internal void Advance(double dt)
        {
            // Split a late frame at each phase boundary so all paths join exactly.
            while (dt>0)
            {
                double limit=Phase==Step.Ready ? .85 : Phase==Step.Landing ? Land :
                    Moving ? duration : Double.PositiveInfinity;
                double step=Math.Min(dt,limit-age);
                dt-=step;
                Clock+=step;
                age+=step;
                if (Phase==Step.Held) return;
                if (Phase==Step.Waiting)
                {
                    Star=new Point(end.X,256-13*Math.Abs(Math.Sin(age*6))*Math.Exp(-age*2.7)-3*Math.Sin(age*2.5));
                    return;
                }
                if (Phase==Step.Ready || Phase==Step.Landing)
                {
                    Star=new Point(PetX,Phase==Step.Ready ? 205-4*Math.Sin(Math.PI*age/limit) :
                        190+15*Ease(age/Land));
                    if (age>=limit) Toss();
                    continue;
                }
                double t=age/duration;
                Star=new Point(start.X+(end.X-start.X)*t,start.Y+(end.Y-start.Y)*t-4*arc*t*(1-t));
                Angle=spinFrom+spin*Ease(t);
                if (Phase==Step.Returning)
                    PetX=startX+(end.X-startX)*Ease(age/(duration-Land));
                if (age<limit) continue;
                age=0;
                if (Phase==Step.Flying)
                {
                    Scored=false;
                    Last=Streak;
                    Streak=0;
                    assists=Math.Min(2,assists+1);
                    Phase=Step.Waiting;
                }
                else Phase=Step.Landing;
            }
        }
    }
}
