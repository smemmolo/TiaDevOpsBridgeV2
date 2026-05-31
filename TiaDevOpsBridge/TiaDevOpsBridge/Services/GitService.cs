using System;
using System.IO;
using System.Linq;
using LibGit2Sharp;

namespace TiaDevOpsBridge.Services
{
    public class GitService
    {
        public static void SyncToGit(string repoPath, string commitMessage, string authorName, string authorEmail, Action<string> logCallback)
        {
            try
            {
                if (!Repository.IsValid(repoPath))
                {
                    logCallback("Directory is not a Git repo. Initializing a new one...");
                    Repository.Init(repoPath);
                    logCallback("Git repository initialized.");
                }

                using (var repo = new Repository(repoPath))
                {
                    Commands.Stage(repo, "*");

                    if (!repo.RetrieveStatus(new StatusOptions()).IsDirty)
                    {
                        logCallback("Working tree clean. Nothing to commit.");
                        return;
                    }

                    var signature = new Signature(authorName, authorEmail, DateTimeOffset.Now);
                    Commit commit = repo.Commit(commitMessage, signature, signature);
                    logCallback($"Commit successful! Hash: {commit.Id.ToString().Substring(0, 7)}");
                }
            }
            catch (Exception ex)
            {
                logCallback($"Local Git error: {ex.Message}");
            }
        }

        public static void PushToRemote(string repoPath, string username, string token, string remoteUrl, Action<string> logCallback)
        {
            try
            {
                using (var repo = new Repository(repoPath))
                {
                    var remote = repo.Network.Remotes["origin"];

                    if (remote == null)
                    {
                        if (string.IsNullOrEmpty(remoteUrl))
                        {
                            logCallback("Error: Nessun server remoto configurato. Inserisci l'URL nel menu Impostazioni.");
                            return;
                        }

                        logCallback($"Configurazione collegamento al server cloud: {remoteUrl}");
                        remote = repo.Network.Remotes.Add("origin", remoteUrl);
                    }

                    var options = new PushOptions
                    {
                        CredentialsProvider = (_url, _user, _cred) => new UsernamePasswordCredentials { Username = username, Password = token }
                    };

                    logCallback("Pushing changes to remote...");
                    repo.Network.Push(repo.Head, options);
                    logCallback("Push complete. Code is live on the remote server.");
                }
            }
            catch (Exception ex)
            {
                logCallback($"Push failed. Check your token, URL, and permissions. Details: {ex.Message}");
            }
        }

        public static void PullFromRemote(string repoPath, string username, string email, string token, Action<string> logCallback)
        {
            using (var repo = new Repository(repoPath))
            {
                var options = new PullOptions
                {
                    FetchOptions = new FetchOptions
                    {
                        CredentialsProvider = (_url, _user, _cred) => new UsernamePasswordCredentials { Username = username, Password = token }
                    }
                };

                var signature = new Signature(username, email, DateTimeOffset.Now);
                logCallback("Fetching from remote...");
                
                Commands.Pull(repo, signature, options);
                logCallback("Pull complete. Local repository is up to date.");
            }
        }

        public static void ForcePullFromRemote(string repoPath, string username, string email, string token, Action<string> logCallback)
        {
            try
            {
                using (var repo = new Repository(repoPath))
                {
                    logCallback("Performing Hard Reset: wiping uncommitted local changes...");
                    repo.Reset(ResetMode.Hard, repo.Head.Tip);

                    logCallback("Pulling from remote...");
                    var options = new PullOptions
                    {
                        FetchOptions = new FetchOptions
                        {
                            CredentialsProvider = (_url, _user, _cred) => new UsernamePasswordCredentials { Username = username, Password = token }
                        }
                    };
                    var signature = new Signature(username, email, DateTimeOffset.Now);
                    Commands.Pull(repo, signature, options);
                    
                    logCallback("Forced pull complete. Local repo now matches remote exactly.");
                }
            }
            catch (Exception ex)
            {
                logCallback($"Critical error during forced pull: {ex.Message}");
            }
        }
    }
}
