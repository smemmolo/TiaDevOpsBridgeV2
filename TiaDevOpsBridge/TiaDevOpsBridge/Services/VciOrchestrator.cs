using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using LibGit2Sharp;

namespace TiaDevOpsBridge.Services
{
    public class VciOrchestrator
    {
        private readonly GitAutomationService _gitService;
        private readonly TiaOpennessService _tiaService;

        public VciOrchestrator()
        {
            _gitService = new GitAutomationService();
            _tiaService = new TiaOpennessService();
        }

        public async Task ExecuteFullSyncAsync(
            string remoteUrl,
            string localRepoPath,
            string gitUsername,
            string gitToken,
            string commitMessage,
            Action<string> logger)
        {
            await Task.Run(() =>
            {
                logger("--- STARTE DEVOPS PIPELINE ---");

                // 1. Git Repository klonen oder überprüfen
                bool isGitReady = _gitService.CloneOrVerifyRepository(remoteUrl, localRepoPath, gitUsername, gitToken, logger);
                if (!isGitReady) return;

                // 2. Mit dem offenen TIA Portal verbinden
                if (!_tiaService.AttachToActiveProject(logger)) return;

                // 3. SPS-Bausteine exportieren
                List<string> exportedFiles = _tiaService.ExportAllBlocks(localRepoPath, logger);
                if (exportedFiles.Count == 0)
                {
                    logger("Abbruch: Keine SPS-Bausteine gefunden oder Export fehlgeschlagen.");
                    return;
                }

                // 4. XML-Dateien deterministisch normalisieren
                logger($"Normalisiere {exportedFiles.Count} XML-Dateien...");
                foreach (var file in exportedFiles)
                {
                    XmlNormalizer.NormalizeFile(file);
                }

                // 5. Lokaler Commit
                logger("Erstelle Git Commit...");
                GitService.SyncToGit(localRepoPath, commitMessage, gitUsername, "auto@devops.com", logger);

                // 6. Direkter Push in die Cloud über LibGit2Sharp (umgeht Parameter-Fehler)
                try
                {
                    logger("Push in die Cloud wird ausgeführt...");
                    using (var repo = new Repository(localRepoPath))
                    {
                        var options = new PushOptions
                        {
                            CredentialsProvider = (_url, _user, _cred) => new UsernamePasswordCredentials { Username = gitUsername, Password = gitToken }
                        };
                        repo.Network.Push(repo.Head, options);
                        logger("Push erfolgreich! Das Cloud-Repository ist nun auf dem neuesten Stand.");
                    }
                }
                catch (Exception ex)
                {
                    logger($"Fehler beim Hochladen in die Cloud: {ex.Message}");
                }

                logger("--- PIPELINE ERFOLGREICH ABGESCHLOSSEN ---");
            });
        }
    }
}