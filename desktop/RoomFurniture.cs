using System.Windows;
using System.Windows.Media;

namespace XiaobaDesktop
{
    // The backdrop, the live fish and pointer picking share these room coordinates.
    internal static class RoomFurniture
    {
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
        internal double StudyX { get { return deskSlot == 1 ? 84 : deskSlot == 2 ? 167 : 146; } }

        internal void SetFurniture(int desk, int tankSlot, int light, bool rain)
        {
            if (deskSlot == desk && aquariumSlot == tankSlot && pendantSlot == light && Rainy == rain) return;
            bool movingDesk = deskSlot != desk;
            deskSlot = desk;
            aquariumSlot = tankSlot;
            pendantSlot = light;
            Rainy = weather.Rainy = rain;
            backdrop = -1;
            Rect glass = RoomFurniture.Aquarium(tankSlot);
            SetLeft(bowl, glass.Left);
            SetTop(bowl, glass.Top);
            // Canvas may still arrange a resized Viewbox into its previous
            // allocation. Keep the original viewport and scale from its corner.
            bowl.RenderTransform = tankSlot == 2 ?
                new ScaleTransform(glass.Width / bowl.Width, glass.Height / bowl.Height) : Transform.Identity;
            // Retarget a walk from its current position. A seated reader finishes
            // putting the book away before taking the new seat.
            if (movingDesk && (activity == "study" || activity == "write") && queued == null)
            {
                if (Walking) BeginAction(activity);
                else
                {
                    queued = activity;
                    exitFrom = elapsed - walk;
                    exitElapsed = 0;
                }
            }
        }

        internal bool HitTank(Point p)
        {
            Rect glass = RoomFurniture.Aquarium(aquariumSlot);
            return new Rect(glass.X - 8, glass.Y - 7, glass.Width + 17, glass.Height + 13).Contains(p);
        }

        internal bool HitDesk(Point p)
        {
            if (deskSlot == 0) return p.X < 193 && p.Y >= 91 && p.Y <= 264;
            Matrix inverse = RoomFurniture.Table(deskSlot);
            inverse.Invert();
            return new Rect(-6, 96, 199, 172).Contains(inverse.Transform(p));
        }

        private DrawingImage DecoratedRoom(int period, int rug, int level)
        {
            return RoomArt.Image(period, rug, level, deskSlot, aquariumSlot, pendantSlot, Rainy);
        }
    }
}
