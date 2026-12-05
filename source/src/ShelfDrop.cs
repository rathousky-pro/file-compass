using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
namespace FileCompass {
 internal static class ShelfDrop {
  internal static DragDropEffects Effect(IDataObject data,DragDropEffects allowed){if(!data.GetDataPresent(DataFormats.FileDrop))return DragDropEffects.None;return(allowed&DragDropEffects.Copy)!=0?DragDropEffects.Copy:(allowed&DragDropEffects.Link)!=0?DragDropEffects.Link:DragDropEffects.None;}
 }
 public partial class MainWindow {
  internal string ChooseShelf(){var shelves=FileBasket.Data().Shelves;if(shelves.Count==0)return "default";if(shelves.Count==1)return shelves[0].Id;
   var dialog=new Window();CopyUi.Style(dialog,this,L.Text("shelf.choose"),480);var root=SettingsUx.Frame(dialog,L.Text("shelf.choose"),out var actions);var list=new ListBox{ItemsSource=shelves,DisplayMemberPath="Name",MinHeight=140,Margin=new Thickness(18),SelectedItem=shelves.FirstOrDefault(x=>x.Id==FileBasket.Active)??shelves[0]};root.Children.Add(list);var cancel=CopyUi.Button(L.Text("action.cancel"),()=>dialog.DialogResult=false);cancel.IsCancel=true;actions.Children.Add(cancel);var add=CopyUi.Button(L.Text("projection.addToBasket"),()=>{if(list.SelectedItem!=null)dialog.DialogResult=true;});FluentTheme.Primary(add);actions.Children.Add(add);return dialog.ShowDialog()==true?((Shelf)list.SelectedItem).Id:null;
  }
  internal void AddShelfReferences(string[] paths,string targetId=null){if(paths==null||paths.Length==0)return;targetId=targetId??ChooseShelf();if(targetId==null)return;try{FileBasket.Add(paths,targetId);FileBasket.Active=targetId;if(bottomShelves!=null)bottomShelves.IsExpanded=true;RefreshBottomShelves(true);foreach(var panel in new[]{left,right})if(panel.Projection?.Kind=="Basket")panel.Refresh();}catch(Exception ex){MessageBox.Show(this,ex.Message,L.Text("shelf.title"));}}
  internal void AttachShelfDrop(FrameworkElement element,string targetId=null,Action refresh=null){element.AllowDrop=true;element.DragOver+=delegate(object sender,DragEventArgs e){e.Effects=ShelfDrop.Effect(e.Data,e.AllowedEffects);e.Handled=true;};element.Drop+=delegate(object sender,DragEventArgs e){e.Handled=true;if(ShelfDrop.Effect(e.Data,e.AllowedEffects)==DragDropEffects.None)return;if(e.Data.GetData(DataFormats.FileDrop) is string[] paths){AddShelfReferences(paths,targetId);refresh?.Invoke();e.Effects=ShelfDrop.Effect(e.Data,e.AllowedEffects);}};}
 }
}
