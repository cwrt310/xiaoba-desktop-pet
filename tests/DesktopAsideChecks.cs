using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using XiaobaDesktop;

internal static class DesktopAsideChecks
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SendMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam);

    private static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException(label);
    }

    internal static void Run(string output)
    {
        int dismissed = 0, muted = 0;
        var aside = new DesktopAside(delegate { dismissed++; }, delegate { muted++; }) {
            Topmost = false, Opacity = 0
        };
        try
        {
            Check(!aside.IsVisible && !aside.ShowActivated && !aside.Focusable && !aside.ShowInTaskbar,
                "A remark must start hidden and never request activation");
            var area = new Rect(-960,-100,960,740);
            var pet = new Rect(-100,532,100,108);
            aside.Place(pet,area);
            aside.Say("给你留了一杯。");
            aside.UpdateLayout();
            var surface = (Grid)aside.Content;
            var body = surface.Children.OfType<StackPanel>().Single();
            var line = body.Children.OfType<TextBlock>().Single();
            var buttons = body.Children.OfType<DockPanel>().Single().Children.OfType<Button>().ToList();
            var quiet = buttons.Single(b => AutomationProperties.GetName(b).Contains("今天"));
            var close = buttons.Single(b => b != quiet);
            Check(aside.IsVisible && !aside.IsActive && aside.Top + aside.Height <= pet.Top &&
                aside.Width <= 190 && aside.Height <= 90, "Short first remark above the pet");
            // Ask our own invisible test window about a client click. No physical input.
            const int WM_MOUSEACTIVATE = 0x21, WM_LBUTTONDOWN = 0x201, HTCLIENT = 1, MA_NOACTIVATE = 3;
            var handle = new WindowInteropHelper(aside).Handle;
            Check(SendMessage(handle,WM_MOUSEACTIVATE,handle,new IntPtr((WM_LBUTTONDOWN<<16) | HTCLIENT))
                == new IntPtr(MA_NOACTIVATE), "Accept a click without activating or swallowing it");
            Check(quiet.ToolTip.ToString().Contains("消息提醒照常") && buttons.All(b =>
                !b.IsTabStop && !b.Focusable && b.IsHitTestVisible && b.ActualHeight >= 23 &&
                b.ActualWidth >= 23 && !String.IsNullOrEmpty(AutomationProperties.GetName(b))),
                "Accessible, distinct controls with clear notification scope");

            const string longer = "刚才那颗小星星落到我的茶杯里，差一点就喝掉啦。";
            double single = aside.Height;
            aside.Say(longer);
            aside.UpdateLayout();
            Check(line.Text == longer && aside.Height > single && aside.Height < 120,
                "A replacement wraps to two lines in the same window");
            var middle = new Rect(340,20,100,108);
            aside.Place(middle,new Rect(0,0,720,150));
            aside.UpdateLayout();
            Check(aside.Left >= middle.Right-1 || aside.Left + aside.Width <= middle.Left+1,
                "Move beside the pet if neither vertical gap fits");
            foreach (var screen in new[] { area, new Rect(0,0,172,460), new Rect(0,0,128,460) })
            foreach (var x in new[] { screen.Left,screen.Right-100 })
            foreach (var y in new[] { screen.Top,screen.Bottom-108 })
            {
                var actor = new Rect(x,y,100,108);
                aside.Place(actor,screen);
                aside.UpdateLayout();
                var box = new Rect(aside.Left,aside.Top,aside.Width,aside.Height);
                var tolerance = screen;
                tolerance.Inflate(1,1); // Native coordinates are rounded to device pixels.
                Check(tolerance.Contains(box) && !box.IntersectsWith(actor) &&
                    (y == screen.Top ? box.Top >= actor.Bottom : box.Bottom <= actor.Top),
                    "Corner placement " + actor + " -> " + box);
                Check(((FrameworkElement)quiet.Content).ActualWidth <= quiet.ActualWidth &&
                    buttons.All(b => new Rect(surface.RenderSize).Contains(
                    new Rect(b.TranslatePoint(new Point(),surface),b.RenderSize))),
                    "Keep both controls in reach after reflow");
            }

            aside.Place(pet,area);
            aside.Say("我想靠近一点点。");
            aside.UpdateLayout();
            Check(aside.Width < 190 && Math.Abs(aside.Height-single)<2,
                "Replacing a visible remark can shrink it too");
            close.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(dismissed == 1 && muted == 0, "One-off dismiss never mutes");
            aside.Hide();
            aside.Place(pet,area);
            aside.Say("我想靠近一点点。");
            aside.UpdateLayout();
            Check(aside.IsVisible && !aside.IsActive && Math.Abs(aside.Height-single)<2,
                "Reusing a hidden remark stays inactive");
            quiet.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(dismissed == 1 && muted == 1, "Quiet today only calls its own action");
        }
        finally { aside.Close(); }
        int reacted = 0;
        var interactive = new DesktopAside(delegate { dismissed++; }, delegate { muted++; }, delegate { reacted++; }) {
            Topmost = false, Opacity = 0
        };
        try
        {
            var area = new Rect(0,0,960,740);
            var pet = new Rect(860,632,100,108);
            interactive.Place(pet,area);
            interactive.Say("给你留了一杯。");
            interactive.UpdateLayout();
            var surface = (Grid)interactive.Content;
            var buttons = surface.Children.OfType<StackPanel>().Single()
                .Children.OfType<DockPanel>().Single().Children.OfType<Button>().ToList();
            var pat = buttons.Single(b => AutomationProperties.GetName(b).Contains("摸摸"));
            Check(pat.Visibility == Visibility.Visible && !pat.Focusable && !pat.IsTabStop,
                "Positive reply button visible and non-focusable on normal screens");
            var liveHandle=new WindowInteropHelper(interactive).Handle;
            Check(SendMessage(liveHandle,0x21,liveHandle,new IntPtr((0x201<<16) | 1))==new IntPtr(3),
                "The three-button remark also accepts mouse input without activation");
            pat.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(reacted == 1 && dismissed == 1 && muted == 1, "Positive reply invokes only its own callback");
            if (output != null) Preview(interactive,surface,output);
            interactive.Place(new Rect(0,352,100,108),new Rect(0,0,128,460));
            interactive.UpdateLayout();
            Check(pat.Visibility == Visibility.Collapsed, "Positive reply collapses on ultra-narrow viewports");
            foreach (int width in new[]{174,175,244}) {
                interactive.Place(new Rect(0,352,100,108),new Rect(0,0,width,460));
                interactive.UpdateLayout();
                Check((pat.Visibility==Visibility.Visible)==(width>=175) &&
                    buttons.Where(b=>b.IsVisible).All(b=>b.ActualWidth>=23 &&
                        new Rect(surface.RenderSize).Contains(new Rect(b.TranslatePoint(new Point(),surface),b.RenderSize))),
                    "All visible controls stay reachable at width "+width);
            }
        }
        finally { interactive.Close(); }
        Console.WriteLine("PASS unobtrusive remarks, narrow screens, replacement and separate controls");
    }

    private static void Preview(DesktopAside aside, FrameworkElement surface, string output)
    {
        Directory.CreateDirectory(output);
        var scene = new Canvas { Background = PanelTheme.Paint("#242538"), LayoutTransform = new ScaleTransform(1.5,1.5) };
        var pet = new Rect(94,112,100,108);
        aside.Place(pet,new Rect(0,0,288,232));
        aside.UpdateLayout();
        var bubble = new Border { Width = aside.Width, Height = aside.Height, Background = new VisualBrush(surface) };
        Canvas.SetLeft(bubble,aside.Left);
        Canvas.SetTop(bubble,aside.Top);
        scene.Children.Add(bubble);
        var actor = new Image { Width = pet.Width, Height = pet.Height,
            Source = Animation.Load()["idle"].Frames[0], RenderTransform = new MatrixTransform(Animation.Rest) };
        Canvas.SetLeft(actor,pet.Left);
        Canvas.SetTop(actor,pet.Top);
        scene.Children.Add(actor);
        RuntimeChecks.Render(scene,432,348,output,"desktop-aside");
    }
}
