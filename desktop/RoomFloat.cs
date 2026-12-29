using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using Forms = System.Windows.Forms;

namespace XiaobaDesktop
{
    // Compact mode reuses the current window, timer, render loop and data.
    internal sealed partial class CompanionWindow
    {
        private static readonly int[] RoomWidths = { 288, 364, 456 };
        private int roomSize = 1;
        private bool floating, restoreMaximized;
        private Rect panelBounds;
        private Brush panelBackground;
        private Point? floatPosition;
        private string timerError;

        private void InitRoomFloat()
        {
            SetFloatIcon("FloatSize","M2,7 H8 V13 H2 Z M6,4 H12 V10 M10,1 H15 V6");
            SetFloatIcon("FloatExpand","M1,6 V1 H6 M10,1 H15 V6 M15,10 V15 H10 M6,15 H1 V10");
            SetFloatIcon("FloatClose","M3,3 L13,13 M13,3 L3,13");
            ClickOn("RoomFloat",FloatRoom);
            ClickOn("FloatExpand",ExpandRoom);
            ClickOn("FloatClose",Close);
            ClickOn("FloatSize",delegate {
                roomSize=(roomSize+1)%RoomWidths.Length;
                SizeRoom(new Point(Left,Top));
            });
            ClickOn("FloatClock",delegate {
                var c=model.Clock;
                if (model.Finishing || c.Unavailable) return;
                timerError=PlayTimerControl(!c.Active ? "专注"+preferences.Focus+"分钟" : c.Paused ? "继续" : "暂停");
                Refresh(DateTime.UtcNow);
            });
            Part<Border>("FloatGrip").MouseLeftButtonDown+=delegate(object sender, MouseButtonEventArgs e) {
                e.Handled=true;
                if (e.ClickCount>1) { ExpandRoom(); return; }
                if (e.LeftButton!=MouseButtonState.Pressed || !IsVisible) return;
                DragMove();
                if (floating) SizeRoom(new Point(Left,Top));
            };
        }

        private void SetFloatIcon(string name, string data)
        {
            Part<Button>(name).Content=new Path { Width=16, Height=16, Stroke=PanelTheme.Paint("#E2EBFB"),
                StrokeThickness=1.5, StrokeStartLineCap=PenLineCap.Round, StrokeEndLineCap=PenLineCap.Round,
                StrokeLineJoin=PenLineJoin.Round, Data=Geometry.Parse(data) };
        }

        private Rect PanelWorkArea()
        {
            var src=PresentationSource.FromVisual(this);
            if (src==null || src.CompositionTarget==null) return SystemParameters.WorkArea;
            var screen=Forms.Screen.FromHandle(new WindowInteropHelper(this).Handle).WorkingArea;
            var toDip=src.CompositionTarget.TransformFromDevice;
            return new Rect(toDip.Transform(new Point(screen.Left,screen.Top)),toDip.Transform(new Point(screen.Right,screen.Bottom)));
        }

        private void SizeRoom(Point at)
        {
            var area=PanelWorkArea();
            Width=Math.Min(area.Width,RoomWidths[roomSize]);
            Height=42+(Width-12)*.5;
            var pos=PetLayout.Fit(area,Width,Height,at.X,at.Y);
            Left=pos.X; Top=pos.Y;
        }

        private void FloatRoom()
        {
            if (floating || editingRoom || readingDiary || current!=PanelPage.Room) return;
            restoreMaximized=WindowState==WindowState.Maximized;
            if (WindowState!=WindowState.Normal) WindowState=WindowState.Normal;
            var work=PanelWorkArea();
            panelBounds=new Rect(Double.IsNaN(Left) ? work.Left : Left,Double.IsNaN(Top) ? work.Top : Top,Width,Height);
            panelBackground=view.Background;
            floating=true;
            timerError=null;
            ShowPart("Navigation",false);
            ShowPart("RoomHeader",false);
            ShowPart("RoomFloatBar",true);
            view.Background=PanelTheme.Paint("#212C46");
            Part<StackPanel>("RoomShell").Margin=new Thickness(6,0,6,6);
            Part<ScrollViewer>("RoomView").VerticalScrollBarVisibility=ScrollBarVisibility.Disabled;
            MinWidth=MinHeight=0;
            ResizeMode=ResizeMode.NoResize;
            WindowStyle=WindowStyle.None;
            SizeRoom(floatPosition ?? new Point(work.Right-RoomWidths[roomSize]-20,work.Top+28));
            Topmost=true;
            ChangeRoomPage();
            UpdateRoom(DateTime.UtcNow);
            Part<Button>("FloatExpand").Focus();
        }

        private void ExpandRoom()
        {
            if (!floating) return;
            floatPosition=new Point(Left,Top);
            floating=false;
            Topmost=false;
            if (WindowState==WindowState.Minimized) WindowState=WindowState.Normal;
            WindowStyle=WindowStyle.SingleBorderWindow;
            ResizeMode=ResizeMode.CanResize;
            MinWidth=490; MinHeight=356;
            Width=panelBounds.Width; Height=panelBounds.Height;
            Left=panelBounds.Left; Top=panelBounds.Top;
            var pos=PetLayout.Fit(PanelWorkArea(),Width,Height,Left,Top);
            Left=pos.X; Top=pos.Y;
            if (restoreMaximized) WindowState=WindowState.Maximized;
            view.Background=panelBackground;
            Part<StackPanel>("RoomShell").Margin=new Thickness(14,11,14,14);
            Part<ScrollViewer>("RoomView").VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
            ShowPart("RoomFloatBar",false);
            ShowPart("Navigation",true);
            ShowPart("RoomHeader",true);
            ChangeRoomPage();
            UpdateRoom(DateTime.UtcNow);
            Part<Button>("RoomFloat").Focus();
        }

        private void FloatStatus(DateTime utc)
        {
            var clock=model.Clock;
            var timer=Part<Button>("FloatClock");
            timer.IsEnabled=!model.Finishing && !clock.Unavailable;
            string title=!clock.Active ? "▶ 专注" : clock.Paused ? "▶ 继续" : clock.IsBreak ? "Ⅱ 休息" : "Ⅱ 专注";
            timer.Content=clock.Unavailable ? "计时不可用" : title+"  "+Time(clock.Active ? clock.RemainingSeconds(utc) : preferences.Focus*60);
            timer.ToolTip=!clock.Active ? "开始一轮专注" : clock.Paused ? "继续计时" : "暂停计时";
            System.Windows.Automation.AutomationProperties.SetName(timer,(string)timer.ToolTip);
            var grip=Part<Border>("FloatGrip");
            var warning=timerError ?? (room.Saved ? roomFailure : "小屋记录未保存，请展开面板查看");
            var caption=Part<TextBlock>("FloatName");
            caption.Text=warning==null ? PetName+"的小屋" : "未能保存";
            Part<Ellipse>("FloatLight").Fill=warning==null ? PanelTheme.Paint("#87E4CB") : PanelTheme.Paint("#FFAD86");
            grip.ToolTip=warning ?? "拖动小屋，双击展开";
        }

        private bool BackFromRoom()
        {
            if (floating) ExpandRoom();
            else if (readingDiary) ShowDiary();
            else if (editingRoom)
            {
                if (!HasRoomDraft || MessageBox.Show(this,"放弃这次昵称和地毯修改吗？","返回小屋",
                    MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes)
                    EndEdit();
            }
            else return false;
            return true;
        }
    }
}
