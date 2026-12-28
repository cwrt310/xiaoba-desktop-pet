using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace XiaobaDesktop
{
    internal sealed class RecentBubble : Window
    {
        internal const double CardWidth = 324;
        private const int Limit = 3;
        private static readonly SolidColorBrush Ink = Paint("#18264A"), Muted = Paint("#657699"),
            Blue = Paint("#3859D9"), Mist = Paint("#F4F7FF"), Line = Paint("#DCE5F8");
        private static readonly FontFamily Face = new FontFamily("Segoe UI, Microsoft YaHei UI");

        // Use the same feedback for a tinted text action, a primary action and the pet's envelope.
        // Bind to the button so callers can change its colors, content or padding after creation.
        private static readonly ControlTemplate ButtonSkin = (ControlTemplate)XamlReader.Parse(@"
            <ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                             xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>
              <Grid x:Name='Surface'>
                <Border Background='{TemplateBinding Background}' CornerRadius='9'
                        BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}'
                        Padding='{TemplateBinding Padding}'>
                  <ContentPresenter HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}'
                                    VerticalAlignment='{TemplateBinding VerticalContentAlignment}'/>
                </Border>
                <Border x:Name='Feedback' CornerRadius='9' IsHitTestVisible='False' BorderThickness='2'/>
              </Grid>
              <ControlTemplate.Triggers>
                <Trigger Property='IsMouseOver' Value='True'>
                  <Setter TargetName='Feedback' Property='Background' Value='#121C398C'/>
                </Trigger>
                <Trigger Property='IsPressed' Value='True'>
                  <Setter TargetName='Feedback' Property='Background' Value='#2C132661'/>
                </Trigger>
                <Trigger Property='IsKeyboardFocused' Value='True'>
                  <Setter TargetName='Feedback' Property='BorderBrush' Value='#7593FF'/>
                </Trigger>
                <Trigger Property='IsEnabled' Value='False'>
                  <Setter TargetName='Surface' Property='Opacity' Value='.5'/>
                  <Setter TargetName='Surface' Property='Cursor' Value='Arrow'/>
                </Trigger>
              </ControlTemplate.Triggers>
            </ControlTemplate>");

        // Leave scrolling, page clicks and thumb dragging to the native controls.
        internal static readonly Style VerticalScrollStyle = (Style)XamlReader.Parse(@"
            <Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                   xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ScrollBar'>
              <Style.Resources>
                <ControlTemplate x:Key='Page' TargetType='RepeatButton'><Border Background='Transparent'/></ControlTemplate>
              </Style.Resources>
              <Setter Property='Width' Value='12'/>
              <Setter Property='Template'>
                <Setter.Value>
                  <ControlTemplate TargetType='ScrollBar'>
                    <Track x:Name='PART_Track' Orientation='Vertical' IsDirectionReversed='True'>
                      <Track.DecreaseRepeatButton>
                        <RepeatButton Command='ScrollBar.PageUpCommand' Template='{StaticResource Page}' Focusable='False'/>
                      </Track.DecreaseRepeatButton>
                      <Track.Thumb>
                        <Thumb>
                          <Thumb.Template>
                            <ControlTemplate TargetType='Thumb'>
                              <Border Background='Transparent'>
                                <Border x:Name='Grip' Width='6' CornerRadius='3' Background='#B9C8E8'/>
                              </Border>
                              <ControlTemplate.Triggers>
                                <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Grip' Property='Background' Value='#819AE0'/></Trigger>
                                <Trigger Property='IsDragging' Value='True'><Setter TargetName='Grip' Property='Background' Value='#3859D9'/></Trigger>
                              </ControlTemplate.Triggers>
                            </ControlTemplate>
                          </Thumb.Template>
                        </Thumb>
                      </Track.Thumb>
                      <Track.IncreaseRepeatButton>
                        <RepeatButton Command='ScrollBar.PageDownCommand' Template='{StaticResource Page}' Focusable='False'/>
                      </Track.IncreaseRepeatButton>
                    </Track>
                  </ControlTemplate>
                </Setter.Value>
              </Setter>
            </Style>");

        private readonly UnreadPanel panel;
        private readonly DispatcherTimer refresh = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        private string displayed;
        private bool reading, closed, pending;
        private int unchanged;
        private DateTime inboxStamp, historyStamp;

        internal RecentBubble(Window owner, Action<string> openMessage, Action<string> markMessageRead, Action allUnread)
        {
            Owner = owner; Title = "小巴 · 未读消息"; Width = CardWidth;
            SizeToContent = SizeToContent.Height; WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize; AllowsTransparency = true; Background = Brushes.Transparent;
            Topmost = true; ShowInTaskbar = false;
            panel = new UnreadPanel(openMessage, id => {
                markMessageRead(id);
                unchanged = 5;
                if (reading) pending = true;
                else UpdateList();
            }, allUnread, Close);
            Content = Card(panel);
            PreviewKeyDown += delegate(object sender, KeyEventArgs e) {
                if (e.Key == Key.Escape) { e.Handled = true; Close(); }
                else if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control)
                { e.Handled = true; openMessage(null); }
            };
            MouseRightButtonUp += delegate { Close(); };
            Loaded += delegate { UpdateList(); refresh.Start(); };
            refresh.Tick += delegate { UpdateList(); };
            Closed += delegate { closed = true; refresh.Stop(); };
        }

        internal static Button ActionButton(string caption, Action action)
        {
            var b = new Button { Content = caption, Template = ButtonSkin, FocusVisualStyle = null,
                FontFamily = Face, FontSize = 13,
                Padding = new Thickness(10,6,10,6), Background = Mist, Foreground = Blue,
                BorderBrush = Line, BorderThickness = new Thickness(1), Cursor = Cursors.Hand };
            b.Click += delegate { action(); };
            return b;
        }

        private static SolidColorBrush Paint(string hex)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            brush.Freeze();
            return brush;
        }

        private static TextBlock Label(string text, double size, Brush color, bool bold = false)
        {
            return new TextBlock { Text = text, FontSize = size, Foreground = color,
                FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
                VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
        }

        private static Button Primary(string caption, Action action)
        {
            var button = ActionButton(caption, action);
            button.Background = Blue;
            button.BorderThickness = new Thickness(0);
            button.Padding = new Thickness(11,7,11,7);
            button.FontWeight = FontWeights.SemiBold;
            button.Foreground = Brushes.White;
            return button;
        }

        private static FrameworkElement Card(FrameworkElement content)
        {
            var shell = new Grid { Width = CardWidth, UseLayoutRounding = true, VerticalAlignment = VerticalAlignment.Top };
            shell.Resources.Add(typeof(ScrollBar), VerticalScrollStyle);
            System.Windows.Documents.TextElement.SetFontFamily(shell, Face);
            TextOptions.SetTextFormattingMode(shell, TextFormattingMode.Display);
            // Shadow only the back plate. Text and scrolling stay on their own crisp layer.
            shell.Children.Add(new Border { Margin = new Thickness(8,6,8,10), Background = Brushes.White,
                CornerRadius = new CornerRadius(18), BorderBrush = Line, BorderThickness = new Thickness(1),
                Effect = new DropShadowEffect { BlurRadius = 8, ShadowDepth = 2, Direction = 270,
                    Opacity = .16, Color = Color.FromRgb(25,46,99) } });
            content.Margin = new Thickness(21,19,21,23);
            shell.Children.Add(content);
            KeyboardNavigation.SetTabNavigation(shell, KeyboardNavigationMode.Cycle);
            KeyboardNavigation.SetDirectionalNavigation(shell, KeyboardNavigationMode.Cycle);
            return shell;
        }

        private static ScrollViewer Scroller(FrameworkElement content, double maxHeight)
        {
            return new ScrollViewer { Content = content, MaxHeight = maxHeight,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto, IsTabStop = false };
        }

        private static FrameworkElement Metadata(Notice notice, string time, bool summary)
        {
            var tone = summary ? Blue : notice.state == "failed" ? Paint("#B63449") :
                notice.state == "waiting" ? Paint("#A25D09") : notice.state == "running" ? Blue : Paint("#107A64");
            var line = new DockPanel();
            var status = Label(summary ? "简报" : notice.Status, 12, tone, true);
            var chip = new Border { Background = new SolidColorBrush(tone.Color) { Opacity = .09 },
                CornerRadius = new CornerRadius(6), Padding = new Thickness(6,2,6,2),
                VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0,0,7,0), Child = status };
            line.Children.Add(chip);
            var source = Label(notice.source, 12, Muted);
            if (time != null)
            {
                var stamp = Label(time, 11, Muted);
                stamp.Margin = new Thickness(5,2,0,0);
                stamp.VerticalAlignment = VerticalAlignment.Top;
                DockPanel.SetDock(stamp, Dock.Right);
                line.Children.Add(stamp);
                // Give long sender names the entire row instead of wrapping between two fixed labels.
                if (notice.source.Length > 10)
                {
                    line.LastChildFill = false;
                    source.Margin = new Thickness(1,3,0,0);
                    var block = new StackPanel();
                    block.Children.Add(line);
                    block.Children.Add(source);
                    return block;
                }
            }
            line.Children.Add(source);
            return line;
        }

        // Update actions are bound locally. An incoming message can never request installation.
        internal static FrameworkElement UpdateCard(string title, string detail, Action install, Action dismiss)
        {
            var panel = new StackPanel();
            panel.Children.Add(Label("小巴  ·  版本更新", 12, Blue, true));
            var heading = Label(title, 16, Ink, true);
            heading.Margin = new Thickness(0,6,0,4);
            panel.Children.Add(heading);
            panel.Children.Add(Label(detail, 13, Muted));
            var row = new DockPanel { Margin = new Thickness(0,13,0,0) };
            var close = ActionButton(install == null ? "知道了" : "稍后", dismiss);
            if (install != null)
            {
                DockPanel.SetDock(close, Dock.Right);
                close.Margin = new Thickness(8,0,0,0);
            }
            row.Children.Add(close);
            if (install != null) row.Children.Add(Primary("更新并重启", install));
            panel.Children.Add(row);
            return Card(panel);
        }

        internal static FrameworkElement NoticeCard(Notice notice, bool summary, Action markOrDismiss,
            Action unread, Action openSource, bool attention = false)
        {
            var text = new StackPanel { Margin = new Thickness(3,1,3,1) };
            if (!summary) text.Cursor = Cursors.Hand;
            text.Children.Add(Metadata(notice, null, summary));
            var title = Label(notice.title, 16, Ink, true);
            if (!summary) title.ToolTip = "点击查看消息";
            title.Margin = new Thickness(0,7,0,0);
            text.Children.Add(title);
            if (!String.IsNullOrWhiteSpace(notice.text))
            {
                var body = Label(notice.text, 13, Paint("#475B80"));
                body.Margin = new Thickness(0,5,0,0);
                body.LineHeight = 21;
                text.Children.Add(body);
            }
            var layout = new StackPanel();
            var reading = Scroller(text, 190);
            reading.ScrollChanged += delegate { reading.IsTabStop = reading.ScrollableHeight > 0; };
            layout.Children.Add(reading);
            var link = notice.SourceLink();
            var actions = new Grid { Margin = new Thickness(0,12,0,0) };
            actions.ColumnDefinitions.Add(new ColumnDefinition());
            var more = link == null ? Primary(attention ? "查看需关注" : "未读消息", unread) : ActionButton("未读消息", unread);
            if (link != null)
            {
                string caption = notice.SourceCaption(link);
                var go = Primary("", openSource);
                go.Content = new TextBlock { Text = caption, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center };
                AutomationProperties.SetName(go, caption);
                go.ToolTip = new TextBlock { Text = caption, MaxWidth = 320, TextWrapping = TextWrapping.Wrap };
                go.Measure(new Size(Double.PositiveInfinity, Double.PositiveInfinity));
                if (go.DesiredSize.Width > 136)
                {
                    // Long hosts need more room. Keep the two routine actions at their normal height.
                    var destination = Scroller(go, 136);
                    destination.Margin = new Thickness(0,12,0,0);
                    reading.MaxHeight = 156;
                    layout.Children.Add(destination);
                }
                else
                {
                    actions.Children.Add(go);
                    actions.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    Grid.SetColumn(more, 1);
                    more.Margin = new Thickness(7,0,0,0);
                }
            }
            actions.Children.Add(more);
            var mark = ActionButton(summary ? "收起" : "已读", markOrDismiss);
            mark.ToolTip = summary ? "收起简报" : "标为已读";
            mark.Margin = new Thickness(7,0,0,0);
            Grid.SetColumn(mark, actions.ColumnDefinitions.Count);
            actions.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            actions.Children.Add(mark);
            layout.Children.Add(actions);
            return Card(layout);
        }

        internal static FrameworkElement Preview(IEnumerable<HistoryEntry> entries)
        {
            var view = new UnreadPanel(delegate { }, delegate { }, delegate { }, delegate { });
            view.Display(entries.Take(Limit + 1).ToList());
            return Card(view);
        }

        private sealed class UnreadPanel : StackPanel
        {
            private readonly StackPanel list = new StackPanel();
            private readonly TextBlock count = Label("", 12, Brushes.White, true);
            private readonly Border badge;
            private readonly Button all, search;
            private readonly Action<string> open, mark;

            internal UnreadPanel(Action<string> open, Action<string> mark, Action allUnread, Action close)
            {
                this.open = open;
                this.mark = mark;
                var header = new DockPanel { Margin = new Thickness(3,0,0,10) };
                var collapse = ActionButton("", close);
                collapse.Content = QuickPanel.Icon("close", Muted, 18);
                AutomationProperties.SetName(collapse, "收起未读消息");
                collapse.ToolTip = "收起 (Esc)";
                collapse.Background = Brushes.Transparent;
                collapse.BorderThickness = new Thickness(0);
                collapse.Padding = new Thickness(6);
                DockPanel.SetDock(collapse, Dock.Right);
                header.Children.Add(collapse);
                var icon = QuickPanel.Icon("mail", Blue, 21);
                icon.Margin = new Thickness(0,0,7,0);
                header.Children.Add(icon);
                header.Children.Add(Label("未读消息", 16, Ink, true));
                count.TextAlignment = TextAlignment.Center;
                badge = new Border { Child = count, Background = Blue,
                    HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center,
                    MinWidth = 21, Padding = new Thickness(6,2,6,2), CornerRadius = new CornerRadius(10),
                    Margin = new Thickness(8,0,0,0) };
                header.Children.Add(badge);
                Children.Add(header);
                Children.Add(Scroller(list, 238));
                var footer = new UniformGrid { Rows = 1, Margin = new Thickness(0,11,0,0) };
                all = Primary("全部未读", allUnread);
                all.Margin = new Thickness(0,0,4,0);
                footer.Children.Add(all);
                search = ActionButton("搜索全部消息", delegate { open(null); });
                search.ToolTip = "搜索全部消息 (Ctrl + F)";
                footer.Children.Add(search);
                Children.Add(footer);
                ShowStatus("正在读取消息…");
            }

            internal void ShowStatus(string message)
            {
                list.Children.Clear();
                badge.Visibility = all.Visibility = Visibility.Collapsed;
                search.Margin = new Thickness(0);
                var label = Label(message, 13, Muted);
                label.TextAlignment = TextAlignment.Center;
                list.Children.Add(new Border { Child = label, Padding = new Thickness(10,18,10,18),
                    CornerRadius = new CornerRadius(11), Background = Mist });
            }

            internal void Display(IList<HistoryEntry> items)
            {
                var focused = list.Children.OfType<FrameworkElement>().FirstOrDefault(c => c.IsKeyboardFocusWithin);
                if (items.Count == 0)
                {
                    ShowStatus("暂无未读消息");
                    if (focused != null) search.Focus();
                    return;
                }
                count.Text = items.Count > Limit ? Limit + "+" : items.Count.ToString();
                badge.Visibility = all.Visibility = Visibility.Visible;
                search.Margin = new Thickness(4,0,0,0);
                list.Children.Clear();
                foreach (var entry in items.Take(Limit)) list.Children.Add(Row(entry));
                if (focused != null)
                {
                    var row = list.Children.OfType<FrameworkElement>().FirstOrDefault(c => Equals(c.Tag, focused.Tag));
                    (row ?? list).MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
                }
            }

            private Border Row(HistoryEntry entry)
            {
                var details = new StackPanel();
                var local = entry.ReceivedUtc.ToLocalTime();
                details.Children.Add(Metadata(entry.Notice, local.ToString(local.Date == DateTime.Today ? "HH:mm" : "MM-dd HH:mm"), false));
                var title = Label(entry.Title, 14, Ink, true);
                title.Margin = new Thickness(1,4,0,0);
                details.Children.Add(title);
                var read = ActionButton("", delegate { open(entry.Id); });
                read.Content = details;
                read.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                read.Background = Brushes.Transparent;
                read.BorderThickness = new Thickness(0);
                read.Padding = new Thickness(10,8,6,9);
                read.ToolTip = new TextBlock { Text = entry.Title, TextWrapping = TextWrapping.Wrap, MaxWidth = 310 };
                AutomationProperties.SetName(read, entry + " · " + entry.Notice.Status + " · " + entry.Received);
                var done = ActionButton("已读", delegate { mark(entry.Id); });
                done.FontSize = 12;
                done.Background = Brushes.White;
                done.VerticalAlignment = VerticalAlignment.Center;
                done.Margin = new Thickness(0,0,9,0);
                done.ToolTip = "标为已读";
                AutomationProperties.SetName(done, "标为已读 · " + entry.Title);
                var row = new Grid();
                row.ColumnDefinitions.Add(new ColumnDefinition());
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                Grid.SetColumn(done, 1);
                row.Children.Add(read);
                row.Children.Add(done);
                return new Border { Child = row, Tag = entry.Id, Background = Mist,
                    CornerRadius = new CornerRadius(12), Margin = new Thickness(0, list.Children.Count > 0 ? 7 : 0,0,0) };
            }
        }

        private async void UpdateList()
        {
            if (reading || closed) return;
            reading = true;
            try
            {
                var stamp = Directory.GetLastWriteTimeUtc(Messages.Inbox);
                var archiveStamp = Directory.GetLastWriteTimeUtc(Messages.History);
                // Releasing a file lock does not change the directory timestamp.
                if (displayed != null && stamp == inboxStamp && archiveStamp == historyStamp && ++unchanged < 5) return;
                unchanged = 0;
                // A fourth result distinguishes "3" from "3+" without reading the full history.
                var items = await Task.Run(() => Messages.Recent(Limit + 1));
                if (closed || pending) return;
                string ids = String.Join("/", items.Select(e => e.Id));
                inboxStamp = stamp;
                historyStamp = archiveStamp;
                if (displayed == ids) return;
                displayed = ids;
                panel.Display(items);
            }
            catch (IOException) { if (displayed == null) panel.ShowStatus("暂时无法读取，正在重试…"); }
            catch (UnauthorizedAccessException) { if (displayed == null) panel.ShowStatus("暂时无法读取，正在重试…"); }
            finally
            {
                reading = false;
                if (pending) { pending = false; UpdateList(); }
            }
        }
    }
}
