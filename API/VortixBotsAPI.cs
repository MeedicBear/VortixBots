using System;
using System.Collections.Generic;
using SDG.Unturned;
using Steamworks;
using UnityEngine;
using VortixStudios.VortixBots.AI;
using VortixStudios.VortixBots.Helpers;
using VortixStudios.VortixBots.Models;
using VortixStudios.VortixBots.Services;

namespace VortixStudios.VortixBots.API
{
    public static class VortixBotsAPI
    {
        // Public Events for other plugins to subscribe to
        public static event Action<BotAIController> OnBotSpawned;
        public static event Action<BotAIController, Player, EDeathCause> OnBotDied;
        public static event Action<BotAIController, Player, byte> OnBotDamaged;
        public static event Action<BotAIController, Player> OnBotTargetPlayer;
        public static event Action<BotAIController, Zombie> OnBotTargetZombie;
        public static event Action<BotAIController, PatrolWaypoint> OnWaypointActionExecuted;
        public static event Action<BotAIController, MissionStage> OnMissionStageChanged;
        public static event Action<BotAIController, SquadFormation> OnSquadFormationChanged;

        internal static void FireOnBotSpawned(BotAIController bot)
        {
            try { OnBotSpawned?.Invoke(bot); } catch (Exception ex) { PluginLogger.LogException(ex, "Exception in OnBotSpawned event handler."); }
        }

        internal static void FireOnBotDied(BotAIController bot, Player killer, EDeathCause cause)
        {
            try { OnBotDied?.Invoke(bot, killer, cause); } catch (Exception ex) { PluginLogger.LogException(ex, "Exception in OnBotDied event handler."); }
        }

        internal static void FireOnBotDamaged(BotAIController bot, Player attacker, byte damage)
        {
            try { OnBotDamaged?.Invoke(bot, attacker, damage); } catch (Exception ex) { PluginLogger.LogException(ex, "Exception in OnBotDamaged event handler."); }
        }

        internal static void FireOnBotTargetPlayer(BotAIController bot, Player target)
        {
            try { OnBotTargetPlayer?.Invoke(bot, target); } catch (Exception ex) { PluginLogger.LogException(ex, "Exception in OnBotTargetPlayer event handler."); }
        }

        internal static void FireOnBotTargetZombie(BotAIController bot, Zombie target)
        {
            try { OnBotTargetZombie?.Invoke(bot, target); } catch (Exception ex) { PluginLogger.LogException(ex, "Exception in OnBotTargetZombie event handler."); }
        }

        internal static void FireOnWaypointActionExecuted(BotAIController bot, PatrolWaypoint wp)
        {
            try { OnWaypointActionExecuted?.Invoke(bot, wp); } catch (Exception ex) { PluginLogger.LogException(ex, "Exception in OnWaypointActionExecuted event handler."); }
        }

        internal static void FireOnMissionStageChanged(BotAIController bot, MissionStage stage)
        {
            try { OnMissionStageChanged?.Invoke(bot, stage); } catch (Exception ex) { PluginLogger.LogException(ex, "Exception in OnMissionStageChanged event handler."); }
        }

        // Queries
        public static bool IsBot(Player player)
        {
            if (player == null) return false;
            var manager = VortixBotsPlugin.Instance?.BotManager;
            if (manager != null) return manager.TryGetBot(player, out _);
            return player.GetComponent<BotAIController>() != null;
        }

        public static bool IsBot(CSteamID steamId)
        {
            var manager = VortixBotsPlugin.Instance?.BotManager;
            return manager != null && manager.IsBot(steamId.m_SteamID);
        }

        public static BotAIController GetBot(Player player)
        {
            if (player == null) return null;
            var manager = VortixBotsPlugin.Instance?.BotManager;
            if (manager != null && manager.TryGetBot(player, out var bot)) return bot;
            return player.GetComponent<BotAIController>();
        }

        public static bool IsBot(Animal animal)
        {
            if (animal == null) return false;
            var manager = VortixBotsPlugin.Instance?.BotManager;
            if (manager != null) return manager.TryGetBot(animal, out _);
            return animal.GetComponent<BotAIController>() != null;
        }

