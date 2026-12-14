using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Cysharp.Threading.Tasks;
using OpenMod.Core.Commands;
using OpenMod.Unturned.Commands;
using OpenMod.Unturned.Users;
using SDG.Unturned;
using UnityEngine;
using VortixStudios.VortixBots.Helpers;
using VortixStudios.VortixBots.Models;
using Color = UnityEngine.Color;

namespace VortixStudios.VortixBots.Commands
{
    [Command("bot")]
    [CommandAlias("bots")]
    [CommandAlias("vbot")]
    [CommandDescription("Manage VortixBots (spawn, fireteam, formation, squad, tp, bring, freeze, unfreeze, heal, drive, bail, enter, mission, path, zone, speedzone, respawn, kill, list, inspect, debug, reload, clear)")]
    [CommandSyntax("<spawn|fireteam|formation|squad|tp|bring|freeze|unfreeze|heal|drive|bail|enter|mission|path|zone|speedzone|respawn|kill|list|inspect|debug|reload|clear> [parameters]")]
    public class CommandBot : UnturnedCommand
    {
        public CommandBot(IServiceProvider serviceProvider) : base(serviceProvider)
        {
        }

        private Player GetCallerPlayer()
        {
            if (Context.Actor is UnturnedUser unturnedUser)
            {
                return unturnedUser.Player?.Player;
            }
            return null;
        }

        private void Reply(string message, Color color)
        {
            var player = GetCallerPlayer();
            if (player != null)
            {
                ChatHelper.SendToPlayer(player, message, color);
            }
            else
            {
                var sysColor = System.Drawing.Color.FromArgb(
                    Mathf.Clamp(Mathf.RoundToInt(color.r * 255f), 0, 255),
                    Mathf.Clamp(Mathf.RoundToInt(color.g * 255f), 0, 255),
                    Mathf.Clamp(Mathf.RoundToInt(color.b * 255f), 0, 255));
                _ = Context.Actor.PrintMessageAsync(message, sysColor);
            }
        }

        protected override async UniTask OnExecuteAsync()
        {
            await UniTask.SwitchToMainThread();

            var command = Context.Parameters.ToArray();
            if (command.Length == 0)
            {
                Reply("Usage: /bot <spawn | fireteam | formation | squad | tp | bring | freeze | unfreeze | heal | drive | bail | enter | mission | path | zone | speedzone | respawn | kill | list | inspect | debug | reload | clear>", Color.yellow);
                return;
            }

            var sub = command[0].ToLowerInvariant();
            var plugin = VortixBotsPlugin.Instance;
            var manager = plugin?.BotManager;
            if (manager == null)
            {
                Reply("BotManager is not initialized.", Color.red);
                return;
            }

            switch (sub)
            {
                case "spawn":
                    HandleSpawn(command, manager);
                    break;
                case "fireteam":
                    HandleFireTeam(command, manager);
                    break;
                case "formation":
                    HandleFormation(command, manager);
                    break;
                case "kill":
                    HandleKill(command, manager);
                    break;
                case "clear":
                    manager.DespawnAllBots();
                    Reply("All active bots have been removed.", Color.green);
                    break;
                case "list":
                    HandleList(command, manager);
                    break;
                case "tp":
                case "goto":
                    HandleTeleport(command, manager);
                    break;
                case "bring":
                    HandleBring(command, manager);
                    break;
                case "freeze":
                    HandleFreeze(command, manager, true);
                    break;
                case "unfreeze":
                    HandleFreeze(command, manager, false);
                    break;
                case "heal":
                    HandleHeal(command, manager);
                    break;
                case "path":
                    HandlePath(command, manager);
                    break;
                case "zone":
                    HandleZone(command, manager);
                    break;
                case "respawn":
                    HandleRespawn(command, manager);
                    break;
                case "drive":
                    HandleDrive(command, manager);
                    break;
                case "bail":
                case "exit":
                    HandleBail(command, manager);
                    break;
                case "enter":
                    HandleEnter(command, manager);
                    break;
                case "mission":
                    HandleMission(command, manager);
                    break;
                case "squad":
                    HandleSquad(command, manager);
                    break;
                case "speedzone":
                    HandleSpeedZone(command, manager);
                    break;
                case "inspect":
                    HandleInspect(command, manager);
                    break;
                case "debug":
                    HandleDebug(command, manager);
                    break;
                case "reload":
                    manager.Reload();
                    Reply("VortixBots configurations reloaded and active bots rebound.", Color.green);
                    break;
                default:
                    Reply("Unknown subcommand. Usage: /bot <spawn | fireteam | formation | squad | tp | bring | freeze | unfreeze | heal | drive | bail | enter | mission | path | zone | speedzone | respawn | kill | list | inspect | debug | reload | clear>", Color.red);
                    break;
            }
        }

        private void HandleSpawn(string[] command, Services.BotManager manager)
        {
            var player = GetCallerPlayer();
            if (player == null)
            {
                Reply("This command can only be executed by in-game players.", Color.red);
                return;
            }

            if (command.Length < 2)
            {
                Reply("Usage: /bot spawn <profileName> [hostile|neutral|passive|dummy] [pathName] [veh:<id>] [onelife|respawn] [45s|respawn:45] [temp|persist]", Color.yellow);
                return;
            }

            var profileName = command[1];
            BotType? overrideType = null;
            string pathName = null;
            bool? oneLife = null;
            float? customRespawnSeconds = null;
            ushort vehicleId = 0;
            bool makePersistent = manager.ConfigManager.Settings.DefaultBotsPersistent;
            SquadRole role = SquadRole.None;

            for (int i = 2; i < command.Length; i++)
            {
                var arg = command[i];

                if (Enum.TryParse<BotType>(arg, true, out var parsedType))
                {
                    overrideType = parsedType;
                }
                else if (arg.StartsWith("role:", StringComparison.OrdinalIgnoreCase) && Enum.TryParse<SquadRole>(arg.Substring("role:".Length), true, out var parsedRole))
                {
                    role = parsedRole;
                }
                else if ((arg.StartsWith("veh:", StringComparison.OrdinalIgnoreCase) || arg.StartsWith("vehicle:", StringComparison.OrdinalIgnoreCase)) && ushort.TryParse(arg.Substring(arg.IndexOf(':') + 1), out var parsedVeh))
                {
                    vehicleId = parsedVeh;
                }
                else if (arg.Equals("onelife", StringComparison.OrdinalIgnoreCase))
                {
                    oneLife = true;
                    makePersistent = true;
                }
                else if (arg.Equals("respawn", StringComparison.OrdinalIgnoreCase))
                {
                    oneLife = false;
                }
                else if (arg.StartsWith("respawn:", StringComparison.OrdinalIgnoreCase) && float.TryParse(arg.Substring("respawn:".Length), NumberStyles.Float, CultureInfo.InvariantCulture, out var rSec))
                {
                    customRespawnSeconds = rSec;
                    oneLife = false;
                }
                else if (arg.EndsWith("s", StringComparison.OrdinalIgnoreCase) && float.TryParse(arg.Substring(0, arg.Length - 1), NumberStyles.Float, CultureInfo.InvariantCulture, out var sSec))
                {
                    customRespawnSeconds = sSec;
                    oneLife = false;
                }
                else if (arg.Equals("temp", StringComparison.OrdinalIgnoreCase) || arg.Equals("temporary", StringComparison.OrdinalIgnoreCase))
                {
                    makePersistent = false;
                }
                else if (arg.Equals("persist", StringComparison.OrdinalIgnoreCase) || arg.Equals("persistent", StringComparison.OrdinalIgnoreCase))
                {
                    makePersistent = true;
                }
                else if (bool.TryParse(arg, out var parsedBool))
                {
                    makePersistent = parsedBool;
                }
                else if (ushort.TryParse(arg, out var numVeh) && numVeh > 0 && numVeh < 30000)
                {
                    vehicleId = numVeh;
                }
                else
                {
                    pathName = arg;
                }
            }

            var spawnPos = player.transform.position;
            var profile = manager.GetProfile(profileName);
            if (profile == null)
            {
                var available = string.Join(", ", manager.ConfigManager.Profiles.Select(p => p.Name));
                Reply($"Profile '{profileName}' not found. Available profiles: {available}", Color.yellow);
                return;
            }

            var roleDef = profile.GetSquadRole(role);
            var bot = manager.SpawnBot(profileName, spawnPos, overrideType, pathName, null, makePersistent, oneLife, customRespawnSeconds, vehicleId, roleDef, role);

            if (bot != null)
            {
                string persistInfo;
                if (bot.PersistentData != null)
                {
                    persistInfo = bot.PersistentData.OneLife
                        ? $" [Persist: {bot.PersistentData.Id} (OneLife)]"
                        : $" [Persist: {bot.PersistentData.Id} (Respawn: {bot.PersistentData.RespawnIntervalSeconds:F0}s)]";
                }
                else
                {
                    persistInfo = " [Temporary]";
                }

                string roleInfo = bot.SquadRole != SquadRole.None ? $" [Role: {bot.SquadRole}]" : "";
                Reply($"Spawned bot '{profileName}'{roleInfo} [{bot.Type}]{persistInfo} at ({spawnPos.x:F1}, {spawnPos.y:F1}, {spawnPos.z:F1}).", Color.green);
            }
            else
            {
                Reply($"Failed to spawn bot '{profileName}'. Check console/Profiles.json.", Color.red);
            }
        }

