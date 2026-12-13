#if APP_TESTS
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace FileCompass {
 internal static class WhiteThemeTests {
  static void Open(Window w) { w.WindowStartupLocation=WindowStartupLocation.Manual;w.Left=-18000;w.Top=-18000;w.ShowActivated=false;w.ShowInTaskbar=false;w.Show();Pump(w); }
  static void Pump(Window w) { NavigationTests.Wait(Task.Delay(150));w.UpdateLayout(); }
  static Color ColorOf(Brush brush) { return ((SolidColorBrush)brush).Color; }
  internal static int Run(string root) {
   Directory.CreateDirectory(root);var windows=new List<Window>();var checks=new List<string>();string mode=AppearanceTheme.Mode,palette=FluentColors.Current.Id;
   Action<bool,string> check=(ok,message)=>{if(!ok)throw new Exception(message);checks.Add(message);};
   try {
    check(new ProgramSettings().ColorTheme=="White"&&ProgramSettings.Load(Path.Combine(root,"missing-settings.xml")).ColorTheme=="White","fresh and missing settings default to Pure White");
    SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
    FluentTheme.Ensure();L.ChangeLanguage("cs");FluentColors.Select("azure");AppearanceTheme.Apply("White");
    var settings=new ProgramSettings{AutoRefresh=false,ColorTheme="White"};settings.Save();check(ProgramSettings.Load().ColorTheme=="White","white mode survives settings save and reload");
    string files=Directory.CreateDirectory(Path.Combine(root,"Ukázkové soubory")).FullName;
    File.WriteAllText(Path.Combine(files,"Poznámky.txt"),"File Compass – čistě bílý režim\nUkázka souboru pro náhled.");
    File.WriteAllText(Path.Combine(files,"Nastavení.json"),"{\"name\":\"File Compass\",\"theme\":\"white\"}");
    for(int i=0;i<5;i++)File.WriteAllText(Path.Combine(files,"Dokument "+(i+1)+".txt"),new string('x',2000*(i+1)));
    var image=new DrawingVisual();using(var dc=image.RenderOpen()){dc.DrawRectangle(Brushes.WhiteSmoke,null,new Rect(0,0,800,500));dc.DrawRoundedRectangle(Brushes.SteelBlue,null,new Rect(75,70,650,360),20,20);dc.DrawEllipse(Brushes.White,null,new Point(400,250),110,110);}
    var bitmap=new RenderTargetBitmap(800,500,96,96,PixelFormats.Pbgra32);bitmap.Render(image);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));string photo=Path.Combine(files,"Ukázka.png");using(var stream=File.Create(photo))png.Save(stream);
    var main=new MainWindow(files,settings){Width=1380,Height=880};windows.Add(main);Open(main);NavigationTests.WaitPanels(main);Pump(main);
    var windowColor=Color.FromRgb(245,246,248);var paperColor=Color.FromRgb(253,253,254);
    check(ColorOf(CompactTheme.Chrome)==windowColor&&ColorOf(CompactTheme.WhiteSurface)==paperColor&&ColorOf(CompactTheme.ToolbarSurface)==windowColor,"white mode separates cool grey window chrome from near-white working surfaces");
    check(ColorOf(CompactTheme.ControlLine)==Color.FromRgb(201,209,221)&&ColorOf(CompactTheme.Line)==Color.FromRgb(224,228,235),"control outlines are distinct from quiet surface separators");
    var panels=FluentUiTests.Children<FilePanel>(main).ToArray();check(panels.Length==2&&panels.All(p=>p.BorderThickness.Left==1),"both file panels use thin borders");
    check(!WindowGlass.Enabled(main),"white mode disables tinted acrylic");NextStageTests.Draw(main,Path.Combine(root,"01-panels.png"));
    var entry=new Entry{FullPath=photo,Name=Path.GetFileName(photo),Bytes=new FileInfo(photo).Length};
    var copy=new CopySetupDialog(main,new[]{entry},files,new string[0],false,settings);windows.Add(copy);Open(copy);
    string expectedDestination=files.TrimEnd('\\')+"\\";
    var destination=FluentUiTests.Children<ComboBox>(copy).FirstOrDefault(x=>x.IsEditable&&x.Text==expectedDestination);
    check(destination!=null,"editable copy destination retains its initialized path after styling");
    AppearanceTheme.Apply("Dark");Pump(copy);AppearanceTheme.Apply("White");Pump(copy);
    var editableDestination=(TextBox)destination.Template.FindName("PART_EditableTextBox",destination);
    check(destination.Text==expectedDestination&&editableDestination.Text==expectedDestination&&destination.BorderThickness==new Thickness(1),"changing appearance preserves the model and visible destination text and restores thin input outlines");
    NextStageTests.Draw(copy,Path.Combine(root,"02-copy-setup.png"));
    using(var control=new CopyControl()) {
     var progress=new CopyProgressDialog(main,control);windows.Add(progress);progress.Update(new CopyUpdate{Phase="Kopírování",Source=photo,Target=Path.Combine(files,"Archiv","Ukázka.png"),FileDone=65,FileTotal=100,TotalDone=650,TotalBytes=1000,Completed=3,TotalFiles=8,BytesPerSecond=135*1048576,RemainingSeconds=12});Open(progress);NextStageTests.Draw(progress,Path.Combine(root,"03-copy-progress.png"));progress.Close();windows.Remove(progress);
    }
    var pack=new ArchivePackDialog(main,8,Path.Combine(files,"Dokumenty.zip"));windows.Add(pack);Open(pack);
    var archiveFormats=FluentUiTests.Children<ComboBox>(pack).Single(x=>x.Items.Contains("7-ZIP"));
    FluentUiTests.Children<RadioButton>(pack).Single(x=>Convert.ToString(x.Content)=="7-ZIP").IsChecked=true;
    check(Convert.ToString(archiveFormats.SelectedItem)=="7-ZIP"&&FluentUiTests.Children<TextBox>(pack).Any(x=>x.Text.EndsWith(".7z",StringComparison.OrdinalIgnoreCase)),"archive format segment updates the selected format and filename extension");
    FluentUiTests.Children<RadioButton>(pack).Single(x=>Convert.ToString(x.Content)=="TAR").IsChecked=true;
    check(!FluentUiTests.Children<ComboBox>(pack).Single(x=>x.Items.Count==10&&x.Items[0] is int).IsEnabled,"TAR segment disables unsupported compression levels");
    FluentUiTests.Children<RadioButton>(pack).Single(x=>Convert.ToString(x.Content)=="ZIP").IsChecked=true;Pump(pack);NextStageTests.Draw(pack,Path.Combine(root,"04-compression.png"));
    foreach(var choiceMode in new[]{"Light","Dark","White"}){
     AppearanceTheme.Apply(choiceMode);Pump(pack);
     var selected=FluentUiTests.Children<RadioButton>(pack).Single(r=>Convert.ToString(r.Content)=="ZIP");
     var groupFrame=(Border)((WrapPanel)selected.Parent).Parent;
     check(groupFrame.BorderThickness==new Thickness(0) && groupFrame.BorderBrush==null,choiceMode+" format choices have no outer border");
     var segment=(Border)selected.Template.FindName("Segment",selected);
     var caption=(ContentPresenter)selected.Template.FindName("Caption",selected);
     check(ColorOf(segment.Background)==FluentColors.ActionAccent.Color && ColorOf(System.Windows.Documents.TextElement.GetForeground(caption))==Colors.White,choiceMode+" selected format has accent fill and white text");
     NextStageTests.Draw(pack,Path.Combine(root,"compression-"+choiceMode+".png"));
    }
    var analyzer=new DiskAnalyzerWindow(main,files,null,true);windows.Add(analyzer);Open(analyzer);NavigationTests.Wait(analyzer.ScanTask);Pump(analyzer);check(analyzer.Result.Root.Files==8,"disk analyzer keeps its scan results in white mode");NextStageTests.Draw(analyzer,Path.Combine(root,"05-disk-analyzer.png"));analyzer.Close();windows.Remove(analyzer);
    pack.Close();windows.Remove(pack);copy.Close();windows.Remove(copy);
    var converter=new MediaConverterWindow(main,new[]{photo},files,true,delegate{},delegate{});windows.Add(converter);Open(converter);NavigationTests.Wait(converter.AnalysisTask);converter.ImageFormat.SelectedItem="JPEG";Pump(converter);
    var modeTab=(TabItem)converter.Mode.Items[0];var modeFrame=(Border)modeTab.Template.FindName("TabFrame",modeTab);var modeCaption=(ContentPresenter)modeTab.Template.FindName("TabCaption",modeTab);
    check(ColorOf(modeFrame.Background)==FluentColors.ActionAccent.Color&&ColorOf(System.Windows.Documents.TextElement.GetForeground(modeCaption))==Colors.White,"selected media mode is filled with the accent and has a white caption");
    NextStageTests.Draw(converter,Path.Combine(root,"10-image-converter.png"));
    string savedFolder=converter.Folder.Text;converter.quality.Text="85";converter.SetConverterDetails(true);Pump(converter);
    check(converter.ConverterDetailsVisible&&converter.ConverterForm.IsVisible&&converter.Folder.Text==savedFolder&&converter.ImageOptions().Quality==85,"More reveals left navigation and details without resetting quick settings");
    NextStageTests.Draw(converter,Path.Combine(root,"13-image-details.png"));converter.SetConverterDetails(false);Pump(converter);
    check(converter.ConverterFilesPage.IsVisible&&converter.Folder.Text==savedFolder&&converter.ImageOptions().Quality==85,"returning to files preserves detail values");
    var converterMore=FluentUiTests.Children<Button>(converter).Single(x=>System.Windows.Automation.AutomationProperties.GetAutomationId(x)=="CleanMore");converterMore.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
    converter.Mode.SelectedIndex=1;Pump(converter);NextStageTests.Draw(converter,Path.Combine(root,"11-audio-converter.png"));converter.SetConverterDetails(true);Pump(converter);NextStageTests.Draw(converter,Path.Combine(root,"14-audio-details.png"));converter.Close();windows.Remove(converter);
    var rename=new BatchRenameWindow(main,new[]{photo},delegate{});windows.Add(rename);Open(rename);NavigationTests.Wait(rename.PreviewTask);Pump(rename);NextStageTests.Draw(rename,Path.Combine(root,"12-batch-rename.png"));rename.Close();windows.Remove(rename);
    var panel=panels.First();panel.List.SelectedItem=panel.List.Items.Cast<Entry>().First(x=>x.FullPath==photo);var preview=main.PreviewInOtherPanel(panel);NavigationTests.Wait(preview.LoadingTask);NavigationTests.Wait(preview.MetadataLoadingTask);Pump(main);NextStageTests.Draw(main,Path.Combine(root,"06-file-preview.png"));
    foreach(string id in new[]{"ruby","forest","indigo"}) {FluentColors.Select(id);Pump(main);check(ColorOf(CompactTheme.Chrome)==windowColor&&ColorOf(CompactTheme.WhiteSurface)==paperColor,"accent "+id+" leaves neutral surface hierarchy unchanged");check(ColorOf(FluentTheme.Accent)==(Color)ColorConverter.ConvertFromString(FluentColors.Current.Accent),"accent "+id+" updates existing accent brushes");}
    check(FluentColors.TitleSurface.Color!=windowColor&&FluentColors.TitleSurface.Color.R>220&&FluentColors.TitleSurface.Color.G>220&&FluentColors.TitleSurface.Color.B>220,"title band uses a restrained palette tint while working surfaces remain neutral");
    NextStageTests.Draw(main,Path.Combine(root,"07-purple-preview.png"));
    var coloredCopy=new CopySetupDialog(main,new[]{entry},files,new string[0],false,settings);windows.Add(coloredCopy);Open(coloredCopy);
    var selectedRule=FluentUiTests.Children<RadioButton>(coloredCopy).First(r=>r.IsChecked==true&&r.Template.FindName("Caption",r)!=null);
    var ruleCaption=(ContentPresenter)selectedRule.Template.FindName("Caption",selectedRule);var ruleFrame=(Border)selectedRule.Template.FindName("Frame",selectedRule);
    check(ColorOf(System.Windows.Documents.TextElement.GetForeground(ruleCaption))==Colors.White&&ColorOf(ruleFrame.Background)==ColorOf(FluentTheme.Accent),"selected copy policy uses the chosen accent and a white caption");
    NextStageTests.Draw(coloredCopy,Path.Combine(root,"09-purple-copy.png"));coloredCopy.Close();windows.Remove(coloredCopy);
    var config=new ConfigurationDialog(main);windows.Add(config);Open(config);var choice=FluentUiTests.Children<ComboBox>(config).Single(x=>System.Windows.Automation.AutomationProperties.GetAutomationId(x)=="AppearanceMode");check(choice.SelectedIndex==2&&choice.Items.Count==3,"appearance settings expose the saved white mode alongside light and dark");NextStageTests.Draw(config,Path.Combine(root,"08-settings.png"));config.Close();windows.Remove(config);
    AppearanceTheme.Apply("Dark");check(AppearanceTheme.IsDark&&ColorOf(CompactTheme.Chrome)!=Colors.White,"dark mode remains available");AppearanceTheme.Apply("Light");check(!AppearanceTheme.IsWhite&&ColorOf(CompactTheme.Chrome)!=Colors.White,"previous light mode remains available");AppearanceTheme.Apply("White");Pump(main);check(panels.All(p=>p.BorderThickness.Left==1),"switching back restores thin white-mode panel borders");
    File.WriteAllLines(Path.Combine(root,"result.txt"),checks.Concat(new[]{"PASS: "+checks.Count+" checks"}));return 0;
   } catch(Exception ex) {File.WriteAllLines(Path.Combine(root,"result.txt"),checks.Concat(new[]{"FAIL: "+ex}));return 1;}
   finally {foreach(var w in windows.ToArray())w.Close();FluentColors.Select(palette);AppearanceTheme.Apply(mode);}
  }
 }
}
#endif
