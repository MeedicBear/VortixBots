using System;
using Rocket.Core.Logging;
using Rocket.Core.Plugins;
using VortixStudios.VortixBots.Helpers;
using VortixStudios.VortixBots.Patches;
using VortixStudios.VortixBots.Services;

namespace VortixStudios.VortixBots
{
    public class VortixBotsPlugin : RocketPlugin<VortixBotsConfiguration>
    {
        public const string HarmonyId = "com.vortixstudios.vortixbots";

        public static VortixBotsPlugin Instance { get; private set; }
        public BotManager BotManager { get; private set; }

        private bool m_HarmonyPatched;

        static VortixBotsPlugin()
        {
            DependencyResolver.EnsureInitialized();
        }

        protected override void Load()
        {
            DependencyResolver.SetPluginDirectory(Directory);
            DependencyResolver.EnsureInitialized();

            Instance = this;
            BotManager = new BotManager();
            BotManager.Initialize(Directory);

            if (BotManager.ConfigManager?.Settings?.EnableHarmonyIsolation ?? true)
            {
                try
                {
                    BotHarmonyBootstrap.PatchAll(HarmonyId);
                    m_HarmonyPatched = true;
                }
                catch (Exception ex)
                {
                    Logger.LogException(ex, "Failed initializing Harmony isolation patches; continuing in fallback mode.");
                }
            }

            Logger.Log($"{Name} {Assembly.GetName().Version.ToString(3)} loaded successfully!");
        }

        protected override void Unload()
        {
            if (BotManager != null)
            {
                BotManager.Shutdown();
                BotManager = null;
            }

            if (m_HarmonyPatched)
            {
                BotHarmonyBootstrap.UnpatchAll(HarmonyId);
                m_HarmonyPatched = false;
            }

            Instance = null;
            Logger.Log($"{Name} unloaded successfully!");
        }
    }
}
