using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace FileCompass
{
    public sealed class NetworkCopyDialog : Window
    {
        public NetworkCopyRule Rule;
        public bool QueueByProtocol { get; private set; }
        public NetworkCopyDialog(Window owner, int count, string source, string target, NetworkProfile sourceProfile = null, NetworkProfile targetProfile = null, bool move = false)
        {
            CopyUi.Style(this, owner, move ? L.Text("network.moveTitle") : L.Text("network.copyTitle"), 780);
            var summary=(move ? L.Text("transfer.moveQuestionPrefix") : L.Text("transfer.copyQuestionPrefix")) + (count == 1 ? L.Text("transfer.singleItemQuestion") : count + L.Text("transfer.multipleItemsQuestionSuffix"));
            if(move)summary+=" · "+L.Text("transfer.moveSourceDeletionHelp");
            var layout=new OperationDialogLayout(this,L.Text(move?"network.moveTitle":"network.copyTitle"),summary);
            var panel=layout.AddPage(L.Text("operation.basic"));var details=layout.AddPage(L.Text("transfer.progressDetails"));
            panel.Children.Add(new TextBlock{Text=summary,Foreground=FluentTheme.Muted,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,16)});
            AddLocation(panel,L.Text("transfer.sourceLabel").Trim().TrimEnd(':'),source,sourceProfile);AddLocation(panel,L.Text("transfer.targetLabel").Trim().TrimEnd(':'),target,targetProfile);
            var collisions=OperationDialogLayout.Group(panel,L.Text("transfer.existingFilesLabel").TrimEnd(':'));
            bool scp=(sourceProfile!=null&&sourceProfile.Protocol==NetworkProtocol.SCP)||(targetProfile!=null&&targetProfile.Protocol==NetworkProtocol.SCP)||source.StartsWith("scp://",StringComparison.OrdinalIgnoreCase)||target.StartsWith("scp://",StringComparison.OrdinalIgnoreCase);
            bool relay=sourceProfile!=null&&targetProfile!=null,cloudUpload=targetProfile!=null&&!String.IsNullOrEmpty(targetProfile.CloudAccountId);
            string resumeHint=cloudUpload?L.Text("cloud.restartHelp"):relay?(scp?L.Text("transfer.scpResumeUnsupportedHelp"):L.Text("transfer.partialResumeChecksHelp")):scp?L.Text("transfer.scpSkipCompletedHint"):L.Text("transfer.quickResumeHint");
            RulePicker = new ConflictChoiceSelector<NetworkCopyRule>(
                new[]{Tuple.Create(NetworkCopyRule.Overwrite,L.Text("action.overwrite")),Tuple.Create(NetworkCopyRule.Skip,L.Text("action.skip")),Tuple.Create(NetworkCopyRule.Ask,L.Text("conflict.ask"))},
                new[]{Tuple.Create(NetworkCopyRule.Resume,L.Text(cloudUpload?"cloud.restartTransfer":"action.resumeTransfer"))},
                NetworkCopyRule.Ask);
            collisions.Children.Add(RulePicker);
            if(move)collisions.Children.Add(new TextBlock{Text=L.Text("transfer.skippedSourceHint"),Foreground=FluentTheme.Muted,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,6,0,0)});
            var hint=new TextBlock{Text=resumeHint,TextWrapping=TextWrapping.Wrap,Foreground=FluentTheme.Muted,Margin=new Thickness(0,8,0,0),Visibility=Visibility.Collapsed};
            collisions.Children.Add(hint);
            RulePicker.Changed+=delegate(NetworkCopyRule value){Rule=value;hint.Visibility=value==NetworkCopyRule.Resume?Visibility.Visible:Visibility.Collapsed;layout.Refit();};
            SelectRule(NetworkCopyRule.Ask);
            bool ftp = (sourceProfile != null && sourceProfile.Protocol == NetworkProtocol.FTP) || (targetProfile != null && targetProfile.Protocol == NetworkProtocol.FTP) ||
                (!String.IsNullOrEmpty(source) && source.StartsWith("ftp://", StringComparison.OrdinalIgnoreCase)) ||
                (!String.IsNullOrEmpty(target) && target.StartsWith("ftp://", StringComparison.OrdinalIgnoreCase));
            if (ftp)
            {
                QueueByProtocol = true;
                QueueByProtocolCheck = new CheckBox { Content = L.Text("transfer.queueAfterFtp"), IsChecked = true, Margin = new Thickness(2, 0, 2, 12), ToolTip = L.Text("transfer.queueByProtocolHelp") };
                QueueByProtocolCheck.Checked += delegate { QueueByProtocol = true; };
                QueueByProtocolCheck.Unchecked += delegate { QueueByProtocol = false; };
                panel.Children.Add(QueueByProtocolCheck);
            }
            var explanation=OperationDialogLayout.Group(details,L.Text("transfer.existingFilesLabel").TrimEnd(':'));
            explanation.Children.Add(new TextBlock{Text=cloudUpload?L.Text("cloud.restartHelp"):relay?(scp?L.Text("transfer.scpResumeUnsupportedHelp"):L.Text("transfer.partialResumeChecksHelp")):L.Text("transfer.resumeVerificationHelp"),TextWrapping=TextWrapping.Wrap,Foreground=FluentTheme.Muted});
            var buttons=layout.Actions;var cancel=CopyUi.Button(L.Text("action.cancel"),delegate{DialogResult=false;});cancel.IsCancel=true;buttons.Children.Add(cancel);
            Start=CopyUi.Button(L.Text(move?"action.move":"action.copy"),delegate{DialogResult=true;});Start.IsDefault=true;FluentTheme.Primary(Start);buttons.Children.Add(Start);CopyUi.EnterDefault(this,Start);
        }
        internal readonly ConflictChoiceSelector<NetworkCopyRule> RulePicker;
        internal readonly Button Start;
        internal readonly CheckBox QueueByProtocolCheck;
        internal void SelectRule(NetworkCopyRule rule){RulePicker.Select(rule);}
        static void AddLocation(StackPanel panel, string direction, string location, NetworkProfile profile)
        {
            Uri uri;
            bool remote = Uri.TryCreate(location, UriKind.Absolute, out uri) && !uri.IsFile;
            string heading = direction + ": ", details = location, path = null;
            if(profile!=null&&!String.IsNullOrEmpty(profile.CloudAccountId)){heading+=profile.DisplayLabel;} else if (profile != null || remote)
            {
                heading += (profile == null ? uri.Scheme.ToUpperInvariant() : profile.Protocol.ToString()) + " · " + (profile == null ? uri.Host : profile.Name);
                details = profile == null ? uri.Authority : (String.IsNullOrWhiteSpace(profile.UserName) ? "" : profile.UserName + "@") + profile.Host + ":" + profile.Port;
                path = remote ? Uri.UnescapeDataString(uri.AbsolutePath) : location;
            }
            else heading += L.Text("transfer.localFolderLabel");
            var body = new StackPanel { Margin = new Thickness(6, 4, 6, 4) };
            if(profile==null&&!remote)body.Children.Add(new PathTextBlock{FullPath=details,Foreground=FluentTheme.Muted,Margin=new Thickness(0,2,0,0)});else body.Children.Add(new TextBlock { Text = details, Foreground = FluentTheme.Muted, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = details, Margin = new Thickness(0, 2, 0, 0) });
            if (path != null) body.Children.Add(new PathTextBlock { Prefix=L.Text("transfer.folderPrefix"),FullPath=path,Margin=new Thickness(0,2,0,0) });
            panel.Children.Add(new GroupBox { Header=heading,Content=body,Margin=new Thickness(0,0,0,12),Padding=new Thickness(8) });
        }
    }
}
