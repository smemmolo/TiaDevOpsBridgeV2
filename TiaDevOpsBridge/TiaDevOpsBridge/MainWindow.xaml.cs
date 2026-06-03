using System;
using System.Threading.Tasks;
using System.Windows;
using TiaDevOpsBridge.Services;

namespace TiaDevOpsBridge
{
    public partial class MainWindow : Window
    {
        private readonly GitWorkspaceManager _gitManager;

        public MainWindow()
        {
            InitializeComponent();
            _gitManager = new GitWorkspaceManager();
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            LogToConsole("VCI Companion avviato. Caricamento configurazioni precedenti...");

            // Carica i dati salvati
            var settings = SettingsManager.LoadSettings();
            TxtRemoteUrl.Text = settings.RemoteUrl;
            TxtLocalPath.Text = settings.LocalPath;
            TxtGitUser.Text = settings.GitUser;
            TxtGitToken.Password = SettingsManager.UnprotectToken(settings.EncryptedToken);
        }

        private void BtnBrowse_Click(object sender, RoutedEventArgs e)
        {
            // Utilizzo del FolderBrowserDialog standard di Windows
            using (var dialog = new System.Windows.Forms.FolderBrowserDialog())
            {
                dialog.Description = "Seleziona la cartella locale del Workspace VCI";
                dialog.ShowNewFolderButton = true;

                if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                {
                    TxtLocalPath.Text = dialog.SelectedPath;
                }
            }
        }

        private async void BtnPull_Click(object sender, RoutedEventArgs e)
        {
            if (!ValidateInputs()) return;
            SaveCurrentSettings(); // Salva i dati al click

            SetButtonsState(false);
            TxtConsole.Clear();

            string url = TxtRemoteUrl.Text.Trim();
            string path = TxtLocalPath.Text.Trim();
            string user = TxtGitUser.Text.Trim();
            string token = TxtGitToken.Password.Trim();

            await Task.Run(() =>
            {
                if (_gitManager.InitializeOrVerifyRepo(url, path, user, token, LogToConsole))
                {
                    _gitManager.PullFromCloud(path, user, token, LogToConsole);
                }
            });

            SetButtonsState(true);
        }

        private async void BtnPush_Click(object sender, RoutedEventArgs e)
        {
            if (!ValidateInputs()) return;

            string commitMsg = TxtCommitMsg.Text.Trim();
            if (string.IsNullOrEmpty(commitMsg))
            {
                System.Windows.MessageBox.Show("Inserisci un messaggio di commit valido per descrivere le modifiche.", "Validazione", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            SaveCurrentSettings(); // Salva i dati al click

            SetButtonsState(false);
            TxtConsole.Clear();

            string url = TxtRemoteUrl.Text.Trim();
            string path = TxtLocalPath.Text.Trim();
            string user = TxtGitUser.Text.Trim();
            string token = TxtGitToken.Password.Trim();

            await Task.Run(() =>
            {
                if (_gitManager.InitializeOrVerifyRepo(url, path, user, token, LogToConsole))
                {
                    _gitManager.NormalizeAndPushToCloud(path, commitMsg, user, token, LogToConsole);
                }
            });

            SetButtonsState(true);
        }

        private void SaveCurrentSettings()
        {
            SettingsManager.SaveSettings(
                TxtRemoteUrl.Text.Trim(),
                TxtLocalPath.Text.Trim(),
                TxtGitUser.Text.Trim(),
                TxtGitToken.Password.Trim()
            );
        }

        private bool ValidateInputs()
        {
            if (string.IsNullOrEmpty(TxtRemoteUrl.Text) || string.IsNullOrEmpty(TxtLocalPath.Text) ||
                string.IsNullOrEmpty(TxtGitUser.Text) || string.IsNullOrEmpty(TxtGitToken.Password))
            {
                System.Windows.MessageBox.Show("Compila tutti i campi di configurazione, incluso il Token Git.", "Errore", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }
            return true;
        }

        private void SetButtonsState(bool isEnabled)
        {
            Dispatcher.Invoke(() =>
            {
                BtnPull.IsEnabled = isEnabled;
                BtnPush.IsEnabled = isEnabled;
            });
        }

        private void LogToConsole(string message)
        {
            Dispatcher.Invoke(() =>
            {
                TxtConsole.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}");
                TxtConsole.ScrollToEnd();
            });
        }
    }
}