using System;
using System.Collections.Generic;
using System.IO;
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

    internal static partial class PanelTheme
    {
        private static readonly string[] Keys = { "BackHome", "MessagesTab", "RoomTab", "Mind" };
        private static readonly string[] Icons = { "companion", "messages", "room", "options" };
        private static readonly string[] Shortcuts = { "Ctrl+1", "Ctrl+2", "Ctrl+3", "Ctrl+," };
        private static readonly string SettingsFile = Path.Combine(Profile.Home, "panel-style.txt");
        private static string saved;
        private static bool loaded, english, dark;
        private static readonly Dictionary<string, Brush[]> Palette = new Dictionary<string, Brush[]> {
            { "CanvasBrush", Pair("#F4F6F8", "#151D28") },
            { "SurfaceBrush", Pair("#FFFFFF", "#202B39") },
            { "Ink", Pair("#1F3046", "#EFF5FC") },
            { "Muted", Pair("#51637B", "#B4C3D8") },
            { "Line", Pair("#DFE5EC", "#38475A") },
            { "Accent", Pair("#166D66", "#207A72") },
            { "Soft", Pair("#E2F3EE", "#244743") },
            { "Link", Pair("#12665E", "#92E7CF") },
            { "FieldFill", Pair("#F7F9FB", "#182331") },
            { "FieldEdge", Pair("#D3DDE6", "#4A5C6E") },
            { "Outline", Pair("#24887F", "#8DE3D2") },
            { "Danger", Pair("#9F3451", "#FFA9BA") },
            { "DangerFill", Pair("#FFEAF0", "#522E3F") },
            { "Gold", Pair("#8B5118", "#FFD18B") },
            { "GoldFill", Pair("#FFF1DB", "#513D29") },
            { "Violet", Pair("#675197", "#C9BBFF") },
            { "VioletFill", Pair("#F0EDFF", "#383653") },
            { "Mist", Pair("#C4E9DF", "#315751") },
            { "Moon", Pair("#CCFFFFFF", "#2CA4D6C8") }
        };

        private static Brush[] Pair(string day, string night) { return new[] { Paint(day), Paint(night) }; }

        internal static Brush Paint(string hex)
        {
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            b.Freeze();
            return b;
        }

        private static void ReadStyle()
        {
            if (loaded) return;
            loaded = true;
            try { saved = AssistantOptions.ReadSmall(SettingsFile, 12); }
            catch (IOException) { return; }
            catch (UnauthorizedAccessException) { return; }
            if (!ValidStyle(saved)) return;
            dark = saved[2] == '1';
            english = saved[3] == '1';
        }

        private static bool ValidStyle(string s)
        {
            return s == "1|00" || s == "1|01" || s == "1|10" || s == "1|11";
        }

        internal static bool IsDark { get { ReadStyle(); return dark; } }
        internal static bool English { get { ReadStyle(); return english; } }
        internal static string Text(string zh, string en) { return English ? en : zh; }
        internal static string Status(Notice notice)
        {
            return Text(notice.Status,notice.state=="failed" ? "Failed" : notice.state=="running" ? "Running" :
                notice.state=="waiting" ? "Pending" : "Done");
        }

        internal static Brush ColorOf(string key) { return Palette[key][IsDark ? 1 : 0]; }

        internal static void SetStyle(Grid root, bool night, bool en)
        {
            ReadStyle();
            if ((saved != null && !ValidStyle(saved)) || AssistantOptions.ReadSmall(SettingsFile, 12) != saved)
                throw new IOException("Panel settings changed.");
            string value = "1|" + (night ? "1" : "0") + (en ? "1" : "0");
            Messages.WriteSetting(SettingsFile, value);
            saved = value;
            dark = night;
            english = en;
            SetResources(root);
        }

        internal static void SetResources(FrameworkElement root)
        {
            foreach (var p in Palette) root.Resources[p.Key] = ColorOf(p.Key);
            root.Resources["Sky"] = new LinearGradientBrush(
                IsDark ? Color.FromRgb(30, 62, 67) : Color.FromRgb(225, 245, 238),
                IsDark ? Color.FromRgb(41, 52, 81) : Color.FromRgb(223, 236, 253), 15);
            foreach (var label in Captions) root.Resources[label[0]] = Text(label[1], label[2]);
        }

        private static object Read(string resource)
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
                return XamlReader.Load(stream);
        }

        internal static void Apply(FrameworkElement root)
        {
            SetResources(root);
            root.Resources.MergedDictionaries.Add((ResourceDictionary)Read("PanelTheme.xaml"));
            root.Resources[typeof(ScrollBar)] = RecentBubble.VerticalScrollStyle;
        }

        internal static Grid Load()
        {
            var root = (Grid)Read("CompanionWindow.xaml");
            Apply(root);
            ((Border)root.FindName("MessageHost")).Child = (Grid)Read("MessageCenter.xaml");
            Select(root, PanelPage.Home);
            return root;
        }

        internal static void Select(Grid root, PanelPage active)
        {
            ((ScrollViewer)root.FindName("HomeView")).Visibility = active == PanelPage.Home ? Visibility.Visible : Visibility.Collapsed;
            ((Border)root.FindName("MessageHost")).Visibility = active == PanelPage.Messages ? Visibility.Visible : Visibility.Collapsed;
            ((Grid)root.FindName("SettingsDrawer")).Visibility = active == PanelPage.Mind ? Visibility.Visible : Visibility.Collapsed;
            ((ScrollViewer)root.FindName("MindView")).Visibility = active == PanelPage.Mind ? Visibility.Visible : Visibility.Collapsed;
            ((ScrollViewer)root.FindName("LakeView")).Visibility = active == PanelPage.Lake ? Visibility.Visible : Visibility.Collapsed;
            ((ScrollViewer)root.FindName("RoomView")).Visibility = active == PanelPage.Room ? Visibility.Visible : Visibility.Collapsed;
            string[] labels = { Text("陪伴","Focus"), Text("消息","Inbox"), Text("小巴","Xiaoba"), Text("设置","Settings") };
            int tab = active == PanelPage.Home ? 0 : active == PanelPage.Messages ? 1 : active == PanelPage.Mind ? 3 : 2;
            for (int i = 0; i < Keys.Length; i++)
            {
                var button = (Button)root.FindName(Keys[i]);
                bool current = i == tab;
                button.Background = current ? ColorOf("Soft") : Brushes.Transparent;
                button.Foreground = ColorOf(current ? "Link" : "Muted");
                button.FontWeight = current ? FontWeights.SemiBold : FontWeights.Normal;
                string caption = i == 3 ? Text("设置与接入","Settings & connections") : labels[i];
                button.ToolTip = caption + "    " + Shortcuts[i];
                AutomationProperties.SetName(button, caption);
                AutomationProperties.SetAcceleratorKey(button, Shortcuts[i]);
                AutomationProperties.SetItemStatus(button, current ? Text("当前页","Selected") : "");
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                row.Children.Add(QuickPanel.Icon(Icons[i], button.Foreground, 17));
                row.Children.Add(new TextBlock { Text = labels[i], Margin = new Thickness(6, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center });
                button.Content = row;
            }
        }

        internal static void Connect(Window owner, Grid root, Action home, Action messages, Action mind, Action lake, Action room)
        {
            var actions = new[] { home, messages, room, mind };
            for (int i = 0; i < Keys.Length; i++)
            {
                var run = actions[i];
                ((Button)root.FindName(Keys[i])).Click += delegate { run(); };
            }
            ((Button)root.FindName("LakeTab")).Click += delegate { lake(); };
            ((Button)root.FindName("BackToRoom")).Click += delegate { room(); };
            owner.PreviewKeyDown += delegate(object sender, KeyEventArgs e) {
                if (Keyboard.Modifiers != ModifierKeys.Control) return;
                Action run;
                switch (e.Key)
                {
                    case Key.D1: run = home; break;
                    case Key.D2: run = messages; break;
                    case Key.D3: case Key.D5: run = room; break;
                    case Key.D4: run = lake; break;
                    case Key.OemComma: run = mind; break;
                    default: return;
                }
                e.Handled = true;
                if (!e.IsRepeat) run();
            };
        }

    }
}
