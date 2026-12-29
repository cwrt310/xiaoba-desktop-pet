using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using XiaobaDesktop;

internal static class UpdateChecks
{
    private static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    private static void Shot(FrameworkElement control, int width, string output, string name)
    {
        control.UpdateLayout();
        int h = RuntimeChecks.CardHeight(control, width);
        Require(h < 420 && h > 95,"update layout " + name + " " + h);
        RuntimeChecks.Render(control, width, h, output, name);
    }

    internal static void Run(string output)
    {
        var options = PetOptions.Load();
        Require(options.AutoUpdate, "default check");
        options.AutoUpdate = false;
        options.Save();
        Require(!PetOptions.Load().AutoUpdate && PetOptions.Load().Automatic, "separate update preference");

        var release = new UpdateRelease(new Version(9,1,3),new string('1',64),1024);
        var state = new UpdateState();
        Require(!state.Due(true,0) && !state.Due(false,30000) && state.Due(true,30000), "delayed opt-out");
        Require(!state.Begin(true) && state.Begin(false) && !state.Begin(false), "no duplicate calls");
        state.Checked(release,30000,true);
        Require(state.Pending && !state.Due(true,30000 + 86399999L), "offer once, check daily");
        state.Seen();
        Require(!state.Pending && state.Due(true,30000 + 86400000L), "dismissed offer");
        state.Checked(release,90000000,true);
        Require(!state.Pending && state.Begin(true) && !state.Begin(false), "manual install after reminder");
        state.Progress(42);
        Require(state.Status.Contains("42%"), "progress");
        state.Failed("failed",90000001);
        Require(!state.Busy && state.Available != null && state.Begin(false), "download retry");
        state.Failed("offline",90000002);
        Require(!state.Begin(true) && !state.Due(true,90000003) && state.Due(true,97200002), "retry interval");
        state.Checked(release,98000000,false);
        Require(!state.Pending, "disabled during check");

        string chosen = "";
        var menu = new QuickPanel(options,Animation.Load()["idle"].Frames[0],0,key=>chosen=key);
        var view = (Grid)menu.Content;
        Func<string,Button> get = name=>(Button)view.FindName(name);
        Action<Button> click = button=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        menu.RefreshUpdate("已是最新版",null,false);
        Require(get("OverviewUpdate").Visibility == Visibility.Collapsed, "no permanent banner");
        menu.RefreshUpdate("",Program.Version.ToString(3),false);
        Require((get("OverviewUpdate").Visibility == Visibility.Visible) == Program.DisplayVersion.Contains("-preview."), "stable can replace matching preview");
        menu.RefreshUpdate("",release.Version.ToString(),false);
        Shot(view,(int)QuickPanel.PanelWidth,output,"updates-available");
        click(get("OverviewUpdate"));
        Require(chosen == "installUpdate", "home action");
        click(get("Options"));
        var toggle = ((StackPanel)view.FindName("Flags")).Children.OfType<Button>().Single(b=>(string)b.Tag=="autoUpdate");
        click(toggle);
        Require(chosen=="autoUpdate", "change auto checking");
        click(get("CheckUpdate"));
        Require(chosen=="checkUpdate", "manual check");
        click(get("InstallUpdate"));
        Require(chosen=="installUpdate", "settings action");
        menu.RefreshUpdate("正在下载 · 42%",release.Version.ToString(),true);
        Shot(view,(int)QuickPanel.PanelWidth,output,"updates-progress");
        Require(!get("CheckUpdate").IsEnabled && !get("InstallUpdate").IsEnabled, "disable during install");
        menu.Close();

        var card = RecentBubble.UpdateCard("发现新版本 v9.1.3","下载约 16.8 MB，更新后自动重启。消息、记忆和设置会保留。",
            delegate { chosen="install"; },delegate { chosen="later"; });
        Shot(card,(int)RecentBubble.CardWidth, output,"updates-notice");
        var row = (DockPanel)((StackPanel)((Grid)card).Children[1]).Children[3];
        click((Button)row.Children[0]);
        Require(chosen=="later", "defer without installing");
        click((Button)row.Children[1]);
        Require(chosen=="install", "activate from reminder");
    }
}
