using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace XiaobaDesktop
{
    internal sealed partial class CompanionWindow
    {
        private enum TimerMenu { None, Lengths, Running, ConfirmEnd, Result }
        private TimerMenu timerMenu;
        private TimerResult offered;
        private bool pausedRoomClock;
        private static readonly string[] FlowerNames={"绿叶","花苞","初开","盛开"};

        private void InitRoomTimers()
        {
            // A double click must not turn "request" into "confirm" on the same button.
            foreach (var name in new[]{"RoomClock","FloatClock","RoomTimes","FloatTimes",
                "RoomChoice1","RoomChoice2","RoomChoice3","RoomChoiceClose"})
            {
                Part<Button>(name).PreviewMouseLeftButtonDown+=(sender,e)=> {
                    if (e.ClickCount>1) e.Handled=true;
                };
                Part<Button>(name).PreviewKeyDown+=(sender,e)=> {
                    if (e.IsRepeat && (e.Key==System.Windows.Input.Key.Enter || e.Key==System.Windows.Input.Key.Space))
                        e.Handled=true;
                };
            }
            ClickOn("RoomClock",ToggleRoomClock);
            ClickOn("FloatClock",ToggleRoomClock);
            ClickOn("RoomTimes",ToggleTimerMenu);
            ClickOn("FloatTimes",ToggleTimerMenu);
            ClickOn("RoomChoiceClose",HideTimerMenu);
            for(int i=1;i<=3;i++)
            {
                int id=i;
                ClickOn("RoomChoice"+i,delegate {
                    if (timerMenu!=TimerMenu.None) ChooseTime(Part<Button>("RoomChoice"+id).Tag as string);
                });
            }
            ClickOn("RoomWater",delegate { Interact("water"); });
            ClickOn("EndFlowerPreview",delegate { interior.EndFlowerPreview(); UpdateRoomLine(); });
        }

        internal bool CanShowRoomResult(TimerResult result,DateTime utc)
        {
            if (closed || current!=PanelPage.Room || !IsVisible || (!floating && !IsActive) ||
                editingRoom || readingDiary || WindowState==WindowState.Minimized ||
                !result.Fresh(utc) || context.Suppress) return false;
            // Delivery and display must use the same quiet state, even if it just changed.
            roomQuiet=Messages.QuietUntil();
            if (roomQuiet>utc) return false;
            var stage=Part<Grid>("RoomStage");
            if (!stage.IsVisible || stage.ActualHeight<55) return false;
            // A small, scrolled window may have the entire prompt above its viewport.
            var viewport=Part<ScrollViewer>("RoomView");
            double y=stage.TranslatePoint(new Point(0,7),viewport).Y;
            return y>=0 && y+45<=viewport.ViewportHeight;
        }

        private void ToggleRoomClock()
        {
            var clock=model.Clock;
            if (model.Finishing || clock.Unavailable) return;
            ChooseTime(!clock.Active ? "专注"+preferences.Focus+"分钟" : clock.Paused ? "继续" : "暂停");
        }

        private void ToggleTimerMenu()
        {
            if (timerMenu!=TimerMenu.None && timerMenu!=TimerMenu.Result)
            {
                HideTimerMenu();
                return;
            }
            HideTimerMenu();
            timerMenu=model.Clock.Active ? TimerMenu.Running : TimerMenu.Lengths;
            ShowTimerMenu();
        }

        private void HideTimerMenu()
        {
            timerMenu=TimerMenu.None;
            offered=null;
            model.DismissResult();
            ShowPart("RoomPrompt",false);
            RefreshPlacementEnabled();
            TossMenu(false);
            if (interior!=null) RefreshFlowerPreview();
        }

        private void ChooseTime(string command)
        {
            if (command==null) return;
            if (command=="ask")
            {
                timerMenu=TimerMenu.ConfirmEnd;
                ShowTimerMenu();
                return;
            }
            if (command=="cancel") { HideTimerMenu(); return; }
            var now=DateTime.UtcNow;
            if (model.Finishing || model.Clock.Unavailable) return;
            if (offered!=null && (offered!=model.RoomResult || !offered.Fresh(now)))
            {
                HideTimerMenu();
                return;
            }
            timerError=PlayTimerControl(command);
            if (timerError==null) HideTimerMenu();
            Refresh(DateTime.UtcNow);
        }

        private void Choice(int n,string text,string command)
        {
            var button=Part<Button>("RoomChoice"+n);
            button.Visibility=command==null ? Visibility.Collapsed : Visibility.Visible;
            button.Content=text;
            button.Tag=command;
        }

        private void ShowTimerMenu()
        {
            bool small=floating && Width<340;
            bool running=timerMenu==TimerMenu.Running;
            string caption;
            Choice(3,null,null);
            int focus=preferences.Focus,rest=preferences.Break;
            if (timerMenu==TimerMenu.Result && offered!=null)
            {
                caption=offered.WasBreak ? L("休息结束","Break over") : L((small ? "完成 " : "已专注 ")+offered.Minutes+" 分钟",offered.Minutes+"m done");
                if (offered.WasBreak)
                {
                    Choice(1,L("专注 "+focus+" 分","Focus "+focus+"m"),"专注"+focus+"分钟");
                    Choice(2,null,null);
                }
                else
                {
                    Choice(1,L("休息 "+rest+" 分","Rest "+rest+"m"),"休息"+rest+"分钟");
                    Choice(2,L(small ? "再一轮" : "再专注 "+offered.Minutes+" 分","Again"),"专注"+offered.Minutes+"分钟");
                }
            }
            else if (timerMenu==TimerMenu.ConfirmEnd)
            {
                caption=model.Clock.IsBreak ? L("提前结束休息？","End break?") : L("提前结束不计入专注","End without credit?");
                Choice(1,L("返回","Back"),"cancel");
                Choice(2,L("结束","End"),"结束计时");
            }
            else if (running)
            {
                pausedRoomClock=model.Clock.Paused;
                caption=model.Clock.IsBreak ? L("休息计时","Break") : L("专注计时","Focus");
                string action=pausedRoomClock ? "继续" : "暂停";
                Choice(1,L(action,pausedRoomClock ? "Go" : "Pause"),action);
                Choice(2,L("提前结束","End early"),"ask");
            }
            else
            {
                caption=floating ? "" : L("快速计时","Timer");
                int fast=focus==15 ? 10 : 15, slow=focus==45 ? 60 : 45;
                Choice(1,L("专注 "+fast+" 分","Focus "+fast+"m"),"专注"+fast+"分钟");
                Choice(2,L("专注 "+slow+" 分","Focus "+slow+"m"),"专注"+slow+"分钟");
                Choice(3,L("休息 "+rest+" 分","Rest "+rest+"m"),"休息"+rest+"分钟");
            }
            Label("RoomPromptText",caption);
            ShowPart("RoomPromptText",caption.Length>0);
            ShowPart("RoomPrompt",true);
            RefreshPlacementEnabled();
            TossMenu(true);
            RefreshFlowerPreview();
            if (timerMenu!=TimerMenu.Result && !floating)
                Part<Border>("RoomPrompt").BringIntoView();
        }

        private void RefreshRoomTimer(DateTime utc)
        {
            var c=model.Clock;
            bool ready=!model.Finishing && !c.Unavailable && (!c.Active || c.RemainingSeconds(utc)>0);
            var timer=Part<Button>(floating ? "FloatClock" : "RoomClock");
            timer.IsEnabled=Part<Button>(floating ? "FloatTimes" : "RoomTimes").IsEnabled=ready;
            string state=!c.Active ? L("▶ 专注","▶ Focus") : c.Paused ? L("▶ 继续","▶ Go") : c.IsBreak ? L("Ⅱ 休息","Ⅱ Rest") : L("Ⅱ 专注","Ⅱ Focus");
            string text=c.Unavailable ? L("计时不可用","Unavailable") : !ready ? L("正在结算","Finishing") :
                state+"  "+Time(c.Active ? c.RemainingSeconds(utc) : preferences.Focus*60);
            if (!Object.Equals(timer.Content,text))
            {
                timer.Content=text;
                timer.ToolTip=!ready ? text : !c.Active ? L("开始一轮专注","Start focus") : c.Paused ? L("继续计时","Resume timer") : L("暂停计时","Pause timer");
                AutomationProperties.SetName(timer,(string)timer.ToolTip);
            }
            ShowPart("RoomTimerTrack",c.Active);
            if (c.Active)
            {
                double remaining=c.RemainingSeconds(utc);
                var cols=Part<Grid>("RoomTimerMeter").ColumnDefinitions;
                cols[0].Width=new GridLength(Math.Max(0,c.Minutes*60-remaining),GridUnitType.Star);
                cols[1].Width=new GridLength(remaining,GridUnitType.Star);
                Part<Border>("RoomTimerFill").Background=PanelTheme.Paint(c.Paused ? "#FFCF7B" :
                    c.IsBreak ? "#ACBDFF" : "#75F2D5");
            }
            if (editingRoom || readingDiary) { HideTimerMenu(); return; }
            var result=model.RoomResult;
            if (result!=null)
            {
                if (!result.Fresh(utc) || context.Suppress || roomQuiet>utc || c.Active)
                    HideTimerMenu();
                else if (offered!=result)
                {
                    offered=result;
                    timerError=null;
                    timerMenu=TimerMenu.Result;
                    ShowTimerMenu();
                }
            }
            else if (timerMenu==TimerMenu.Result || (!c.Active &&
                (timerMenu==TimerMenu.Running || timerMenu==TimerMenu.ConfirmEnd)) ||
                (timerMenu==TimerMenu.Lengths && c.Active))
                HideTimerMenu();
            else if (timerMenu==TimerMenu.Running && pausedRoomClock!=c.Paused)
                ShowTimerMenu();
        }
    }
}
