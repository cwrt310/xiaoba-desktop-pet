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
    // Loose XAML is embedded in our single exe. Load the same dictionary for both
    // windows and the off-screen test renderer, without file paths or pack URIs.
    internal static class PanelTheme
    {
        private static readonly string[] Keys = { "BackHome", "MessagesTab", "Mind" };
        private static readonly string[] Names = { "陪伴面板", "消息中心", "感知与记忆" };
        private static readonly string[] Icons = { "companion", "messages", "mind" };
        private static readonly string[] Inks = { "#3055CE", "#087D77", "#6944C5" };
        private static readonly string[] Tints = { "#E8F0FF", "#E3F8F5", "#F1EDFF" };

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

        internal static Grid Load(string resource)
        {
            var root = (Grid)Read(resource);
            root.Resources.MergedDictionaries.Add((ResourceDictionary)Read("PanelTheme.xaml"));
            root.Resources[typeof(ScrollBar)] = RecentBubble.VerticalScrollStyle;
            var host = (Border)root.FindName("Navigation");
            host.Height = 56;
            host.Background = Brushes.White;
            host.BorderThickness = new Thickness(0, 0, 0, 1);
            host.BorderBrush = Paint("#DFE6F5");
            var strip = new UniformGrid { Rows = 1, Margin = new Thickness(9, 8, 9, 8), MaxWidth = 466 };
            host.Child = strip;
            for (int i = 0; i < Keys.Length; i++)
            {
                var button = new Button { Name = Keys[i], Padding = new Thickness(0), Margin = new Thickness(2, 0, 2, 0),
                    ToolTip = Names[i] + "    Ctrl + " + (i + 1) };
                AutomationProperties.SetName(button, Names[i]);
                AutomationProperties.SetAcceleratorKey(button, "Ctrl+" + (i + 1));
                root.RegisterName(Keys[i], button);
                strip.Children.Add(button);
            }
            Select(root, resource == "MessageCenter.xaml" ? 1 : 0);
            return root;
        }

        internal static void Select(Grid root, int active)
        {
            for (int i = 0; i < Keys.Length; i++)
            {
                var button = (Button)root.FindName(Keys[i]);
                bool current = i == active;
                button.Background = current ? Paint(Tints[i]) : Brushes.Transparent;
                button.Foreground = Paint(current ? Inks[i] : "#475A7D");
                button.FontWeight = current ? FontWeights.SemiBold : FontWeights.Normal;
                AutomationProperties.SetItemStatus(button, current ? "当前页" : "");
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                row.Children.Add(QuickPanel.Icon(Icons[i], Paint(Inks[i]), 18));
                row.Children.Add(new TextBlock { Text = Names[i], Margin = new Thickness(6, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center });
                button.Content = row;
            }
        }

        internal static void Connect(Window owner, Grid root, Action home, Action messages, Action mind)
        {
            var actions = new[] { home, messages, mind };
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
