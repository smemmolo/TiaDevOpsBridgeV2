using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace TiaDevOpsBridge.Services
{
    public class AppSettings
    {
        public string RemoteUrl { get; set; }
        public string LocalPath { get; set; }
        public string GitUser { get; set; }
        public string EncryptedToken { get; set; }
    }

    public static class SettingsManager
    {
        private static readonly string SettingsFilePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "VciSettings.json");

        public static void SaveSettings(string remoteUrl, string localPath, string gitUser, string rawToken)
        {
            try
            {
                var settings = new AppSettings
                {
                    RemoteUrl = remoteUrl,
                    LocalPath = localPath,
                    GitUser = gitUser,
                    EncryptedToken = ProtectToken(rawToken)
                };

                string json = JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(SettingsFilePath, json);
            }
            catch { /* In produzione i fallimenti di salvataggio silenti sono accettabili per i settings */ }
        }

        public static AppSettings LoadSettings()
        {
            try
            {
                if (File.Exists(SettingsFilePath))
                {
                    string json = File.ReadAllText(SettingsFilePath);
                    return JsonSerializer.Deserialize<AppSettings>(json);
                }
            }
            catch { }
            return new AppSettings();
        }

        public static string UnprotectToken(string encryptedToken)
        {
            if (string.IsNullOrEmpty(encryptedToken)) return string.Empty;
            try
            {
                byte[] encryptedBytes = Convert.FromBase64String(encryptedToken);
                byte[] clearBytes = ProtectedData.Unprotect(encryptedBytes, null, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(clearBytes);
            }
            catch { return string.Empty; }
        }

        private static string ProtectToken(string rawToken)
        {
            if (string.IsNullOrEmpty(rawToken)) return string.Empty;
            try
            {
                byte[] clearBytes = Encoding.UTF8.GetBytes(rawToken);
                byte[] encryptedBytes = ProtectedData.Protect(clearBytes, null, DataProtectionScope.CurrentUser);
                return Convert.ToBase64String(encryptedBytes);
            }
            catch { return string.Empty; }
        }
    }
}