using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using TiaDevOpsBridge.Services;

namespace TiaDevOpsBridge
{
    public partial class MainWindow : Window
    {
        private readonly TiaOpennessService _tiaService;
        private AppSettings _cachedSettings;

        public MainWindow()
        {
            InitializeComponent();
            _tiaService = new TiaOpennessService();

            // Load encrypted settings on startup
            _cachedSettings = SettingsService.Load();

            // Populate UI fields
            TxtAuthName.Text = _cachedSettings.DeveloperName;
            TxtAuthEmail.Text = _cachedSettings.DeveloperEmail;
            TxtGitToken.Password = _cachedSettings.CloudToken;
            TxtRemoteUrl.Text = _cachedSettings.RemoteRepoUrl;
            TxtRepoPath.Text = _cachedSettings.LastRepoPath;
            TxtTiaProject.Text = _cachedSettings.TiaProjectPath;

            LogToConsole("DevOps Bridge is ready. Credentials loaded securely.");
        }

        // Smooth tab switching
        private void Nav_Click(object sender, RoutedEventArgs e)
        {
            if (sender == BtnNavDevOps)
            {
                ViewDevOps.Visibility = Visibility.Visible;
                ViewSettings.Visibility = Visibility.Collapsed;
                BtnNavDevOps.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#38bdf8"));
                BtnNavDevOps.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#0f172a"));
                BtnNavSettings.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#475569"));
                BtnNavSettings.Foreground = Brushes.White;
            }
            else
            {
                ViewDevOps.Visibility = Visibility.Collapsed;
                ViewSettings.Visibility = Visibility.Visible;
                BtnNavSettings.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#38bdf8"));
                BtnNavSettings.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#0f172a"));
                BtnNavDevOps.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#475569"));
                BtnNavDevOps.Foreground = Brushes.White;
            }
        }

