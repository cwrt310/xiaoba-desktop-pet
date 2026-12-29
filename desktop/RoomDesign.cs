using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace XiaobaDesktop
{
    internal sealed partial class RoomScene
    {
        internal void PoseForOutfit()
        {
            ClearMoment();
            dayPlan.Cancel();
            EndFlowerPreview();
            if (Playing) EndGame();
            queued=null;
            Position=292;
            FootY=269;
            BeginAction("idle");
        }
    }

    internal sealed partial class CompanionWindow
    {
        private readonly RoomStyle roomStyle=new RoomStyle();
        internal int SavedOutfit { get { return roomStyle.Saved.Outfit; } }

        private void RefreshOutfit()
        {
            var pose=PlaySprites["idle"].Frames[0];
            var portrait=SavedOutfit==0 ? pose : new PetWardrobe(SavedOutfit,PlaySprites).Dressed(pose);
            Part<Image>("Pet").Source=portrait;
            Part<Image>("AssistantPet").Source=portrait;
            changed("wardrobe");
        }
        private RoomDesign previewDesign;
        private readonly List<RoomDesign> undoDesign=new List<RoomDesign>();
        private bool dailyOpen;
        private int designTab;
        private string lastChapter;
        private static readonly string[] DesignGroups={"Looks","Desks","Tanks","Lights","Rugs","Skies"};
        private static readonly string[][] DesignChoices={
            new[]{"初见","樱花裙","薄荷水手服","星夜礼裙"},
            new[]{"原木长桌","迷你书桌","窗边书桌"},
            new[]{"宽鱼缸","高架款","小鱼缸"},
            new[]{"暖光灯","阅读灯","星星双灯"},
            new[]{"星夜","薄荷叶","桃花"},
            new[]{"晴空","细雨"}
        };

        private RoomDesign OriginalDesign()
        {
            RoomDesign saved=roomStyle.Saved;
            saved.Rug=room.Rug;
            return saved;
        }

        private void InitDesign()
        {
            InitLayoutEditor();
            Part<ScrollViewer>("RoomView").SizeChanged+=delegate { FitDesign(); };
            ClickOn("DailyMenu",delegate { ShowDaily(!dailyOpen); });
            ClickOn("EndRoutine",delegate {
                if (interior.Touring) { interior.EndRoutine(); UpdateRoom(DateTime.UtcNow); }
                else ShowDaily(false);
            });
            var icons=new[]{"stretch","study","rain","fishing","nap"};
            for (int i=0;i<DayRoutine.Names.Length;i++)
            {
                int scene=i;
                var body=new StackPanel();
                var icon=QuickPanel.Icon(icons[i],PanelTheme.Paint("#674DA4"),20);
                icon.HorizontalAlignment=HorizontalAlignment.Center;
                body.Children.Add(icon);
                body.Children.Add(new TextBlock {Text=DayRoutine.Names[i],Margin=new Thickness(0,3,0,0)});
                var button=ChoiceButton(body,DayRoutine.Names[i]);
                button.Click+=delegate {
                    if (timerMenu!=TimerMenu.None) HideTimerMenu();
                    EndToss();
                    interior.Perform(scene);
                    lastChapter=null;
                    UpdateRoom(DateTime.UtcNow);
                };
                Part<Panel>("DailyScenes").Children.Add(button);
            }
            for (int i=0;i<3;i++)
            {
                int tab=i;
                ClickOn("DesignTab"+i,delegate { SelectDesignTab(tab); });
            }
            ClickOn("RoomUndo",delegate {
                if (undoDesign.Count==0) return;
                StopTry();
                previewDesign=undoDesign[undoDesign.Count-1];
                undoDesign.RemoveAt(undoDesign.Count-1);
                RefreshDesign();
            });
        }

        private void FitDesign()
        {
            double height=Part<ScrollViewer>("RoomView").ActualHeight;
            Part<Grid>("RoomStage").MaxHeight=editingRoom ? Math.Max(154,Math.Min(350,height-352)) : 350;
        }

        private void ShowDaily(bool open)
        {
            dailyOpen=open;
            ShowPart("DailyList",open);
            ShowPart("RoomProgress",!open);
            Part<Button>("DailyMenu").Content=open ? "收起" : "日常";
            if (open) { lastChapter=null; RefreshChapter(); }
        }

        private void RefreshChapter()
        {
            if (!dailyOpen) return;
            string chapter=interior.Chapter ?? "";
            if (chapter==lastChapter) return;
            lastChapter=chapter;
            Label("DailyTitle",chapter.Length==0 ? "挑一段日常，陪小巴慢慢看" :
                (interior.Touring ? "正在上演   " : "小巴在忙   ")+chapter);
            ShowPart("EndRoutine",interior.Touring);
            Part<Button>("EndRoutine").Content="结束这段";
            for (int i=0;i<DayRoutine.Names.Length;i++)
                MarkChoice((Button)Part<Panel>("DailyScenes").Children[i],chapter.StartsWith(DayRoutine.Names[i],StringComparison.Ordinal));
        }

        private static Button ChoiceButton(object content,string label)
        {
            var button=new Button {Content=content,Padding=new Thickness(0,3,0,3),Margin=new Thickness(2,0,2,0),FontSize=13};
            AutomationProperties.SetName(button,label);
            return button;
        }

        private static void MarkChoice(Button button,bool selected)
        {
            button.Foreground=PanelTheme.Paint(selected ? "#53349B" : "#405783");
            button.Background=PanelTheme.Paint(selected ? "#E8E2FF" : "#F2F5FC");
            button.BorderBrush=PanelTheme.Paint(selected ? "#927ADE" : "#F2F5FC");
            button.FontWeight=selected ? FontWeights.SemiBold : FontWeights.Normal;
            AutomationProperties.SetItemStatus(button,selected ? "已选" : "");
        }

        private void StartDesign()
        {
            interior.PoseForOutfit();
            previewDesign=OriginalDesign();
            undoDesign.Clear();
            // Create thumbnails only on the first visit to the wardrobe.
            if (Part<Panel>("Looks").Children.Count==0)
            {
                for (int g=0;g<DesignGroups.Length;g++)
                {
                    for (int i=0;i<DesignChoices[g].Length;i++)
                    {
                        int group=g,index=i;
                        string title=DesignChoices[g][i];
                        if (g==4)
                        {
                            var rug=Part<Button>("Rug"+i);
                            rug.Content=title;
                            rug.Click+=delegate { SelectDesign(group,index); };
                            continue;
                        }
                        object body=title;
                        if (g==0)
                        {
                            var stack=new StackPanel();
                            var pose=PlaySprites["idle"].Frames[0];
                            var image=new Image { Height=73, Source=i==0 ? pose : new PetWardrobe(i,PlaySprites).Dressed(pose) };
                            RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
                            stack.Children.Add(image);
                            stack.Children.Add(new TextBlock {Text=title,HorizontalAlignment=HorizontalAlignment.Center});
                            body=stack;
                        }
                        var btn=ChoiceButton(body,title);
                        btn.Click+=delegate { SelectDesign(group,index); };
                        Part<Panel>(DesignGroups[g]).Children.Add(btn);
                    }
                }
            }
            SelectDesignTab(0);
            RefreshDesign();
        }

        private void SelectDesignTab(int index)
        {
            if (designTab==1 && index!=1) StopTry();
            designTab=index;
            SetLayoutPage();
            for (int i=0;i<3;i++)
            {
                MarkChoice(Part<Button>("DesignTab"+i),i==index);
                ShowPart("Design"+i,i==index);
            }
            if (index==2)
            {
                var collection=Part<Panel>("RoomCollection").Children;
                collection.Clear();
                string[] items={"窗边灯串","星星灯","纸鹤","桃花结","窗边花","星湖鱼缸"};
                for (int i=0;i<6;i++)
                {
                    bool earned=i<3 ? room.Level>i : i==3 ? room.TotalDays>=7 : i==4 ? room.Growth>=3 : Collection.Discovered==LakeBook.Species;
                    string need=i<3 ? new[]{3,8,18}[i]+" 星光" : i==3 ? "相伴 7 天" :
                        i==4 ? room.Growth+"/3 天" : Collection.Discovered+"/"+LakeBook.Species+" 种";
                    collection.Add(new Border {
                        Margin=new Thickness(3),CornerRadius=new CornerRadius(8),
                        Background=PanelTheme.Paint(earned ? "#E1F6F0" : "#F2F5FC"),
                        Child=new TextBlock {Text=items[i]+"   "+(earned ? "✓ 已收集" : need),FontSize=13,
                            VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center,
                            Foreground=PanelTheme.Paint(earned ? "#126B66" : "#435582")}
                    });
                }
            }
            DesignNote();
        }

        private void SelectDesign(int group,int index)
        {
            StopTry();
            RoomDesign prior=previewDesign;
            switch (group)
            {
                case 0: previewDesign.Outfit=index; break;
                case 1: previewDesign.Desk=index; Refit(Furnishing.Desk,prior); break;
                case 2: previewDesign.Tank=index; Refit(Furnishing.Tank,prior); break;
                case 3: previewDesign.Light=index; Refit(Furnishing.Lamp,prior); break;
                case 4: previewDesign.Rug=index; break;
                case 5: previewDesign.Rain=index==1; break;
            }
            RememberDesign(prior);
        }

        private void RememberDesign(RoomDesign prior)
        {
            if (previewDesign.Equals(prior)) return;
            if (undoDesign.Count==64) undoDesign.RemoveAt(0);
            undoDesign.Add(prior);
            RefreshDesign();
        }

        private void DesignNote()
        {
            Label("RoomEditNote",designTab==2 ? "到访和互动会点亮收藏，离开几天也没关系。" :
                designTab==1 ? LayoutNote() : "试穿后点保存，桌面小巴也会换上新衣。");
        }

        private void RefreshDesign()
        {
            var d=previewDesign;
            int[] ids={d.Outfit,d.Desk,d.Tank,d.Light,d.Rug,d.Rain ? 1 : 0};
            for (int g=0;g<DesignGroups.Length;g++)
                for (int i=0;i<DesignChoices[g].Length;i++)
                {
                    var b=g==4 ? Part<Button>("Rug"+i) : (Button)Part<Panel>(DesignGroups[g]).Children[i];
                    MarkChoice(b,ids[g]==i);
                }
            Part<Button>("RoomUndo").IsEnabled=undoDesign.Count>0;
            if (designTab==1) RefreshLayoutEditor();
            DesignNote();
            UpdateRoom(DateTime.UtcNow);
        }
    }
}
