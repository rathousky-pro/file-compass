using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace FileCompass
{
    public partial class MainWindow
    {
        readonly System.Collections.Generic.List<Image> toolbarImages = new System.Collections.Generic.List<Image>();
        void ChooseToolbarTheme()
        {
            var dialog = new ToolbarThemeDialog(this);
            if (dialog.ShowDialog() == true)
                ApplyToolbarTheme(dialog.SelectedTheme);
        }
        internal void ApplyToolbarTheme(ToolbarTheme theme)
        { foreach (var icon in toolbarImages) icon.Source = DesktopIcons.ToolbarDrawing((string)icon.Tag, theme); }
        internal void RefreshCleanToolbar() { ApplyToolbarTheme(ToolbarThemeSettings.Current); UpdateViewToolbarControls(); ApplyToolbarTileSizes(); }
        readonly TextBox commandLine = new TextBox { Height = 24, VerticalContentAlignment = VerticalAlignment.Center, BorderBrush = CompactTheme.Line, BorderThickness = new Thickness(1) };
        readonly TextBlock commandPrompt = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 4, 0), TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 500 };

        void AddChrome(DockPanel root, StackPanel bottom)
        {
            var top = new StackPanel { Tag="main-toolbar-area", Background = CompactTheme.Chrome };
            bottom.Tag="main-bottom-area";
            DockPanel.SetDock(top, Dock.Top); root.Children.Insert(0, top);
            var menuRow = fluentLegacyMenu = new DockPanel { Tag="main-menu-area" };
            var help = new Menu { Tag="main-menu-area", Background = CompactTheme.Chrome };
            var helpItem = new MenuItem { Header = L.Text("action.help"), Height = 28 }; help.Items.Add(helpItem);
            AddMenu(helpItem, L.Text("help.open"), delegate { HelpService.Open(this); }, "F1");
            helpItem.Items.Add(new Separator());
            AddMenu(helpItem, L.Text("app.aboutMenu"), delegate { new AboutWindow(this).ShowDialog(); });
            DockPanel.SetDock(help, Dock.Right); menuRow.Children.Add(help);
            var menus = new Menu { Tag="main-menu-area", Background = CompactTheme.Chrome, Height = 30 };
            var file = MenuRoot(menus, L.Text("menu.file"));
            AddMenu(file, L.Text("action.properties"), ShowProperties, "Alt+Enter"); AddMenu(file, L.Text("action.openWith"), OpenWith); AddMenu(file, L.Text("action.changeAttributes"), ChangeAttributes); file.Items.Add(new Separator());
            AddArchiveMenu(file, L.Text("action.compress"), CreateArchive, "Alt+F5", "pack");
            AddArchiveMenu(file, L.Text("action.extract"), ExtractArchives, "Alt+F9", "unpack");
            AddArchiveMenu(file, L.Text("action.testArchive"), TestArchives, "Alt+Shift+F9", "archive-test");
            file.Items.Add(new Separator());
            AddMenu(file, L.Text("action.compareFiles"), CompareFilesByContent, "Ctrl+Shift+D");
            AddMenu(file, L.Text("action.createChecksums"), CreateChecksumsDialog);
            AddMenu(file, L.Text("action.verifyChecksums"), delegate { VerifyChecksumsDialog(); });
            file.Items.Add(new Separator());
            AddMenu(file, L.Text("menu.view"), delegate { active.ViewSelected(); }, "F3"); AddMenu(file, L.Text("action.edit"), EditSelected, "F4"); AddMenu(file,L.Text("codeEditor.external"),EditExternalSelected,"Shift+F4");
            AddMenu(file, L.Text("action.copy"), delegate { Transfer(false); }, "F5"); AddMenu(file, L.Text("action.move"), delegate { Transfer(true); }, "F6");
            AddMenu(file, L.Text("action.newFolder"), NewFolder, "F7"); AddMenu(file, L.Text("action.rename"), Rename, "Shift+F6");
            AddMenu(file,L.Text("codeEditor.new"),NewTextFile,"F2 / Ctrl+N");
            AddMenu(file, L.Text("action.batchRename"), MultiRename, "Ctrl+M");
            AddMenu(file, L.Text("tags.edit"), EditTags);
            AddMenu(file, L.Text("parts.split"), SplitSelectedFile); AddMenu(file, L.Text("parts.combine"), CombineSelectedFiles);
            AddMenu(file, L.Text("action.delete"), DeleteSelected, "F8 / Delete"); file.Items.Add(new Separator()); AddMenu(file, L.Text("action.exit"), Close, "Alt+F4");
            var select = MenuRoot(menus, L.Text("menu.selection"));
            AddMenu(select, L.Text("selection.markAll"), delegate { active.MarkAll(true); }, "Ctrl+A");
            AddMenu(select, L.Text("selection.clearMarks"), delegate { active.MarkAll(false); });
            AddMenu(select, L.Text("selection.invertMarks"), delegate { active.InvertMarks(); }, "Num *");
            AddMenu(select, L.Text("selection.markByMask"), delegate { active.SelectMask(true); }, "Num +");
            AddMenu(select, L.Text("selection.unmarkByMask"), delegate { active.SelectMask(false); }, "Num −");
            AddMenu(select, L.Text("selection.markSameExtension"), delegate { active.SelectExtension(); });
            AddMenu(select, L.Text("selection.saveMarks"), delegate { active.RememberSelection(); }); AddMenu(select, L.Text("selection.restoreMarks"), delegate { active.RestoreSelection(); });
            var edit = MenuRoot(menus, L.Text("menu.edit"));
            AddMenu(edit, L.Text("action.copyToClipboard"), delegate { CopyClipboard(false); }, "Ctrl+C"); AddMenu(edit, L.Text("action.cut"), delegate { CopyClipboard(true); }, "Ctrl+X"); AddMenu(edit, L.Text("action.paste"), PasteClipboard, "Ctrl+V");
            AddMenu(edit, L.Text("clipboard.copyNames"), delegate { CopyNames(false); }, "Ctrl+Shift+N"); AddMenu(edit, L.Text("clipboard.copyFullPaths"), delegate { CopyNames(true); }, "Ctrl+Shift+C");
            AddMenu(edit, L.Text("clipboardFile.title"), PasteClipboardAsFile, "Ctrl+Shift+V"); var commands = MenuRoot(menus, L.Text("menu.commands"));
            AddMenu(commands, L.Text("action.refresh"), RefreshPanels, "Ctrl+R",true);
            AddMenu(commands, L.Text("action.parentFolder"), delegate { active.Up(); }, "Backspace");
            AddMenu(commands, L.Text("panel.swap"), SwapPanels);
            AddMenu(commands, L.Text("panel.openSameFolderInOtherPanel"), OpenSameFolder);
            AddMenu(commands, L.Text("favorites.openMenu"), ShowFavorites, "Ctrl+D");
            AddMenu(commands, L.Text("organize.quickOpen"), ShowQuickOpen, "Ctrl+P");
            AddMenu(commands,L.Text("discover.title"),ShowDiscovery,"Ctrl+Shift+F");
            AddMenu(commands, L.Text("organize.places"), TogglePlaces, "Ctrl+B");
            AddMenu(commands, L.Text("organize.manageTags"), ShowTagManager);
            AddMenu(commands, L.Text("workspace.title"), ShowWorkspaces);
            AddMenu(commands, L.Text("tags.workspace"), ShowTaggedFiles);
            AddMenu(commands, L.Text("projection.addToBasket"), AddToBasket, "Alt+A"); AddMenu(commands, L.Text("projection.basket"), ShowBasket, "Ctrl+Shift+B"); AddMenu(commands, L.Text("projection.removeFromBasket"), RemoveFromBasket);
            AddMenu(commands, L.Text("everything.title"), SearchEverything);
            AddMenu(commands, L.Text("analyzer.title"), AnalyzeFolder); AddMenu(commands, L.Text("smart.title"), ShowDiskSmart);
            AddMenu(commands, L.Text("diskUsage.title"), delegate { active.ToggleDiskUsage(); }, "Alt+Shift+Enter");
            AddMenu(commands, L.Text("tabs.new"), delegate { active.NewTab(); }, "Ctrl+T"); AddMenu(commands, L.Text("tabs.close"), delegate { active.CloseTab(active.CurrentTabIndex); }, "Ctrl+W");
            AddMenu(commands, L.Text("tabs.toggleLock"), delegate { active.LockTab(active.CurrentTabIndex); });
            AddMenu(commands, L.Text("queue.copyTitle"), ShowCopyQueue);
            AddMenu(commands,L.Text("cleanup.title"),()=>new ProjectCleanupWindow(this,active.SavedLocalFolder??active.CurrentPath).Show());
            AddMenu(commands,L.Text("queue.restoreSaved"),ShowDurableQueue);
            AddMenu(commands,L.Text("queue.saveAndExit"),SaveQueueAndExit);
            AddMenu(commands, L.Text("queue.networkCopyTitle"), delegate { ShowNetworkQueue(null); });
            AddMenu(commands, L.Text("action.findFiles"), FindFiles, "Alt+F7");
            AddMenu(commands,L.Text("duplicates.title"),FindDuplicates);
            AddMenu(commands, L.Text("action.batchRename"), MultiRename, "Ctrl+M");
            AddMenu(commands, L.Text("panelCompare.command"), CompareOpenPanels);
            AddMenu(commands, L.Text("action.compareFiles"), CompareFilesByContent, "Ctrl+Shift+D");
            AddMenu(commands, L.Text("action.compareFolders"), delegate { CompareFolders(false); }); AddMenu(commands, L.Text("action.synchronizeFolders"), delegate { CompareFolders(true); });
            var media = MenuRoot(menus,L.Text("media.menu"));
            var network = MenuRoot(menus, L.Text("connections.title"));
            AddMenu(network, L.Text("network.manageConnectionsMenu"), delegate { ManageConnections(); });
            network.Items.Add(new Separator());
            AddMenu(network, L.Text("network.openActiveSshTerminal"), OpenActiveSshTerminal);
            AddMenu(network, L.Text("network.disconnectActivePanel"), DisconnectNetwork);
            AddMenu(network, L.Text("network.mapDriveMenu"), MapNetworkDrive);
            AddMenu(network, L.Text("network.browseDevices"), delegate { active.Navigate("network:", true); });
            var display = MenuRoot(menus, L.Text("menu.view"));
            AddPanelLayoutMenu(display);
            AddMenu(display, L.Text("panel.quickPreviewOtherPanel"), ToggleQuickPreview, "Ctrl+Q");

            AddMenu(display, L.Text("tags.filter"), FilterTags);
            AddMenu(display, L.Text("projection.includeChildren"), ShowFlatView);
            AddMenu(display, L.Text("projection.normal"), delegate { if (active.CurrentPath != null) active.Navigate(active.CurrentPath, false); });
            var cancelListing = new MenuItem { Header = L.Text("projection.cancelLoading"), InputGestureText = "Esc" }; cancelListing.Click += delegate { active.CancelNavigation(); }; display.Items.Add(cancelListing);
            AddMenu(display, L.Text("panel.quickSearchFilter"), delegate { active.FocusFilter(); }, "Ctrl+F"); AddMenu(display, L.Text("panel.editPath"), delegate { active.FocusAddress(); }, "Ctrl+L");
            AddMenu(display, L.Text("panel.allFiles"), delegate { active.Refresh(); }); AddMenu(display, L.Text("panel.detailsView"), delegate { active.SetDisplay("Details"); });
            AddMenu(display,L.Text("panel.shortView"),delegate { active.SetDisplay("Short"); }); AddMenu(display,L.Text("action.preview"),delegate { active.SetDisplay("Thumbnails"); }); AddMenu(display,L.Text("panel.folderTree"),delegate { active.ToggleTree(); });
            var config = MenuRoot(menus, L.Text("menu.configuration"));
            AddMenu(config, L.Text("action.settings"), delegate { new ConfigurationDialog(this).ShowDialog(); });
            config.Items.Add(new Separator()); AddMenu(config, L.Text("settings.saveView"), SaveView);
            AddMenu(config, L.Text("history.openMenu"), ShowOperationHistory);
            var start = MenuRoot(menus, L.Text("menu.start"));
            AddMenu(start, L.Text("action.openExplorer"), OpenExplorer);
            AddMenu(start, L.Text("action.runCommandPromptHere"), OpenCommandPrompt);
            AddMenu(start, L.Text("action.runPowerShellHere"), OpenPowerShell, "Ctrl+Alt+P");
            AddReleaseTools(edit, commands, config);
            AddMediaMenu(media,file,commands);
            AddMenu(commands,L.Text("ext.title"),delegate{new ExtBrowserWindow(this).Show();});
            AddMenu(commands,L.Text("usb.devices"),ShowUsbDevices);
            OrganizeMainMenus(file, select, edit, commands, network, display);
            menuRow.Children.Add(menus); top.Children.Add(menuRow);
                        var tools = new WrapPanel { Orientation = Orientation.Horizontal };
            var view=ToolbarGroup(tools,"view");AddViewToolbarControls(view);
            Tool(view,"invert",L.Text("selection.invertMarks")+" (Num *)",delegate{active.InvertMarks();});
            Tool(view,"undo",L.Text("undoHistory.title"),ShowSafeUndo);
            var navigation=ToolbarGroup(tools,"navigation");
            var directions=new StackPanel{Orientation=Orientation.Horizontal};
            Tool(directions,"forward",L.Text("toolbar.folderLeftToRight"),delegate{OpenFolderInOtherPanel(left);});
            Tool(directions,"back",L.Text("toolbar.folderRightToLeft"),delegate{OpenFolderInOtherPanel(right);});navigation.Children.Add(directions);
            Button folderTools = null;
            folderTools = Tool(navigation,"sync",L.Text("tabCompare.toolbarHelp"),delegate
            {
                var menu = new ContextMenu { PlacementTarget=folderTools, Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom };
                AddToolbarMenuItem(menu,"action.synchronizeFolders",delegate{CompareFolders(true);});
                AddToolbarMenuItem(menu,"panelCompare.command",CompareOpenPanels);
                AddToolbarMenuItem(menu,"duplicates.title",FindDuplicates);
                folderTools.ContextMenu = menu;
                menu.IsOpen = true;
            },L.Text("tabCompare.toolbar")+" ▾");
            System.Windows.Automation.AutomationProperties.SetName(folderTools,L.Text("tabCompare.toolbar"));
            updateDirectionTools=delegate{directions.Visibility=panelLayout=="Single"?Visibility.Collapsed:Visibility.Visible;};
            var files=ToolbarGroup(tools,"files");
            toolbarPreviewButton=Tool(files,"view",L.Text("toolbar.filePreviewHelp"),ToggleQuickPreview,L.Text("toolbar.filePreview"));
            Tool(files,"edit",L.Text("toolbar.editHelp"),EditSelected,L.Text("toolbar.editor"));
            toolbarThumbnailsButton=Tool(files,"picture",L.Text("media.tilesHelp"),delegate{active.SetDisplay(active.DisplayMode=="Thumbnails"?"Details":"Thumbnails");},L.Text("action.preview"));
            var utilities=ToolbarGroup(tools,"utilities");
            AddToolsToolbarButton(utilities);
            var archives=ToolbarGroup(tools,"archives");
            Tool(archives,"pack",L.Text("toolbar.compressShortcut"),CreateArchive,L.Text("action.compressArchive"));
            Tool(archives,"unpack",L.Text("toolbar.extractShortcut"),ExtractArchives,L.Text("action.extractArchive"));
            var connections=ToolbarGroup(tools,"connections");
            Tool(connections,"ftp",L.Text("connections.title"),delegate{ManageConnections();},L.Text("toolbar.connections"));
            var settingsTools=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Top};
            Tool(settingsTools,"settings",L.Text("settings.title"),delegate{new ConfigurationDialog(this).ShowDialog();});
            var search=new TextBox{Width=220,Height=38,VerticalContentAlignment=VerticalAlignment.Center,Margin=new Thickness(16,0,8,0),ToolTip=L.Text("newui.3")};
            System.Windows.Automation.AutomationProperties.SetName(search,L.Text("newui.15"));
            fluentSearchInput=search;
            search.TextChanged+=delegate{if(!synchronizingFluentSearch&&active!=null)QueueToolbarFilter(search.Text);};
            search.KeyDown+=delegate(object sender,KeyEventArgs e){if(e.Key==Key.Enter||e.Key==Key.Down){FlushToolbarFilter();active.FocusFiles();e.Handled=true;}if(e.Key==Key.Escape){search.Clear();active.FocusFiles();e.Handled=true;}};
            search.Background=CompactTheme.WhiteSurface;search.Template=CleanFieldTemplates.For(typeof(TextBox));var searchHost=new Grid{Width=240,Margin=new Thickness(16,0,8,0)};search.Width=Double.NaN;search.Margin=new Thickness(0);searchHost.Children.Add(search);var hint=new TextBlock{Text="Hledat soubor…",Foreground=FluentTheme.Muted,Margin=new Thickness(14,0,0,0),VerticalAlignment=VerticalAlignment.Center,IsHitTestVisible=false};searchHost.Children.Add(hint);search.TextChanged+=delegate{hint.Visibility=String.IsNullOrEmpty(search.Text)?Visibility.Visible:Visibility.Collapsed;};fluentSearchBox=searchHost;
            searchHost.ColumnDefinitions.Add(new ColumnDefinition());searchHost.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(38)});Grid.SetColumnSpan(search,2);search.Padding=new Thickness(10,6,40,6);hint.Margin=new Thickness(14,0,0,0);
            search.Loaded+=delegate{var textHost=search.Template.FindName("PART_ContentHost",search) as ScrollViewer;if(textHost!=null)textHost.Margin=new Thickness(10,0,40,0);};
            var advancedSearch=CopyUi.Button("",delegate{if(!busy&&!PanelsLoading)ShowDiscovery();});advancedSearch.Content=new TextBlock{Text="\uE721",FontFamily=new FontFamily("Segoe MDL2 Assets"),FontSize=17,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};advancedSearch.ToolTip=L.Text("toolbar.findFilesShortcut");advancedSearch.Width=32;advancedSearch.Height=30;advancedSearch.MinWidth=0;advancedSearch.Margin=new Thickness(0,4,4,4);advancedSearch.Padding=new Thickness(0);advancedSearch.Background=Brushes.Transparent;advancedSearch.BorderThickness=new Thickness(0);Grid.SetColumn(advancedSearch,1);System.Windows.Automation.AutomationProperties.SetAutomationId(advancedSearch,"AdvancedSearch");System.Windows.Automation.AutomationProperties.SetName(advancedSearch,L.Text("search.title"));searchHost.Children.Add(advancedSearch);
            var bar=new DockPanel{LastChildFill=true};fluentSearchBox.VerticalAlignment=VerticalAlignment.Top;DockPanel.SetDock(fluentSearchBox,Dock.Right);bar.Children.Add(fluentSearchBox);DockPanel.SetDock(settingsTools,Dock.Right);bar.Children.Add(settingsTools);bar.Children.Add(tools);
            top.Children.Add(new Border{Tag="main-toolbar-frame",Child=bar,Padding=new Thickness(12,8,12,8),Background=CompactTheme.PanelSurface,BorderBrush=CompactTheme.Line,BorderThickness=new Thickness(0,1,0,1)});

            var commandRow = new DockPanel { Margin = new Thickness(8, 2, 8, 6),Background=CompactTheme.Chrome };
            DockPanel.SetDock(commandPrompt, Dock.Left); commandRow.Children.Add(commandPrompt); commandRow.Children.Add(commandLine);
            commandLine.ToolTip = L.Text("commandLine.inputHelp");
            commandLine.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == Key.Escape) { commandLine.Clear(); active.List.Focus(); e.Handled = true; }
                if (e.Key == Key.Enter && !String.IsNullOrWhiteSpace(commandLine.Text))
                {
                    if (active.IsRemote || active.IsArchive) { MessageBox.Show(this, L.Text("commandLine.localFolderRequired"), L.Text("commandLine.title")); e.Handled = true; return; }
                    try
                    {
                        Process.Start(new ProcessStartInfo("cmd.exe", "/K " + commandLine.Text) { WorkingDirectory = active.CurrentPath, UseShellExecute = true });
                        commandLine.Clear(); active.List.Focus();
                    }
                    catch (Exception ex) { MessageBox.Show(this, ex.Message, L.Text("commandLine.launchFailed")); }
                    e.Handled = true;
                }
            };
            InitializeCopySummary(); bottom.Children.Add(copySummary); InstallBottomShelves(bottom);
            // The command prompt is intentionally omitted from the visible workspace.
            var keys = new UniformGrid { Rows = 1, Columns = 8, Margin = new Thickness(6, 0, 6, 7) };
            AddAction(keys,"F2 "+L.Text("codeEditor.new"),NewTextFile,"newFile");
            AddAction(keys, L.Text("functionKey.view"), delegate { active.ViewSelected(); },"view"); AddAction(keys, L.Text("functionKey.edit"), EditSelected,"edit");
            AddAction(keys, L.Text("functionKey.copy"), delegate { Transfer(false); },"copy"); AddAction(keys, L.Text("functionKey.move"), delegate { Transfer(true); },"move");
            AddAction(keys, L.Text("functionKey.newFolder"), NewFolder,"newFolder");
            AddAction(keys, L.Text("functionKey.delete"), DeleteSelected,"delete");
            AddAction(keys, L.Text("functionKey.exit"), Close,"exit"); bottom.Children.Add(keys);
        }

        MenuItem MenuRoot(Menu menu, string name) { var item = new MenuItem { Header = name, Height = 28, Padding = new Thickness(8, 3, 8, 3) }; menu.Items.Add(item); return item; }
        void AddArchiveMenu(MenuItem parent, string title, Action action, string shortcut, string icon)
        {
            AddMenu(parent, title, action, shortcut);
            ((MenuItem)parent.Items[parent.Items.Count - 1]).Icon = DesktopIcons.Toolbar(icon, 16);
            toolbarImages.Add((Image)((MenuItem)parent.Items[parent.Items.Count - 1]).Icon);
        }
        void AddMenu(MenuItem parent, string title, Action action, string shortcut = "", bool allowDuringLoading=false)
        {
            var item = new MenuItem { Header = title, InputGestureText = shortcut, IsEnabled = action != null, ToolTip = action == null ? L.Text("common.featureNotImplemented") : null };
            RegisterReleaseCommand(item, title, action, shortcut);
            ToolTipService.SetShowOnDisabled(item, true);
            if (action != null) item.Click += delegate { if (!busy && (!PanelsLoading||allowDuringLoading)) action(); }; parent.Items.Add(item);
        }
        Button Tool(Panel panel, string icon, string tooltip, Action action, string label = null, bool allowDuringLoading=false)
        {
            var image = DesktopIcons.Toolbar(icon, 20); toolbarImages.Add(image);
            object content = image;
            if (label != null)
            {
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                row.Children.Add(image); row.Children.Add(new TextBlock { Text = label, Margin = new Thickness(7, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }); content = row;
            }
            var button = CompactTheme.Button(content, tooltip, delegate { if (!busy && (!PanelsLoading||allowDuringLoading) && action != null) action(); });
            if(allowDuringLoading)refreshActions.Add(button);
            CompactTheme.ToolbarTile(button);
            button.Tag="toolbar-action";FluentToolbarUx.Refresh(button);
            System.Windows.Automation.AutomationProperties.SetName(button, label ?? tooltip);
            if (action == null) { button.IsEnabled = false; button.ToolTip = tooltip + L.Text("common.notImplementedSuffix"); } else actions.Add(button);
            ToolTipService.SetShowOnDisabled(button, true); panel.Children.Add(button);
            return button;
        }
        readonly System.Collections.Generic.HashSet<Button> refreshActions=new System.Collections.Generic.HashSet<Button>();
        internal void RefreshPanels(){if(!left.IsLoading)left.Refresh();if(!right.IsLoading)right.Refresh();}
        StackPanel ToolbarGroup(Panel toolbar,string name){var group=new StackPanel{Orientation=Orientation.Horizontal,Tag="toolbar-group-"+name,Margin=new Thickness(0,0,5,0)};bool first=toolbar.Children.Count==0;toolbar.Children.Add(group);if(!first)ToolSeparator(group);return group;}
        TextBlock toolsToolbarLabel;
        void AddToolsToolbarButton(Panel toolbar){
            Button button=null;
            button=Tool(toolbar,"tools",L.Text("operation.tools"),delegate{
                button.ContextMenu.PlacementTarget=button;button.ContextMenu.IsOpen=true;
            },L.Text("operation.tools")+" ▾");
            toolsToolbarLabel=((StackPanel)button.Content).Children.OfType<TextBlock>().Single();
            var menu=new ContextMenu{Placement=PlacementMode.Bottom};button.ContextMenu=menu;
            Action<string,Action> add=(key,run)=>{
                var item=new MenuItem{Header=L.Text(key)};
                item.Click+=delegate{if(!busy&&!PanelsLoading)run();};menu.Items.Add(item);
            };
            add("analyzer.title",AnalyzeFolder);add("smart.title",ShowDiskSmart);
            menu.Items.Add(new Separator());
            add("mediaEditor.title",ShowMediaEditor);
            add("media.convertImages",delegate{OpenMediaConverter(true);});
            add("media.convertAudio",delegate{OpenMediaConverter(false);});
        }
        void ToolSeparator(Panel panel) { panel.Children.Add(new Border { Width = 1, Height = 22, Background = CompactTheme.Line, Margin = new Thickness(5, 7, 5, 7) }); }
        internal void OpenExplorer() {
            if(active.IsRemote){MessageBox.Show(this,L.Text("network.directPanelConnectionHelp"),L.Text("network.connectionTitle"));return;}
            string path=active.IsArchive?Path.GetDirectoryName(active.Archive.Root.FilePath):active.CurrentPath;if(path==null)return;
            if(path==NetworkBrowser.Root)path="shell:::{F02C1A0D-BE21-4350-88B0-7367FC96EF3C}";
            try{Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),SshTerminal.QuoteWindowsArgument(path)){UseShellExecute=true});}
            catch(Exception ex){MessageBox.Show(this,ex.Message,L.Text("error.cannotOpenFile"));}
        }
        internal void OpenPowerShell()
        {
            if (active.IsRemote || active.IsArchive || active.IsVirtualBrowser || active.CurrentPath == null) { MessageBox.Show(this, L.Text("shell.localFolderRequired"), L.Text("shell.powerShellTitle")); return; }
            try { Process.Start(PowerShellStartInfo(active.CurrentPath)); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, L.Text("shell.powerShellTitle")); }
        }
        internal void OpenCommandPrompt()
        {
            if(active.IsRemote||active.IsArchive||active.IsVirtualBrowser||active.CurrentPath==null){MessageBox.Show(this,L.Text("shell.localFolderRequired"),L.Text("commandLine.title"));return;}
            try{Process.Start(CommandPromptStartInfo(active.CurrentPath));}catch(Exception ex){MessageBox.Show(this,ex.Message,L.Text("commandLine.title"));}
        }
        internal static ProcessStartInfo CommandPromptStartInfo(string path)
        {
            // Pass the folder through the environment, never through CMD command source.
            return new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),"cmd.exe"),"/D /K") {UseShellExecute=true,WorkingDirectory=path};
        }
        internal static ProcessStartInfo PowerShellStartInfo(string path)
        {
            // The folder is a literal value, never executable PowerShell source.
            string command = "Set-Location -LiteralPath '" + path.Replace("'", "''") + "'";
            return new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell", "v1.0", "powershell.exe"), "-NoLogo -NoExit -EncodedCommand " + Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(command))) { UseShellExecute = true, WorkingDirectory = path };
        }
        void SwapPanels()
        {
            if (PanelsLoading) return;
            CloseQuickPreview();
            var split = left.Parent as Grid; if (split == null) return;
            var temporary = left; left = right; right = temporary;
            SetPanelLayout(panelLayout, false, false);
        }
        void EditSelected()
        {
            if(RejectExtWrite())return;
            if (active.IsArchive) { var item = active.List.SelectedItem as Entry; if (item != null && !item.IsDirectory) OpenArchiveFile(active, item, true); return; }
            if (active.IsRemote) { EditRemoteSelected(true); return; }
            var entry = active.List.SelectedItem as Entry; if (entry == null || entry.IsDirectory) return;
            try { if(ProgramSettings.Load().InternalTextEditor&&FileViewers.CanEditInternally(entry.FullPath))OpenInternalEditor(entry.FullPath);else FileViewers.Open(this, entry.FullPath, true); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, L.Text("editor.openFailed")); }
        }
        void UpdatePrompt() { if (active != null) commandPrompt.Text = (active.DisplayPath ?? "") + ">"; }
        internal void ShowConnections(Window dialogOwner) { ManageConnections(null, dialogOwner); }
        internal string[] ViewFolders()
        {
            if (left.LocalLoading || right.LocalLoading) throw new IOException(L.Text("settings.waitBeforeSavingView"));
            string fallback = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            return new[] { left.SavedLocalFolder ?? fallback, right.SavedLocalFolder ?? fallback };
        }
        void SaveView()
        {
            try { var paths = ViewFolders(); var settings = ProgramSettings.Load(); settings.RememberFolders(paths[0], paths[1]); CaptureView(settings); settings.Save(); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, L.Text("settings.saveViewFailed"), MessageBoxButton.OK, MessageBoxImage.Warning); }
        }
    }
}
