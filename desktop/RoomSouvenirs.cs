using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace XiaobaDesktop
{
    [Flags]
    internal enum Souvenir { None=0, Chime=1, Boat=2, Crown=4 }

    // This file only describes what is on display. A move from another PC
    // or a reset cannot give the room credit for a single extra day.
    internal sealed class RoomSouvenirs
    {
        private static readonly string FileName=Path.Combine(Profile.Home,"room-souvenir.txt");
        private string snapshot;
        private Souvenir choice;
        internal bool Unavailable { get; private set; }
        internal static readonly Souvenir[] Items={Souvenir.Chime,Souvenir.Boat,Souvenir.Crown};
        internal static int Day(Souvenir item)
        {
            return item==Souvenir.Chime ? 30 : item==Souvenir.Boat ? 60 : item==Souvenir.Crown ? 100 : Int32.MaxValue;
        }

        internal RoomSouvenirs()
        {
            try
            {
                snapshot=AssistantOptions.ReadSmall(FileName,5);
                if (snapshot==null) return;
                if (snapshot.Length!=5 || snapshot[0]!='1' || snapshot[1]!='|') throw new IOException();
                for (int i=0;i<Items.Length;i++)
                {
                    if (snapshot[2+i]=='1') choice|=Items[i];
                    else if (snapshot[2+i]!='0') throw new IOException();
                }
            }
            catch (IOException) { Unavailable=true; }
            catch (UnauthorizedAccessException) { Unavailable=true; }
        }

        internal static Souvenir Unlocked(Souvenir shown,int days)
        {
            foreach (var item in Items) if (days<Day(item)) shown&=~item;
            return shown;
        }

        internal Souvenir Visible(int days) { return Unavailable ? Souvenir.None : Unlocked(choice,days); }

        internal bool Toggle(Souvenir item,int days)
        {
            return Array.IndexOf(Items,item)>=0 && days>=Day(item) && Save(choice^item,false);
        }

        internal bool Reset() { return Save(Souvenir.None,true); }

        private bool Save(Souvenir next,bool reset)
        {
            if (Unavailable) return false;
            try
            {
                if (AssistantOptions.ReadSmall(FileName,5)!=snapshot) return false;
                string text=null;
                if (reset)
                {
                    if (snapshot!=null) File.Delete(FileName);
                }
                else
                {
                    text="1|";
                    foreach (var item in Items) text+=(next&item)!=0 ? "1" : "0";
                    Messages.WriteSetting(FileName,text);
                }
                choice=next;
                snapshot=text;
                return true;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }
    }

    internal sealed partial class RoomScene
    {
        private readonly Image chime=Ornament(39,86), boat=Ornament(56,47), crown=Ornament(28,17);
        internal Souvenir OnDisplay { get; private set; }

        private static Image Ornament(double width,double height)
        {
            return new Image { Width=width,Height=height,Stretch=Stretch.Fill,IsHitTestVisible=false,
                HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,
                Visibility=Visibility.Collapsed };
        }

        private void InitSouvenirs()
        {
            SetLeft(chime,214); SetTop(chime,22);
            SetLeft(boat,321); SetTop(boat,117);
            Children.Add(chime);
            Children.Add(boat);
            crown.RenderTransform=new MatrixTransform();
        }

        internal void Display(RoomSouvenirs saved) { PlaceSouvenirs(saved.Visible(visitDays)); }

        // A still, detached scene. No visit, activity, timing or save callback
        // is connected to the preview. Only this copy may show a locked item.
        internal void PreviewSouvenirs(Viewbox frame,RoomSouvenirs saved,Souvenir item,int rug,int level,int growth)
        {
            // Reuse the rasterized layers as the user switches between items.
            var copy=frame.Child as RoomScene;
            if (copy==null)
            {
                copy=new RoomScene(motions,null) { IsHitTestVisible=false };
                frame.Child=copy;
            }
            if (copy==this) return;
            copy.SetFurniture(arrangement);
            copy.SetOutfit(wardrobe==null ? 0 : wardrobe.Id);
            copy.tank.SetFish(displayedFish);
            copy.Configure(new[]{8,12,18,21}[Period],rug,level,false,false);
            copy.SetGrowth(growth);
            copy.SetVisitDays(visitDays);
            copy.ShowRibbon(wearingRibbon);
            copy.PlaceSouvenirs(saved.Visible(visitDays)|item);
        }

        private void PlaceSouvenirs(Souvenir next)
        {
            if (next==OnDisplay) return;
            OnDisplay=next;
            if ((next&Souvenir.Chime)!=0 && chime.Source==null) chime.Source=SouvenirArt.WindChime();
            if ((next&Souvenir.Boat)!=0 && boat.Source==null) boat.Source=SouvenirArt.MoonBoat();
            if ((next&Souvenir.Crown)!=0 && crown.Source==null) crown.Source=SouvenirArt.Tiara();
            chime.Visibility=(next&Souvenir.Chime)!=0 ? Visibility.Visible : Visibility.Collapsed;
            boat.Visibility=(next&Souvenir.Boat)!=0 ? Visibility.Visible : Visibility.Collapsed;
            DrawKeepsakes();
        }
    }
}
