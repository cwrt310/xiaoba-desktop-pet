using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace XiaobaDesktop
{
    internal sealed partial class RoomScene
    {
        internal Action<Furnishing,Vector> FurnitureDropped;
        internal Action<Furnishing> FurniturePicked;
        internal bool AllowPlacement;
        internal bool EditingLayout { get; private set; }
        internal bool DraggingFurniture { get { return movingPiece; } }
        private Furnishing? heldPiece;
        private Furnishing selectedPiece;
        private Point pressPoint;
        private string pressedAction;
        private bool movingPiece;
        private RoomDesign beforeDrag;
        private readonly Border guide=new Border {
            IsHitTestVisible=false, Visibility=Visibility.Collapsed, CornerRadius=new CornerRadius(10),
            BorderThickness=new Thickness(2),Background=PanelTheme.Paint("#16548CFF")
        };
        private readonly TextBlock pieceName=new TextBlock {
            Foreground=Brushes.White,FontSize=13,FontWeight=FontWeights.SemiBold
        };
        private readonly Border pieceLabel=new Border {
            IsHitTestVisible=false,Visibility=Visibility.Collapsed,CornerRadius=new CornerRadius(9),
            Padding=new Thickness(9,4,9,4)
        };
        private readonly Ellipse footGuide=new Ellipse {
            IsHitTestVisible=false,Width=45,Height=11,Stroke=Brushes.White,StrokeThickness=1.5,
            Fill=PanelTheme.Paint("#AD008875"),Visibility=Visibility.Collapsed
        };
        private static readonly Brush placing=PanelTheme.Paint("#315DD5"), crowded=PanelTheme.Paint("#A85017");

        private void InitFurnitureInput()
        {
            pieceLabel.Child=pieceName;
            Children.Add(guide); Children.Add(footGuide); Children.Add(pieceLabel);
            MouseLeftButtonUp+=delegate(object sender,MouseButtonEventArgs e) {
                if (!heldPiece.HasValue) return;
                e.Handled=true;
                FinishFurniture(e.GetPosition(this));
            };
            LostMouseCapture+=delegate { CancelFurniture(); };
            IsHitTestVisibleChanged+=delegate { if (!IsHitTestVisible) CancelFurniture(); };
        }

        internal void SetPlacementMode(bool editing,Furnishing selected)
        {
            if (editing!=EditingLayout) CancelFurniture();
            EditingLayout=editing;
            selectedPiece=selected;
            SortLayers();
            if (!editing) Cursor=Cursors.Arrow;
            DrawGuide();
        }

        private void DrawGuide()
        {
            bool visible=(EditingLayout && Resting) || movingPiece;
            guide.Visibility=pieceLabel.Visibility=footGuide.Visibility=visible ? Visibility.Visible : Visibility.Collapsed;
            if (!visible) return;
            var item=heldPiece ?? selectedPiece;
            Rect bounds=RoomBounds.Box(arrangement,item);
            bounds.Inflate(3,3);
            bounds.Intersect(new Rect(2,2,596,296));
            guide.Width=bounds.Width;
            guide.Height=bounds.Height;
            SetLeft(guide,bounds.Left); SetTop(guide,bounds.Top);
            bool overlap=RoomBounds.Crowded(arrangement,item);
            guide.BorderBrush=pieceLabel.Background=overlap ? crowded : placing;
            pieceName.Text=PanelTheme.PlaceName((int)item)+PanelTheme.Text(
                overlap ? " · 有重叠" : movingPiece ? " · 移动中" : " · 拖动",
                overlap ? " · Overlap" : movingPiece ? " · Moving" : " · Drag");
            SetLeft(pieceLabel,Math.Max(4,Math.Min(488,bounds.Left+1)));
            SetTop(pieceLabel,bounds.Top>30 ? bounds.Top-28 : bounds.Bottom+3);
            string action=RoomBounds.Actions[(int)item];
            SetLeft(footGuide,SeatX(action)-22);
            SetTop(footGuide,SeatY(action)-8);
        }

        internal Furnishing? PieceAt(Point p)
        {
            if (EditingLayout && RoomBounds.Contains(arrangement,selectedPiece,p)) return selectedPiece;
            var front=FrontAt(p);
            if (front.HasValue) return front;
            // The desk rectangle includes blank space above the screen. Pick the
            // visible reading lamp there, in the same order as a normal click.
            if (RoomBounds.Contains(arrangement,Furnishing.Lamp,p) && Hit(p)=="light") return Furnishing.Lamp;
            for (int i=RoomArt.Order.Length-1;i>=0;i--)
                if (RoomBounds.Contains(arrangement,RoomArt.Order[i],p)) return RoomArt.Order[i];
            return null;
        }

        private void ClickRoom(Point point,string key)
        {
            effects.Hint(null);
            if (key=="come")
            {
                if (ChoseRug!=null && RoomBounds.Contains(arrangement,Furnishing.Rug,point)) ChoseRug(Furnishing.Rug);
                CallTo(point.X);
            }
            else if (key!=null) interact(key=="garden" ? "watchfish" : key);
        }

        private bool BeginFurnitureInput(Point point)
        {
            if (!PressFurniture(point)) return false;
            if (CaptureMouse()) return true;
            CancelFurniture();
            return false;
        }

        // Input coordinates are local to the room Canvas. Viewbox scaling and monitor
        // DPI are already accounted for by WPF before the first delta is computed.
        internal bool PressFurniture(Point point)
        {
            if (!AllowPlacement || Playing || heldPiece.HasValue) return false;
            var item=PieceAt(point);
            if (!item.HasValue || (!EditingLayout && Hit(point)=="play")) return false;
            // Keep the down target even if Xiaoba walks under the pointer
            // before release. A long click on furniture must never award a pat.
            pressedAction=Hit(point);
            heldPiece=item;
            beforeDrag=arrangement;
            pressPoint=point;
            return true;
        }

        private bool HandleFurnitureMove(MouseEventArgs e)
        {
            if (heldPiece.HasValue)
            {
                if (e.LeftButton!=MouseButtonState.Pressed) CancelFurniture();
                else MoveFurniture(e.GetPosition(this));
                return true;
            }
            if (!EditingLayout) return false;
            Cursor=PieceAt(e.GetPosition(this)).HasValue ? Cursors.SizeAll : Cursors.Arrow;
            return true;
        }

        internal void MoveFurniture(Point point)
        {
            if (!heldPiece.HasValue) return;
            Vector delta=point-pressPoint;
            if (!movingPiece && delta.LengthSquared<16) return;
            Furnishing item=heldPiece.Value;
            if (!movingPiece)
            {
                effects.Hint(null);
                movingPiece=true;
                Cursor=Cursors.SizeAll;
                pet.Opacity=shadow.Opacity=bed.Opacity=.24;
            }
            arrangement.Offsets[item]=RoomBounds.Clamp(beforeDrag,item,beforeDrag.Offsets[item]+delta);
            ApplyOffsets(arrangement.Offsets);
        }

        internal void FinishFurniture(Point point)
        {
            if (!heldPiece.HasValue) return;
            MoveFurniture(point);
            var item=heldPiece.Value;
            bool moved=movingPiece;
            Vector end=arrangement.Offsets[item];
            ReleasePiece();
            if (moved && end!=beforeDrag.Offsets[item])
            {
                if (FurnitureDropped!=null) FurnitureDropped(item,end);
            }
            else if (EditingLayout)
            {
                if (FurniturePicked!=null) FurniturePicked(item);
            }
            else if (!moved) ClickRoom(pressPoint,pressedAction);
        }

        internal bool CancelFurniture()
        {
            if (!heldPiece.HasValue) return false;
            if (movingPiece)
            {
                arrangement=beforeDrag;
                ApplyOffsets(arrangement.Offsets);
            }
            ReleasePiece();
            return true;
        }

        private void ReleasePiece()
        {
            heldPiece=null;
            movingPiece=false;
            SortLayers();
            if (IsMouseCaptured) ReleaseMouseCapture();
            pet.Opacity=shadow.Opacity=bed.Opacity=1;
            Cursor=Cursors.Arrow;
            DrawGuide();
        }
    }
}