        private void HandleKill(string[] command, Services.BotManager manager)
        {
            if (command.Length < 2)
            {
                var lookBot = FindBotOrLookTarget(command, manager, 1);
                if (lookBot != null && lookBot.Player != null)
                {
                    var sId = lookBot.Player.channel.owner.playerID.steamID.m_SteamID;
                    var bName = lookBot.Player.channel.owner.playerID.characterName;
                    manager.DespawnBot(sId);
                    Reply($"Despawned targeted bot '{bName}' [{sId}].", Color.green);
                    return;
                }

                Reply("Usage: /bot kill <steamId | persistId | name | all> or aim directly at a bot.", Color.yellow);
                return;
            }

            if (command[1].Equals("all", StringComparison.OrdinalIgnoreCase))
            {
                manager.DespawnAllBots();
                Reply("Killed and removed all active bots.", Color.green);
                return;
            }

            var targetId = command[1];
            var foundBot = FindBot(targetId, manager);
            if (foundBot != null && foundBot.Player != null)
            {
                var sId = foundBot.Player.channel.owner.playerID.steamID.m_SteamID;
                var bName = foundBot.Player.channel.owner.playerID.characterName;
                manager.DespawnBot(sId);
                Reply($"Despawned bot '{bName}' [{sId}].", Color.green);
                return;
            }

            if (ulong.TryParse(targetId, out var steamId))
            {
                if (manager.DespawnBot(steamId))
                {
                    Reply($"Despawned bot {steamId}.", Color.green);
                    return;
                }
            }

            if (manager.DespawnPersistentBot(targetId))
            {
                Reply($"Despawned persistent bot '{targetId}'.", Color.green);
                return;
            }

            Reply($"No active or persistent bot found matching '{targetId}'.", Color.red);
        }

        private void HandleList(string[] command, Services.BotManager manager)
        {
            var bots = manager.ActiveBots.ToList();
            var deadPersistents = manager.ConfigManager.PersistentBots.Where(b => !b.IsAlive).ToList();

            if (bots.Count == 0 && deadPersistents.Count == 0)
            {
                Reply("No bots are currently active or scheduled.", Color.yellow);
                return;
            }

            int page = 1;
            if (command.Length > 1 && int.TryParse(command[1], out var parsedPage))
            {
                page = Mathf.Max(1, parsedPage);
            }

            const int pageSize = 6;
            int totalBots = bots.Count;
            int totalPages = Mathf.Max(1, (int)Math.Ceiling(totalBots / (double)pageSize));
            page = Mathf.Min(page, totalPages);

            var pagedBots = bots.Skip((page - 1) * pageSize).Take(pageSize).ToList();

            Reply($"--- [Active Bots ({totalBots}) - Page {page}/{totalPages}] ---", Color.cyan);
            foreach (var bot in pagedBots)
            {
                var steamId = bot.Player.channel.owner.playerID.steamID.m_SteamID;
                var hp = bot.Player.life.health;
                string timerInfo = "";
                if (bot.PersistentData != null)
                {
                    timerInfo = bot.PersistentData.OneLife
                        ? " [OneLife]"
                        : $" [Respawn: {bot.PersistentData.RespawnIntervalSeconds:F0}s]";
                }
                var pId = bot.PersistentData != null ? $" [Persist: {bot.PersistentData.Id}{timerInfo}]" : "";
                string squadInfo = "";
                if (bot.IsSquadLeader)
                {
                    squadInfo = $" [Leader: {bot.SquadMembers.Count} members, {bot.Formation}]";
                }
                else if (bot.IsSquadMember)
                {
                    var lName = bot.SquadLeader.Player?.channel?.owner?.playerID?.characterName ?? "Leader";
                    squadInfo = $" [Member of {lName}]";
                }
                string roleTag = bot.SquadRole != SquadRole.None ? $" [{bot.SquadRole}]" : "";
                string frozenTag = bot.IsFrozen ? " <color=#00D2FF>[FROZEN]</color>" : "";
                Reply($"- [{bot.Type}]{roleTag} ID: {steamId}{pId}{squadInfo} | State: {bot.State} | HP: {hp}%{frozenTag}", Color.white);
            }

            if (page < totalPages)
            {
                Reply($"Type '/bot list {page + 1}' to view the next page.", Color.yellow);
            }

            if (deadPersistents.Count > 0 && page == totalPages)
            {
                Reply($"Dead Persistent Bots (Awaiting Respawn: {deadPersistents.Count}):", Color.yellow);
                foreach (var b in deadPersistents)
                {
                    var elapsed = (DateTime.UtcNow - (b.DeathTimeUtc ?? DateTime.UtcNow)).TotalSeconds;
                    var remaining = Mathf.Max(0, (int)(b.RespawnIntervalSeconds - elapsed));
                    Reply($"- [{b.BotType}] ID: {b.Id} ({b.ProfileName}) | Respawning in {remaining}s (Timer: {b.RespawnIntervalSeconds:F0}s)", Color.gray);
                }
            }
        }