        public static BotAIController GetBot(Animal animal)
        {
            if (animal == null) return null;
            var manager = VortixBotsPlugin.Instance?.BotManager;
            if (manager != null && manager.TryGetBot(animal, out var bot)) return bot;
            return animal.GetComponent<BotAIController>();
        }

        public static BotAIController GetBot(ulong steamId)
        {
            var manager = VortixBotsPlugin.Instance?.BotManager;
            return manager?.GetActiveBot(steamId);
        }

        public static BotAIController GetBotByPersistentId(string persistentId)
        {
            if (string.IsNullOrEmpty(persistentId)) return null;
            var manager = VortixBotsPlugin.Instance?.BotManager;
            if (manager == null) return null;
            foreach (var bot in manager.ActiveBots)
            {
                if (bot.PersistentData != null && bot.PersistentData.Id.Equals(persistentId, StringComparison.OrdinalIgnoreCase))
                {
                    return bot;
                }
            }
            return null;
        }

        public static IReadOnlyCollection<BotAIController> GetAllBots()
        {
            var manager = VortixBotsPlugin.Instance?.BotManager;
            return manager != null ? manager.ActiveBots : new List<BotAIController>();
        }

        public static IReadOnlyCollection<BotProfile> GetAllProfiles()
        {
            var config = VortixBotsPlugin.Instance?.BotManager?.ConfigManager;
            return config != null ? config.Profiles : new List<BotProfile>();
        }

        public static IReadOnlyCollection<BotSpawnZone> GetAllZones()
        {
            var config = VortixBotsPlugin.Instance?.BotManager?.ConfigManager;
            return config != null ? config.SpawnZones : new List<BotSpawnZone>();
        }

        public static IReadOnlyCollection<PersistentBotData> GetPersistentBots()
        {
            var config = VortixBotsPlugin.Instance?.BotManager?.ConfigManager;
            return config != null ? config.PersistentBots : new List<PersistentBotData>();
        }

        // Actions
        public static BotAIController SpawnBot(string profileName, Vector3 position, BotType? type = null, string patrolPath = null, bool persistent = false, bool? oneLife = null, float? respawnSeconds = null, ushort vehicleId = 0)
        {
            var manager = VortixBotsPlugin.Instance?.BotManager;
            return manager?.SpawnBot(profileName, position, type, patrolPath, null, persistent, oneLife, respawnSeconds, vehicleId);
        }

        public static bool MountBotInVehicle(BotAIController bot, InteractableVehicle vehicle)
        {
            if (bot == null || bot.Player == null || vehicle == null) return false;
            return BotEquipmentHelper.TrySafeBoardVehicle(bot.Player, vehicle);
        }

        public static List<Vector3> BuildRoadRoute(Vector3 start, Vector3 end)
        {
            var manager = VortixBotsPlugin.Instance?.BotManager;
            if (manager?.RoadNetwork == null) return new List<Vector3>(0);
            manager.RoadNetwork.EnsureBuilt(manager.ConfigManager?.Settings);
            return manager.RoadNetwork.BuildRoute(start, end);
        }

        public static List<Vector3> BuildRoadRouteToLocation(Vector3 start, string locationFilter, out string matchedLocationName)
        {
            matchedLocationName = null;
            var manager = VortixBotsPlugin.Instance?.BotManager;
            if (manager?.RoadNetwork == null || string.IsNullOrWhiteSpace(locationFilter))
                return new List<Vector3>(0);

            manager.RoadNetwork.EnsureBuilt(manager.ConfigManager?.Settings);
            if (!manager.RoadNetwork.TryFindLocation(locationFilter, out MapLocationEntry match))
                return new List<Vector3>(0);

            matchedLocationName = match.Name;
            return manager.RoadNetwork.BuildRoute(start, match.Position);
        }

        public static float SampleGroundY(Vector3 pos, Transform ignoreRoot = null)
        {
            return RoadNetworkService.SampleGroundY(pos, ignoreRoot);
        }

        public static bool IsPointUnderwater(Vector3 pos)
        {
            return RoadNetworkService.IsPointSubmerged(pos);
        }

        public static bool DismountBotFromVehicle(BotAIController bot)
        {
            if (bot == null) return false;
            bot.BailFromVehicle();
            return true;
        }

        public static InteractableVehicle GetBotVehicle(BotAIController bot)
        {
            return bot != null && bot.Player != null && bot.Player.movement != null
                ? bot.Player.movement.getVehicle()
                : null;
        }

