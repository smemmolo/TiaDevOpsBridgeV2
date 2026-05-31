using System;
using System.IO;
using System.Reflection;
using System.Windows;
using Microsoft.Win32;

namespace TiaDevOpsBridge
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            // Hook the assembly resolver before loading any WPF UI
            AppDomain.CurrentDomain.AssemblyResolve += CurrentDomain_AssemblyResolve;

            LaunchMainWindow();

            base.OnStartup(e);
        }

        // Prevent JIT from loading Siemens dependencies before the resolver is hooked
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private void LaunchMainWindow()
        {
            var mainWindow = new MainWindow();
            mainWindow.Show();
        }

        private Assembly? CurrentDomain_AssemblyResolve(object? sender, ResolveEventArgs args)
        {
            if (args.Name.StartsWith("Siemens.Engineering"))
            {
                // Try fetching path from the registry for any supported version
                string[] versions = new[] { "20", "19", "18", "17", "16", "15" };
                foreach (var v in versions)
                {
                    string regKey = $@"SOFTWARE\Siemens\Automation\Openness\{v}.0\PublicAPI";
                    using (RegistryKey? key = Registry.LocalMachine.OpenSubKey(regKey))
                    {
                        if (key != null)
                        {
                            string? path = key.GetValue("Path") as string;
                            if (!string.IsNullOrEmpty(path))
                            {
                                string asmName = new AssemblyName(args.Name).Name + ".dll";
                                string fullPath = Path.Combine(path, asmName);
                                if (File.Exists(fullPath)) return Assembly.LoadFrom(fullPath);
                            }
                        }
                    }
                }

                // Fallback: search standard installation paths
                string libName = new AssemblyName(args.Name).Name + ".dll";
                string[] fallbackPaths = new[]
                {
                    $@"C:\Program Files\Siemens\Automation\Portal V19\PublicAPI\V19\{libName}",
                    $@"C:\Program Files\Siemens\Automation\Portal V18\PublicAPI\V18\{libName}"
                };

                foreach (var path in fallbackPaths)
                {
                    if (File.Exists(path)) return Assembly.LoadFrom(path);
                }
            }
            return null;
        }
    }
}
