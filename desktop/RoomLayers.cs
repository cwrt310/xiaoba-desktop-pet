using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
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
            internal Image Front;
            private readonly byte[] probe=new byte[4];

            internal bool Covers(Point at)
            {
                if (bitmap==null || Front==null || Front.Visibility!=Visibility.Visible || Front.Opacity<.5)
                    return false;
                Point local=new Point(at.X-Move.X-bounds.Left,at.Y-Move.Y-bounds.Top);
                if (!Front.Clip.Bounds.Contains(local)) return false;
                int x=(int)(2*local.X), y=(int)(2*local.Y);
                if (x<0 || y<0 || x>=bitmap.PixelWidth || y>=bitmap.PixelHeight) return false;
                // Avoid catching a pat in the gap under the desk, between
                // leaves, or inside a translucent floor shadow.
                bitmap.CopyPixels(new Int32Rect(x,y,1,1),probe,4,0);
                return probe[3]>=192;
            }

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
                if (Front != null)
                {
                    Front.Source=bitmap;
                    Front.Width=bounds.Width;
                    Front.Height=bounds.Height;
                    SetLeft(Front,bounds.X);
                    SetTop(Front,bounds.Y);
                }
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

        // Reuse the same raster and translation on both sides of the actor.
        // Only the near edge can occlude her. Keep the monitor, lamp, pillow
        // and other tall details behind the face, including on moved furniture.
        private static readonly Furnishing[] FrontOrder={ Furnishing.Desk, Furnishing.Bed, Furnishing.Plant };

        private Furnishing? FrontAt(Point at)
        {
            for (int i=FrontOrder.Length-1;i>=0;--i)
                if (furnitureLayers[FrontOrder[i]].Covers(at)) return FrontOrder[i];
            return null;
        }

        private void InitForeground()
        {
            foreach (var item in FrontOrder)
            {
                var layer=furnitureLayers[item];
                layer.Front=new Image { IsHitTestVisible=false, Visibility=Visibility.Collapsed,
                    RenderTransform=layer.Move, Stretch=Stretch.Fill };
                Children.Add(layer.Front);
            }
        }

        private void SortLayers()
        {
            foreach (var item in FrontOrder)
            {
                var front=furnitureLayers[item].Front;
                Rect box=RoomBounds.Box(arrangement,item);
                double depth=box.Bottom-FootY;
                bool visible=depth>0 && !Playing && !EditingLayout && !DraggingFurniture &&
                    bed.Visibility!=Visibility.Visible && Position>box.Left-58 && Position<box.Right+58;
                if (visible) front.Opacity=Math.Min(1,depth/8);
                front.Visibility=visible ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private void ClipFront(Furnishing item,Rect region)
        {
            var front=furnitureLayers[item].Front;
            region.Offset(-GetLeft(front),-GetTop(front));
            front.Clip=new RectangleGeometry(region);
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
            ClipFront(Furnishing.Desk,Rect.Transform(new Rect(-5,179,195,86),RoomFurniture.Table(deskSlot)));
            ClipFront(Furnishing.Bed,new Rect(409,178,191,67));
            ClipFront(Furnishing.Plant,new Rect(357,186,82,69));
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
            SortLayers();
        }
    }
}
