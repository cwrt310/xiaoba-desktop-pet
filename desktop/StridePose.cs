using System;
using System.Collections.Generic;
using System.Windows.Media;

namespace XiaobaDesktop
{
    // One snapshot of the desktop gait. Turn is signed, Phase counts cycles,
    // Side and Down are fractions of the maximum visible travel speed.
    internal struct StridePose
    {
        internal double Turn, Phase, Side, Down;
        internal const double CoastMs = 75, CoastCycles = CoastMs * 2.1 / 1000;
        // Match the room's 69 logical pixels per step. Above 2.1 cycles/s
        // the animation saturates while the window still follows the cursor.
        internal const double CoastDistance = 138 * CoastCycles;

        internal static double Ease(double t)
        {
            t = Math.Min(1, Math.Max(0, t));
            return t * t * (3 - 2 * t);
        }

        internal StridePose Released(double seconds)
        {
            var pose = this;
            pose.Turn *= 1 - Ease(seconds / .21);
            pose.Phase += Math.Abs(Side) * CoastCycles * (1 - Math.Exp(-seconds * 1000 / CoastMs));
            return pose;
        }

        // A damped forward sway with a smaller, earlier knee response.
        // Shear about the soles so the planted boot cannot go through the floor.
        internal static Matrix Cushion(double seconds, double side, double down)
        {
            if (DesktopPreferences.ReduceMotion) return Matrix.Identity;
            double strength = Math.Min(1, Math.Abs(side) * .72 + Math.Max(0, down));
            double fade = Math.Exp(-5.5 * seconds) * Ease((PetActivity.Duration("settle") - seconds) / .22);
            double lean = .1 * side * Math.Sin(13 * seconds) * fade;
            double dip = (.018 + .05 * strength) * Math.Sin(17 * seconds) * fade;
            double spread = .4 * dip;
            return new Matrix(1 + spread, 0, -lean, 1 - dip, 105 * lean - 50 * spread, 105 * dip);
        }

        internal void Draw(RoomStride layer, Dictionary<string, Animation> motions, PetWardrobe outfit)
        {
            int direction = Turn < 0 ? -1 : 1;
            double amount = Math.Abs(Turn);
            var idle = motions["idle"];
            var front = idle.Frames[0];
            var side = front;
            // The eyes lead the shoulders. Delay decoding the profile sheet
            // until it is visible, including during a quick change of mind.
            int depth = Math.Min(4, (int)(amount * 10));
            if (amount < .61 && depth > 0 && idle.Directions != null)
                front = idle.Directions.Look(direction > 0 ? 4 : 12, depth);
            if (amount > .39)
            {
                var gait = motions[direction > 0 ? "running-right" : "running-left"];
                int count = gait.LoopLength;
                side = gait.Frames[(int)Math.Round(Phase * count) % count];
            }
            if (outfit != null)
            {
                if (amount < .61) front = outfit.Dressed(front);
                if (amount > .39) side = outfit.Dressed(side);
            }
            layer.Step(front, side, direction, amount, Phase);
        }
    }
}
