using System;
using System.Collections;
using Cysharp.Threading.Tasks;
using Microsoft.Extensions.Logging;
using OpenMod.API.Plugins;
using OpenMod.Unturned.Plugins;
using UnityEngine;
using VortixStudios.VortixBots.Helpers;
using VortixStudios.VortixBots.Patches;
using VortixStudios.VortixBots.Services;
using Object = UnityEngine.Object;

[assembly: PluginMetadata("VortixStudios.VortixBots", DisplayName = "VortixBots", Author = "VortixStudios")]

namespace VortixStudios.VortixBots
{
    public class BotCoroutineRunner : MonoBehaviour
    {
    }

    public class VortixBotsPlugin : OpenModUnturnedPlugin
    {
        public const string HarmonyId = "com.vortixstudios.vortixbots";

        public static VortixBotsPlugin Instance { get; private set; }
        public BotManager BotManager { get; private set; }

        private readonly ILogger<VortixBotsPlugin> m_Logger;
        private GameObject m_RunnerObject;
        private BotCoroutineRunner m_CoroutineRunner;
        private bool m_HarmonyPatched;

        public VortixBotsPlugin(
            ILogger<VortixBotsPlugin> logger,
            IServiceProvider serviceProvider) : base(serviceProvider)
        {
            m_Logger = logger;
        }

        protected override async UniTask OnLoadAsync()
        {
            await UniTask.SwitchToMainThread();

            Instance = this;
            PluginLogger.LoggerInstance = m_Logger;

            m_RunnerObject = new GameObject("VortixBots_CoroutineRunner");
            Object.DontDestroyOnLoad(m_RunnerObject);
            m_CoroutineRunner = m_RunnerObject.AddComponent<BotCoroutineRunner>();

            BotManager = new BotManager();
            BotManager.Initialize(WorkingDirectory);

            if (BotManager.ConfigManager?.Settings?.EnableHarmonyIsolation ?? true)
            {
                try
                {
                    BotHarmonyBootstrap.PatchAll(HarmonyId);
                    m_HarmonyPatched = true;
                }
                catch (Exception ex)
                {
                    m_Logger.LogError(ex, "Failed initializing Harmony isolation patches; continuing in fallback mode.");
                }
            }

            m_Logger.LogInformation($"VortixBots (OpenMod) v{Version} loaded successfully!");
        }

        protected override async UniTask OnUnloadAsync()
        {
            await UniTask.SwitchToMainThread();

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

            if (m_RunnerObject != null)
            {
                Object.Destroy(m_RunnerObject);
                m_RunnerObject = null;
                m_CoroutineRunner = null;
            }

            Instance = null;
            PluginLogger.LoggerInstance = null;

            m_Logger.LogInformation("VortixBots (OpenMod) unloaded successfully!");
        }

        public Coroutine StartCoroutine(IEnumerator routine)
        {
            return m_CoroutineRunner != null ? m_CoroutineRunner.StartCoroutine(routine) : null;
        }

        public void StopCoroutine(Coroutine routine)
        {
            if (routine != null && m_CoroutineRunner != null)
            {
                m_CoroutineRunner.StopCoroutine(routine);
            }
        }

        public void StopAllCoroutines()
        {
            if (m_CoroutineRunner != null)
            {
                m_CoroutineRunner.StopAllCoroutines();
            }
        }
    }
}
