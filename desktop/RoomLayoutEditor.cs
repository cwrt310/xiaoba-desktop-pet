using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace XiaobaDesktop
{
    internal sealed partial class CompanionWindow
    {
        private static readonly string[] EnglishVerbs={"Read","Nap","Water","Watch fish","Look up","Rest","Drink tea"};
        private Furnishing selectedItem;
        private bool tryingPiece;

        private void InitLayoutEditor()
        {
            for (int i=0;i<RoomBounds.Count;i++)
            {
                var item=(Furnishing)i;
                var title=RoomBounds.Names[i];
                var b=ChoiceButton(title,"选择"+title);
                b.Click+=delegate { PickPiece(item); };
                Part<Panel>("FurniturePicker").Children.Add(b);
            }
            ClickOn("PieceReset",delegate { MovePiece(selectedItem,default(Vector)); });
            ClickOn("LayoutReset",delegate {
                StopTry();
                var prior=previewDesign;
                previewDesign.Offsets=new RoomOffsets();
                RememberDesign(prior);
            });
            ClickOn("TryPiece",delegate {
                tryingPiece=true;
                interior.Act(RoomBounds.Actions[(int)selectedItem]);
                interior.SetPlacementMode(true,selectedItem);
                Label("RoomEditNote","试互动不计星光，点保存后应用新位置。");
            });
            PreviewKeyDown+=delegate(object sender,KeyEventArgs e) {
                if (!editingRoom || designTab!=1 || current!=PanelPage.Room || interior.DraggingFurniture) return;
                if (e.Key==Key.Z && Keyboard.Modifiers==ModifierKeys.Control)
                {
                    var undo=Part<Button>("RoomUndo");
                    if (undo.IsEnabled) undo.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    e.Handled=true;
                    return;
                }
                if (Keyboard.Modifiers!=ModifierKeys.None && Keyboard.Modifiers!=ModifierKeys.Shift) return;
                var v=new Vector(e.Key==Key.Right ? 1 : e.Key==Key.Left ? -1 : 0,
                    e.Key==Key.Down ? 1 : e.Key==Key.Up ? -1 : 0);
                if (v.LengthSquared==0) return;
                e.Handled=true;
                MovePiece(selectedItem,previewDesign.Offsets[selectedItem]+v*(Keyboard.Modifiers==ModifierKeys.Shift ? 10 : 1));
            };
        }

        private void RefreshPlacementEnabled()
        {
            if (interior==null) return;
            interior.AllowPlacement=!floating && !readingDiary && !roomStyle.Unavailable && !RoomData.Unavailable &&
                timerMenu==TimerMenu.None && (!editingRoom || designTab==1);
            if (!interior.AllowPlacement) interior.CancelFurniture();
        }

        private void SetLayoutPage()
        {
            var viewbox=Part<Viewbox>("RoomFrame");
            bool active=editingRoom && designTab==1;
            viewbox.IsHitTestVisible=!editingRoom || active;
            viewbox.Focusable=active || interior.Playing;
            interior.SetPlacementMode(active,selectedItem);
            RefreshPlacementEnabled();
            if (active) RefreshLayoutEditor();
        }

        private void StopTry()
        {
            if (!tryingPiece) return;
            tryingPiece=false;
            interior.PoseForOutfit();
        }

        private void PickPiece(Furnishing item)
        {
            StopTry();
            selectedItem=item;
            interior.SetPlacementMode(true,item);
            RefreshLayoutEditor();
            DesignNote();
        }

        // Dragging in the normal room keeps the same viewport until release.
        // Only then open the editor and turn the entire drag into one undo record.
        private void DropPiece(Furnishing item,Vector end)
        {
            if (!editingRoom)
            {
                EditRoom();
                if (!editingRoom) { UpdateRoom(DateTime.UtcNow); return; }
                SelectDesignTab(1);
            }
            PickPiece(item);
            MovePiece(item,end);
            Part<Viewbox>("RoomFrame").Focus();
        }

        private void MovePiece(Furnishing item,Vector end)
        {
            StopTry();
            var prior=previewDesign;
            previewDesign.Offsets[item]=RoomBounds.Clamp(previewDesign,item,end);
            RememberDesign(prior);
        }

        private void Refit(Furnishing item,RoomDesign prior)
        {
            var v=prior.Offsets[item];
            if (v==default(Vector)) return;
            // Keep a moved piece centred when its artwork changes size.
            var a=RoomBounds.Box(prior,item);
            var b=RoomBounds.Box(previewDesign,item);
            v+=new Vector(a.X-b.X+(a.Width-b.Width)/2,a.Y-b.Y+(a.Height-b.Height)/2);
            previewDesign.Offsets[item]=RoomBounds.Clamp(previewDesign,item,v);
        }

        private string LayoutNote()
        {
            return RoomBounds.Crowded(previewDesign,selectedItem) ? L("家具重叠了。点物件名可以单独移开。","Items overlap. Pick one by name to move it.") :
                L("直接拖动家具，绿圈是小巴的落脚点。","Drag furniture. Green circles show where Xiaoba stands.");
        }

        private void RefreshLayoutEditor()
        {
            var items=Part<Panel>("FurniturePicker").Children;
            for (int i=0;i<items.Count;i++)
            {
                var b=(Button)items[i];
                string title=PanelTheme.PlaceName(i);
                b.Content=title;
                System.Windows.Automation.AutomationProperties.SetName(b,L("选择"+title,"Select "+title));
                b.ToolTip=L("拖动"+title+"或使用方向键微调，按住 Shift 加快","Drag or use the arrow keys. Hold Shift to move faster.");
                MarkChoice(b,(int)selectedItem==i);
            }
            int row=selectedItem==Furnishing.Desk ? 0 : selectedItem==Furnishing.Tank ? 1 :
                selectedItem==Furnishing.Lamp ? 2 : selectedItem==Furnishing.Rug ? 3 : -1;
            for (int i=0;i<4;i++) ShowPart("StyleRow"+i,i==row);
            ShowPart("PlaceTip",row<0);
            Part<Button>("TryPiece").Content=L("试互动  ·  "+RoomBounds.Verbs[(int)selectedItem],"Try  ·  "+EnglishVerbs[(int)selectedItem]);
            Part<Button>("PieceReset").IsEnabled=previewDesign.Offsets[selectedItem]!=default(Vector);
            Part<Button>("LayoutReset").IsEnabled=!previewDesign.Offsets.IsEmpty;
        }
    }
}
