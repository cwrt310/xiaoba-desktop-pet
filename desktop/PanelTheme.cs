using System;
using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;

namespace XiaobaDesktop
{
    internal enum PanelPage { Home, Messages, Mind, Lake, Room }

    // One navigation strip and resource dictionary for the entire window.
    internal static class PanelTheme
    {
        private static readonly string[] Keys = { "BackHome", "MessagesTab", "Mind", "LakeTab", "RoomTab" };
        private static readonly string[] Names = { "陪伴面板", "消息中心", "感知与记忆", "一起玩", "小屋" };
        private static readonly string[] Icons = { "companion", "messages", "mind", "lake", "room" };
        private static readonly string[] Inks = { "#3055CE", "#087D77", "#6944C5", "#B55424", "#AE465F" };
        private static readonly string[] Tints = { "#E8F0FF", "#E3F8F5", "#F1EDFF", "#FFF0DF", "#FFEAF0" };

        internal static Brush Paint(string hex)
        {
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            b.Freeze();
            return b;
        }

        private static object Read(string resource)
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
                return XamlReader.Load(stream);
        }

        internal static Grid Load()
        {
            var root = (Grid)Read("CompanionWindow.xaml");
            root.Resources.MergedDictionaries.Add((ResourceDictionary)Read("PanelTheme.xaml"));
            root.Resources[typeof(ScrollBar)] = RecentBubble.VerticalScrollStyle;
            // Keep a separate XAML namescope for the reader and its bindings.
            ((Border)root.FindName("MessageHost")).Child = (Grid)Read("MessageCenter.xaml");
            var host = (Border)root.FindName("Navigation");
            host.Height = 56;
            host.Background = Brushes.White;
            host.BorderThickness = new Thickness(0, 0, 0, 1);
            host.BorderBrush = Paint("#DFE6F5");
            var strip = new Grid { Margin = new Thickness(7, 8, 7, 8), MaxWidth = 688 };
            host.Child = strip;
            for (int i = 0; i < Keys.Length; i++)
            {
                var button = new Button { Name = Keys[i], Padding = new Thickness(0), Margin = new Thickness(2, 0, 2, 0),
                    ToolTip = Names[i] + "    Ctrl + " + (i + 1) };
                AutomationProperties.SetName(button, Names[i]);
                AutomationProperties.SetAcceleratorKey(button, "Ctrl+" + (i + 1));
                root.RegisterName(Keys[i], button);
                double weight = i<3 ? 1.25 : i==3 ? .95 : .75;
                strip.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(weight,GridUnitType.Star) });
                Grid.SetColumn(button,i);
                strip.Children.Add(button);
            }
            Select(root, PanelPage.Home);
            return root;
        }

        internal static void Select(Grid root, PanelPage active)
        {
            ((ScrollViewer)root.FindName("HomeView")).Visibility = active == PanelPage.Home ? Visibility.Visible : Visibility.Collapsed;
            ((Border)root.FindName("MessageHost")).Visibility = active == PanelPage.Messages ? Visibility.Visible : Visibility.Collapsed;
            ((ScrollViewer)root.FindName("MindView")).Visibility = active == PanelPage.Mind ? Visibility.Visible : Visibility.Collapsed;
            ((ScrollViewer)root.FindName("LakeView")).Visibility = active == PanelPage.Lake ? Visibility.Visible : Visibility.Collapsed;
            ((ScrollViewer)root.FindName("RoomView")).Visibility = active == PanelPage.Room ? Visibility.Visible : Visibility.Collapsed;
            for (int i = 0; i < Keys.Length; i++)
            {
                var button = (Button)root.FindName(Keys[i]);
                bool current = i == (int)active;
                button.Background = current ? Paint(Tints[i]) : Brushes.Transparent;
                button.Foreground = Paint(current ? Inks[i] : "#475A7D");
                button.FontWeight = current ? FontWeights.SemiBold : FontWeights.Normal;
                AutomationProperties.SetItemStatus(button, current ? "当前页" : "");
                if (button.Content != null) continue;
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                row.Children.Add(QuickPanel.Icon(Icons[i], Paint(Inks[i]), 18));
                row.Children.Add(new TextBlock { Text = Names[i], Margin = new Thickness(6, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center });
                button.Content = row;
            }
        }

        internal static void Connect(Window owner, Grid root, Action home, Action messages, Action mind, Action lake, Action room)
        {
            var actions = new[] { home, messages, mind, lake, room };
            for (int i = 0; i < Keys.Length; i++)
            {
                var run = actions[i];
                ((Button)root.FindName(Keys[i])).Click += delegate { run(); };
            }
            owner.PreviewKeyDown += delegate(object sender, KeyEventArgs e) {
                if (Keyboard.Modifiers != ModifierKeys.Control) return;
                int index = (int)e.Key - (int)Key.D1;
                if (index < 0 || index >= actions.Length) return;
                e.Handled = true;
                if (!e.IsRepeat) actions[index]();
            };
        }
    }
}