        public static bool IsBotDriving(BotAIController bot)
        {
            var v = GetBotVehicle(bot);
            if (v == null) return false;
            return v.findPlayerSeat(bot.Player, out byte seat) && seat == 0;
        }

        public static bool IsBotGunner(BotAIController bot)
        {
            var v = GetBotVehicle(bot);
            if (v == null) return false;
            if (v.findPlayerSeat(bot.Player, out byte seat) && seat > 0)
            {
                var passenger = v.GetSeatByIndex(seat);
                return passenger?.turret != null;
            }
            return false;
        }

        public static bool SetBotRespawnTimer(string persistentId, float seconds)
        {
            var manager = VortixBotsPlugin.Instance?.BotManager;
            return manager != null && manager.SetBotRespawnTimer(persistentId, seconds);
        }

        public static bool DespawnBot(ulong steamId)
        {
            var manager = VortixBotsPlugin.Instance?.BotManager;
            return manager != null && manager.DespawnBot(steamId);
        }

        public static bool DespawnPersistentBot(string persistentId)
        {
            var manager = VortixBotsPlugin.Instance?.BotManager;
            return manager != null && manager.DespawnPersistentBot(persistentId);
        }

        public static void SetTarget(BotAIController bot, Player target)
        {
            if (bot != null)
            {
                bot.SetTargetPlayer(target);
            }
        }

        public static void SetTarget(BotAIController bot, Zombie target)
        {
            if (bot != null)
            {
                bot.SetTargetZombie(target);
            }
        }

        public static void ClearTarget(BotAIController bot)
        {
            if (bot != null)
            {
                bot.ClearTarget();
            }
        }

        public static void StartMission(BotAIController bot, string missionName)
        {
            if (bot == null || string.IsNullOrEmpty(missionName)) return;
            var mission = VortixBotsPlugin.Instance?.BotManager?.GetMission(missionName);
            if (mission != null)
            {
                bot.StartMission(mission);
            }
        }

        public static void ExecuteSquadDismount(InteractableVehicle vehicle, bool dismountDriver = false, string passengerPath = null)
        {
            VortixBotsPlugin.Instance?.BotManager?.ExecuteSquadDismount(vehicle, dismountDriver, passengerPath);
        }

        public static List<BotAIController> SpawnFireTeam(string profileName, Vector3 leaderPosition, SquadFormation formation = SquadFormation.Wedge, string patrolPathName = null, BotType? overrideType = null, bool makePersistent = false, float spacing = 3.5f)
        {
            return VortixBotsPlugin.Instance?.BotManager?.SpawnFireTeam(profileName, leaderPosition, formation, patrolPathName, overrideType, makePersistent, spacing);
        }

        public static void SetSquadFormation(BotAIController leader, SquadFormation formation, float spacing = 3.5f)
        {
            if (leader == null) return;
            leader.Formation = formation;
            if (spacing > 0f) leader.FormationSpacing = spacing;
            try { OnSquadFormationChanged?.Invoke(leader, formation); } catch (Exception ex) { PluginLogger.LogException(ex, "Exception in OnSquadFormationChanged."); }
        }

        public static void LinkSquad(BotAIController leader, IEnumerable<BotAIController> members)
        {
            if (leader == null || members == null) return;
            foreach (var m in members)
            {
                leader.AddSquadMember(m);
            }
        }

        public static SquadRole GetBotSquadRole(BotAIController bot)
        {
            return bot != null ? bot.SquadRole : SquadRole.None;
        }

        public static SquadRoleDefinition GetBotRoleDefinition(BotAIController bot)
        {
            return bot != null ? bot.RoleDefinition : null;
        }

        public static BotAIController SpawnBotWithRole(string profileName, Vector3 position, SquadRole role, BotType? overrideType = null, string patrolPathName = null, bool makePersistent = false)
        {
            var manager = VortixBotsPlugin.Instance?.BotManager;
            if (manager == null) return null;
            var profile = manager.GetProfile(profileName);
            var roleDef = profile?.GetSquadRole(role);
            return manager.SpawnBot(profileName, position, overrideType, patrolPathName, null, makePersistent, null, null, 0, roleDef, role);
        }
    }
}