        private void HandleRespawn(string[] command, Services.BotManager manager)
        {
            if (command.Length < 3)
            {
                Reply("Usage: /bot respawn <persistId> <seconds>", Color.yellow);
                return;
            }

            var persistId = command[1];
            if (!float.TryParse(command[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds) || seconds <= 0f)
            {
                Reply("Please enter a valid positive number of seconds.", Color.red);
                return;
            }

            if (manager.SetBotRespawnTimer(persistId, seconds))
            {
                Reply($"Updated respawn timer for bot '{persistId}' to {seconds:F0} seconds.", Color.green);
            }
            else
            {
                Reply($"No persistent bot found with ID '{persistId}'.", Color.red);
            }
        }

        private void HandlePath(string[] command, Services.BotManager manager)
        {
            if (command.Length < 2)
            {
                Reply("Usage: /bot path <add | clear | road | towns> ...", Color.yellow);
                return;
            }

            var action = command[1].ToLowerInvariant();
            if (action == "towns")
            {
                if (manager.RoadNetwork == null)
                {
                    Reply("Road network service is not initialized.", Color.red);
                    return;
                }
                manager.RoadNetwork.EnsureBuilt(manager.ConfigManager.Settings);
                var locs = manager.RoadNetwork.Locations;
                string names = locs.Count > 0 ? string.Join(", ", locs.Select(l => l.Name)) : "None";
                Reply($"Road Graph: {manager.RoadNetwork.Nodes.Count} nodes | Locations ({locs.Count}): {names}", Color.cyan);
                return;
            }

            var player = GetCallerPlayer();
            if (player == null)
            {
                Reply("This command can only be executed by in-game players.", Color.red);
                return;
            }

            if (command.Length < 3)
            {
                Reply("Usage: /bot path <add | clear | road> <pathName> ...", Color.yellow);
                return;
            }

            var pathName = command[2];
            var path = manager.GetPatrolPath(pathName);

            if (action == "road")
            {
                if (command.Length < 4)
                {
                    Reply("Usage: /bot path road <pathName> <locationName | x z> [loop|oneway]", Color.yellow);
                    return;
                }

                if (manager.RoadNetwork == null)
                {
                    Reply("Road network service is not initialized.", Color.red);
                    return;
                }

                manager.RoadNetwork.EnsureBuilt(manager.ConfigManager.Settings);

                bool isLoop = true;
                var targetArgs = new List<string>();
                for (int i = 3; i < command.Length; i++)
                {
                    if (command[i].Equals("loop", StringComparison.OrdinalIgnoreCase)) isLoop = true;
                    else if (command[i].Equals("oneway", StringComparison.OrdinalIgnoreCase)) isLoop = false;
                    else targetArgs.Add(command[i]);
                }

                Vector3 destinationPos;
                string destLabel;
                if (targetArgs.Count >= 2 &&
                    float.TryParse(targetArgs[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float tx) &&
                    float.TryParse(targetArgs[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float tz))
                {
                    destinationPos = new Vector3(tx, Services.RoadNetworkService.SampleGroundY(new Vector3(tx, player.transform.position.y, tz)), tz);
                    destLabel = $"({tx:F0}, {tz:F0})";
                }
                else
                {
                    string query = string.Join(" ", targetArgs);
                    if (!manager.RoadNetwork.TryFindLocation(query, out var loc))
                    {
                        Reply($"Location '{query}' not found. Run '/bot path towns' to list map locations.", Color.red);
                        return;
                    }
                    destinationPos = loc.Position;
                    destLabel = loc.Name;
                }

                var points = manager.RoadNetwork.BuildRoute(player.transform.position, destinationPos);
                if (points.Count == 0)
                {
                    Reply($"Failed to plot route to {destLabel}.", Color.red);
                    return;
                }

                var newPath = new PatrolPath(pathName, isLoop);
                for (int i = 0; i < points.Count; i++)
                {
                    newPath.Waypoints.Add(new PatrolWaypoint(points[i]));
                }
                manager.RegisterPatrolPath(newPath);
                Reply($"Generated road path '{pathName}' to {destLabel} ({points.Count} waypoints, Loop: {isLoop}).", Color.green);
                return;
            }

            if (action == "add")
            {
                if (path == null)
                {
                    path = new PatrolPath(pathName, true);
                    manager.RegisterPatrolPath(path);
                }

                var actionType = WaypointActionType.None;
                float actionValue = 0f;
                string targetParam = null;
                ushort vehId = 0;

                for (int i = 3; i < command.Length; i++)
                {
                    var arg = command[i];
                    if (arg.Equals("enter", StringComparison.OrdinalIgnoreCase))
                    {
                        actionType = WaypointActionType.EnterVehicle;
                    }
                    else if (arg.Equals("exit", StringComparison.OrdinalIgnoreCase) || arg.Equals("bail", StringComparison.OrdinalIgnoreCase))
                    {
                        actionType = WaypointActionType.ExitVehicle;
                    }
                    else if (arg.Equals("dropship", StringComparison.OrdinalIgnoreCase) || arg.Equals("squadexit", StringComparison.OrdinalIgnoreCase))
                    {
                        actionType = WaypointActionType.DismountPassengersOnly;
                    }
                    else if (arg.StartsWith("wait:", StringComparison.OrdinalIgnoreCase) && float.TryParse(arg.Substring(5), NumberStyles.Float, CultureInfo.InvariantCulture, out var wSec))
                    {
                        actionType = WaypointActionType.Wait;
                        actionValue = wSec;
                    }
                    else if (arg.StartsWith("switch:", StringComparison.OrdinalIgnoreCase))
                    {
                        actionType = WaypointActionType.SwitchPath;
                        targetParam = arg.Substring(7);
                    }
                    else if (arg.StartsWith("speed:", StringComparison.OrdinalIgnoreCase) && float.TryParse(arg.Substring(6), NumberStyles.Float, CultureInfo.InvariantCulture, out var spd))
                    {
                        actionType = WaypointActionType.SetSpeed;
                        actionValue = spd;
                    }
                    else if (arg.StartsWith("veh:", StringComparison.OrdinalIgnoreCase) && ushort.TryParse(arg.Substring(4), out var vId))
                    {
                        vehId = vId;
                    }
                }

                path.Waypoints.Add(new PatrolWaypoint(player.transform.position, actionType, actionValue, targetParam, vehId));
                manager.ConfigManager.SavePatrolPaths();

                string actionDesc = actionType != WaypointActionType.None ? $" [Action: {actionType}]" : "";
                Reply($"Added waypoint #{path.Waypoints.Count}{actionDesc} to path '{pathName}' at {player.transform.position}.", Color.green);
            }
            else if (action == "clear")
            {
                if (path != null)
                {
                    path.Waypoints.Clear();
                    manager.ConfigManager.SavePatrolPaths();
                    Reply($"Cleared waypoints for path '{pathName}'.", Color.green);
                }
                else
                {
                    Reply($"Path '{pathName}' not found.", Color.red);
                }
            }
        }

        private void HandleZone(string[] command, Services.BotManager manager)
        {
            var player = GetCallerPlayer();
            if (player == null)
            {
                Reply("This command can only be executed by in-game players.", Color.red);
                return;
            }

            if (command.Length < 3)
            {
                Reply("Usage: /bot zone add <name> <profile> <radius> <maxBots> [type] OR /bot zone transition <name> <mount|dismount|speed> <radius> [targetPath] [vehicleId/speed]", Color.yellow);
                return;
            }

            var sub = command[1].ToLowerInvariant();
            if (sub == "transition")
            {
                if (command.Length < 5)
                {
                    Reply("Usage: /bot zone transition <name> <mount|dismount|speed> <radius> [targetPath] [vehicleId/speed]", Color.yellow);
                    return;
                }

                var zName = command[2];
                var transTypeStr = command[3].ToLowerInvariant();
                if (!float.TryParse(command[4], NumberStyles.Float, CultureInfo.InvariantCulture, out var zRadius)) zRadius = 15f;
                zRadius = Mathf.Max(1f, zRadius);
                string tPath = command.Length >= 6 ? command[5] : null;

                SpawnZoneType zoneType;
                ushort targetVehId = 0;
                float zoneSpeed = 0f;

                if (transTypeStr == "mount")
                {
                    zoneType = SpawnZoneType.VehicleMount;
                    if (command.Length >= 7 && ushort.TryParse(command[6], out var vid)) targetVehId = vid;
                }
                else if (transTypeStr == "dismount")
                {
                    zoneType = SpawnZoneType.VehicleDismount;
                }
                else if (transTypeStr == "speed")
                {
                    zoneType = SpawnZoneType.SpeedZone;
                    if (command.Length >= 7 && float.TryParse(command[6], NumberStyles.Float, CultureInfo.InvariantCulture, out var spd))
                    {
                        zoneSpeed = Mathf.Max(0.5f, spd);
                    }
                }
                else
                {
                    Reply("Unknown transition type. Use: mount, dismount, or speed.", Color.red);
                    return;
                }

                var tZone = new BotSpawnZone
                {
                    Name = zName,
                    ProfileName = "Transition",
                    ZoneType = zoneType,
                    MaxBots = 0,
                    Radius = zRadius,
                    TargetPathName = tPath,
                    TargetVehicleId = targetVehId,
                    ZoneSpeed = zoneSpeed,
                    Center = new SerializableVector3(player.transform.position)
                };

                manager.RegisterSpawnZone(tZone);
                Reply($"Created transition zone '{zName}' [{zoneType}] (Radius: {zRadius}m) at your location.", Color.green);
                return;
            }

            if (command.Length < 6)
            {
                Reply("Usage: /bot zone add <zoneName> <profile> <radius> <maxBots> [hostile|neutral|passive|dummy]", Color.yellow);
                return;
            }

            var zoneName = command[2];
            var profileName = command[3];
            if (!float.TryParse(command[4], NumberStyles.Float, CultureInfo.InvariantCulture, out var radius)) radius = 25f;
            if (!int.TryParse(command[5], out var maxBots)) maxBots = 2;
            radius = Mathf.Max(1f, radius);
            maxBots = Mathf.Max(0, maxBots);

            var botType = BotType.Hostile;
            if (command.Length >= 7 && Enum.TryParse<BotType>(command[6], true, out var parsedType))
            {
                botType = parsedType;
            }

            var zone = new BotSpawnZone
            {
                Name = zoneName,
                ProfileName = profileName,
                BotType = botType,
                Radius = radius,
                MaxBots = maxBots,
                RespawnIntervalSeconds = 45f,
                Center = new SerializableVector3(player.transform.position)
            };

            manager.RegisterSpawnZone(zone);
            Reply($"Created spawn zone '{zoneName}' (Radius: {radius}m, Max: {maxBots}, Type: {botType}) at your location.", Color.green);
        }

        private void HandleMission(string[] command, Services.BotManager manager)
        {
            if (command.Length < 2)
            {
                Reply("Usage: /bot mission <list | start <botId> <missionName>>", Color.yellow);
                return;
            }

            var sub = command[1].ToLowerInvariant();
            if (sub == "list")
            {
                var missions = manager.ConfigManager.Missions;
                if (missions.Count == 0)
                {
                    Reply("No missions configured in Missions.json.", Color.yellow);
                    return;
                }

                Reply($"--- Configured Missions ({missions.Count}) ---", Color.cyan);
                foreach (var m in missions)
                {
                    Reply($"• <b>{m.Name}</b>: {m.Stages.Count} stages (Loop: {m.LoopMission})", Color.white);
                }
            }
            else if (sub == "start")
            {
                if (command.Length < 4)
                {
                    Reply("Usage: /bot mission start <botId> <missionName>", Color.yellow);
                    return;
                }

                var botId = command[2];
                var missionName = command[3];

                var bot = FindBot(botId, manager);
                if (bot == null)
                {
                    Reply($"Bot '{botId}' not found.", Color.red);
                    return;
                }

                var mission = manager.GetMission(missionName);
                if (mission == null)
                {
                    Reply($"Mission '{missionName}' not found in Missions.json.", Color.red);
                    return;
                }

                bot.StartMission(mission);
                Reply($"Bot '{bot.Profile.Name}' started mission '{missionName}'!", Color.green);
            }
        }

        private void HandleSquad(string[] command, Services.BotManager manager)
        {
            if (command.Length < 2)
            {
                Reply("Usage: /bot squad <link | disband | status | roles | mount> [parameters]", Color.yellow);
                return;
            }

            var subAction = command[1].ToLowerInvariant();

            if (subAction == "link")
            {
                if (command.Length < 4)
                {
                    Reply("Usage: /bot squad link <leaderBotId> <memberBotId1> [memberBotId2...]", Color.yellow);
                    return;
                }

                var leader = FindBot(command[2], manager);
                if (leader == null)
                {
                    Reply($"Leader bot '{command[2]}' not found.", Color.red);
                    return;
                }

                int linkedCount = 0;
                for (int i = 3; i < command.Length; i++)
                {
                    var member = FindBot(command[i], manager);
                    if (member != null && member != leader)
                    {
                        leader.AddSquadMember(member);
                        linkedCount++;
                    }
                }

                Reply($"Linked {linkedCount} bots to Squad Leader '{leader.Profile.Name}' in {leader.Formation} formation.", Color.green);
                return;
            }

            if (subAction == "disband")
            {
                if (command.Length < 3)
                {
                    Reply("Usage: /bot squad disband <leaderBotId>", Color.yellow);
                    return;
                }

                var leader = FindBot(command[2], manager);
                if (leader == null)
                {
                    Reply($"Leader bot '{command[2]}' not found.", Color.red);
                    return;
                }

                int memberCount = leader.SquadMembers.Count;
                leader.DisbandSquad();
                Reply($"Disbanded squad of {memberCount + 1} bots under '{leader.Profile.Name}'.", Color.green);
                return;
            }

            if (subAction == "status")
            {
                if (command.Length < 3)
                {
                    Reply("Usage: /bot squad status <botId>", Color.yellow);
                    return;
                }

                var bot = FindBot(command[2], manager);
                if (bot == null)
                {
                    Reply($"Bot '{command[2]}' not found.", Color.red);
                    return;
                }

                if (bot.IsSquadLeader)
                {
                    string leaderRole = bot.SquadRole != SquadRole.None ? $" [{bot.SquadRole}]" : "";
                    Reply($"Squad Leader: {bot.Profile.Name}{leaderRole} | Formation: {bot.Formation} (Spacing: {bot.FormationSpacing:F1}m) | Members ({bot.SquadMembers.Count}):", Color.cyan);
                    for (int i = 0; i < bot.SquadMembers.Count; i++)
                    {
                        var m = bot.SquadMembers[i];
                        if (m != null && m.Player != null)
                        {
                            float dist = (m.transform.position - bot.transform.position).magnitude;
                            string rName = m.SquadRole != SquadRole.None ? $" [{m.SquadRole}]" : (m.RoleDefinition != null ? $" [{m.RoleDefinition.RoleName}]" : "");
                            Reply($"  - [{i + 1}] {m.Player.channel.owner.playerID.characterName}{rName} (Dist: {dist:F1}m, HP: {m.Player.life.health}%)", Color.white);
                        }
                    }
                }
                else if (bot.IsSquadMember)
                {
                    var lName = bot.SquadLeader.Player?.channel?.owner?.playerID?.characterName ?? "Leader";
                    float dist = (bot.transform.position - bot.SquadLeader.transform.position).magnitude;
                    string myRole = bot.SquadRole != SquadRole.None ? $" [{bot.SquadRole}]" : "";
                    Reply($"Squad Member{myRole} of '{lName}' | Distance to Leader: {dist:F1}m | Formation: {bot.SquadLeader.Formation}", Color.cyan);
                }
                else
                {
                    Reply($"Bot '{bot.Profile.Name}' is not part of any squad.", Color.yellow);
                }
                return;
            }

            if (subAction == "roles")
            {
                if (command.Length < 3)
                {
                    Reply("Usage: /bot squad roles <leaderBotId>", Color.yellow);
                    return;
                }

                var leader = FindBot(command[2], manager);
                if (leader == null)
                {
                    Reply($"Bot '{command[2]}' not found.", Color.red);
                    return;
                }

                Reply($"Squad Equipment Roster for '{leader.Profile.Name}' Squad:", Color.cyan);
                string leaderWep = leader.SelectedWeapon != null ? $"Weapon: {leader.SelectedWeapon.WeaponId} (Ammo: {leader.SelectedWeapon.AmmoId})" : "No Weapon";
                Reply($"  - [Leader] {leader.Player.channel.owner.playerID.characterName} (Role: {leader.SquadRole}) | {leaderWep}", Color.green);

                for (int i = 0; i < leader.SquadMembers.Count; i++)
                {
                    var m = leader.SquadMembers[i];
                    if (m != null && m.Player != null)
                    {
                        string wep = m.SelectedWeapon != null ? $"Weapon: {m.SelectedWeapon.WeaponId} (Ammo: {m.SelectedWeapon.AmmoId})" : "No Weapon";
                        Reply($"  - [Slot {i + 1}] {m.Player.channel.owner.playerID.characterName} (Role: {m.SquadRole}) | {wep} | HP: {m.Player.life.health}%", Color.white);
                    }
                }
                return;
            }

            int startIndex = subAction == "mount" ? 2 : 1;
            if (command.Length < startIndex + 2)
            {
                Reply("Usage: /bot squad <link | disband | status | roles | mount> [parameters]", Color.yellow);
                return;
            }

            var driverArg = command[startIndex];
            if (!int.TryParse(command[startIndex + 1], out var passCount)) passCount = 2;
            string pathName = command.Length >= startIndex + 3 ? command[startIndex + 2] : null;

            var driver = FindBot(driverArg, manager);
            if (driver == null || driver.Player == null)
            {
                Reply($"Driver bot '{driverArg}' not found or inactive.", Color.red);
                return;
            }

            var vehicle = driver.Player.movement.getVehicle();
            if (vehicle == null)
            {
                Reply($"Driver bot '{driver.Profile.Name}' is not inside a vehicle.", Color.red);
                return;
            }

            int mounted = 0;
            for (int i = 0; i < passCount; i++)
            {
                var passengerBot = manager.SpawnBot(driver.Profile.Name, driver.transform.position, driver.Type, pathName);
                if (passengerBot != null && passengerBot.Player != null)
                {
                    driver.AddSquadMember(passengerBot);
                    if (AI.BotEquipmentHelper.TrySafeBoardVehicle(passengerBot.Player, vehicle))
                    {
                        mounted++;
                    }
                }
            }

            Reply($"Spawned and mounted {mounted} squad members into vehicle '{vehicle.asset.vehicleName}'.", Color.green);
        }

        private void HandleFireTeam(string[] command, Services.BotManager manager)
        {
            var player = GetCallerPlayer();
            if (player == null)
            {
                Reply("This command can only be executed by in-game players.", Color.red);
                return;
            }

            if (command.Length < 2)
            {
                Reply("Usage: /bot fireteam <profileName> [wedge|line|column|diamond|echelonleft|echelonright] [pathName] [temp|persist] [spacing:meters]", Color.yellow);
                return;
            }

            var profileName = command[1];
            var profile = manager.GetProfile(profileName);
            if (profile == null)
            {
                var available = string.Join(", ", manager.ConfigManager.Profiles.Select(p => p.Name));
                Reply($"Profile '{profileName}' not found. Available profiles: {available}", Color.yellow);
                return;
            }

            var formation = SquadFormation.Wedge;
            string pathName = null;
            bool makePersistent = manager.ConfigManager.Settings.DefaultBotsPersistent;
            float spacing = 3.5f;

            for (int i = 2; i < command.Length; i++)
            {
                var arg = command[i];
                if (Enum.TryParse<SquadFormation>(arg, true, out var parsedFormation))
                {
                    formation = parsedFormation;
                }
                else if (arg.StartsWith("spacing:", StringComparison.OrdinalIgnoreCase) && float.TryParse(arg.Substring("spacing:".Length), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedSpacing))
                {
                    spacing = Mathf.Clamp(parsedSpacing, 1.5f, 15f);
                }
                else if (arg.Equals("temp", StringComparison.OrdinalIgnoreCase) || arg.Equals("temporary", StringComparison.OrdinalIgnoreCase))
                {
                    makePersistent = false;
                }
                else if (arg.Equals("persist", StringComparison.OrdinalIgnoreCase) || arg.Equals("persistent", StringComparison.OrdinalIgnoreCase))
                {
                    makePersistent = true;
                }
                else if (manager.GetPatrolPath(arg) != null)
                {
                    pathName = arg;
                }
            }

            var spawnPos = player.transform.position;
            var fireteam = manager.SpawnFireTeam(profileName, spawnPos, formation, pathName, null, makePersistent, spacing);

            if (fireteam.Count > 0)
            {
                Reply($"Spawned 5-bot Fire Team '{profileName}' in {formation} formation! (Leader: {fireteam[0].Player.channel.owner.playerID.characterName}, Spacing: {spacing:F1}m)", Color.green);
            }
            else
            {
                Reply($"Failed to spawn fire team for profile '{profileName}'.", Color.red);
            }
        }

        private void HandleFormation(string[] command, Services.BotManager manager)
        {
            if (command.Length < 3)
            {
                Reply("Usage: /bot formation <leaderBotId> <wedge|line|column|diamond|echelonleft|echelonright> [spacing]", Color.yellow);
                return;
            }

            var botArg = command[1];
            var bot = FindBot(botArg, manager);
            if (bot == null)
            {
                Reply($"Bot '{botArg}' not found.", Color.red);
                return;
            }

            if (!Enum.TryParse<SquadFormation>(command[2], true, out var formation))
            {
                Reply("Invalid formation. Options: wedge, line, column, diamond, echelonleft, echelonright", Color.red);
                return;
            }

            float spacing = bot.FormationSpacing;
            if (command.Length >= 4 && float.TryParse(command[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedSpacing))
            {
                spacing = Mathf.Clamp(parsedSpacing, 1.5f, 15f);
            }

            bot.Formation = formation;
            bot.FormationSpacing = spacing;

            Reply($"Squad formation for '{bot.Profile.Name}' set to {formation} (Spacing: {spacing:F1}m). Squad size: {bot.SquadMembers.Count + 1}", Color.green);
        }

        private void HandleDrive(string[] command, Services.BotManager manager)
        {
            if (command.Length < 3)
            {
                Reply("Usage: /bot drive <botSteamId|persistentId> <vehicleId>", Color.yellow);
                return;
            }

            var botArg = command[1];
            if (!ushort.TryParse(command[2], out var vehicleId))
            {
                Reply("Invalid vehicle ID. Must be a numeric ID (e.g. 109, 1, 51).", Color.red);
                return;
            }

            var bot = FindBot(botArg, manager);
            if (bot == null || bot.Player == null)
            {
                Reply($"Bot '{botArg}' not found or inactive.", Color.red);
                return;
            }

            var vehicle = VehicleManager.spawnVehicleV2(vehicleId, bot.transform.position + Vector3.up * 0.8f, bot.transform.rotation);
            if (vehicle != null)
            {
                float offset = ReflectionHelper.ComputeChassisGroundOffset(vehicle);
                Vector3 vehPos = bot.transform.position;
                vehPos.y = Services.RoadNetworkService.SampleRoadGroundY(vehPos, vehPos.y + 8f, 36f, vehicle.transform) + offset;
                ReflectionHelper.SyncServerVehicleTransformAndState(vehicle, vehPos, bot.transform.rotation);
                bot.ChassisGroundOffset = offset;
                bot.SpawnedVehicle = vehicle;
                manager.RegisterTransientVehicle(vehicle, $"DriveCmd:{bot.Profile.Name}");

                AI.BotEquipmentHelper.TrySafeBoardVehicle(bot.Player, vehicle);
                Reply($"Bot '{bot.Profile.Name}' is now driving vehicle {vehicleId}!", Color.green);
            }
            else
            {
                Reply($"Failed to spawn vehicle with ID {vehicleId}.", Color.red);
            }
        }

        private void HandleBail(string[] command, Services.BotManager manager)
        {
            if (command.Length < 2)
            {
                Reply("Usage: /bot bail <botSteamId|persistentId>", Color.yellow);
                return;
            }

            var botArg = command[1];
            var bot = FindBot(botArg, manager);
            if (bot == null || bot.Player == null)
            {
                Reply($"Bot '{botArg}' not found or inactive.", Color.red);
                return;
            }

            var vehicle = bot.Player.movement.getVehicle();
            if (vehicle == null)
            {
                Reply($"Bot '{bot.Profile.Name}' is not inside a vehicle.", Color.yellow);
                return;
            }

            bot.BailFromVehicle();
            Reply($"Bot '{bot.Profile.Name}' has bailed out of their vehicle.", Color.green);
        }

        private void HandleEnter(string[] command, Services.BotManager manager)
        {
            if (command.Length < 2)
            {
                Reply("Usage: /bot enter <botSteamId|persistentId> [radius]", Color.yellow);
                return;
            }

            var botArg = command[1];
            float radius = 25f;
            if (command.Length >= 3 && float.TryParse(command[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedRadius))
            {
                radius = parsedRadius;
            }

            var bot = FindBot(botArg, manager);
            if (bot == null || bot.Player == null)
            {
                Reply($"Bot '{botArg}' not found or inactive.", Color.red);
                return;
            }

            InteractableVehicle closestVehicle = null;
            lock (AI.BotAIController.s_NearbyVehiclesBuffer)
            {
                AI.BotAIController.s_NearbyVehiclesBuffer.Clear();
                VehicleManager.getVehiclesInRadius(bot.transform.position, radius * radius, AI.BotAIController.s_NearbyVehiclesBuffer);
                closestVehicle = AI.BotAIController.FindClosestVehicle(bot.transform.position, AI.BotAIController.s_NearbyVehiclesBuffer);
            }

            if (closestVehicle == null)
            {
                Reply($"No vehicles found within {radius}m of bot '{bot.Profile.Name}'.", Color.red);
                return;
            }

            bool success = AI.BotEquipmentHelper.TrySafeBoardVehicle(bot.Player, closestVehicle);

            if (success)
            {
                Reply($"Bot '{bot.Profile.Name}' entered vehicle '{closestVehicle.asset.vehicleName}'.", Color.green);
            }
            else
            {
                Reply("Failed to enter vehicle (all seats full or locked).", Color.red);
            }
        }

        private void HandleSpeedZone(string[] command, Services.BotManager manager)
        {
            var settings = manager.ConfigManager.Settings;
            if (command.Length < 2)
            {
                Reply("Usage: /bot speedzone <status | set <radius> <vehSpeed> [footSpeed] | clear>", Color.yellow);
                return;
            }

            var action = command[1].ToLowerInvariant();
            switch (action)
            {
                case "status":
                {
                    if (!settings.EnableGlobalSpeedZone)
                    {
                        Reply("Global Speed Zone: DISABLED", Color.yellow);
                    }
                    else
                    {
                        Reply($"Global Speed Zone: ENABLED | Center: ({settings.GlobalSpeedZoneCenter.X:F1}, {settings.GlobalSpeedZoneCenter.Y:F1}, {settings.GlobalSpeedZoneCenter.Z:F1}) | Radius: {settings.GlobalSpeedZoneRadius}m | VehSpeed: {settings.GlobalSpeedZoneVehicleSpeed} | FootSpeed: {settings.GlobalSpeedZoneFootSpeed}", Color.green);
                    }
                    break;
                }

                case "set":
                {
                    var player = GetCallerPlayer();
                    if (player == null)
                    {
                        Reply("Only in-game players can set the speed zone center position.", Color.red);
                        return;
                    }

                    if (command.Length < 4 ||
                        !float.TryParse(command[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var radius) ||
                        !float.TryParse(command[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var vehSpeed))
                    {
                        Reply("Usage: /bot speedzone set <radius> <vehSpeed> [footSpeed]", Color.yellow);
                        return;
                    }

                    float footSpeed = 3.2f;
                    if (command.Length >= 5 && float.TryParse(command[4], NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedFootSpeed))
                    {
                        footSpeed = parsedFootSpeed;
                    }

                    var pos = player.transform.position;
                    settings.EnableGlobalSpeedZone = true;
                    settings.GlobalSpeedZoneCenter = new SerializableVector3(pos);
                    settings.GlobalSpeedZoneRadius = radius;
                    settings.GlobalSpeedZoneVehicleSpeed = vehSpeed;
                    settings.GlobalSpeedZoneFootSpeed = footSpeed;

                    manager.ConfigManager.SaveSettings();
                    Reply($"Global Speed Zone ENABLED at ({pos.x:F1}, {pos.y:F1}, {pos.z:F1}) | Radius: {radius}m | VehSpeed: {vehSpeed} | FootSpeed: {footSpeed}.", Color.green);
                    break;
                }

                case "clear":
                case "disable":
                {
                    settings.EnableGlobalSpeedZone = false;
                    manager.ConfigManager.SaveSettings();
                    Reply("Global Speed Zone has been DISABLED.", Color.green);
                    break;
                }

                default:
                    Reply("Usage: /bot speedzone <status | set <radius> <vehSpeed> [footSpeed] | clear>", Color.yellow);
                    break;
            }
        }

        private void HandleInspect(string[] command, Services.BotManager manager)
        {
            var bot = FindBotOrLookTarget(command, manager, 1);
            if (bot == null || bot.Player == null || bot.Player.channel == null || bot.Player.channel.owner == null)
            {
                Reply("No bot found. Specify a bot ID/name: /bot inspect <id|name> or look directly at a nearby bot.", Color.red);
                return;
            }

            var p = bot.Player;
            string charName = p.channel.owner.playerID.characterName;
            ulong steamId = p.channel.owner.playerID.steamID.m_SteamID;
            var prof = bot.Profile ?? new BotProfile { Name = "Default" };
            var pos = p.transform.position;

            string weaponName = "Unarmed";
            ushort weaponId = p.equipment != null ? p.equipment.itemID : (ushort)0;
            if (p.equipment != null && p.equipment.asset != null)
            {
                weaponName = p.equipment.asset.itemName;
            }

            byte ammo = 0;
            if (p.equipment != null && p.equipment.useable is UseableGun && p.equipment.state != null && p.equipment.state.Length >= 11)
            {
                ammo = p.equipment.state[10];
            }

            string targetInfo = "None";
            if (bot.TargetPlayer != null && bot.TargetPlayer.channel != null && bot.TargetPlayer.channel.owner != null)
            {
                float tDist = Vector3.Distance(pos, bot.TargetPlayer.transform.position);
                targetInfo = $"{bot.TargetPlayer.channel.owner.playerID.characterName} (Player, {tDist:F1}m)";
            }
            else if (bot.TargetZombie != null)
            {
                float tDist = Vector3.Distance(pos, bot.TargetZombie.transform.position);
                targetInfo = $"Zombie ({tDist:F1}m)";
            }

            string leaderName = bot.IsSquadLeader ? "Self (Leader)" : (bot.SquadLeader != null && bot.SquadLeader.Player != null && bot.SquadLeader.Player.channel != null ? bot.SquadLeader.Player.channel.owner.playerID.characterName : "None");

            Reply($"--- [Bot Diagnostic: {charName}] ---", Color.cyan);
            Reply($"ID: {steamId} | Type: {bot.BotType} | Profile: {prof.Name}", Color.white);
            Reply($"State: {bot.State} | Health: {p.life.health}% ({Mathf.RoundToInt(bot.VirtualHealth)}/{Mathf.RoundToInt(bot.EffectiveMaxHealth)} HP) | Stance: {p.stance.stance} | Vehicle: {bot.IsInVehicle}", Color.yellow);
            Reply($"Weapon: {weaponName} (ID: {weaponId}) | Ammo: {ammo} | Accuracy: {prof.AimAccuracyPercent:F0}% | MissChance: {prof.MissChancePercent:F0}% (Spread: {prof.MissSpreadDegrees:F1}°)", Color.green);
            Reply($"Squad Role: {bot.SquadRole} | Leader: {leaderName} | Members: {bot.SquadMembers.Count} | Formation: {bot.Formation}", Color.white);
            Reply($"Target: {targetInfo} | Position: ({pos.x:F1}, {pos.y:F1}, {pos.z:F1})", Color.yellow);
        }

        private void HandleDebug(string[] command, Services.BotManager manager)
        {
            var settings = manager.ConfigManager.Settings;
            var callerPlayer = GetCallerPlayer();

            if (command.Length == 1)
            {
                if (callerPlayer != null)
                {
                    bool active = BotLogger.TogglePlayerDebug(callerPlayer.channel.owner.playerID.steamID.m_SteamID);
                    Reply($"Your in-game live debug chat feed is now: {(active ? "ENABLED" : "DISABLED")}.", active ? Color.green : Color.yellow);
                }
                else
                {
                    settings.EnableDebugLogging = !settings.EnableDebugLogging;
                    manager.ConfigManager.SaveSettings();
                    Reply($"Console debug logging is now: {(settings.EnableDebugLogging ? "ENABLED" : "DISABLED")}.", settings.EnableDebugLogging ? Color.green : Color.yellow);
                }
                return;
            }

            var sub = command[1].ToLowerInvariant();
            switch (sub)
            {
                case "on":
                {
                    if (callerPlayer != null)
                    {
                        BotLogger.SetPlayerDebug(callerPlayer.channel.owner.playerID.steamID.m_SteamID, true);
                        Reply("Your personal in-game live debug chat feed is now ENABLED.", Color.green);
                    }
                    else
                    {
                        settings.EnableDebugLogging = true;
                        manager.ConfigManager.SaveSettings();
                        Reply("Global console debug logging is now ENABLED.", Color.green);
                    }
                    break;
                }

                case "off":
                {
                    if (callerPlayer != null)
                    {
                        BotLogger.SetPlayerDebug(callerPlayer.channel.owner.playerID.steamID.m_SteamID, false);
                        Reply("Your personal in-game live debug chat feed is now DISABLED.", Color.yellow);
                    }
                    else
                    {
                        settings.EnableDebugLogging = false;
                        manager.ConfigManager.SaveSettings();
                        Reply("Global console debug logging is now DISABLED.", Color.yellow);
                    }
                    break;
                }

                case "global":
                {
                    if (command.Length >= 3)
                    {
                        string mode = command[2].ToLowerInvariant();
                        settings.EnableDebugLogging = mode == "on" || mode == "true" || mode == "1";
                    }
                    else
                    {
                        settings.EnableDebugLogging = !settings.EnableDebugLogging;
                    }

                    manager.ConfigManager.SaveSettings();
                    Reply($"Global console debug logging is now: {(settings.EnableDebugLogging ? "ENABLED" : "DISABLED")}.", settings.EnableDebugLogging ? Color.green : Color.yellow);
                    break;
                }

                case "chat":
                {
                    if (command.Length >= 3)
                    {
                        string mode = command[2].ToLowerInvariant();
                        settings.EnableInGameDebugChat = mode == "on" || mode == "true" || mode == "1";
                    }
                    else
                    {
                        settings.EnableInGameDebugChat = !settings.EnableInGameDebugChat;
                    }

                    manager.ConfigManager.SaveSettings();
                    Reply($"Global in-game debug chat broadcast is now: {(settings.EnableInGameDebugChat ? "ENABLED" : "DISABLED")}.", settings.EnableInGameDebugChat ? Color.green : Color.yellow);
                    break;
                }

                case "status":
                {
                    bool playerFeed = callerPlayer != null && BotLogger.ActiveDebugPlayers.Contains(callerPlayer.channel.owner.playerID.steamID.m_SteamID);
                    Reply("--- [VortixBots Debug Status] ---", Color.cyan);
                    Reply($"Global Console Logging: {(settings.EnableDebugLogging ? "ENABLED" : "DISABLED")}", settings.EnableDebugLogging ? Color.green : Color.yellow);
                    Reply($"Global Chat Broadcast: {(settings.EnableInGameDebugChat ? "ENABLED" : "DISABLED")}", settings.EnableInGameDebugChat ? Color.green : Color.yellow);
                    Reply($"Active Chat Listeners: {BotLogger.ActiveDebugPlayers.Count} admin(s)", Color.white);
                    if (callerPlayer != null)
                    {
                        Reply($"Your Personal Listener Feed: {(playerFeed ? "ACTIVE" : "INACTIVE")}", playerFeed ? Color.green : Color.gray);
                    }
                    break;
                }

                default:
                    Reply("Usage: /bot debug [on | off | global [on|off] | chat [on|off] | status]", Color.yellow);
                    break;
            }
        }

        private void HandleTeleport(string[] command, Services.BotManager manager)
        {
            var player = GetCallerPlayer();
            if (player == null)
            {
                Reply("This command can only be executed by in-game players.", Color.red);
                return;
            }

            var bot = FindBotOrLookTarget(command, manager, 1);
            if (bot == null || bot.Player == null)
            {
                Reply("Usage: /bot tp <botId | name> or look towards a bot.", Color.yellow);
                return;
            }

            var bName = bot.Player.channel?.owner?.playerID?.characterName ?? "Bot";
            var targetPos = bot.transform.position + Vector3.up * 0.25f;
            player.teleportToLocation(targetPos, bot.transform.rotation.eulerAngles.y);
            Reply($"Teleported to '{bName}' at ({targetPos.x:F1}, {targetPos.y:F1}, {targetPos.z:F1}).", Color.green);
        }

        private void HandleBring(string[] command, Services.BotManager manager)
        {
            var player = GetCallerPlayer();
            if (player == null)
            {
                Reply("This command can only be executed by in-game players.", Color.red);
                return;
            }

            if (command.Length < 2)
            {
                Reply("Usage: /bot bring <botId | name>", Color.yellow);
                return;
            }

            var bot = FindBot(command[1], manager);
            if (bot == null || bot.Player == null)
            {
                Reply($"Bot '{command[1]}' not found.", Color.red);
                return;
            }

            var bName = bot.Player.channel?.owner?.playerID?.characterName ?? "Bot";
            if (Helpers.ReflectionHelper.ResolveEffectiveVehicle(bot.Player, bot.SpawnedVehicle) != null)
            {
                bot.BailFromVehicle();
            }

            var destPos = player.transform.position + player.transform.forward * 2.5f;
            destPos.y = Services.RoadNetworkService.SampleRoadGroundY(destPos, player.transform.position.y + 1.5f, 8f);
            float facingYaw = (player.transform.rotation.eulerAngles.y + 180f) % 360f;
            bot.Player.teleportToLocation(destPos, facingYaw);
            Reply($"Teleported '{bName}' to your position.", Color.green);
        }

        private void HandleFreeze(string[] command, Services.BotManager manager, bool freeze)
        {
            string actionText = freeze ? "FROZEN" : "UNFROZEN";

            if (command.Length > 1 && command[1].Equals("all", StringComparison.OrdinalIgnoreCase))
            {
                int count = manager.FreezeAllBots(freeze);
                Reply($"All active bots ({count}) have been {actionText}.", freeze ? Color.yellow : Color.green);
                return;
            }

            var bot = FindBotOrLookTarget(command, manager, 1);
            if (bot == null || bot.Player == null)
            {
                Reply($"Usage: /bot {(freeze ? "freeze" : "unfreeze")} [botId | name | all] or look directly at a bot.", Color.yellow);
                return;
            }

            bot.IsFrozen = freeze;
            var bName = bot.Player.channel?.owner?.playerID?.characterName ?? "Bot";
            Reply($"Bot '{bName}' is now {actionText}.", freeze ? Color.yellow : Color.green);
        }

        private void HandleHeal(string[] command, Services.BotManager manager)
        {
            byte amount = 100;
            if (command.Length > 2 && byte.TryParse(command[2], out var parsedAmt))
            {
                amount = parsedAmt;
            }

            if (command.Length > 1 && command[1].Equals("all", StringComparison.OrdinalIgnoreCase))
            {
                int count = manager.HealAllBots(amount);
                Reply($"Healed all active bots ({count}) by {amount} HP.", Color.green);
                return;
            }

            var bot = FindBotOrLookTarget(command, manager, 1);
            if (bot == null || bot.Player == null)
            {
                Reply("Usage: /bot heal [botId | name | all] [amount] or look directly at a bot.", Color.yellow);
                return;
            }

            bot.HealBot(amount);
            var bName = bot.Player.channel?.owner?.playerID?.characterName ?? "Bot";
            Reply($"Healed bot '{bName}' by {amount}% ({Mathf.RoundToInt(bot.VirtualHealth)}/{Mathf.RoundToInt(bot.EffectiveMaxHealth)} HP).", Color.green);
        }

        private AI.BotAIController FindBot(string identifier, Services.BotManager manager)
        {
            if (string.IsNullOrEmpty(identifier) || manager == null) return null;

            if (ulong.TryParse(identifier, out var steamId))
            {
                var byId = manager.GetActiveBot(steamId);
                if (byId != null) return byId;
            }

            foreach (var b in manager.ActiveBots)
            {
                if (b?.PersistentData != null && string.Equals(b.PersistentData.Id, identifier, StringComparison.OrdinalIgnoreCase))
                {
                    return b;
                }
            }

            foreach (var b in manager.ActiveBots)
            {
                var charName = b?.Player?.channel?.owner?.playerID?.characterName;
                if (!string.IsNullOrEmpty(charName) && charName.IndexOf(identifier, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return b;
                }
            }

            return null;
        }

        private AI.BotAIController FindBotOrLookTarget(string[] command, Services.BotManager manager, int argIndex = 1)
        {
            if (command.Length > argIndex)
            {
                return FindBot(command[argIndex], manager);
            }

            var player = GetCallerPlayer();
            if (player != null && player.look != null && player.look.aim != null)
            {
                Vector3 eyePos = player.look.aim.position;
                Vector3 lookDir = player.look.aim.forward;
                float bestDot = 0.75f;
                float maxDist = 50f;
                AI.BotAIController bestBot = null;

                foreach (var b in manager.ActiveBots)
                {
                    if (b == null || b.Player == null) continue;
                    Vector3 toBot = b.Player.transform.position - eyePos;
                    float dist = toBot.magnitude;
                    if (dist < 0.001f || dist > maxDist) continue;
                    float dot = Vector3.Dot(lookDir, toBot / dist);
                    if (dot > bestDot)
                    {
                        bestDot = dot;
                        bestBot = b;
                    }
                }
                return bestBot;
            }

            return null;
        }
    }
}
