#if !OPENMOD
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace System.Runtime.CompilerServices
{
    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    internal sealed class ModuleInitializerAttribute : Attribute
    {
    }
}

namespace VortixStudios.VortixBots.Helpers
{
    internal static class DependencyResolver
    {
        private const string ResourcePrefix = "VortixBots.Embedded.";

        private static readonly string[] PreloadNames =
        {
            "0Harmony"
        };

        private static readonly object s_InitLock = new object();
        private static readonly Dictionary<string, Assembly> s_ResolvedCache = new Dictionary<string, Assembly>(StringComparer.OrdinalIgnoreCase);
        private static string s_PluginDirectory;
        private static bool s_Initialized;

        public static void SetPluginDirectory(string pluginDirectory)
        {
            if (!string.IsNullOrWhiteSpace(pluginDirectory))
            {
                s_PluginDirectory = pluginDirectory;
            }
        }

        [ModuleInitializer]
        internal static void EnsureInitialized()
        {
            if (s_Initialized) return;

            lock (s_InitLock)
            {
                if (s_Initialized) return;

                s_Initialized = true;
                AppDomain.CurrentDomain.AssemblyResolve += OnAssemblyResolve;

                for (int i = 0; i < PreloadNames.Length; i++)
                {
                    TryResolveAssembly(PreloadNames[i]);
                }
            }
        }

        private static Assembly OnAssemblyResolve(object sender, ResolveEventArgs args)
        {
            if (args == null || string.IsNullOrWhiteSpace(args.Name)) return null;

            string simpleName = ExtractSimpleName(args.Name);
            if (string.IsNullOrEmpty(simpleName) || simpleName.EndsWith(".resources", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            return TryResolveAssembly(simpleName);
        }

        public static Assembly TryResolveAssembly(string simpleName)
        {
            if (string.IsNullOrWhiteSpace(simpleName)) return null;

            lock (s_InitLock)
            {
                if (s_ResolvedCache.TryGetValue(simpleName, out Assembly cached) && cached != null)
                {
                    return cached;
                }

                Assembly[] loaded = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = loaded.Length - 1; i >= 0; i--)
                {
                    Assembly a = loaded[i];
                    if (a != null && string.Equals(a.GetName().Name, simpleName, StringComparison.OrdinalIgnoreCase))
                    {
                        s_ResolvedCache[simpleName] = a;
                        return a;
                    }
                }

                try
                {
                    var candidateDirs = new List<string>(4);
                    string asmLoc = typeof(DependencyResolver).Assembly.Location;
                    string asmDir = string.IsNullOrEmpty(asmLoc) ? null : Path.GetDirectoryName(asmLoc);
                    if (!string.IsNullOrEmpty(asmDir))
                    {
                        candidateDirs.Add(asmDir);
                        string rocketParent = Directory.GetParent(asmDir)?.FullName;
                        if (!string.IsNullOrEmpty(rocketParent))
                        {
                            candidateDirs.Add(Path.Combine(rocketParent, "Libraries"));
                        }
                    }

                    if (!string.IsNullOrEmpty(s_PluginDirectory))
                    {
                        candidateDirs.Add(s_PluginDirectory);
                        candidateDirs.Add(Path.GetFullPath(Path.Combine(s_PluginDirectory, "..", "..", "Libraries")));
                    }

                    string cwd = Directory.GetCurrentDirectory();
                    if (!string.IsNullOrEmpty(cwd))
                    {
                        candidateDirs.Add(Path.Combine(cwd, "Libraries"));
                        candidateDirs.Add(Path.Combine(cwd, "Rocket", "Libraries"));
                    }

                    for (int i = 0; i < candidateDirs.Count; i++)
                    {
                        string dir = candidateDirs[i];
                        if (string.IsNullOrEmpty(dir)) continue;
                        string candidatePath = Path.Combine(dir, simpleName + ".dll");
                        if (File.Exists(candidatePath))
                        {
                            Assembly diskAsm = Assembly.LoadFrom(candidatePath);
                            s_ResolvedCache[simpleName] = diskAsm;
                            return diskAsm;
                        }
                    }
                }
                catch
                {
                }

                Assembly self = typeof(DependencyResolver).Assembly;
                string resourceName = ResourcePrefix + simpleName + ".dll";
                using (Stream stream = self.GetManifestResourceStream(resourceName))
                {
                    if (stream == null) return null;

                    byte[] bytes = new byte[stream.Length];
                    int offset = 0;
                    while (offset < bytes.Length)
                    {
                        int read = stream.Read(bytes, offset, bytes.Length - offset);
                        if (read <= 0) break;
                        offset += read;
                    }

                    Assembly embedded = Assembly.Load(bytes);
                    s_ResolvedCache[simpleName] = embedded;
                    return embedded;
                }
            }
        }

        private static string ExtractSimpleName(string assemblyFullName)
        {
            int comma = assemblyFullName.IndexOf(',');
            return (comma > 0 ? assemblyFullName.Substring(0, comma) : assemblyFullName).Trim();
        }
    }
}
#endif
