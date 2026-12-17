#if APP_TESTS
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

namespace FileCompass
{
    internal static class ProtocolQueueTests
    {
        internal static int Run(string root)
        {
            Directory.CreateDirectory(root); MainWindow window = null;
            try
            {
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
                string source = Directory.CreateDirectory(Path.Combine(root, "source")).FullName;
                string smbTargetA = Directory.CreateDirectory(Path.Combine(root, "smb-a")).FullName;
                string smbTargetB = Directory.CreateDirectory(Path.Combine(root, "smb-b")).FullName;
                string smbTargetC = Directory.CreateDirectory(Path.Combine(root, "smb-c")).FullName;
                string localTarget = Directory.CreateDirectory(Path.Combine(root, "local")).FullName;
                foreach (string name in new[] { "a.txt", "b.txt", "c.txt", "local.txt" }) File.WriteAllText(Path.Combine(source, name), name);

                // 1. Verify SMB path detection
                if (!MainWindow.IsSmbPath(@"\\nas1\share\folder")) throw new Exception("UNC path was not detected as SMB");
                if (!MainWindow.IsSmbPath(@"\\?\UNC\nas1\share\folder")) throw new Exception("Extended UNC path was not detected as SMB");
                if (MainWindow.IsSmbPath(@"\\?\C:\Temp\file.txt")) throw new Exception("Extended local path was misclassified as SMB");
                if (MainWindow.IsSmbPath(localTarget)) throw new Exception("Local path was misclassified as SMB");
                if (MainWindow.IsSmbPath(@"Z:\export\file.txt", "Z:")) throw new Exception("Mapped NFS drive was misclassified as SMB");

                window = new MainWindow(source, new ProgramSettings { AutoRefresh = false }) { Left = -20000, Top = -20000, ShowInTaskbar = false, ShowActivated = false };
                window.Show(); NavigationTests.WaitPanels(window);

                // 2. Verify dialogs
                var localDialog = new CopySetupDialog(window, new[] { new Entry { FullPath = Path.Combine(source, "local.txt") } }, localTarget, new string[0]);
                if (localDialog.QueueByProtocolCheck.Visibility != Visibility.Collapsed || localDialog.CreateOptions(false).QueueByProtocol)
                    throw new Exception("Local copy dialog unexpectedly enabled SMB protocol queueing");

                var smbDialog = new CopySetupDialog(window, new[] { new Entry { FullPath = Path.Combine(source, "a.txt") } }, @"\\nas\share\", new string[0]);
                if (smbDialog.QueueByProtocolCheck.Visibility != Visibility.Visible || smbDialog.QueueByProtocolCheck.IsChecked != true || !smbDialog.CreateOptions(false).QueueByProtocol)
                    throw new Exception("SMB copy dialog did not enable SMB protocol queueing by default");
                smbDialog.QueueByProtocolCheck.IsChecked = false;
                if (smbDialog.CreateOptions(false).QueueByProtocol)
                    throw new Exception("Unchecking SMB protocol queueing did not disable it");

                var ftpProfile = new NetworkProfile { Protocol = NetworkProtocol.FTP, Name = "Test FTP", Host = "127.0.0.1", Port = 21 };
                var ftpDialog = new NetworkCopyDialog(window, 2, source, "ftp://127.0.0.1/upload", null, ftpProfile);
                if (ftpDialog.QueueByProtocolCheck == null || ftpDialog.QueueByProtocolCheck.IsChecked != true || !ftpDialog.QueueByProtocol)
                    throw new Exception("FTP copy dialog did not enable FTP protocol queueing by default");
                ftpDialog.QueueByProtocolCheck.IsChecked = false;
                if (ftpDialog.QueueByProtocol)
                    throw new Exception("Unchecking FTP protocol queueing did not disable it");

                var sftpProfile = new NetworkProfile { Protocol = NetworkProtocol.SFTP, Name = "Test SFTP", Host = "127.0.0.1", Port = 22 };
                var sftpDialog = new NetworkCopyDialog(window, 2, source, "sftp://127.0.0.1/upload", null, sftpProfile);
                if (sftpDialog.QueueByProtocolCheck != null || sftpDialog.QueueByProtocol)
                    throw new Exception("SFTP dialog unexpectedly enabled FTP protocol queueing");

                // 3. Verify SMB sequential queueing across different targets and concurrency with local transfers
                window.VerifyProtocolQueue(source, smbTargetA, smbTargetB, smbTargetC, localTarget);

                window.Close(); window = null;
                File.WriteAllText(Path.Combine(root, "result.txt"), "PASS: protocol queueing for FTP/SMB dialogs, SMB sequential grouping across targets, cancellation, and local concurrency");
                return 0;
            }
            catch (Exception ex) { File.WriteAllText(Path.Combine(root, "result.txt"), "FAIL: " + ex); return 1; }
            finally { MainWindow.SmbPathOverride = null; if (window != null) window.Close(); }
        }
    }

