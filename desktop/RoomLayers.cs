using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace XiaobaDesktop
{
    internal sealed partial class RoomScene
    {
        // Keep a stable Canvas allocation even when a different preset has
        // different ink bounds. Only the painted rectangle needs a bitmap.
        private sealed class FurnitureLayer : FrameworkElement
        {
            internal readonly TranslateTransform Move = new TranslateTransform();
            private Rect bounds;
            private BitmapSource bitmap;

            internal FurnitureLayer()
            {
                Width = 600;
                Height = 300;
                IsHitTestVisible = false;
                RenderTransform = Move;
            }

            internal void Paint(Drawing art)
            {
                // Keep off-screen artwork (desk edges, light and shadows) so
                // moving it into the room doesn't reveal a cut-off edge.
                Rect b = art.Bounds;
                bounds = new Rect(new Point(Math.Floor(b.Left), Math.Floor(b.Top)),
                                  new Point(Math.Ceiling(b.Right), Math.Ceiling(b.Bottom)));
                bitmap = Rasterize(art, bounds);
                InvalidateVisual();
            }

            protected override void OnRender(DrawingContext d)
            {
                if (bitmap != null) d.DrawImage(bitmap, bounds);
            }
        }

        private readonly Dictionary<Furnishing, FurnitureLayer> furnitureLayers =
            new Dictionary<Furnishing, FurnitureLayer>();

        private void InitLayers()
        {
            foreach (var item in RoomArt.Order)
            {
                var layer = new FurnitureLayer();
                furnitureLayers.Add(item, layer);
                Children.Add(layer);
            }
        }

        private void PaintLayers(int period, int rug, int level)
        {
            var backdropArt = RoomArt.Layer(null, period, rug, level, deskSlot, aquariumSlot, pendantSlot, Rainy);
            background.Source = Rasterize(backdropArt, new Rect(0, 0, 600, 300));
            foreach (var item in RoomArt.Order)
            {
                var art = RoomArt.Layer(item, period, rug, level, deskSlot, aquariumSlot, pendantSlot, Rainy);
                furnitureLayers[item].Paint(art);
            }
        }

        private static BitmapSource Rasterize(Drawing art, Rect bounds)
        {
            var visual = new DrawingVisual();
            using (var d = visual.RenderOpen())
            {
                d.PushTransform(new TranslateTransform(-bounds.X, -bounds.Y));
                d.DrawDrawing(art);
                d.Pop();
            }
            var bitmap = new RenderTargetBitmap((int)bounds.Width * 2, (int)bounds.Height * 2,
                192, 192, PixelFormats.Pbgra32);
            bitmap.Render(visual);
            bitmap.Freeze();
            return bitmap;
        }

        private void MoveLayers(RoomOffsets offsets)
        {
            foreach (var pair in furnitureLayers)
            {
                var position = offsets[pair.Key];
                var move = pair.Value.Move;
                if (move.X != position.X) move.X = position.X;
                if (move.Y != position.Y) move.Y = position.Y;
            }
        }
    }
}
