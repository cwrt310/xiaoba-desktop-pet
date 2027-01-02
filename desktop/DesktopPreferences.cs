using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace XiaobaDesktop
{
    internal sealed class DesktopPreferences : Window
    {
        internal static bool ReduceMotion;
        private readonly StackPanel list=new StackPanel { Margin=new Thickness(18,14,18,20) };
        private readonly PetOptions options;
        private readonly Action apply;
        private StackPanel section;
        private static string L(string zh,string en) { return PanelTheme.Text(zh,en); }
        private static Brush C(string key) { return PanelTheme.ColorOf(key); }
        private const string RunPath=@"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunName="XiaobaDesktop";
        private static readonly string Exe=typeof(Program).Assembly.Location;

        internal DesktopPreferences(PetOptions value,Action save)
        {
            options=value; apply=save;
            Title=L("小巴 · 接入与桌面偏好","Xiaoba · Connections & desktop");
            Width=536; Height=705; MinWidth=340; MinHeight=320;
            MaxHeight=Math.Max(320,SystemParameters.WorkArea.Height-42);
            MaxWidth=Math.Max(340,SystemParameters.WorkArea.Width-30);
            WindowStartupLocation=WindowStartupLocation.CenterOwner;
            Background=C("CanvasBrush"); Foreground=C("Ink");
            FontFamily=new FontFamily("Microsoft YaHei UI, Segoe UI");
            FontSize=14;
            Content=new ScrollViewer { Content=list, VerticalScrollBarVisibility=ScrollBarVisibility.Auto };
            list.Children.Add(new TextBlock { Text=L("我的桌面","My desktop"), FontSize=22,
                FontWeight=FontWeights.SemiBold, Margin=new Thickness(4,0,0,4),Foreground=C("Ink") });
            Group(L("显示与声音","Appearance & sounds"));
            Toggle(L("小巴保持置顶","Keep Xiaoba on top"),value.Pin,b=>value.Pin=b);
            Toggle(L("悬浮小屋打开时，收起桌面小巴","Hide the desktop pet while the room floats"),value.HideWhenFloating,b=>value.HideWhenFloating=b);
            Toggle(L("减少动态效果和视线跟随","Reduce motion and gaze tracking"),value.Reduced,b=>ReduceMotion=value.Reduced=b);
            Toggle(L("听雨时播放轻柔雨声","Play soft rain while listening to rain"),value.RainAudio,b=>value.RainAudio=b);
            Toggle(L("专注计时期间播放轻柔雨声","Play soft rain during focus sessions"),value.FocusRain,b=>value.FocusRain=b);
            Toggle(L("新消息轻提示音","Play a subtle message sound"),value.Chime,b=>value.Chime=b);
            AddStartup();
            Group(L("静默规则","Quiet rules"));
            Note(value.Aware ? L("仅在环境感知开启时生效。至少保留一项，或在设置中关闭总开关。","Active while sensing is on. Keep one signal or switch sensing off in Settings.") :
                L("感知已关闭。以下偏好不会开启采样。","Sensing is off. Changing these preferences will not start sampling."));
            var system=Toggle(L("遵循系统专注、全屏和锁屏状态","Respect Windows Focus, full screen and lock"),value.WatchSystem,b=>value.WatchSystem=b);
            var idle=Toggle(L("按空闲时间静默，等操作停顿再闲聊","Pause when idle and wait for a break before chatting"),value.WatchIdle,b=>value.WatchIdle=b);
            Action update=delegate { system.IsEnabled=value.WatchIdle; idle.IsEnabled=value.WatchSystem; };
            system.Click+=delegate { update(); }; idle.Click+=delegate { update(); }; update();
            Group(L("开发工具","Developer connections"));
            Note(L("仅收完成信号。先预览命令，再决定是否写入个人配置。Codex 需要在 /hooks 中手动信任。","Only completion alerts are saved. Preview changes before writing user settings. Review and trust Codex commands in /hooks."));
            AddHook(false); AddHook(true);
            Note(L("构建通知在设置中启用，可复制命令接入脚本。QQ 和微信可在设置的「感知与通知」中授权。","Enable build alerts in Settings to copy the script. Manage QQ and WeChat in Settings under Sensing & notifications."));
            var done=ButtonFor(L("完成","Done"),delegate { Close(); });
            done.IsCancel=true; done.HorizontalAlignment=HorizontalAlignment.Right;
            list.Children.Add(done);
            PanelTheme.Apply((FrameworkElement)Content);
        }
        private void Group(string title)
        {
            section=new StackPanel();
            list.Children.Add(new Border { Background=C("SurfaceBrush"), CornerRadius=new CornerRadius(13),
                BorderThickness=new Thickness(1), BorderBrush=C("Line"), Padding=new Thickness(16,13,16,14),
                Margin=new Thickness(0,10,0,0), Child=section });
            section.Children.Add(new TextBlock { Text=title, FontSize=16,FontWeight=FontWeights.SemiBold, Foreground=C("Link") });
        }
        private void Note(string text)
        {
            section.Children.Add(new TextBlock { Text=text, Foreground=C("Muted"),FontSize=12.5,
                LineHeight=20,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,7,0,1) });
        }
        private CheckBox Toggle(string name,bool on,Action<bool> set)
        {
            var box=new CheckBox { Content=new TextBlock { Text=name,TextWrapping=TextWrapping.Wrap },Foreground=C("Ink"),
                IsChecked=on, Margin=new Thickness(0,10,0,1),VerticalContentAlignment=VerticalAlignment.Center };
            box.Click+=delegate { set(box.IsChecked==true); apply(); };
            section.Children.Add(box); return box;
        }
        private Button ButtonFor(string label,Action action)
        {
            var b=new Button { Content=label,Foreground=C("Link"),Background=C("Soft"), BorderThickness=new Thickness(0),
                Padding=new Thickness(13,7,13,7),Margin=new Thickness(0,10,6,0),Cursor=System.Windows.Input.Cursors.Hand };
            b.Click+=delegate { action(); };
            return b;
        }
        private void AddStartup()
        {
            string quoted="\""+Exe+"\"";
            try {
                object current=Registry.GetValue(@"HKEY_CURRENT_USER\"+RunPath,RunName,null);
                if (current!=null && !quoted.Equals(current)) {
                    Note(L("已存在其他启动路径，保留原设置。","Another startup entry exists. It will be left unchanged.")); return;
                }
                var box=new CheckBox { Content=L("登录 Windows 时启动小巴","Start Xiaoba when I sign in"),IsChecked=current!=null,
                    Foreground=C("Ink"), Margin=new Thickness(0,10,0,1) };
                box.Click+=delegate {
                    bool enable=box.IsChecked==true;
                    try {
                        using (var key=Registry.CurrentUser.CreateSubKey(RunPath)) {
                            object existing=key.GetValue(RunName,null,RegistryValueOptions.DoNotExpandEnvironmentNames);
                            if (existing!=null && !quoted.Equals(existing)) throw new IOException();
                            if (enable) key.SetValue(RunName,quoted,RegistryValueKind.String);
                            else if (existing!=null) key.DeleteValue(RunName);
                        }
                    } catch (Exception ex) {
                        if (!SettingsError(ex)) throw;
                        box.IsChecked=!enable;
                        MessageBox.Show(this,L("未能更改启动项。","Could not change startup settings."),Title);
                    }
                };
                section.Children.Add(box);
            } catch (Exception ex) {
                if (!SettingsError(ex)) throw;
                Note(L("当前无法读取登录启动项。","Startup settings are unavailable."));
            }
        }
        private static bool SettingsError(Exception ex)
        {
            return ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException ||
                ex is ArgumentException || ex is InvalidOperationException || ex is FormatException || ex is NotSupportedException;
        }
        private void AddHook(bool claude)
        {
            string app=claude ? "Claude Code" : "Codex";
            var row=new WrapPanel();
            row.Children.Add(ButtonFor(app+"  ·  "+L("预览接入","Preview setup"),delegate { Preview(claude,false); }));
            row.Children.Add(ButtonFor(L("移除 "+app+" 接入","Disconnect "+app),delegate { Preview(claude,true); }));
            section.Children.Add(row);
        }
        private void Preview(bool claude,bool remove)
        {
            try {
                var plan=ConnectionPlan.ForUser(claude,remove,Exe);
                if (plan.Changes.Length==0) {
                    MessageBox.Show(this,L("当前无需改动。","No changes needed."),Title); return;
                }
                string text=plan.PathName+"\n\n"+plan.Changes+"\n\n"+
                    L("仅修改上面列出的命令。已有配置将在同目录备份，可能包含私人设置。确认继续？",
                      "Only the listed commands will change. A backup beside the original may include private settings. Continue?");
                if (MessageBox.Show(this,text,Title,MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes) return;
                plan.Apply();
                MessageBox.Show(this,L("已保存，请重新加载工具。","Saved. Reload your tool.")+
                    (claude||remove ? "" : L(" 请在 Codex /hooks 中审核。"," Review in Codex /hooks.")),Title);
            } catch (Exception ex) {
                if (!SettingsError(ex)) throw;
                MessageBox.Show(this,L("未完成接入。请检查权限、路径、JSON 格式或配置是否已变化。","Check permissions, paths and JSON. The file may have changed."),Title);
            }
        }
    }
}