    public partial class MainWindow
    {
        internal void VerifyProtocolQueue(string source, string smbTargetA, string smbTargetB, string smbTargetC, string localTarget)
        {
            SmbPathOverride = path => !String.IsNullOrEmpty(path) &&
                (path.StartsWith(smbTargetA, StringComparison.OrdinalIgnoreCase) ||
                 path.StartsWith(smbTargetB, StringComparison.OrdinalIgnoreCase) ||
                 path.StartsWith(smbTargetC, StringComparison.OrdinalIgnoreCase));
            try
            {
                QueueExternalCopy(new[] { Path.Combine(source, "a.txt") }, new CopyOptions { Target = smbTargetA, Rule = CopyRule.OverwriteAll, QueueByProtocol = true });
                if (activeCopyJobs.Count != 1 || !smbCopyRunning) throw new Exception("First SMB job did not start on SMB queue");
                var first = activeCopyJobs.Single().Value;
                first.Item2.TogglePause();

                QueueExternalCopy(new[] { Path.Combine(source, "b.txt") }, new CopyOptions { Target = smbTargetB, Rule = CopyRule.OverwriteAll, QueueByProtocol = true });
                var cancelledRecord = QueueExternalCopy(new[] { Path.Combine(source, "c.txt") }, new CopyOptions { Target = smbTargetC, Rule = CopyRule.OverwriteAll, QueueByProtocol = true });
                if (activeCopyJobs.Count != 1 || smbCopyJobs.Count != 2)
                    throw new Exception("Additional SMB jobs to different targets were not queued sequentially");
                if (!OperationRows().Any(x => x.Target == smbTargetB && x.State == L.Text("discover.waiting")))
                    throw new Exception("Queued SMB job did not appear as waiting in UnifiedOperations");

                // Cancel the third queued SMB job before it starts
                cancelledRecord.Cancel();
                if (smbCopyJobs.Count != 1) throw new Exception("Cancelling a queued SMB job did not remove it from SMB queue");

                // Local copy must run concurrently without waiting for the paused SMB queue
                QueueExternalCopy(new[] { Path.Combine(source, "local.txt") }, new CopyOptions { Target = localTarget, Rule = CopyRule.OverwriteAll });
                PanelWorkflowTests.Until(delegate { return File.Exists(Path.Combine(localTarget, "local.txt")) && activeCopyJobs.Count == 1; });
                if (File.Exists(Path.Combine(smbTargetA, "a.txt")) || File.Exists(Path.Combine(smbTargetB, "b.txt")))
                    throw new Exception("SMB queue progressed while paused");

                // Resume first SMB job and verify sequential completion of A then B, while cancelled C does not run
                first.Item2.TogglePause();
                PanelWorkflowTests.Until(delegate { return !copyRunning && !smbCopyRunning && smbCopyJobs.Count == 0; });
                if (!File.Exists(Path.Combine(smbTargetA, "a.txt")) || !File.Exists(Path.Combine(smbTargetB, "b.txt")))
                    throw new Exception("Queued SMB transfers did not complete sequentially");
                if (File.Exists(Path.Combine(smbTargetC, "c.txt")))
                    throw new Exception("Cancelled SMB transfer ran unexpectedly");
                NavigationTests.Wait(operationJournal.PendingWrites);
            }
            finally { SmbPathOverride = null; }
        }
    }
}
#endif
