using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using XiaobaDesktop;

internal static class RoomDragChecks
{
    private static void Check(bool ok,string name)
    {
        if (!ok) throw new InvalidOperationException("Furniture input: "+name);
        Console.WriteLine("PASS "+name);
    }

    private static void Drag(RoomScene room,Point p,Vector delta)
    {
        Check(room.PressFurniture(p),"press "+p);
        room.MoveFurniture(p+delta*.5);
        room.MoveFurniture(p+delta);
        room.FinishFurniture(p+delta);
    }

    private static void Settle(RoomScene room)
    {
        for (int i=0;i<180 && room.Walking;i++) room.Advance(1.0/30);
    }

    private static void CheckForeground(System.Collections.Generic.Dictionary<string,Animation> art)
    {
        string chosen=null;
        var room=new RoomScene(art,action=>chosen=action) { AllowPlacement=true };
        room.Configure(12,0,0,false,false);
        var design=new RoomDesign();
        design.Offsets[Furnishing.Plant]=new Vector(-105,25);
        room.SetFurniture(design);
        var pot=new Point(292,260);
        Check(room.Hit(pot)=="water" && room.PieceAt(pot)==Furnishing.Plant,
            "foreground pot covers pet");
        Check(room.Hit(new Point(324,260))=="pat","empty space beside pot stays tappable");
        Check(room.PressFurniture(pot),"press visible pot");
        room.FinishFurniture(pot);
        Check(chosen=="water" && room.Pats==0,"foreground click waters the plant");
        room.SetPlacementMode(true,Furnishing.Plant);
        Check(room.Hit(pot)=="pat" && room.PieceAt(pot)==Furnishing.Plant,"edit uses selected furniture");
        room.SetPlacementMode(false,Furnishing.Plant);
        Check(room.Hit(pot)=="water","foreground restored after edit");
        design.Offsets[Furnishing.Desk]=new Vector(261,19);
        room.SetFurniture(design);
        Check(room.Hit(new Point(292,246))=="water","topmost visible furnishing wins");
        design.Offsets[Furnishing.Plant]=default(Vector);
        room.SetFurniture(design);
        Check(room.Hit(new Point(292,246))=="study","drawer covers boots");
        design.Offsets[Furnishing.Desk]=default(Vector);
        room.SetFurniture(design);
        Check(room.Hit(pot)=="pat","pet returns to the front");
    }