        private void BtnSaveSettings_Click(object sender, RoutedEventArgs e)
        {
            _cachedSettings.DeveloperName = TxtAuthName.Text.Trim();
            _cachedSettings.DeveloperEmail = TxtAuthEmail.Text.Trim();
            _cachedSettings.CloudToken = TxtGitToken.Password.Trim();
            _cachedSettings.RemoteRepoUrl = TxtRemoteUrl.Text.Trim();

            SettingsService.Save(_cachedSettings);
            MessageBox.Show("Settings encrypted and saved successfully!", "Settings Saved", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void BtnBrowse_Click(object sender, RoutedEventArgs e)
        {
            using (var dialog = new System.Windows.Forms.FolderBrowserDialog())
            {
                dialog.Description = "Select Git Repository / PLC Project folder";
                if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                {
                    TxtRepoPath.Text = dialog.SelectedPath;
                    _cachedSettings.LastRepoPath = dialog.SelectedPath;
                    SettingsService.Save(_cachedSettings); 
                }
            }
        }

        private void BtnBrowseTia_Click(object sender, RoutedEventArgs e)
        {
            using (var dialog = new System.Windows.Forms.OpenFileDialog())
            {
                dialog.Filter = "TIA Portal Projects (*.ap*)|*.ap*";
                dialog.Title = "Select TIA Portal project file";
                if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                {
                    TxtTiaProject.Text = dialog.FileName;
                    _cachedSettings.TiaProjectPath = dialog.FileName;
                    SettingsService.Save(_cachedSettings);
                }
            }
        }

        private async void BtnSync_Click(object sender, RoutedEventArgs e)
        {
            string repoPath = TxtRepoPath.Text.Trim();
            string commitMsg = TxtCommitMessage.Text.Trim();

            if (string.IsNullOrEmpty(repoPath) || string.IsNullOrEmpty(commitMsg))
            {
                MessageBox.Show("Please enter the repo path and a commit message.", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            DisableButtons();
            TxtConsoleLog.Clear();

            await Task.Run(() =>
            {
                try
                {
                    bool connected = _tiaService.ConnectOrStartInstance(_cachedSettings.TiaProjectPath, LogToConsole);
                    if (!connected) return;

                    List<string> files = _tiaService.ExportSoftwareBlocks(repoPath, LogToConsole);
                    if (files.Count > 0)
                    {
                        LogToConsole($"Normalizing {files.Count} XML files for stable diffs...");
                        foreach (var file in files) XmlNormalizer.NormalizeFile(file);

                        LogToConsole("Starting local Git commit...");
                        GitService.SyncToGit(repoPath, commitMsg, _cachedSettings.DeveloperName, _cachedSettings.DeveloperEmail, LogToConsole);
                    }
                }
                catch (Exception ex)
                {
                    LogToConsole($"CRITICAL ERROR: {ex.Message}");
                }
                finally
                {
                    // Ensure ghost process is killed even if something crashes
                    _tiaService.DisconnectAndCleanup(LogToConsole);
                }
            });

            EnableButtons();
        }

        private async void BtnPush_Click(object sender, RoutedEventArgs e)
        {
            string repoPath = TxtRepoPath.Text.Trim();
            if (string.IsNullOrEmpty(repoPath) || string.IsNullOrEmpty(_cachedSettings.CloudToken))
            {
                MessageBox.Show("Please make sure you have configured your token in the Settings tab.", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            var confirm = MessageBox.Show(
                "WARNING: You are about to push your local PLC blocks to the remote Cloud!\n\n" +
                "This will update the central repository for your entire team.\n\n" +
                "Do you want to proceed with the PUSH?",
                "Confirm Push",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning,
                MessageBoxResult.No); 

            if (confirm != MessageBoxResult.Yes)
            {
                LogToConsole("Push aborted by user.");
                return;
            }

            DisableButtons();
            await Task.Run(() => GitService.PushToRemote(repoPath, _cachedSettings.DeveloperName, _cachedSettings.CloudToken, _cachedSettings.RemoteRepoUrl, LogToConsole));
            EnableButtons();
        }

        private async void BtnPull_Click(object sender, RoutedEventArgs e)
        {
            string repoPath = TxtRepoPath.Text.Trim();
            if (string.IsNullOrEmpty(repoPath) || string.IsNullOrEmpty(_cachedSettings.CloudToken))
            {
                MessageBox.Show("Please configure your credentials and token first.", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            DisableButtons();
            await Task.Run(() =>
            {
                try
                {
                    GitService.PullFromRemote(repoPath, _cachedSettings.DeveloperName, _cachedSettings.DeveloperEmail, _cachedSettings.CloudToken, LogToConsole);
                }
                catch (Exception ex) when (ex.Message.Contains("conflicts prevent checkout") || 
                                           ex.Message.Contains("conflict") || 
                                           ex.Message.Contains("uncommitted changes") ||
                                           ex.Message.Contains("overwritten by merge"))
                {
                    Dispatcher.Invoke(() =>
                    {
                        var result = MessageBox.Show(
                            "Uncommitted local changes or conflicts detected.\n\nDo you want to FORCE pull and OVERWRITE your local logic with the remote one?", 
                            "Conflict Warning", 
                            MessageBoxButton.YesNo, 
                            MessageBoxImage.Warning);

                        if (result == MessageBoxResult.Yes)
                        {
                            Task.Run(() => GitService.ForcePullFromRemote(repoPath, _cachedSettings.DeveloperName, _cachedSettings.DeveloperEmail, _cachedSettings.CloudToken, LogToConsole));
                        }
                    });
                }
                catch (Exception ex)
                {
                    LogToConsole($"Pull Error: {ex.Message}");
                }
            });
            EnableButtons();
        }

        private void DisableButtons() { Dispatcher.Invoke(() => { BtnSync.IsEnabled = false; BtnPush.IsEnabled = false; BtnPull.IsEnabled = false; BtnCompare.IsEnabled = false; }); }
        private void EnableButtons() { Dispatcher.Invoke(() => { BtnSync.IsEnabled = true; BtnPush.IsEnabled = true; BtnPull.IsEnabled = true; BtnCompare.IsEnabled = true; }); }

        private async void BtnCompare_Click(object sender, RoutedEventArgs e)
        {
            string repoPath = TxtRepoPath.Text.Trim();

            if (string.IsNullOrEmpty(repoPath) || string.IsNullOrEmpty(_cachedSettings.CloudToken))
            {
                MessageBox.Show("Configure Token and Remote URL in Settings.", "Configuration Error", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            DisableButtons();
            LogToConsole("Analyzing cloud synchronization status...");

            List<DiffItem> remoteDiffs = null;
            await Task.Run(() =>
            {
                remoteDiffs = DiffService.GetCloudDifferences(repoPath, _cachedSettings.DeveloperName, _cachedSettings.CloudToken, _cachedSettings.RemoteRepoUrl, LogToConsole);
            });

            if (remoteDiffs != null && remoteDiffs.Count > 0)
            {
                var diffWindow = new DiffWindow(remoteDiffs) { Owner = this, Title = "Cloud Synchronization Report" };
                diffWindow.ShowDialog();
            }
            else
            {
                LogToConsole("Your repository is perfectly aligned with the remote server.");
            }

            EnableButtons();
        }

        private void LogToConsole(string message)
        {
            Dispatcher.Invoke(() => { TxtConsoleLog.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}"); TxtConsoleLog.ScrollToEnd(); });
        }
    }
}
