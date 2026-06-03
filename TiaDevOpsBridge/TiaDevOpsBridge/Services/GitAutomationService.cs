using LibGit2Sharp;
using System;
using System.IO;
using System.Linq;

namespace TiaDevOpsBridge.Services
{
    public class GitAutomationService
    {
        public bool CloneOrVerifyRepository(string remoteUrl, string localPath, string username, string token, Action<string> logCallback)
        {
            try
            {
                if (!Directory.Exists(localPath))
                {
                    Directory.CreateDirectory(localPath);
                }

                if (Repository.IsValid(localPath))
                {
                    logCallback("Repository Git locale rilevato. Sincronizzazione in corso (Fetch)...");
                    using (var repo = new Repository(localPath))
                    {
                        var options = new FetchOptions
                        {
                            CredentialsProvider = (_url, _user, _cred) => new UsernamePasswordCredentials { Username = username, Password = token }
                        };
                        var remote = repo.Network.Remotes["origin"];
                        if (remote != null)
                        {
                            Commands.Fetch(repo, remote.Name, remote.FetchRefSpecs.Select(x => x.Specification), options, null);
                        }
                    }
                    return true;
                }

                logCallback("Clonazione del repository remoto in corso. Attendere...");

                var cloneOptions = new CloneOptions
                {
                    IsBare = false
                };
                cloneOptions.FetchOptions.CredentialsProvider = (_url, _user, _cred) => new UsernamePasswordCredentials { Username = username, Password = token };

                Repository.Clone(remoteUrl, localPath, cloneOptions);
                logCallback("Klonen erfolgreich abgeschlossen.");
                return true;
            }
            catch (Exception ex)
            {
                logCallback($"Errore di rete Git: {ex.Message}");
                return false;
            }
        }
    }
}