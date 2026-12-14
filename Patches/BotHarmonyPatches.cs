using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using SDG.Unturned;
using Steamworks;
using UnityEngine;
using VortixStudios.VortixBotCore;
using VortixStudios.VortixBots.AI;
using VortixStudios.VortixBots.Helpers;
using VortixStudios.VortixBots.Services;
#if !OPENMOD
using Rocket.Unturned.Events;
using Rocket.Unturned.Player;
#endif

namespace VortixStudios.VortixBots.Patches
{
    internal static class BotHarmonyBootstrap
    {
        private static Harmony s_Harmony;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void PatchAll(string harmonyId)
        {
            if (s_Harmony != null) return;
            s_Harmony = new Harmony(harmonyId);
            s_Harmony.PatchAll(typeof(BotHarmonyBootstrap).Assembly);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void UnpatchAll(string harmonyId)
        {
            if (s_Harmony == null) return;
            try
            {
                s_Harmony.UnpatchAll(harmonyId);
            }
            catch (Exception ex)
            {
                PluginLogger.LogException(ex, "Error while unpatching Harmony hooks");
            }
            finally
            {
                s_Harmony = null;
            }
        }
    }

    internal static class BotHarmonyPatches
    {
        [ThreadStatic]
        private static bool s_SuppressExplosionRecursion;

        [ThreadStatic]
        private static int s_SuppressLogDepth;

        private static readonly List<Player> s_ExplosionBotScratch = new List<Player>(32);

        internal static void BeginLogSuppress() => s_SuppressLogDepth++;

        internal static void EndLogSuppress()
        {
            if (s_SuppressLogDepth > 0) s_SuppressLogDepth--;
        }

        private static bool IsSuppressingLogs
        {
            get
            {
                if (s_SuppressLogDepth <= 0) return false;
                var settings = Manager?.ConfigManager?.Settings;
                return settings == null || settings.SuppressBotJoinMessages;
            }
        }

        private static BotManager Manager => VortixBotsPlugin.Instance?.BotManager;

        private static bool ShouldSuppressBotLifecycle(CSteamID steamId)
        {
            var mgr = Manager;
            if (mgr == null || steamId == CSteamID.Nil) return false;
            bool suppress = mgr.ConfigManager?.Settings?.SuppressBotJoinMessages ?? true;
            return suppress && mgr.IsBot(steamId.m_SteamID);
        }

        private static bool ShouldSuppressBotLifecycle(SteamPlayer player)
        {
            if (player is null || player.playerID is null) return false;
            return ShouldSuppressBotLifecycle(player.playerID.steamID);
        }

        [HarmonyPatch(typeof(Player), nameof(Player.save))]
        private static class PlayerSavePatch
        {
            [HarmonyPrefix]
            [HarmonyPriority(Priority.First)]
            private static bool Prefix(Player __instance)
            {
                var mgr = Manager;
                return mgr == null || !mgr.IsBotPlayer(__instance);
            }
        }

        [HarmonyPatch(typeof(Provider), "broadcastServerDisconnected", new[] { typeof(CSteamID) })]
        private static class BroadcastServerDisconnectedPatch
        {
            [HarmonyPrefix]
            [HarmonyPriority(Priority.First)]
            private static bool Prefix(CSteamID steamID) => !ShouldSuppressBotLifecycle(steamID);
        }

        [HarmonyPatch(typeof(Provider), "broadcastEnemyConnected", new[] { typeof(SteamPlayer) })]
        private static class BroadcastEnemyConnectedPatch
        {
            [HarmonyPrefix]
            [HarmonyPriority(Priority.First)]
            private static bool Prefix(SteamPlayer player) => !ShouldSuppressBotLifecycle(player);
        }

        [HarmonyPatch(typeof(Provider), "broadcastEnemyDisconnected", new[] { typeof(SteamPlayer) })]
        private static class BroadcastEnemyDisconnectedPatch
        {
            [HarmonyPrefix]
            [HarmonyPriority(Priority.First)]
            private static bool Prefix(SteamPlayer player) => !ShouldSuppressBotLifecycle(player);
        }

        [HarmonyPatch(typeof(CommandWindow), nameof(CommandWindow.Log), new[] { typeof(object) })]
        private static class CommandWindowLogPatch
        {
            [HarmonyPrefix]
            [HarmonyPriority(Priority.First)]
            private static bool Prefix() => !IsSuppressingLogs;
        }

