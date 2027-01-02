using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using XiaobaDesktop;

internal static class RoomPostcardChecks
{
    internal static void Run(string output)
    {
        if (Application.Current == null) new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
        var pet = Animation.Load()["idle"].Frames[0];
        var start = new DateTime(2025, 11, 8);
        var colors = new HashSet<int>();
        if (output != null) Directory.CreateDirectory(output);
        foreach (int day in new[] { 1, 3, 7, 14, 30, 60, 100, 365 })
        {
            DateTime reached = start.AddDays(day-1 + day/7);
            var card = RoomPostcard.Draw("小巴",day,start,reached,day*2,day/2,pet);
            if (!card.IsFrozen || card.PixelWidth != 1000 || card.PixelHeight != 600)
                throw new InvalidOperationException("Unexpected postcard dimensions or mutable image");
            var pixel = new byte[4];
            card.CopyPixels(new Int32Rect(32,32,1,1),pixel,4,0);
            if (pixel[3]!=255 || !colors.Add(BitConverter.ToInt32(pixel,0)))
                throw new InvalidOperationException("Expected a distinct sky for day " + day);

            if (output == null) continue;
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(card));
            using (var file = File.Create(Path.Combine(output,"room-postcard-"+day+".png")))
                png.Save(file);
        }
        var custom = RoomPostcard.Draw("湖边喜欢收集星星的小朋友",10000,start,start.AddDays(11000),40000,8999,pet);
        if (!custom.IsFrozen) throw new InvalidOperationException("Custom day with full-length nickname");
        Console.WriteLine("PASS eight distinct milestone postcards and custom day");
    }
}
