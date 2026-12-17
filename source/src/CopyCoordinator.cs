using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace FileCompass
{
    public partial class MainWindow
    {
        sealed class CopyJob
        {
            public string[] Sources; public CopyOptions Options; public OperationRecord Record;
            internal ExtSource EjectDestination;
            internal DurableTransfer Durable; internal Dictionary<string,string> RecoveryTargets;
            public override string ToString() { return String.Join("; ", Sources) + "\n→ " + Options.Target; }
        }
        readonly Queue<CopyJob> copyJobs = new Queue<CopyJob>();
        readonly Queue<CopyJob> smbCopyJobs = new Queue<CopyJob>();
        readonly List<string> copyTargets = new List<string>();
        readonly Dictionary<string, CopyJob> copyEjectRequests = new Dictionary<string, CopyJob>(StringComparer.OrdinalIgnoreCase);
        bool copyRunning;
        bool smbCopyRunning;
        bool smbQueueBackgrounded;
        CopyProgressDialog copyProgress;
        CopyJob runningCopyJob;
        CopyControl copyControl;
        int activeCopyWorkers;
        readonly Dictionary<CopyJob, Tuple<CopyControl, CopyProgressDialog>> activeCopyJobs = new Dictionary<CopyJob, Tuple<CopyControl, CopyProgressDialog>>();
        internal static Func<string, bool> SmbPathOverride;
        int WaitingCopyCount { get { return copyJobs.Count + smbCopyJobs.Count; } }

        internal static bool IsSmbPath(string path, params string[] nfsDrives)
        {
            if (SmbPathOverride != null) return SmbPathOverride(path);
            if (String.IsNullOrWhiteSpace(path)) return false;
            if (path.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase)) return true;
            if (path.StartsWith(@"\\?\", StringComparison.Ordinal)) return false;
            if (path.StartsWith(@"\\", StringComparison.Ordinal)) return true;
            string root = null;
            try { root = System.IO.Path.GetPathRoot(path); } catch (ArgumentException) { return false; }
            if (String.IsNullOrEmpty(root)) return false;
            if (nfsDrives != null && nfsDrives.Any(d => !String.IsNullOrEmpty(d) && root.StartsWith(d.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))) return false;
            if (SshfsMount.MappedDrives().ContainsKey(root)) return false;
            return DesktopIcons.NetworkPath(path);
        }

        bool IsSmbJob(CopyJob job)
        {
            if (job == null || job.Options == null) return false;
            string leftNfs = left == null ? null : left.NfsDrive;
            string rightNfs = right == null ? null : right.NfsDrive;
            return IsSmbPath(job.Options.Target, leftNfs, rightNfs) || (job.Sources != null && job.Sources.Any(s => IsSmbPath(s, leftNfs, rightNfs)));
        }

        void StartCopyQueues()
        {
            if (activeCopyWorkers == 0 && copyJobs.Count > 0) RunCopyQueue();
            if (!smbCopyRunning && smbCopyJobs.Count > 0) RunSmbCopyQueue();
        }

        void StartCopy(bool move = false)
        {
            if (PanelsLoading || active.LocalLoading || (active == left ? right : left).LocalLoading) return;
            if (active.IsRemote || (active == left ? right : left).IsRemote) { NetworkTransfer(move); return; }
            var entries = active.Selected(); var other = active == left ? right : left;
            if (entries.Count == 0 || other.CurrentPath == null) return;
            var setup = new CopySetupDialog(this, entries, other.CurrentPath, copyTargets, move, allowUsbEject:true);
            var sourcePanel = active;
            bool accepted = setup.ShowDialog() == true; sourcePanel.FocusFiles(); if (!accepted) return;
            copyTargets.Remove(setup.Options.Target); copyTargets.Insert(0, setup.Options.Target); if (copyTargets.Count > 15) copyTargets.RemoveAt(15);
            setup.Options.Move = move;
            EnqueueCopy(new CopyJob { Sources = entries.Select(x => x.FullPath).ToArray(), Options = setup.Options, EjectDestination = setup.EjectDestination });
            operation.Visibility = Visibility.Visible;
            bool wasRunning = copyRunning;
            StartCopyQueues();
            if (wasRunning && WaitingCopyCount > 0) operation.Text = L.Text("copy.runningWithWaitingCount") + WaitingCopyCount + L.Text("progress.clickToShowSuffix");
        }

        async void RunCopyQueue(CopyJob immediate = null)
        {
            activeCopyWorkers++; copyRunning = true;
            try
            {
                while (immediate != null || (copyJobs.Count > 0 && activeCopyWorkers == 1))
                {
                    var job = immediate ?? copyJobs.Dequeue(); immediate = null;
                    await ExecuteCopyJob(job, false, false);
                }
            }
            catch (Exception ex) { operation.Text = L.Text("copy.failedPrefix") + ex.Message; MessageBox.Show(this, ex.Message, L.Code("copy.title"), MessageBoxButton.OK, MessageBoxImage.Error); }
            finally {
                activeCopyWorkers--; copyRunning = activeCopyWorkers > 0 || smbCopyRunning;
                if (!copyRunning) {
                    copyProgress = null; copyControl = null; runningCopyJob = null;
                }
                if (activeCopyWorkers == 0 && copyJobs.Count > 0) RunCopyQueue();
                else if (!copyRunning) await EjectCompletedCopyDestinations();
            }
        }

        async void RunSmbCopyQueue()
        {
            if (smbCopyRunning) return;
            smbCopyRunning = true; copyRunning = true; smbQueueBackgrounded = false;
            try
            {
                while (smbCopyJobs.Count > 0)
                {
                    var job = smbCopyJobs.Dequeue();
                    await ExecuteCopyJob(job, true, smbQueueBackgrounded);
                }
            }
            catch (Exception ex) { operation.Text = L.Text("copy.failedPrefix") + ex.Message; MessageBox.Show(this, ex.Message, L.Code("copy.title"), MessageBoxButton.OK, MessageBoxImage.Error); }
            finally
            {
                smbCopyRunning = false; copyRunning = activeCopyWorkers > 0 || smbCopyRunning;
                if (!copyRunning)
                {
                    copyProgress = null; copyControl = null; runningCopyJob = null;
                }
                if (smbCopyJobs.Count > 0) RunSmbCopyQueue();
                else if (!copyRunning) await EjectCompletedCopyDestinations();
            }
        }

        async Task ExecuteCopyJob(CopyJob job, bool smbQueued, bool startBackground)
        {
            runningCopyJob = job;
            using (var control = new CopyControl())
            {
                copyControl = control;
                var dialog = new CopyProgressDialog(this, control, delegate
                {
                    int waiting = smbQueued ? smbCopyJobs.Count : copyJobs.Count;
                    return waiting > 0 ? L.Format("transfer.waitingInProtocolQueue", smbQueued ? "SMB" : L.Text("taskDock.local"), waiting) : "";
                }); copyProgress = dialog;
                activeCopyJobs[job] = Tuple.Create(control, dialog);
                var activity = AddCopyActivity((job.Options.Move ? L.Text("copy.preparingMovePrefix") : L.Text("copy.preparingCopyPrefix")) + job.Options.Target, control.Cancel, dialog.RestoreProgress, job.Record);
                activity.Kind=smbQueued||DesktopIcons.NetworkPath(job.Options.Target)||job.Sources.Any(DesktopIcons.NetworkPath)?DockActivityKind.NetworkTransfer:DockActivityKind.LocalTransfer;
                activity.TransferTitle = (job.Options.Move ? L.Text("copy.movingStatus") : L.Text("copy.copyingStatus")) + (job.Sources.Length == 1 ? System.IO.Path.GetFileName(job.Sources[0].TrimEnd('\\')) : job.Sources.Length + L.Text("common.itemCountSuffix"));
                activity.TransferRoute = String.Join("; ", job.Sources) + L.Text("common.routeArrow") + job.Options.Target;
                activity.LocalMetrics = dialog.Metrics;
                activity.PauseAction=dialog.TogglePause;activity.IsPaused=delegate{return control.Paused;};
                dialog.MetricsChanged = RefreshCopySummary;
                activity.Backgrounded = false;
                dialog.BecameBackground = delegate { activity.Backgrounded = true; if (smbQueued) smbQueueBackgrounded = true; RefreshCopySummary(); };
                dialog.BecameForeground = delegate { activity.Backgrounded = false; if (smbQueued) smbQueueBackgrounded = false; RefreshCopySummary(); };
                dialog.Show();
                if (startBackground) dialog.SendToBackground();
                RefreshCopySummary();
                operation.Text = L.Text("copy.copyingPrefix") + job.Options.Target + L.Text("progress.clickToShowSuffix");
                var updates = new Progress<CopyUpdate>(delegate(CopyUpdate update)
                {
                    if (!activeCopyJobs.ContainsKey(job)) return;
                    dialog.Update(update);
                    string preparation = update.DisplayPhase + L.Text("search.foundCountSeparator") + update.TotalFiles.ToString("N0") + L.Text("copy.filesAndBytesSeparator") + CopyUi.Bytes(update.TotalBytes);
                    activity.Update(update.Preparing ? preparation : update.DisplayPhase + " · " + System.IO.Path.GetFileName(update.Source) + L.Text("copy.currentFilePrefix") + (update.FileTotal > 0 ? (100.0 * update.FileDone / update.FileTotal).ToString("F0") : "0") + L.Text("progress.percentAndTotalSeparator") + (update.TotalBytes > 0 ? (100.0 * update.TotalDone / update.TotalBytes).ToString("F0") : "0") + "% · " + update.Completed + " / " + update.TotalFiles + L.Text("common.fileCountSuffix"),
                        update.FileTotal > 0 ? (double)update.FileDone / update.FileTotal : 0,
                        update.TotalBytes > 0 ? (double)update.TotalDone / update.TotalBytes : (update.TotalFiles > 0 ? (double)update.Completed / update.TotalFiles : 0), update.Preparing);
                    operation.Text = (control.Paused ? L.Text("state.paused") : update.Preparing ? preparation : update.DisplayPhase + ": " + update.Completed + " / " + update.TotalFiles) +
                        L.Text("queue.waitingCountPrefix") + WaitingCopyCount + L.Text("progress.clickToShowSuffix");
                });
                ConfigureCopyRetry(activity.Record, job.Options);
                CopyResult result;
                try
                {
                    result = await Task.Run(delegate
                    {
                        var engine = new CopyEngine(job.Options, control, delegate(CopyConflict conflict)
                        {
                            control.Check();
                            return Dispatcher.Invoke(new Func<CopyDecision>(delegate
                            {
                                if (!dialog.IsVisible) dialog.RestoreProgress(); dialog.Activate();
                                var collision = new CopyConflictDialog(dialog, conflict); collision.ShowDialog(); return collision.Decision;
                            }));
                        }, ((IProgress<CopyUpdate>)updates).Report, delegate(CopyFailure failure)
                        {
                            control.Check();
                            return Dispatcher.Invoke(new Func<CopyErrorChoice>(delegate
                            {
                                if(!dialog.IsVisible)dialog.RestoreProgress();dialog.Activate();
                                var error = new CopyErrorDialog(dialog, failure, moving:job.Options.Move); error.ShowDialog(); return error.Choice;
                            }));
                        });
                        engine.RecoveryTargets = job.RecoveryTargets;
                        engine.PlanReady = delegate(List<DurableFile> plan) {
                            if (job.RecoveryTargets != null) { foreach (var file in job.Durable.Files.Where(x => !x.Done && !x.Directory)) { var current = plan.FirstOrDefault(x => x.Source == file.Source); if (current == null || current.Bytes != file.Bytes || current.Modified != file.Modified) throw new System.IO.IOException(L.Text("queue.sourceChangedSinceSavePrefix") + file.Source); } }
                            else durableQueue.Plan(job.Durable,plan);
                        };
                        engine.PersistDone = delegate(string path) { durableQueue.Done(job.Durable,path); };
                        var copied = engine.Run(job.Sources);
                        if (job.RecoveryTargets != null && job.Options.Move && !copied.Cancelled && copied.Errors.Count == 0) foreach (var folder in job.Durable.Files.Where(x => x.Directory).OrderByDescending(x => x.Source.Length)) if (System.IO.Directory.Exists(folder.Source) && !System.IO.Directory.EnumerateFileSystemEntries(folder.Source).Any()) System.IO.Directory.Delete(folder.Source,false);
                        return copied;
                    });
                }
                catch (Exception ex) { RecordCopyEject(job,false); durableQueue.Finish(job.Durable,false); activity.Finish(L.Text("copy.failedPrefix") + ex.Message, false); throw; }
                finally { dialog.Finish(); activeCopyJobs.Remove(job); if (copyProgress == dialog) { var remaining = activeCopyJobs.LastOrDefault(); copyProgress = remaining.Value == null ? null : remaining.Value.Item2; copyControl = remaining.Value == null ? null : remaining.Value.Item1; runningCopyJob = remaining.Key; } }
                if (!left.IsRemote && (job.Options.Move || left.CurrentPath == job.Options.Target)) left.Refresh();
                if (!right.IsRemote && (job.Options.Move || right.CurrentPath == job.Options.Target)) right.Refresh();
                operation.Text = (result.Cancelled ? L.Code("state.cancelled") : L.Code("state.completed")) + (job.Options.Move ? L.Text("copy.movedCountPrefix") : L.Text("copy.copiedCountPrefix")) + result.Copied + L.Text("copy.skippedCountSeparator") + result.Skipped + L.Text("operation.errorCountSeparator") + result.Errors.Count;
                activity.Record.Undo=SafeUndo.Record(L.Text(job.Options.Move?"action.move":"action.copy"),result.Undo);
                activity.Record.Items.AddRange(result.Items);
                durableQueue.Finish(job.Durable,(result.Cancelled && !preserveQueueOnExit) || (!result.Cancelled && result.Errors.Count == 0 && !result.Items.Any(x => x.State == L.Code("state.error"))));
                activity.Finish(operation.Text, !result.Cancelled && result.Errors.Count == 0 && !result.Items.Any(x => x.State == L.Code("state.error")));
                RecordCopyEject(job,!result.Cancelled && result.Skipped == 0 && result.Errors.Count == 0 && !result.Items.Any(x => x.State == L.Code("state.error")));
                if (result.Errors.Count > 0) ShowCopyErrors(result);
            }
        }

        void RecordCopyEject(CopyJob job, bool complete) {
            string root=System.IO.Path.GetPathRoot(job.Options.Target);
            if(String.IsNullOrEmpty(root))return;
            if(!complete) {
                foreach(var request in copyEjectRequests.Where(x=>x.Key==job.EjectDestination?.Token ||
                    UsbDriveActions.OnRoots(x.Value.Options.Target,new[]{root})).ToArray())copyEjectRequests.Remove(request.Key);
                return;
            }
            if(job.EjectDestination!=null)copyEjectRequests[job.EjectDestination.Token]=job;
        }

        async Task EjectCompletedCopyDestinations() {
            if(copyEjectRequests.Count==0)return;
            var requests=copyEjectRequests.Values.ToArray();
            copyEjectRequests.Clear();
            try {
                await Task.WhenAll(left.NavigationTask??Task.CompletedTask,right.NavigationTask??Task.CompletedTask);
                foreach(var job in requests) {
                    if(!IsLoaded)return;
                    var target=await Task.Run(()=>UsbDriveActions.ResolveCopyDestination(job.Options.Target));
                    var source=job.EjectDestination;
                    if(target==null || target.Device!=source.Device || target.Token!=source.Token || target.Length!=source.Length)
                        throw new System.IO.IOException(L.Text("ext.changed"));
                    await RunUsbDriveAction(System.IO.Path.GetPathRoot(job.Options.Target),source,false);
                }
            } catch(Exception ex) { MessageBox.Show(this,ex.Message,L.Text("usb.eject"),MessageBoxButton.OK,MessageBoxImage.Warning); }
        }

        void ShowCopyProgress()
        {
            if (copyProgress != null) copyProgress.RestoreProgress();
        }
        void ShowCopyQueue() { ShowAllOperations(); }
        void ShowCopyErrors(CopyResult result)
        {
            var window = new Window(); CopyUi.Style(window, this, L.Text("copy.resultTitle"), 760);
            var panel = new StackPanel { Margin = new Thickness(10) }; window.Content = panel;
            panel.Children.Add(CopyUi.Label(L.Text("copy.copiedPrefix") + result.Copied + L.Text("copy.skippedSummaryPrefix") + result.Skipped + L.Text("operation.errorSummaryPrefix") + result.Errors.Count));
            panel.Children.Add(new TextBox { Text = String.Join("\r\n\r\n", result.Errors), IsReadOnly = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Height = 300 });
            panel.Children.Add(CopyUi.Button(L.Text("action.close"), window.Close)); window.ShowDialog();
        }
    }
}
