#if APP_TESTS
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
namespace FileCompass {
 internal static class MediaLayoutTests {
  internal static int Run(string root) {
   Directory.CreateDirectory(root);var log=new List<string>();MediaConverterWindow window=null;string language=L.Language,theme=AppearanceTheme.Mode;int checks=0;
   Action<bool,string> check=(ok,message)=>{if(!ok)throw new Exception(message);checks++;log.Add(message);};
   try {
    FluentTheme.Ensure();AppearanceTheme.Apply("White");
    foreach(string locale in new[]{"cs","en","de"}) {
     L.ChangeLanguage(locale);window=new MediaConverterWindow(null,new string[0],root,true,delegate{},delegate{}){Left=-18000,Top=-18000,ShowActivated=false,ShowInTaskbar=false};window.Show();NavigationTests.Wait(window.AnalysisTask);
     foreach(var size in new[]{new Size(800,560),new Size(1080,900)})foreach(int mode in new[]{0,1}) {
      window.Width=size.Width;window.Height=size.Height;window.Mode.SelectedIndex=mode;window.SetConverterDetails(false);NavigationTests.Wait(Task.Delay(100));window.UpdateLayout();string label=locale+" / "+size+" / "+mode;
      var grid=FluentUiTests.Children<DataGrid>(window).Single();check(window.ConverterFilesPage.IsVisible&&grid.ActualWidth>400&&grid.ActualHeight>=90,label+": files and quick settings retain a usable dominant list; grid="+grid.ActualWidth+"x"+grid.ActualHeight);
      check(window.Start.TranslatePoint(new Point(0,window.Start.ActualHeight),window).Y<window.ActualHeight&&window.Start.TranslatePoint(new Point(window.Start.ActualWidth,0),window).X<window.ActualWidth,label+": pinned primary action stays inside the window");
      check(FluentUiTests.Children<RadioButton>(window).Where(x=>x.IsVisible).All(x=>x.TranslatePoint(new Point(x.ActualWidth,0),window).X<=window.ActualWidth-15),label+": segmented choices wrap inside the viewport");
      string destination=window.Folder.Text;window.SetConverterDetails(true);NavigationTests.Wait(Task.Delay(60));window.UpdateLayout();
      check(window.ConverterDetailsVisible&&window.ConverterForm.IsVisible&&!grid.IsVisible&&window.Folder.Text==destination,label+": More opens left navigation and a separate details page without resetting destination");
      if(locale=="en"&&size.Width==1080)NextStageTests.Draw(window,Path.Combine(root,locale+"-details-"+mode+".png"));
      window.SetConverterDetails(false);NavigationTests.Wait(Task.Delay(60));window.UpdateLayout();
      check(grid.ActualHeight>=64&&grid.Columns.Sum(x=>x.ActualWidth)<grid.ActualWidth-12,label+": returning to files retains bounded columns and usable rows");
      if(locale=="en"&&size.Width==1080||locale=="cs"&&size.Width==800)NextStageTests.Draw(window,Path.Combine(root,locale+"-"+(int)size.Width+"-"+mode+".png"));
     }
     window.Close();window=null;
    }
    log.Add("PASS: "+checks+" checks across 12 language, size and mode combinations");return 0;
   }catch(Exception ex){if(window!=null)NextStageTests.Draw(window,Path.Combine(root,"failure.png"));log.Add("FAIL: "+ex);return 1;}
   finally{if(window!=null)window.Close();L.ChangeLanguage(language);AppearanceTheme.Apply(theme);File.WriteAllLines(Path.Combine(root,"result.txt"),log);}
  }
 }
}
#endif
