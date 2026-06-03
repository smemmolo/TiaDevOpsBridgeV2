using LibGit2Sharp;
using System;
using System.IO;
using System.Linq;

namespace TiaDevOpsBridge.Services
{
    public class GitWorkspaceManager
    {
        public bool InitializeOrVerifyRepo(string remoteUrl, string localPath, string username, string token, Action<string> logCallback)
        {
            try
            {
                if (!Directory.Exists(localPath)) Directory.CreateDirectory(localPath);

                if (Repository.IsValid(localPath))
                {
                    logCallback("Workspace Git locale verificato.");
                    return true;
                }

                logCallback("Inizializzazione del nuovo Workspace VCI dal Cloud in corso...");
                var cloneOptions = new CloneOptions { IsBare = false };
                cloneOptions.FetchOptions.CredentialsProvider = (_url, _user, _cred) => new UsernamePasswordCredentials { Username = username, Password = token };

                Repository.Clone(remoteUrl, localPath, cloneOptions);
                logCallback("Workspace clonato con successo. Ora puoi collegarlo al VCI di TIA Portal.");
                return true;
            }
            catch (Exception ex)
            {
                logCallback($"Errore di connessione Git: {ex.Message}");
                return false;
            }
        }

        public void PullFromCloud(string localPath, string username, string token, Action<string> logCallback)
        {
            try
            {
                using (var repo = new Repository(localPath))
                {
                    var signature = new Signature(username, "auto@tiadevops.com", DateTimeOffset.Now);
                    var pullOptions = new PullOptions
                    {
                        FetchOptions = new FetchOptions
                        {
                            CredentialsProvider = (_url, _user, _cred) => new UsernamePasswordCredentials { Username = username, Password = token }
                        },
                        MergeOptions = new MergeOptions { FailOnConflict = true } // Sicurezza: previene merge testuali corrotti
                    };

                    logCallback("Ricerca aggiornamenti dal Cloud...");
                    var result = Commands.Pull(repo, signature, pullOptions);

                    if (result.Status == MergeStatus.UpToDate)
                        logCallback("Il tuo Workspace è già aggiornato con il Cloud.");
                    else
                        logCallback($"Pull completato ({result.Status}). Vai su TIA Portal VCI per importare le modifiche.");
                }
            }
            catch (MergeFetchHeadNotFoundException)
            {
                logCallback("Il server remoto non ha ancora un branch principale. Fai prima un Push.");
            }
            catch (Exception ex)
            {
                logCallback($"Errore durante il Pull: {ex.Message}");
                logCallback("SUGGERIMENTO: Potrebbe esserci un conflitto nei file XML. Risolvi il conflitto prima di riprovare.");
            }
        }

        public void NormalizeAndPushToCloud(string localPath, string commitMessage, string username, string token, Action<string> logCallback)
        {
            try
            {
                // 1. Normalizzazione (Il vero valore aggiunto per i file di Siemens)
                logCallback("Avvio Normalizzazione XML del Workspace VCI...");
                int normalizedCount = 0;
                string[] xmlFiles = Directory.GetFiles(localPath, "*.xml", SearchOption.AllDirectories);

                foreach (var file in xmlFiles)
                {
                    // Chiamata alla tua classe XmlNormalizer esistente
                    XmlNormalizer.NormalizeFile(file);
                    normalizedCount++;
                }
                logCallback($"Normalizzati {normalizedCount} blocchi PLC.");

                // 2. Commit & Push
                using (var repo = new Repository(localPath))
                {
                    Commands.Stage(repo, "*");

                    if (!repo.RetrieveStatus(new StatusOptions()).IsDirty)
                    {
                        logCallback("Nessuna modifica rilevata nel codice logico dopo la normalizzazione.");
                        return;
                    }

                    var signature = new Signature(username, "auto@tiadevops.com", DateTimeOffset.Now);
                    Commit commit = repo.Commit(commitMessage, signature, signature);
                    logCallback($"Commit creato: {commit.Id.ToString().Substring(0, 7)}");

                    var pushOptions = new PushOptions
                    {
                        CredentialsProvider = (_url, _user, _cred) => new UsernamePasswordCredentials { Username = username, Password = token }
                    };

                    logCallback("Invio delle modifiche al Cloud in corso...");
                    repo.Network.Push(repo.Head, pushOptions);
                    logCallback("Push completato con successo. Il team ha ora accesso alle tue modifiche.");
                }
            }
            catch (Exception ex)
            {
                logCallback($"Errore critico durante il Push: {ex.Message}");
            }
        }
    }
}