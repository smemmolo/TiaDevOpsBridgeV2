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
        private TiaPortal? _tiaInstance;
        private Project? _activeProject;

        private bool _isHeadlessMode = false;

        public bool ConnectOrStartInstance(string projectPath, Action<string> logCallback)
        {
            _isHeadlessMode = false;

            // 1. Quick attach (if TIA is already open)
            var processes = TiaPortal.GetProcesses();
            if (processes.Count > 0)
            {
                logCallback("Found an active TIA Portal instance. Attaching...");
                _tiaInstance = processes[0].Attach();
                _activeProject = _tiaInstance.Projects.FirstOrDefault();
                if (_activeProject != null) return true;
            }

            // 2. Headless mode (start a new instance in background)
            if (string.IsNullOrEmpty(projectPath) || !File.Exists(projectPath))
            {
                logCallback("ERROR: No TIA Portal instance running and no valid project path (.ap1x) provided.");
                return false;
            }

            try
            {
                logCallback("Starting TIA Portal in background (CI/CD mode). This might take a few minutes...");
                _isHeadlessMode = true;
                
                _tiaInstance = new TiaPortal(TiaPortalMode.WithoutUserInterface);
                
                logCallback("Engine started. Opening project file...");
                _activeProject = _tiaInstance.Projects.Open(new FileInfo(projectPath));
                
                logCallback($"Project {_activeProject.Name} opened successfully in background.");
                return true;
            }
            catch (Exception ex)
            {
                logCallback($"Fatal error while starting background instance: {ex.Message}");
                return false;
            }
        }

        public void DisconnectAndCleanup(Action<string> logCallback)
        {
            if (_isHeadlessMode && _tiaInstance != null)
            {
                logCallback("Closing background TIA Portal instance and cleaning up memory...");
                _activeProject?.Close();
                _tiaInstance.Dispose(); // Kill the zombie process
                _tiaInstance = null;
            }
        }

        public List<string> ExportSoftwareBlocks(string repositoryPath, Action<string> logCallback)
        {
            var exportedFiles = new List<string>();
            if (_activeProject == null)
            {
                logCallback("Consistency error: Project is not initialized.");
                return exportedFiles;
            }

            string exportFolder = Path.Combine(repositoryPath, "PLC_Src");
            if (!Directory.Exists(exportFolder))
            {
                Directory.CreateDirectory(exportFolder);
            }

            logCallback("Scanning hardware for PLC modules...");
            foreach (var device in _activeProject.Devices)
            {
                foreach (var item in device.DeviceItems)
                {
                    var container = item.GetService<SoftwareContainer>();
                    if (container != null && container.Software is PlcSoftware plcSoftware)
                    {
                        logCallback($"Starting block export for CPU: {item.Name}");
                        ProcessBlockGroup(plcSoftware.BlockGroup, exportFolder, exportedFiles, logCallback);
                    }
                }
            }

            return exportedFiles;
        }

        private void ProcessBlockGroup(PlcBlockGroup group, string targetFolder, List<string> exportedFiles, Action<string> logCallback)
        {
            foreach (var block in group.Blocks)
            {
                // Skip system/protected blocks to avoid Openness crashes
                //if (block.IsSystemBlock) continue;

                string cleanName = block.Name.Replace("\"", "").Replace("/", "_").Replace("\\", "_");
                string fileTarget = Path.Combine(targetFolder, $"{cleanName}.xml");

                try
                {
                    // Anti-cache workaround (Temporary Swap)
                    // We export to a temp file first, then rename it, because TIA sometimes complains the file exists
                    string tempTarget = fileTarget + ".tmp";

                    if (File.Exists(tempTarget))
                    {
                        File.Delete(tempTarget);
                    }

                    logCallback($"Exporting block: {block.Name} -> XML");

                    block.Export(new FileInfo(tempTarget), ExportOptions.WithDefaults);

                    if (File.Exists(fileTarget))
                    {
                        File.Delete(fileTarget);
                    }
                    File.Move(tempTarget, fileTarget);

                    exportedFiles.Add(fileTarget);
                }
                catch (Exception ex)
                {
                    logCallback($"Warning: Block '{block.Name}' might be protected or failed to export. Details: {ex.Message}");
                }

            }

            foreach (var subGroup in group.Groups)
            {
                ProcessBlockGroup(subGroup, targetFolder, exportedFiles, logCallback);
            }
        }
    }
}