    internal static void Run(string output)
    {
        Check(Profile.Home==Environment.GetEnvironmentVariable("XIAOBA_TEST_PROFILE") &&
            !Directory.EnumerateFileSystemEntries(Profile.Home).Any(),"isolated layout profile");
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        var art=Animation.Load();
        CheckForeground(art);
        Func<CompanionWindow> open=()=>new CompanionWindow(new Companion(),art["idle"].Frames[0],
            a=>{},id=>{},ids=>{},lakeMotions:art);
        string path=Path.Combine(Profile.Home,"room-style.txt");
        var panel=open();
        var root=(Grid)panel.Content;
        Action<Button> tap=b=>b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Action<string> click=name=>tap((Button)root.FindName(name));
        Action<Furnishing> choose=item=>tap((Button)((Panel)root.FindName("FurniturePicker")).Children[(int)item]);
        Action<string> shot=name=>RuntimeChecks.Render(root,620,670,output,name);
        click("RoomTab");
        var scene=(RoomScene)((Viewbox)root.FindName("RoomFrame")).Child;
        var desk=new Point(95,153);
        int stars=new RoomJournal().Stars;
        click("RoomTimes");
        Check(!scene.PressFurniture(desk),"timer menu suspends moving items immediately");
        click("RoomChoiceClose");
        Check(scene.PressFurniture(desk),"start casual room drag");
        scene.MoveFurniture(new Point(159,178));
        Check(scene.DraggingFurniture && scene.CancelFurniture() && scene.StudyX==146 &&
            !panel.HasDraft,"cancel before release");
        Drag(scene,desk,new Vector(1,-1));
        Check(scene.Activity=="study" && !panel.HasDraft,"mouse jitter is a click");
        var heldPoint=new Point(150,180);
        Check(scene.PressFurniture(heldPoint),"press desk during approach");
        scene.Advance(2.5);
        Check(scene.Hit(heldPoint)=="pat","pet now in front of desk");
        scene.FinishFurniture(heldPoint);
        Check(scene.Pats==0 && !new RoomJournal().Days.First().Pat,"release respects press target");
        Drag(scene,desk,new Vector(50,12));
        Check(scene.EditingLayout && scene.StudyX==196 && panel.HasDraft && !File.Exists(path),
            "drop opens one unsaved draft");
        Check(((Viewbox)root.FindName("RoomFrame")).IsHitTestVisible,"editor accepts captured input");
        click("RoomUndo");
        Check(scene.StudyX==146 && !panel.HasDraft,"one drag is one undo");
        choose(Furnishing.Bed);
        Drag(scene,new Point(510,185),new Vector(-388,-14));
        choose(Furnishing.Desk);
        Drag(scene,desk,new Vector(385,2));
        Check(scene.SeatX("nap")==87 && scene.SeatY("nap")==255 && scene.StudyX==531,
            "swap sides using the item picker");
        choose(Furnishing.Plant);
        Drag(scene,new Point(398,234),new Vector(-177,14));
        choose(Furnishing.Tank);
        Drag(scene,new Point(500,98),new Vector(-230,-12));
        choose(Furnishing.Lamp);
        Drag(scene,new Point(580,70),new Vector(-401,-10));
        choose(Furnishing.Rug);
        Drag(scene,new Point(297,270),new Vector(30,-8));
        choose(Furnishing.Tea);
        Drag(scene,new Point(218,148),new Vector(102,0));
        var positioned=scene.Arrangement.Offsets;
        for (int i=0;i<7;i++) Check(positioned[(Furnishing)i]!=default(Vector),"relocated "+(Furnishing)i);
        Check(scene.Hit(new Point(493,154))=="study" && scene.Hit(new Point(100,184))=="nap" &&
            scene.Hit(new Point(265,90))=="garden" && scene.Hit(new Point(176,60))=="light" &&
            scene.Hit(new Point(220,236))=="water","clicks follow the artwork");
        Check(!scene.HitTank(new Point(500,100)) && !scene.HitDesk(desk),"old hotspots removed");
        choose(Furnishing.Tank);
        panel.Refresh(DateTime.Today.AddHours(10).ToUniversalTime());
        scene.Advance(.3);
        shot("room-layout");
        Check(((Button)root.FindName("TryPiece")).ActualHeight>=22,"preview action is accessible");
        click("TryPiece");
        Settle(scene);
        Check(scene.Activity=="watchfish" && Math.Abs(scene.Position-266)<.01,"preview walks to relocated tank");
        scene.Advance(2);
        shot("room-watch");
        choose(Furnishing.Bed); click("TryPiece"); Settle(scene); scene.Advance(2);
        Check(scene.Hit(new Point(141,166))=="pat","sleep touch target on moved bed");
        shot("room-rearranged-bed");
        click("LayoutReset");
        Check(scene.Arrangement.Offsets.IsEmpty,"clear all positions");
        click("RoomUndo");
        Check(positioned.Equals(scene.Arrangement.Offsets),"undo layout reset");
        choose(Furnishing.Desk);
        click("PieceReset");
        Check(scene.StudyX==146 && scene.SeatX("nap")==87,"reset just one piece");
        click("RoomUndo");
        click("BackHome"); click("RoomTab");
        Check(scene.EditingLayout && positioned.Equals(scene.Arrangement.Offsets),"keep draft between tabs");
        click("RoomSave");
        Check(positioned.Equals(new RoomStyle().Saved.Offsets) && !panel.HasDraft &&
            new RoomJournal().Stars==stars,"save coordinates without interaction rewards");
        panel.Close();

        panel=open(); root=(Grid)panel.Content;
        click("RoomTab");
        scene=(RoomScene)((Viewbox)root.FindName("RoomFrame")).Child;
        Check(positioned.Equals(scene.Arrangement.Offsets),"reopen saved positions");
        click("RoomFloat");
        Check(!scene.PressFurniture(new Point(450,180)),"floating mode cannot drag furniture");
        click("FloatExpand");
        click("RoomDecor"); click("DesignTab1");
        choose(Furnishing.Plant);
        Drag(scene,new Point(220,230),new Vector(-4000,4000));
        Check(scene.Arrangement.Offsets[Furnishing.Plant]==new Vector(-350,34),"clamp release outside room");
        click("RoomCancel");
        Check(positioned.Equals(scene.Arrangement.Offsets) && !panel.HasDraft,"cancel restores all furniture");
        panel.Close();
        var d=new RoomDesign();
        for (int i=0;i<RoomBounds.Count;i++)
        {
            var item=(Furnishing)i;
            foreach (double side in new double[]{-1,1})
            {
                d.Offsets[item]=RoomBounds.Clamp(d,item,new Vector(side*5000,side*5000));
                scene.SetFurniture(d);
                string action=RoomBounds.Actions[i];
                Check(RoomBounds.Valid(d) && scene.SeatX(action)>=55 && scene.SeatX(action)<=545 &&
                    scene.SeatY(action)>=200 && scene.SeatY(action)<=292,"safe stand point "+item+" "+side);
            }
        }
        scene.Configure(12,0,0,true,false);
        scene.VisitAfterMove(Furnishing.Bed);
        scene.Advance(1.7);
        Check(scene.Activity=="nap","automatic inspection after rearranging");
        scene.Advance(20);
        scene.VisitAfterMove(Furnishing.Desk);
        scene.Act("tea");
        scene.Advance(12); scene.Advance(1.8);
        Check(scene.Resting,"manual choice cancels automatic furniture visit");
        scene.VisitAfterMove(Furnishing.Tank);
        scene.Configure(12,0,0,true,true);
        scene.Advance(2);
        Check(scene.Activity=="study","focus cancels a planned visit");
        scene.Configure(12,0,0,false,false);
        scene.Advance(15);
        d.Offsets[Furnishing.Plant]=new Vector(-350,-39);
        scene.SetFurniture(d);
        scene.SetVisitDays(7);
        scene.ShowRibbon(true);
        scene.Act("tend");
        Settle(scene);
        scene.Advance(2);
        RuntimeChecks.Render(scene,600,300,output,"room-ribbon-tend");
        scene.Advance(10);
        double y=scene.FootY;
        scene.Act("play");
        Check(y<220 && scene.FootY==y,"game begins at the previous foot position");
        scene.Advance(.35);
        Check(scene.FootY>y && scene.FootY<269,"game approach");
        scene.Advance(.5);
        Check(scene.FootY==269,"arrive before the first toss");
        scene.EndGame();
        scene.Act("rugrest");
        Settle(scene);
        scene.Advance(2.7);
        RuntimeChecks.Render(scene,600,300,output,"room-ribbon-rug");
        double angle,drop,sink;
        PetActivity.VisitHead("rugrest",2.7,out angle,out drop,out sink);
        Check(sink>14 && sink+drop>16,"bow descends with the head");
        Console.WriteLine("PASS seven objects and two-dimensional movement");
    }
}