        [HarmonyPatch(typeof(UnturnedLog), nameof(UnturnedLog.info), new[] { typeof(string) })]
        private static class UnturnedLogInfoStringPatch
        {
            [HarmonyPrefix]
            [HarmonyPriority(Priority.First)]
            private static bool Prefix() => !IsSuppressingLogs;
        }

        [HarmonyPatch(typeof(UnturnedLog), nameof(UnturnedLog.info), new[] { typeof(object) })]
        private static class UnturnedLogInfoObjectPatch
        {
            [HarmonyPrefix]
            [HarmonyPriority(Priority.First)]
            private static bool Prefix() => !IsSuppressingLogs;
        }

        [HarmonyPatch(typeof(Provider), "KickClientsWithBadConnection")]
        private static class ProviderKickClientsWithBadConnectionPatch
        {
            [HarmonyPrefix]
            [HarmonyPriority(Priority.First)]
            private static void Prefix()
            {
                var mgr = Manager;
                if (mgr != null && mgr.HasAnyTrackedBots)
                {
                    mgr.RefreshBotKeepalives(Time.realtimeSinceStartup);
                }
            }
        }

        [HarmonyPatch(typeof(PlayerInput), "internalDismiss")]
        private static class PlayerInputInternalDismissPatch
        {
            [HarmonyPrefix]
            [HarmonyPriority(Priority.First)]
            private static bool Prefix(PlayerInput __instance)
            {
                var mgr = Manager;
                return mgr == null || __instance == null || !mgr.IsBotPlayer(__instance.player);
            }
        }

        [HarmonyPatch(typeof(InteractableVehicle), nameof(InteractableVehicle.isAutoClearable), MethodType.Getter)]
        private static class TransientVehiclePersistencePatch
        {
            private static void Postfix(InteractableVehicle __instance, ref bool __result)
            {
                if (__result || __instance == null) return;

                var registry = Manager?.TransientVehicles;
                if (registry != null && registry.IsActiveTransient(__instance.instanceID))
                {
                    __result = true;
                }
            }
        }

        [HarmonyPatch(
            typeof(DamageTool),
            nameof(DamageTool.explode),
            new[] { typeof(ExplosionParameters), typeof(List<EPlayerKill>) },
            new[] { ArgumentType.Normal, ArgumentType.Out })]
        private static class DamageToolExplodePvEPatch
        {
            [HarmonyPostfix]
            private static void Postfix(ExplosionParameters parameters)
            {
                if (s_SuppressExplosionRecursion || Provider.isPvP || !Provider.isServer) return;
                if (parameters.damageType != EExplosionDamageType.CONVENTIONAL || parameters.playerDamage <= 0.5f) return;

                var mgr = Manager;
                var settings = mgr?.ConfigManager?.Settings;
                if (mgr == null || settings == null || !settings.AllowBotCombatInPvE || !settings.EnablePvEExplosiveDamage)
                {
                    return;
                }

                if (parameters.damageRadius <= 0.01f || mgr.ActiveBots.Count == 0) return;

                bool respectSafezones = settings.RespectSafezones;
                s_ExplosionBotScratch.Clear();
                foreach (var b in mgr.ActiveBots)
                {
                    if (b != null && b.Player != null) s_ExplosionBotScratch.Add(b.Player);
                }

                s_SuppressExplosionRecursion = true;
                try
                {
                    BotVirtualHealth.ForwardPvEExplosion(parameters, s_ExplosionBotScratch, botPlayer =>
                    {
                        if (!respectSafezones) return true;
                        return (botPlayer.movement == null || !botPlayer.movement.isSafe) &&
                               !BotManager.IsPositionInSafezone(botPlayer.transform.position);
                    });
                }
                finally
                {
                    s_ExplosionBotScratch.Clear();
                    s_SuppressExplosionRecursion = false;
                }
            }
        }

        [HarmonyPatch(typeof(Animal), nameof(Animal.tick))]
        private static class AnimalTickPatch
        {
            [HarmonyPrefix]
            [HarmonyPriority(Priority.First)]
            private static bool Prefix(Animal __instance) => !BotAnimalEngine.IsManagedAnimal(__instance);
        }

        [HarmonyPatch(typeof(Animal), "Update")]
        private static class AnimalUpdatePatch
        {
            [HarmonyPrefix]
            [HarmonyPriority(Priority.First)]
            private static bool Prefix(Animal __instance) => !BotAnimalEngine.IsManagedAnimal(__instance);
        }

        [HarmonyPatch(typeof(Animal), nameof(Animal.alertPlayer), new[] { typeof(Player), typeof(bool) })]
        private static class AnimalAlertPlayerPatch
        {
            [HarmonyPrefix]
            [HarmonyPriority(Priority.First)]
            private static bool Prefix(Animal __instance) => !BotAnimalEngine.IsManagedAnimal(__instance);
        }

