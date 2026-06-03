using Siemens.Engineering;
using Siemens.Engineering.HW;
using Siemens.Engineering.HW.Features;
using Siemens.Engineering.SW;
using Siemens.Engineering.SW.Blocks;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace TiaDevOpsBridge.Services
{
    public class TiaOpennessService
    {
        private TiaPortal _tiaInstance;
        private Project _activeProject;

        public bool AttachToActiveProject(Action<string> logCallback)
        {
            try
            {
                logCallback("Suche nach einem aktiven TIA Portal...");
                var processes = TiaPortal.GetProcesses();

                if (processes.Count == 0)
                {
                    logCallback("Fehler: TIA Portal muss geöffnet sein (mit geladenem Projekt).");
                    return false;
                }

                _tiaInstance = processes[0].Attach();
                _activeProject = _tiaInstance.Projects.FirstOrDefault();

                if (_activeProject == null)
                {
                    logCallback("Fehler: TIA Portal läuft, aber es ist kein Projekt geöffnet.");
                    return false;
                }

                logCallback($"Erfolgreich mit Projekt '{_activeProject.Name}' verbunden.");
                return true;
            }
            catch (Exception ex)
            {
                logCallback($"TIA Verbindungsfehler: {ex.Message}");
                return false;
            }
        }

        public List<string> ExportAllBlocks(string repositoryPath, Action<string> logCallback)
        {
            var exportedFiles = new List<string>();
            if (_activeProject == null) return exportedFiles;

            string targetFolder = Path.Combine(repositoryPath, "PLC_Src");
            if (!Directory.Exists(targetFolder)) Directory.CreateDirectory(targetFolder);

            logCallback("Starte Export der SPS-Bausteine in den Git-Workspace...");

            foreach (var device in _activeProject.Devices)
            {
                foreach (var item in device.DeviceItems)
                {
                    var container = item.GetService<SoftwareContainer>();
                    if (container != null && container.Software is PlcSoftware plcSoftware)
                    {
                        ProcessBlockGroup(plcSoftware.BlockGroup, targetFolder, exportedFiles, logCallback);
                    }
                }
            }

            return exportedFiles;
        }

        private void ProcessBlockGroup(PlcBlockGroup group, string targetFolder, List<string> exportedFiles, Action<string> logCallback)
        {
            foreach (var block in group.Blocks)
            {
                // Ignoriere geschützte Systembausteine
                //if (block.IsSystemBlock) continue;

                string cleanName = block.Name.Replace("\"", "").Replace("/", "_").Replace("\\", "_");
                string fileTarget = Path.Combine(targetFolder, $"{cleanName}.xml");

                try
                {
                    // WICHTIG: TIA mag es oft nicht, wenn man existierende Dateien überschreibt.
                    // Wir exportieren in eine Temp-Datei und benennen sie dann um.
                    string tempTarget = fileTarget + ".tmp";
                    if (File.Exists(tempTarget)) File.Delete(tempTarget);

                    block.Export(new FileInfo(tempTarget), ExportOptions.WithDefaults);

                    if (File.Exists(fileTarget)) File.Delete(fileTarget);
                    File.Move(tempTarget, fileTarget);

                    exportedFiles.Add(fileTarget);
                }
                catch (Exception ex)
                {
                    logCallback($"Warnung bei {block.Name}: {ex.Message}");
                }
            }

            foreach (var subGroup in group.Groups)
            {
                ProcessBlockGroup(subGroup, targetFolder, exportedFiles, logCallback);
            }
        }
    }
}