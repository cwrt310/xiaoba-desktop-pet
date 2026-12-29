using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using XiaobaDesktop;

internal static class RoomFurnitureChecks
{
    private static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException("Room furniture: " + label);
    }

    private static BitmapSource Frame(RoomScene scene, string output = null, string name = null)
    {
        scene.Measure(new Size(600, 300));
        scene.Arrange(new Rect(0, 0, 600, 300));
        scene.UpdateLayout();
        var image = new RenderTargetBitmap(600, 300, 96, 96, PixelFormats.Pbgra32);
        image.Render(scene);
        if (output != null)
        {
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            using (var file = File.Create(Path.Combine(output, "room-furniture-" + name + ".png")))
                encoder.Save(file);
        }
        return image;
    }

    private static byte[] Area(BitmapSource image, int x, int y, int width, int height)
    {
        var pixels = new byte[width * height * 4];
        image.CopyPixels(new Int32Rect(x, y, width, height), pixels, width * 4, 0);
        return pixels;
    }

    internal static void Run(string output)
    {
        var room = new RoomScene(Animation.Load(), delegate { });
        room.SetVisitDays(14);
        room.SetFish(new[] { 0, 2, 3, 5 });
        room.Configure(12, 0, 3, false, false);
        var original = Frame(room, output, "classic");
        for (int desk = 0; desk < 3; desk++)
        for (int shelf = 0; shelf < 3; shelf++)
        for (int lamp = 0; lamp < 3; lamp++)
        {
            room.SetFurniture(desk, shelf, lamp, false);
            Check(room.Hit(new Point(126, 47)) == "play" && room.Hit(new Point(223, 146)) == "tea" &&
                room.Hit(new Point(464, 200)) == "nap" && room.Hit(new Point(312, 286)) == "come", "shared targets");
            Check((room.Hit(new Point(498, 99)) == "garden") == (shelf == 0) &&
                  (room.Hit(new Point(498, 30)) == "garden") == (shelf == 1) &&
                  (room.Hit(new Point(50, 43)) == "garden") == (shelf == 2), "tank follows its shelf");
            Check(room.Hit(new Point(96, 150)) == "study" &&
                  room.HitDesk(new Point(15, 150)) == (desk != 2) &&
                  room.HitDesk(new Point(178, 150)) == (desk != 1), "desks have independent bounds");
        }
        room.SetFurniture(0, 0, 0, false);
        room.Configure(12, 0, 3, false, false);
        Check(Area(original, 0, 0, 600, 300).SequenceEqual(Area(Frame(room), 0, 0, 600, 300)), "restore classic");
        room.SetFurniture(0, 0, 1, false);
        room.Configure(12, 0, 3, false, false);
        var reading = Frame(room);
        Check(room.Hit(new Point(129,99))=="light" && room.PieceAt(new Point(129,99))==Furnishing.Lamp,
            "consistent reading lamp click and drag above the desk");
        Check(!Area(original, 109, 75, 40, 30).SequenceEqual(Area(reading, 109, 75, 40, 30)) &&
            !Area(original, 563, 55, 36, 32).SequenceEqual(Area(reading, 563, 55, 36, 32)), "move reading light");
        room.SetFurniture(0, 0, 2, false);
        room.Configure(12, 0, 3, false, false);
        var lanterns = Frame(room);
        Check(!Area(original, 164, 51, 28, 28).SequenceEqual(Area(lanterns, 164, 51, 28, 28)) &&
            !Area(original, 392, 51, 28, 28).SequenceEqual(Area(lanterns, 392, 51, 28, 28)), "two window lamps");
        room.SetFurniture(0, 0, 0, true);
        room.Configure(12, 0, 3, false, false);
        var rain = Frame(room, output, "rain");
        Check(room.Rainy && room.Hit(new Point(284, 64)) == "rain", "window interaction");
        Check(Area(original, 0, 0, 185, 300).SequenceEqual(Area(rain, 0, 0, 185, 300)) &&
              Area(original, 410, 0, 190, 300).SequenceEqual(Area(rain, 410, 0, 190, 300)) &&
              !Area(original, 250, 58, 80, 55).SequenceEqual(Area(rain, 250, 58, 80, 55)), "rain behind window");
        room.Advance(.6);
        Check(!Area(rain, 250, 58, 80, 48).SequenceEqual(Area(Frame(room), 250, 58, 80, 48)), "drops move");
        for (int slot = 1; slot < 3; slot++)
        {
            room.SetFurniture(slot, slot, slot, slot == 2);
            room.Configure(21, slot, 3, false, false);
            var before = Frame(room, output, "night-" + slot);
            room.Advance(.85);
            Rect glass = RoomFurniture.Aquarium(slot);
            int x = (int)glass.X, y = (int)glass.Y;
            var viewport = room.Children.OfType<System.Windows.Controls.Viewbox>().Single(v => v.Child is FishGarden);
            var visible = viewport.TransformToAncestor(room).TransformBounds(new Rect(viewport.RenderSize));
            Check(Math.Abs(visible.Left - glass.Left) < .01 && Math.Abs(visible.Right - glass.Right) < .01 &&
                Math.Abs(visible.Bottom - glass.Bottom) < .01, "aquarium rests on shelf");
            Check(!Area(before, x, y, 90, 44).SequenceEqual(Area(Frame(room), x, y, 90, 44)), "live fish moved");
            room.Configure(12, slot, 0, false, false);
            Frame(room, output, "day-" + slot);
        }
        room.SetFurniture(2, 1, 0, false);
        room.Configure(18, 1, 3, false, false);
        Frame(room, output, "dusk");
        Check(!room.Rainy && room.Hit(new Point(284, 64)) == "waving", "clear window");
        room.Act("study");
        room.Advance(.45);
        room.SetFurniture(1, 0, 0, false);
        room.Advance(3);
        Check(!room.Walking && room.Position == 84 && room.Activity == "study", "redirect a walk");
        room.SetFurniture(2, 0, 0, false);
        room.Advance(2);
        Check(!room.Walking && room.Position == 167 && room.Activity == "study", "move after putting book away");
        room.Advance(20);
        room.Act("write");
        room.Advance(.62);
        room.SetFurniture(0, 0, 0, false);
        room.Advance(1.8);
        Check(!room.Walking && room.Position == 146 && room.Activity == "write", "write at the new desk");
    }
}