        [HarmonyPatch(typeof(Animal), nameof(Animal.alertDamagedFromPoint), new[] { typeof(Vector3) })]
        private static class AnimalAlertDamagedFromPointPatch
        {
            [HarmonyPrefix]
            [HarmonyPriority(Priority.First)]
            private static bool Prefix(Animal __instance) => !BotAnimalEngine.IsManagedAnimal(__instance);
        }

        [HarmonyPatch(typeof(Animal), nameof(Animal.alertRunAwayFromPoint), new[] { typeof(Vector3), typeof(bool) })]
        private static class AnimalAlertRunAwayFromPointPatch
        {
            [HarmonyPrefix]
            [HarmonyPriority(Priority.First)]
            private static bool Prefix(Animal __instance) => !BotAnimalEngine.IsManagedAnimal(__instance);
        }

        [HarmonyPatch(typeof(Animal), nameof(Animal.alertPoint), new[] { typeof(Vector3), typeof(bool) })]
        private static class AnimalAlertPointPatch
        {
            [HarmonyPrefix]
            [HarmonyPriority(Priority.First)]
            private static bool Prefix(Animal __instance) => !BotAnimalEngine.IsManagedAnimal(__instance);
        }

        [HarmonyPatch(typeof(Animal), nameof(Animal.alertDirection), new[] { typeof(Vector3), typeof(bool) })]
        private static class AnimalAlertDirectionPatch
        {
            [HarmonyPrefix]
            [HarmonyPriority(Priority.First)]
            private static bool Prefix(Animal __instance) => !BotAnimalEngine.IsManagedAnimal(__instance);
        }

        [HarmonyPatch(typeof(Animal), nameof(Animal.alertGoToPoint), new[] { typeof(Vector3), typeof(bool) })]
        private static class AnimalAlertGoToPointPatch
        {
            [HarmonyPrefix]
            [HarmonyPriority(Priority.First)]
            private static bool Prefix(Animal __instance) => !BotAnimalEngine.IsManagedAnimal(__instance);
        }

        [HarmonyPatch(typeof(AnimalManager), nameof(AnimalManager.dropLoot), new[] { typeof(Animal) })]
        private static class AnimalManagerDropLootPatch
        {
            [HarmonyPrefix]
            [HarmonyPriority(Priority.First)]
            private static bool Prefix(Animal animal) => !BotAnimalEngine.IsManagedAnimal(animal);
        }

#if !OPENMOD
        [HarmonyPatch(typeof(UnturnedEvents), "triggerOnPlayerConnected", new[] { typeof(UnturnedPlayer) })]
        private static class UnturnedEventsTriggerConnectedPatch
        {
            [HarmonyPrefix]
            [HarmonyPriority(Priority.First)]
            private static bool Prefix(UnturnedPlayer player)
            {
                if (player == null) return true;
                return !ShouldSuppressBotLifecycle(player.CSteamID);
            }
        }

        [HarmonyPatch(typeof(UnturnedPlayerFeatures), "Check")]
        private static class UnturnedPlayerFeaturesCheckPatch
        {
            [HarmonyPrefix]
            [HarmonyPriority(Priority.First)]
            private static bool Prefix(UnturnedPlayerFeatures __instance)
            {
                var mgr = Manager;
                if (mgr == null || __instance == null) return true;
                Player p = __instance.GetComponent<Player>();
                return p == null || !mgr.IsBotPlayer(p);
            }
        }

        [HarmonyPatch]
        private static class UnturnedPlayerEventsInternalDispatchPatch
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                MethodInfo[] methods = typeof(UnturnedPlayerEvents).GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                for (int i = 0; i < methods.Length; i++)
                {
                    string name = methods[i].Name;
                    if (name.StartsWith("InternalOn", StringComparison.Ordinal) ||
                        string.Equals(name, "fireOnPlayerUpdatePosition", StringComparison.Ordinal))
                    {
                        yield return methods[i];
                    }
                }
            }

            [HarmonyPrefix]
            [HarmonyPriority(Priority.First)]
            private static bool Prefix(object __0)
            {
                var mgr = Manager;
                if (mgr == null || __0 == null) return true;

                Player target = __0 as Player
                    ?? (__0 as PlayerCaller)?.player
                    ?? (__0 as UnturnedPlayer)?.Player;

                return target == null || !mgr.IsBotPlayer(target);
            }
        }
#endif
    }
}
