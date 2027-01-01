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
        private RoomPlacement roomPlacement;
        private bool floating, restoreMaximized, draggingRoom;
        internal bool FloatingRoom { get { return floating && IsVisible && WindowState!=WindowState.Minimized; } }
        internal bool AudibleRain { get { return InRoom && interior!=null && (roomStyle.Saved.Rain || interior.ListeningToRain); } }
        private Rect panelBounds;
        private Brush panelBackground;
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
                if (!floating) return;
                roomPlacement.NextSize();
                SizeRoom();
                if (interior.Playing && timerMenu==TimerMenu.None) FocusRoom();
            });
            SourceInitialized+=delegate {
                Microsoft.Win32.SystemEvents.DisplaySettingsChanged+=RoomDisplayChanged;
                SystemParameters.StaticPropertyChanged+=RoomWorkAreaChanged;
            };
            Closed+=delegate {
                Microsoft.Win32.SystemEvents.DisplaySettingsChanged-=RoomDisplayChanged;
                SystemParameters.StaticPropertyChanged-=RoomWorkAreaChanged;
            };
            DpiChanged+=RoomDisplayChanged;
            StateChanged+=RoomDisplayChanged;
            Part<Border>("FloatGrip").MouseLeftButtonDown+=delegate(object sender, MouseButtonEventArgs e) {
                e.Handled=true;
                if (e.ClickCount>1) { ExpandRoom(); return; }
                if (e.LeftButton!=MouseButtonState.Pressed || !IsVisible || !floating) return;
                var start=new Point(Left,Top);
                draggingRoom=true;
                try { DragMove(); }
                finally { draggingRoom=false; }
                if (closed || !floating || WindowState!=WindowState.Normal) return;
                var at=new Point(Left,Top);
                if (at!=start)
                {
                    var screen=Forms.Screen.FromHandle(new WindowInteropHelper(this).Handle);
                    roomPlacement.Move(screen.DeviceName,PanelWorkArea(screen),at);
                }
                SizeRoom();
            };
        }

        private void SetFloatIcon(string name, string data)
        {
            Part<Button>(name).Content=new Path { Width=16, Height=16, Stroke=PanelTheme.Paint("#E2EBFB"),
                StrokeThickness=1.5, StrokeStartLineCap=PenLineCap.Round, StrokeEndLineCap=PenLineCap.Round,
                StrokeLineJoin=PenLineJoin.Round, Data=Geometry.Parse(data) };
        }

        private Rect PanelWorkArea(Forms.Screen target=null)
        {
            var src=PresentationSource.FromVisual(this);
            if (src==null || src.CompositionTarget==null) return SystemParameters.WorkArea;
            var screen=target ?? Forms.Screen.FromHandle(new WindowInteropHelper(this).Handle);
            return MonitorSpace.For(screen,src.CompositionTarget.TransformFromDevice.M11).Work;
        }

        private void RoomDisplayChanged(object sender, EventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(delegate {
                if (!closed && floating && !draggingRoom && WindowState==WindowState.Normal) SizeRoom();
            }));
        }

        private void RoomWorkAreaChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName=="WorkArea") RoomDisplayChanged(sender,e);
        }

        private void SizeRoom()
        {
            // If a screen disappears, use this window's nearest work area.
            // Leave the saved monitor and margins intact for reconnection.
            var screen=Array.Find(Forms.Screen.AllScreens,s=>s.DeviceName==roomPlacement.Display);
            var bounds=roomPlacement.Bounds(PanelWorkArea(screen));
            Width=bounds.Width; Height=bounds.Height;
            if (screen==null || !IsVisible || !MonitorSpace.Move(this,MonitorSpace.For(screen,1).Pixel(bounds.Location))) {
                Left=bounds.Left; Top=bounds.Top;
            }
            if (timerMenu!=TimerMenu.None) ShowTimerMenu();
            FloatStatus();
        }

        private void FloatRoom()
        {
            if (floating || editingRoom || readingDiary || current!=PanelPage.Room) return;
            if (roomPlacement==null) roomPlacement=new RoomPlacement();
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
            SizeRoom();
            Topmost=true;
            ChangeRoomPage();
            UpdateRoom(DateTime.UtcNow);
            FocusRoom();
        }

        private void ExpandRoom()
        {
            if (!floating) return;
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
            if (interior.Playing) FocusRoom();
            else Part<Button>("RoomFloat").Focus();
        }

        private void FloatStatus()
        {
            var grip=Part<Border>("FloatGrip");
            var warning=timerError ?? (room.Saved ? roomFailure : "小屋记录未保存，请展开面板查看");
            var caption=Part<TextBlock>("FloatName");
            caption.Text=warning!=null ? (Width<340 ? "未保存" : "未能保存") :
                Width<340 ? PetName : PetName+"的小屋";
            Part<Ellipse>("FloatLight").Fill=warning==null ? PanelTheme.Paint("#87E4CB") : PanelTheme.Paint("#FFAD86");
            grip.ToolTip=warning ?? (roomPlacement.Saved ? "拖动小屋，双击展开" :
                "悬浮位置和大小仅本次生效，请检查 room-placement.txt。");
        }

        private bool BackFromRoom()
        {
            if (interior!=null && interior.CancelFurniture()) return true;
            if (timerMenu!=TimerMenu.None) HideTimerMenu();
            else if (interior.Playing) EndToss();
            else if (!readingDiary && interior.PreviewSeconds>0)
            {
                interior.EndFlowerPreview();
                RefreshFlowerPreview();
            }
            else if (floating) ExpandRoom();
            else if (readingDiary && albumOpen) HideAlbum();
            else if (readingDiary) ShowDiary();
            else if (editingRoom)
            {
                if (!HasRoomDraft || MessageBox.Show(this,"放弃这次昵称和装扮修改吗？","返回小屋",
                    MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes)
                    EndEdit();
            }
            else if (dailyOpen) ShowDaily(false);
            else return false;
            return true;
        }
    }
}
