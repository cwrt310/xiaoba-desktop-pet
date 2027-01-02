using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace XiaobaDesktop
{
    // A passing remark has no inbox, unread state or timer of its own.
    internal sealed class DesktopAside : Window
    {
        private static readonly Geometry Tail = Geometry.Parse("M-12,-2 V0 C-6,0 -5,8 0,8 S6,0 12,0 V-2 Z");
        private readonly Path paper = new Path {
            Fill = PanelTheme.Paint("#FFFDF8"), Stroke = PanelTheme.Paint("#E8D8CE"),
            Effect = new DropShadowEffect { BlurRadius = 7, ShadowDepth = 2,
                Direction = 270, Opacity = .19, Color = Color.FromRgb(58, 39, 64) }
        };
        private readonly StackPanel body = new StackPanel { Margin = new Thickness(15,15,15,20) };
        private readonly TextBlock line = new TextBlock {
            FontFamily = new FontFamily("Segoe UI, Microsoft YaHei UI"),
            FontSize = 15, LineHeight = 22, TextWrapping = TextWrapping.Wrap,
            Foreground = PanelTheme.Paint("#302943"), Margin = new Thickness(5,0,5,3)
        };
        private readonly Viewbox moon;
        private readonly Button pat;
        private Rect anchor, bounds = Rect.Empty;

        internal DesktopAside(Action dismiss, Action mute, Action react = null)
        {
            Title = "小巴 · 闲聊";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = ShowActivated = Focusable = false;
            SourceInitialized += delegate {
                ((HwndSource)PresentationSource.FromVisual(this)).AddHook(KeepFocus);
            };

            var surface = new Grid { UseLayoutRounding = true };
            TextOptions.SetTextFormattingMode(surface, TextFormattingMode.Display);
            var backdrop = new Canvas { IsHitTestVisible = false };
            backdrop.Children.Add(paper);
            surface.Children.Add(backdrop);
            surface.Children.Add(body);
            Content = surface;

            body.Children.Add(line);
            var actions = new DockPanel { LastChildFill = false };
            var close = ControlButton("收起这次闲聊", dismiss);
            close.Content = QuickPanel.Icon("close", close.Foreground, 17);
            close.Width = 24;
            DockPanel.SetDock(close, Dock.Right);
            actions.Children.Add(close);
            if (react != null)
            {
                pat = ControlButton("摸摸小巴，回应这句话", react);
                pat.Content = QuickPanel.Icon("pat", pat.Foreground, 15);
                pat.Width = 24;
                pat.Margin = new Thickness(0,0,2,0);
                DockPanel.SetDock(pat, Dock.Right);
                actions.Children.Add(pat);
            }

            var quiet = ControlButton("今天暂停小巴的主动闲聊，消息提醒照常送达", mute);
            quiet.Padding = new Thickness(4,0,2,0);
            quiet.Margin = new Thickness(0,0,6,0);
            var label = new StackPanel { Orientation = Orientation.Horizontal };
            moon = QuickPanel.Icon("nap", quiet.Foreground, 15);
            moon.Margin = new Thickness(0,0,4,0);
            label.Children.Add(moon);
            label.Children.Add(new TextBlock { Text = "今天不闲聊",
                FontSize = 12, VerticalAlignment = VerticalAlignment.Center });
            quiet.Content = label;
            actions.Children.Add(quiet);
            body.Children.Add(actions);
        }

        private static Button ControlButton(string hint, Action click)
        {
            var b = RecentBubble.ActionButton("", click);
            b.Focusable = b.IsTabStop = false;
            b.Height = 24;
            b.Background = Brushes.Transparent;
            b.BorderThickness = b.Padding = new Thickness(0);
            b.Foreground = PanelTheme.Paint("#806171");
            b.ToolTip = hint;
            AutomationProperties.SetName(b, hint);
            return b;
        }

        // ShowActivated only covers Show(). Also let a click reach the button
        // while leaving the foreground app's keyboard focus where it was.
        internal static IntPtr KeepFocus(IntPtr hwnd, int msg, IntPtr w, IntPtr l, ref bool handled)
        {
            const int WM_MOUSEACTIVATE = 0x21, MA_NOACTIVATE = 3;
            if (msg != WM_MOUSEACTIVATE) return IntPtr.Zero;
            handled = true;
            return new IntPtr(MA_NOACTIVATE);
        }

        internal void Say(string text)
        {
            if (String.IsNullOrWhiteSpace(text)) return;
            line.Text = text;
            Place(anchor, bounds.IsEmpty ? SystemParameters.WorkArea : bounds);
            if (!IsVisible) Show();
        }

        internal void Place(Rect pet, Rect area)
        {
            anchor = pet;
            bounds = area;
            if (line.Text.Length == 0) return;

            // Reserve the shadow and tail before showing, including on the first frame.
            double max = Math.Min(244,area.Width);
            moon.Visibility = max < 150 ? Visibility.Collapsed : Visibility.Visible;
            if (pat != null) pat.Visibility = max < 175 ? Visibility.Collapsed : Visibility.Visible;
            line.MaxWidth = double.PositiveInfinity;
            line.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
            // Balance the two lines without shrinking the row of actions.
            if (line.DesiredSize.Width+30 > max) line.MaxWidth = line.DesiredSize.Width*.6;
            body.InvalidateMeasure();
            body.Measure(new Size(max, double.PositiveInfinity));
            // Setting Width can synchronously measure the content at its old height.
            Size desired = body.DesiredSize;
            Width = Math.Min(area.Width, Math.Ceiling(desired.Width)+1);
            Height = Math.Min(area.Height, Math.Ceiling(desired.Height)+1);
            var origin = PetLayout.Bubble(area,pet,Width,Height);
            Left = origin.X;
            Top = origin.Y;

            bool above = Top + Height <= pet.Top, below = Top >= pet.Bottom;
            double offset = below ? 8 : above ? 0 : 4;
            body.Margin = new Thickness(15, 15+offset, 15, 20-offset);
            var card = new Rect(7.5, 7.5+offset, Math.Max(0,Width-15), Math.Max(0,Height-23));
            var outline = new RectangleGeometry(card,16,16);
            if (!above && !below)
            {
                paper.Data = outline;
                return;
            }
            // Aim the curved tip at her even when the screen edge shifts the card.
            double x = Math.Max(35, Math.Min(Width-35, pet.Left + pet.Width/2 - Left));
            var tip = Tail.Clone();
            tip.Transform = new MatrixTransform(1,0,0,above ? 1 : -1,x,above ? card.Bottom : card.Top);
            paper.Data = new CombinedGeometry(GeometryCombineMode.Union,outline,tip);
        }
    }
}
