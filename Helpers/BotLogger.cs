using System;
using System.Collections.Generic;
using Logger = VortixStudios.VortixBots.Helpers.PluginLogger;
using SDG.Unturned;
using Steamworks;
using UnityEngine;
using VortixStudios.VortixBotCore;

namespace VortixStudios.VortixBots.Helpers
{
    public static class BotLogger
    {
        public static readonly HashSet<ulong> ActiveDebugPlayers = new HashSet<ulong>();

        public static bool IsDebugEnabled =>
            VortixBotsPlugin.Instance?.BotManager?.ConfigManager?.Settings?.EnableDebugLogging ?? false;

        public static bool EnableInGameChat =>
            VortixBotsPlugin.Instance?.BotManager?.ConfigManager?.Settings?.EnableInGameDebugChat ?? false;

        public static bool ShouldLog => IsDebugEnabled || ActiveDebugPlayers.Count > 0 || EnableInGameChat;

        public static void LogDebug(string category, string message, ConsoleColor consoleColor = ConsoleColor.Cyan)
        {
            if (!ShouldLog) return;

            string formattedConsole = $"[VortixBots:{category}] {message}";

            if (IsDebugEnabled)
            {
                Logger.Log(formattedConsole, consoleColor);
            }

            // In-game chat broadcast to subscribed admins
            if (ActiveDebugPlayers.Count > 0 || EnableInGameChat)
            {
                string chatMessage = $"<color=#00D2FF>[VB:{category}]</color> {message}";
                BroadcastToDebugSubscribers(chatMessage);
            }
        }

        public static void LogCombat(string botName, string targetName, float distance, float accuracy, float roll, bool hit, float damage, float missDeviationDegrees)
        {
            if (!ShouldLog) return;

            string resultText = hit
                ? $"<color=#00FF88>HIT!</color> ({damage:F1} DMG)"
                : $"<color=#FF5555>MISSED!</color> (Deviated {missDeviationDegrees:F1}°)";

            string consoleResult = hit
                ? $"HIT! ({damage:F1} DMG)"
                : $"MISSED! (Deviated {missDeviationDegrees:F1}°)";

            string logMsg = $"'{botName}' -> '{targetName}' (Dist: {distance:F1}m) | Acc: {accuracy:F0}% | Roll: {roll:F1}% -> {consoleResult}";
            string chatMsg = $"<color=#FFCC00>'{botName}'</color> -> <color=#FFFFFF>'{targetName}'</color> (<color=#AAAAAA>{distance:F1}m</color>) | Acc: {accuracy:F0}% | Roll: {roll:F1}% -> {resultText}";

            if (IsDebugEnabled)
            {
                Logger.Log($"[VortixBots:Combat] {logMsg}", hit ? ConsoleColor.Green : ConsoleColor.DarkYellow);
            }

            if (ActiveDebugPlayers.Count > 0 || EnableInGameChat)
            {
                BroadcastToDebugSubscribers($"<color=#FF8800>[VB:Combat]</color> {chatMsg}");
            }
        }

        public static void LogState(Player player, AI.EBotState fromState, AI.EBotState toState, string reason = null)
        {
            if (!ShouldLog) return;

            string botName = player?.channel?.owner?.playerID?.characterName ?? "Bot";
            LogState(botName, fromState.ToString(), toState.ToString(), reason);
        }

        public static void LogState(string botName, string fromState, string toState, string reason = null)
        {
            if (!ShouldLog) return;

            string reasonStr = !string.IsNullOrEmpty(reason) ? $" (Reason: {reason})" : "";
            string logMsg = $"'{botName}': {fromState} -> {toState}{reasonStr}";
            string chatMsg = $"<color=#FFCC00>'{botName}'</color>: <color=#AAAAAA>{fromState}</color> -> <color=#00FFCC>{toState}</color>{reasonStr}";

            if (IsDebugEnabled)
            {
                Logger.Log($"[VortixBots:AI] {logMsg}", ConsoleColor.Cyan);
            }

            if (ActiveDebugPlayers.Count > 0 || EnableInGameChat)
            {
                BroadcastToDebugSubscribers($"<color=#00D2FF>[VB:AI]</color> {chatMsg}");
            }
        }

        public static void LogSquad(string message)
        {
            LogDebug("Squad", message, ConsoleColor.Magenta);
        }

        public static void LogVehicle(string message)
        {
            LogDebug("Vehicle", message, ConsoleColor.Yellow);
        }

        public static void LogSpawn(string botName, ulong steamId, string profile, string role, Vector3 pos)
        {
            string msg = $"Spawned '{botName}' [{steamId}] (Profile: {profile}, Role: {role}) at {pos}";
            LogDebug("Spawn", msg, ConsoleColor.Green);
        }

        public static void LogDespawn(string botName, ulong steamId, string reason)
        {
            string msg = $"Despawned '{botName}' [{steamId}] - {reason}";
            LogDebug("Despawn", msg, ConsoleColor.DarkYellow);
        }

        public static bool TogglePlayerDebug(ulong steamId)
        {
            if (ActiveDebugPlayers.Contains(steamId))
            {
                ActiveDebugPlayers.Remove(steamId);
                return false;
            }
            else
            {
                ActiveDebugPlayers.Add(steamId);
                return true;
            }
        }

        public static void SetPlayerDebug(ulong steamId, bool enabled)
        {
            if (enabled)
            {
                ActiveDebugPlayers.Add(steamId);
            }
            else
            {
                ActiveDebugPlayers.Remove(steamId);
            }
        }

        private static void BroadcastToDebugSubscribers(string chatMessage)
        {
            if (Provider.clients == null) return;

            if (EnableInGameChat)
            {
                for (int i = 0; i < Provider.clients.Count; i++)
                {
                    var c = Provider.clients[i];
                    if (c != null && c.player != null && c.player.channel != null && !BotCoreReflection.IsAnyVortixBotConnection(c.transportConnection))
                    {
                        ChatHelper.SendToPlayer(c.player, chatMessage, Color.white);
                    }
                }
                return;
            }

            if (ActiveDebugPlayers.Count == 0) return;

            for (int i = 0; i < Provider.clients.Count; i++)
            {
                var c = Provider.clients[i];
                if (c == null || c.playerID is null || c.player == null || c.player.channel == null) continue;
                if (ActiveDebugPlayers.Contains(c.playerID.steamID.m_SteamID))
                {
                    ChatHelper.SendToPlayer(c.player, chatMessage, Color.white);
                }
            }
        }
    }
}
