using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using SDG.Unturned;
using Steamworks;
using UnityEngine;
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

        private static readonly List<BotAIController> s_ExplosionBotScratch = new List<BotAIController>(32);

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

                float radius = parameters.damageRadius;
                if (radius <= 0.01f || mgr.ActiveBots.Count == 0) return;

                float radiusSqr = radius * radius;
                bool respectSafezones = settings.RespectSafezones;
                int obstructionMask = parameters.penetrateBuildables
                    ? RayMasks.BLOCK_EXPLOSION_PENETRATE_BUILDABLES
                    : RayMasks.BLOCK_EXPLOSION;

                s_ExplosionBotScratch.Clear();
                foreach (var b in mgr.ActiveBots)
                {
                    if (b != null) s_ExplosionBotScratch.Add(b);
                }

                s_SuppressExplosionRecursion = true;
                try
                {
                    for (int i = 0; i < s_ExplosionBotScratch.Count; i++)
                    {
                        var bot = s_ExplosionBotScratch[i];
                        if (bot == null || bot.Player == null || bot.Player.life == null || bot.Player.life.isDead) continue;

                        if (respectSafezones &&
                            ((bot.Player.movement != null && bot.Player.movement.isSafe) ||
                             BotManager.IsPositionInSafezone(bot.Player.transform.position)))
                        {
                            continue;
                        }

                        Vector3 targetPoint = bot.Player.transform.position + Vector3.up;
                        Vector3 delta = targetPoint - parameters.point;
                        float sqrDist = delta.sqrMagnitude;
                        if (sqrDist > radiusSqr) continue;

                        float dist = Mathf.Sqrt(sqrDist);
                        Vector3 dir = dist > 0.001f ? delta / dist : Vector3.up;
                        if (dist > 0.1f && Physics.Raycast(parameters.point, dir, out RaycastHit hit, dist * 0.95f, obstructionMask))
                        {
                            if (hit.transform != null && !hit.transform.IsChildOf(bot.Player.transform))
                            {
                                continue;
                            }
                        }

                        float falloff = 1f - (dist / radius);
                        if (falloff <= 0f) continue;

                        float explosionArmor = DamageTool.getPlayerExplosionArmor(bot.Player);
                        var dmgParams = new DamagePlayerParameters(bot.Player)
                        {
                            cause = parameters.cause,
                            limb = ELimb.SPINE,
                            killer = parameters.killer,
                            direction = dir,
                            damage = parameters.playerDamage,
                            times = falloff * explosionArmor,
                            respectArmor = true,
                            applyGlobalArmorMultiplier = true,
                            trackKill = false,
                            ragdollEffect = parameters.ragdollEffect
                        };
                        DamageTool.damagePlayer(dmgParams, out _);
                    }
                }
                finally
                {
                    s_ExplosionBotScratch.Clear();
                    s_SuppressExplosionRecursion = false;
                }
            }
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
