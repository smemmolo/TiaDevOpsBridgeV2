using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;

namespace TiaDevOpsBridge.Services
{
    public class AppSettings
    {
        public string DeveloperName { get; set; } = "Automated Engineer";
        public string DeveloperEmail { get; set; } = "dev@company.com";
        public string CloudToken { get; set; } = "";
        public string RemoteRepoUrl { get; set; } = "";
        public string LastRepoPath { get; set; } = "";
        public string TiaProjectPath { get; set; } = "";
    }

    public class SettingsService
    {
        private static readonly string FilePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "appsettings.xml");

        public static AppSettings Load()
        {
            var settings = new AppSettings();
            if (!File.Exists(FilePath)) return settings;

            try
            {
                var doc = XDocument.Load(FilePath);
                var root = doc.Root;
                if (root != null)
                {
                    settings.DeveloperName = root.Element("DeveloperName")?.Value ?? settings.DeveloperName;
                    settings.DeveloperEmail = root.Element("DeveloperEmail")?.Value ?? settings.DeveloperEmail;
                    settings.RemoteRepoUrl = root.Element("RemoteRepoUrl")?.Value ?? "";
                    settings.LastRepoPath = root.Element("LastRepoPath")?.Value ?? "";
                    settings.TiaProjectPath = root.Element("TiaProjectPath")?.Value ?? "";

                    string encryptedToken = root.Element("CloudToken")?.Value ?? "";
                    if (!string.IsNullOrEmpty(encryptedToken))
                    {
                        settings.CloudToken = DecryptToken(encryptedToken);
                    }
                }
            }
            catch
            {
                // Return defaults if file is corrupted
            }
            return settings;
        }

        public static void Save(AppSettings settings)
        {
            try
            {
                string encryptedToken = string.IsNullOrEmpty(settings.CloudToken) 
                    ? "" 
                    : EncryptToken(settings.CloudToken);

                var doc = new XDocument(
                    new XElement("Settings",
                        new XElement("DeveloperName", settings.DeveloperName),
                        new XElement("DeveloperEmail", settings.DeveloperEmail),
                        new XElement("CloudToken", encryptedToken),
                        new XElement("RemoteRepoUrl", settings.RemoteRepoUrl),
                        new XElement("LastRepoPath", settings.LastRepoPath),
                        new XElement("TiaProjectPath", settings.TiaProjectPath)
                    )
                );
                doc.Save(FilePath);
            }
            catch
            {
                // Silently fail to avoid crashing the app on exit
            }
        }

        private static string EncryptToken(string plainText)
        {
            try
            {
                byte[] data = Encoding.UTF8.GetBytes(plainText);
                // Encrypt using Windows DPAPI (tied to current user)
                byte[] encrypted = ProtectedData.Protect(data, null, DataProtectionScope.CurrentUser);
                return Convert.ToBase64String(encrypted);
            }
            catch { return ""; }
        }

        private static string DecryptToken(string encryptedText)
        {
            try
            {
                byte[] data = Convert.FromBase64String(encryptedText);
                byte[] decrypted = ProtectedData.Unprotect(data, null, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(decrypted);
            }
            catch { return ""; }
        }
    }
}
