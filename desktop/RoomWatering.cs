using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace XiaobaDesktop
{
    internal sealed partial class RoomScene
    {
        private int growth;
        private bool waterPending;
        private double preview;
        internal int ActualStage { get { return growth; } }
        internal int FlowerStage { get { return preview>0 ? growth+1 : growth; } }
        internal int PreviewSeconds { get { return (int)Math.Ceiling(preview); } }
        internal bool WaterPending { get { return waterPending; } }
        internal bool Watering { get { return flowers.Active; } }

        internal void SetGrowth(int days)
        {
            // A completed focus day supersedes any speculative stage, including
            // a pour that started just before the timer reached zero.
            if (growth!=days)
            {
                waterPending=false;
                preview=0;
                growth=days;
            }
            flowers.Configure(Period,FlowerStage);
        }

        internal void Water()
        {
            if (Playing || waterPending || preview>0) return;
            // Only an explicit press on the plant or its button gets a preview.
            // A spontaneous visit or a furniture try-out never grants progress.
            waterPending=true;
            dayPlan.Cancel();
            routine.Remember("tend");
            RequestAction("tend",activity=="tend" && elapsed-walk>5);
        }

        private void WaterReachedPot()
        {
            waterPending=false;
            if (growth<3) preview=15;
            else effects.Say("窗边花已盛开，花瓣上挂着小水珠。");
            flowers.Water(FlowerStage);
        }

        internal void EndFlowerPreview()
        {
            if (preview<=0) return;
            preview=0;
            flowers.Revert(growth);
        }

        private void AdvanceFlowers(double dt)
        {
            // Use the same wall clock as the countdown. Never skip a walk to
            // compensate for time that the room spent minimized.
            if (preview>0 && dt>=preview)
            {
                dt-=preview;
                flowers.Advance(preview);
                EndFlowerPreview();
            }
            else if (preview>0) preview-=dt;
            flowers.Advance(dt);
        }
    }

    internal sealed partial class CompanionWindow
    {
        private int shownGrowth=-1, shownCountdown=-1;
        private bool flowerNotice, floatingNotice, canWater=true;

        private static readonly string[] EnglishStages={"Leaves","Bud","Opening","Bloom"};
        private static string FlowerStageName(int stage) { return L(FlowerNames[stage],EnglishStages[stage]); }

        private void RefreshFlowerPreview()
        {
            int stage=interior.ActualStage;
            bool changed=shownGrowth!=stage;
            if (changed)
            {
                shownGrowth=stage;
                Label("RoomGrowth",L("窗边花 · "+FlowerNames[stage]+"   专注 "+stage+"/3 天",EnglishStages[stage]+" · "+stage+"/3 focus days"));
                Part<Button>("RoomWater").ToolTip=stage<3 ?
                    L("给窗边花浇水，预览「"+FlowerNames[stage+1]+"」15 秒。专注天数保持不变。",
                        "Water the plant to preview the next stage for 15 seconds. Your focus days stay the same.") :
                    L("给盛开的窗边花浇水","Water the flowering plant");
                Part<TextBlock>("RoomGrowth").ToolTip=FlowerGuide(stage);
            }
            int remaining=interior.PreviewSeconds;
            bool visible=remaining>0 && timerMenu==TimerMenu.None && !interior.Playing && !editingRoom && !readingDiary;
            if (visible!=flowerNotice || changed || floatingNotice!=floating)
            {
                flowerNotice=visible;
                floatingNotice=floating;
                ShowPart("FlowerPreview",visible);
                if (visible)
                {
                    // Leave the shelf and its star reachable in the 288 DIP room.
                    var badge=Part<Border>("FlowerPreview");
                    badge.HorizontalAlignment=floating ? HorizontalAlignment.Right : HorizontalAlignment.Center;
                    Label("PreviewStages",(floating ? "" : FlowerStageName(stage)+" → ")+FlowerStageName(stage+1));
                }
            }
            bool available=!interior.WaterPending && remaining==0;
            if (canWater!=available)
            {
                canWater=available;
                Part<Button>("RoomWater").IsEnabled=available;
            }
            if (shownCountdown!=remaining)
            {
                shownCountdown=remaining;
                if (remaining>0) Label("FlowerCountdown",remaining+L(" 秒","s"));
            }
        }

        // Draw the same leaves and flowers as the room, in daylight, so even
        // a nighttime visit has a readable reference for all four stages.
        private static ToolTip FlowerGuide(int current)
        {
            var panel=new StackPanel { Background=Brushes.White, Margin=new Thickness(5) };
            panel.Children.Add(new TextBlock { Text=L("窗边花  ·  成长图鉴","Flower growth"), FontSize=15,
                FontWeight=FontWeights.SemiBold, Foreground=PanelTheme.Paint("#1A4D49") });
            var row=new UniformGrid {Rows=1,Columns=4,Margin=new Thickness(0,8,0,8)};
            var leaves=RoomArt.Layer(Furnishing.Plant,1,0,0,0,0,0,false);
            leaves.Freeze();
            var image=new DrawingImage(leaves);
            image.Freeze();
            for (int i=0;i<4;i++)
            {
                var stack=new StackPanel { Margin=new Thickness(4,3,4,5) };
                var art=new Canvas {Width=96,Height=116,ClipToBounds=true};
                var pot=new Image { Source=image,Width=leaves.Bounds.Width,Height=leaves.Bounds.Height };
                Canvas.SetLeft(pot,leaves.Bounds.X-349);
                Canvas.SetTop(pot,leaves.Bounds.Y-142);
                art.Children.Add(pot);
                var bloom=new RoomBloom();
                bloom.Configure(1,i);
                Canvas.SetLeft(bloom,-349); Canvas.SetTop(bloom,-142);
                art.Children.Add(bloom);
                stack.Children.Add(new Viewbox { Width=62,Height=75,Child=art });
                stack.Children.Add(new TextBlock { Text=FlowerStageName(i),TextAlignment=TextAlignment.Center,
                    FontSize=13,FontWeight=FontWeights.SemiBold,Foreground=PanelTheme.Paint("#204956") });
                stack.Children.Add(new TextBlock { Text=i==current ? L("当前","Now") : i==0 ? L("初始","Start") : L("第 "+i+" 天","Day "+i),
                    TextAlignment=TextAlignment.Center,FontSize=12,
                    Foreground=PanelTheme.Paint(i==current ? "#006A5D" : "#607389") });
                row.Children.Add(new Border { Child=stack, CornerRadius=new CornerRadius(10),
                    Margin=new Thickness(2,0,2,0), Background=PanelTheme.Paint(i==current ? "#D7F6EB" : "#F3F6FC") });
            }
            panel.Children.Add(row);
            panel.Children.Add(new TextBlock {
                Text=L("完成专注后当天回小屋，每天算一次。\n浇花可以预览下一阶段，不增加专注天数。","Visit after a focus session, once per day.\nWatering previews the next stage."),
                FontSize=13, Foreground=PanelTheme.Paint("#405779"), LineHeight=19 });
            return new ToolTip { Content=panel, Background=Brushes.White,
                BorderBrush=PanelTheme.Paint("#B6DFD9"), Placement=PlacementMode.Top };
        }
    }
}
