using System.Collections.Generic;
using System.Windows;
using TiaDevOpsBridge.Services;

namespace TiaDevOpsBridge
{
    public partial class DiffWindow : Window
    {
        public DiffWindow(List<DiffItem> differences)
        {
            InitializeComponent();
            ListDiff.ItemsSource = differences;
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }

        private void ListDiff_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (ListDiff.SelectedItem is DiffItem selected)
            {
                if (selected.Status == "Deleted") return;

                var mainWindow = (MainWindow)this.Owner;
                string repoPath = ((MainWindow)this.Owner).TxtLocalPath.Text;
                string remoteUrl = mainWindow.TxtRemoteUrl.Text.Trim();

                // Accessing the specific cloud patch routine with all environment references
                string diffText = DiffService.GetCloudPatchForFile(repoPath, selected.BlockName, remoteUrl);

                var detailWindow = new DiffDetailWindow()
                {
                    Owner = this
                };
                detailWindow.TxtTitle.Text = $"Cloud Delta Analysis for: {selected.BlockName}";
                detailWindow.TxtDiff.Text = diffText;
                detailWindow.ShowDialog();
            }
        }
    }
}