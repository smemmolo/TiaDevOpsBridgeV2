using LibGit2Sharp;
using System;
using System.Collections.Generic;
using System.Linq;

namespace TiaDevOpsBridge.Services
{
    public class DiffItem
    {
        public string BlockName { get; set; }
        public string Status { get; set; }
        public string StatusColor { get; set; }
        public string IconPath { get; set; }
        public string LastCommitMessage { get; set; }
        public string LastAuthor { get; set; }
        public string LocalHash { get; set; }
        public string RemoteHash { get; set; }
    }

    public class DiffService
    {
        public static List<DiffItem> GetLocalDifferences(string repoPath)
        {
            var diffs = new List<DiffItem>();
            try
            {
                if (!Repository.IsValid(repoPath)) return diffs;
                using (var repo = new Repository(repoPath))
                {
                    var status = repo.RetrieveStatus(new StatusOptions { IncludeUnaltered = false });
                    string localSha = repo.Head.Tip?.Id.ToString().Substring(0, 7) ?? "0000000";

                    foreach (var item in status)
                    {
                        // Sfoltimento immediato: escludiamo tutto ciò che non è un estratto sorgente PLC
                        if (!item.FilePath.StartsWith("PLC_Src/", StringComparison.OrdinalIgnoreCase) &&
                            !item.FilePath.StartsWith("PLC_Src\\", StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        string cleanName = item.FilePath.Replace("PLC_Src/", "").Replace("PLC_Src\\", "").Replace(".xml", "");
                        var lastCommit = repo.Commits.QueryBy(item.FilePath).FirstOrDefault()?.Commit;

                        diffs.Add(new DiffItem
                        {
                            BlockName = cleanName,
                            Status = item.State.ToString(),
                            StatusColor = "#f59e0b",
                            IconPath = "🔄",
                            LastCommitMessage = lastCommit?.MessageShort ?? "No local history",
                            LastAuthor = lastCommit?.Author.Name ?? "Unknown",
                            LocalHash = localSha,
                            RemoteHash = "Uncommitted"
                        });
                    }
                }
            }
            catch { }
            return diffs;
        }

        public static List<DiffItem> GetCloudDifferences(string repoPath, string username, string token, string remoteUrl, Action<string> logCallback)
        {
            var diffs = new List<DiffItem>();
            try
            {
                using (var repo = new Repository(repoPath))
                {
                    var remote = repo.Network.Remotes["origin"] ?? repo.Network.Remotes.Add("origin", remoteUrl);

                    var options = new FetchOptions
                    {
                        CredentialsProvider = (_url, _user, _cred) => new UsernamePasswordCredentials { Username = username, Password = token }
                    };
                    Commands.Fetch(repo, remote.Name, remote.FetchRefSpecs.Select(x => x.Specification), options, null);

                    var remoteBranch = repo.Branches["origin/main"];
                    if (remoteBranch == null) return diffs;

                    // Estrazione globale dei due hash di riferimento per il confronto
                    string localSha = repo.Head.Tip?.Id.ToString().Substring(0, 7) ?? "0000000";
                    string remoteSha = remoteBranch.Tip?.Id.ToString().Substring(0, 7) ?? "0000000";

                    var comparison = repo.Diff.Compare<TreeChanges>(repo.Head.Tip.Tree, remoteBranch.Tip.Tree);

                    foreach (var change in comparison)
                    {
                        // WHITELIST: Tagliamo fuori i file spazzatura di TIA Portal dall'albero delle differenze
                        if (!change.Path.StartsWith("PLC_Src/", StringComparison.OrdinalIgnoreCase) &&
                            !change.Path.StartsWith("PLC_Src\\", StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        string cleanName = change.Path.Replace("PLC_Src/", "").Replace("PLC_Src\\", "").Replace(".xml", "");
                        var lastCommit = repo.Commits.QueryBy(change.Path).FirstOrDefault()?.Commit;

                        var item = new DiffItem
                        {
                            BlockName = cleanName,
                            LastCommitMessage = lastCommit?.MessageShort ?? "Sync metadata context",
                            LastAuthor = lastCommit?.Author.Name ?? "System Pipeline",
                            LocalHash = localSha,
                            RemoteHash = remoteSha
                        };

                        if (change.Status == ChangeKind.Modified) { item.Status = "Needs Pull"; item.StatusColor = "#f59e0b"; item.IconPath = "☁️"; }
                        else if (change.Status == ChangeKind.Added) { item.Status = "New on Cloud"; item.StatusColor = "#3b82f6"; item.IconPath = "➕"; }
                        else if (change.Status == ChangeKind.Deleted) { item.Status = "Local Only"; item.StatusColor = "#10b981"; item.IconPath = "💻"; }

                        diffs.Add(item);
                    }
                }
            }
            catch (Exception ex) { logCallback($"Cloud validation tracing failed: {ex.Message}"); }
            return diffs;
        }

        /*
        public static string GetCloudPatchForFile(string repoPath, string blockName, string remoteUrl)
        {
            try
            {
                using (var repo = new Repository(repoPath))
                {
                    string filePath = $"PLC_Src/{blockName}.xml";
                    var remote = repo.Network.Remotes["origin"] ?? repo.Network.Remotes.Add("origin", remoteUrl);
                    var remoteBranch = repo.Branches["origin/main"];

                    if (remoteBranch == null) return "Error: Remote branch 'origin/main' not found.";

                    var patch = repo.Diff.Compare<Patch>(repo.Head.Tip.Tree, remoteBranch.Tip.Tree, new System.Collections.Generic.List<string> { filePath });
                    if (patch == null || string.IsNullOrEmpty(patch.Content)) return "No detectable modifications.";

                    var summary = new System.Text.StringBuilder();
                    var lines = patch.Content.Split('\n');

                    foreach (var line in lines)
                    {
                        string content = line.Trim();
                        if (content.StartsWith("+++") || content.StartsWith("---") || content.StartsWith("index")) continue;

                        string prefix = line.StartsWith("+") ? "[ADDED] " : (line.StartsWith("-") ? "[REMOVED] " : "");
                        if (string.IsNullOrEmpty(prefix)) continue;

                        if (content.Contains("<") && content.Contains(">"))
                        {
                            string clean = content.Replace("<", "").Replace(">", "").Replace("/", "").Replace("\"", "");

                            if (clean.StartsWith("Multilingual") || clean.StartsWith("NetworkSource") ||
                                clean.StartsWith("SW.Blocks") || clean.StartsWith("AttributeList") ||
                                clean.StartsWith("ObjectList") || clean.StartsWith("Culture") ||
                                clean.StartsWith("Access Scope") || clean.StartsWith("Symbol") ||
                                clean.StartsWith("Wires") || clean.StartsWith("Wire") ||
                                clean.StartsWith("NameCon") || clean.StartsWith("IdentCon") ||
                                clean.StartsWith("Powerrail") || clean.StartsWith("FlgNet"))
                            {
                                continue;
                            }

                            if (clean.Contains("Component Name="))
                            {
                                string varName = clean.Replace("Component Name=", "");
                                summary.AppendLine($"{prefix} Variable: {varName}");
                            }
                            else if (clean.Contains("Part Name="))
                            {
                                string partName = clean.Replace("Part Name=", "");
                                summary.AppendLine($"{prefix} Ladder Element: {partName}");
                            }
                        }
                    }

                    return summary.Length > 0 ? summary.ToString() : "Logic changed, but no variables or ladder elements were altered.";
                }
            }
            catch (Exception ex) { return $"Parser Error: {ex.Message}"; }
        }
        */

        public static string GetCloudPatchForFile(string repoPath, string blockName, string remoteUrl)
        {
            try
            {
                using (var repo = new Repository(repoPath))
                {
                    string filePath = $"PLC_Src/{blockName}.xml";
                    var remote = repo.Network.Remotes["origin"] ?? repo.Network.Remotes.Add("origin", remoteUrl);
                    var remoteBranch = repo.Branches["origin/main"];

                    if (remoteBranch == null) return "Error: Remote branch Reference mapping failed.";

                    var patch = repo.Diff.Compare<Patch>(repo.Head.Tip.Tree, remoteBranch.Tip.Tree, new System.Collections.Generic.List<string> { filePath });
                    if (patch == null || string.IsNullOrEmpty(patch.Content)) return "No syntax tracking modifications detected.";

                    var summary = new System.Text.StringBuilder();
                    var lines = patch.Content.Split('\n');

                    string currentNetwork = "Global Scope Reference";
                    int networkCounter = 0;

                    foreach (var line in lines)
                    {
                        string content = line.Trim();
                        if (content.StartsWith("+++") || content.StartsWith("---") || content.StartsWith("index")) continue;

                        if (content.Contains("FlgNet")) { networkCounter++; currentNetwork = $"Network {networkCounter}"; continue; }

                        string prefix = line.StartsWith("+") ? "[ADDED] " : (line.StartsWith("-") ? "[REMOVED] " : "");
                        if (string.IsNullOrEmpty(prefix)) continue;

                        string clean = content.Replace("<", "").Replace(">", "").Replace("/", "").Replace("\"", "").Trim();

                        if (clean.Contains("Component Name="))
                        {
                            summary.AppendLine($"{prefix} {currentNetwork} | Variable: {clean.Replace("Component Name=", "").Trim()}");
                        }
                        else if (clean.Contains("Part Name="))
                        {
                            summary.AppendLine($"{prefix} {currentNetwork} | Ladder Element: {clean.Replace("Part Name=", "").Trim()}");
                        }
                    }
                    return summary.Length > 0 ? summary.ToString() : "Configuration structural delta shifted, no logic modifications found.";
                }
            }
            catch (Exception ex) { return $"Parser Execution Interrupted: {ex.Message}"; }
        }
public static string GetCleanPatchForFile(string repoPath, string blockName)
        {
            try
            {
                using (var repo = new Repository(repoPath))
                {
                    string filePath = $"PLC_Src/{blockName}.xml";
                    var patch = repo.Diff.Compare<Patch>(repo.Head.Tip.Tree, DiffTargets.WorkingDirectory, new System.Collections.Generic.List<string> { filePath });

                    if (string.IsNullOrEmpty(patch?.Content)) return "No detectable modifications.";

                    var rawLines = new System.Collections.Generic.List<string>();
                    var lines = patch.Content.Split('\n');

                    foreach (var line in lines)
                    {
                        if (line.StartsWith("+") && !line.StartsWith("+++"))
                            rawLines.Add("[ADDED] " + line.Substring(1).Trim());
                        else if (line.StartsWith("-") && !line.StartsWith("---"))
                            rawLines.Add("[REMOVED] " + line.Substring(1).Trim());
                    }

                    return rawLines.Count > 0 ? string.Join("\n", rawLines) : "Modifica rilevata, testo non estraibile.";
                }
            }
            catch (Exception ex)
            {
                return $"Parser Error: {ex.Message}";
            }
        }
    }
}