using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Rocket.API;
using Rocket.Unturned.Chat;
using Rocket.Unturned.Player;
using SDG.Unturned;
using UnityEngine;
using VortixStudios.VortixBots.Helpers;
using VortixStudios.VortixBots.Models;

namespace VortixStudios.VortixBots.Commands
{
    public class CommandBot : IRocketCommand
    {
        public AllowedCaller AllowedCaller => AllowedCaller.Both;
        public string Name => "bot";
        public string Help => "Manage VortixBots (spawn, fireteam, formation, squad, tp, bring, freeze, unfreeze, heal, drive, bail, enter, mission, path, zone, speedzone, respawn, kill, list, inspect, debug, reload, clear)";
        public string Syntax => "<spawn|fireteam|formation|squad|tp|bring|freeze|unfreeze|heal|drive|bail|enter|mission|path|zone|speedzone|respawn|kill|list|inspect|debug|reload|clear> [parameters]";
        public List<string> Aliases => new List<string> { "bots", "vbot" };
        public List<string> Permissions => new List<string> { "vortixbots.admin" };

        public void Execute(IRocketPlayer caller, string[] command)
        {
            if (command.Length == 0)
            {
                UnturnedChat.Say(caller, "Usage: /bot <spawn | fireteam | formation | squad | tp | bring | freeze | unfreeze | heal | drive | bail | enter | mission | path | zone | speedzone | respawn | kill | list | inspect | debug | reload | clear>", Color.yellow);
                return;
            }

            var sub = command[0].ToLowerInvariant();
            var plugin = VortixBotsPlugin.Instance;
            var manager = plugin?.BotManager;
            if (manager == null)
            {
                UnturnedChat.Say(caller, "BotManager is not initialized.", Color.red);
                return;
            }

            switch (sub)
            {
                case "spawn":
                    HandleSpawn(caller, command, manager);
                    break;
                case "fireteam":
                    HandleFireTeam(caller, command, manager);
                    break;
                case "formation":
                    HandleFormation(caller, command, manager);
                    break;
                case "kill":
                    HandleKill(caller, command, manager);
                    break;
                case "clear":
                    manager.DespawnAllBots();
                    UnturnedChat.Say(caller, "All active bots have been removed.", Color.green);
                    break;
                case "list":
                    HandleList(caller, command, manager);
                    break;
                case "tp":
                case "goto":
                    HandleTeleport(caller, command, manager);
                    break;
                case "bring":
                    HandleBring(caller, command, manager);
                    break;
                case "freeze":
                    HandleFreeze(caller, command, manager, true);
                    break;
                case "unfreeze":
                    HandleFreeze(caller, command, manager, false);
                    break;
                case "heal":
                    HandleHeal(caller, command, manager);
                    break;
                case "path":
                    HandlePath(caller, command, manager);
                    break;
                case "zone":
                    HandleZone(caller, command, manager);
                    break;
                case "respawn":
                    HandleRespawn(caller, command, manager);
                    break;
                case "drive":
                    HandleDrive(caller, command, manager);
                    break;
                case "bail":
                case "exit":
                    HandleBail(caller, command, manager);
                    break;
                case "enter":
                    HandleEnter(caller, command, manager);
                    break;
                case "mission":
                    HandleMission(caller, command, manager);
                    break;
                case "squad":
                    HandleSquad(caller, command, manager);
                    break;
                case "speedzone":
                    HandleSpeedZone(caller, command, manager);
                    break;
                case "inspect":
                    HandleInspect(caller, command, manager);
                    break;
                case "debug":
                    HandleDebug(caller, command, manager);
                    break;
                case "reload":
                    manager.Reload();
                    UnturnedChat.Say(caller, "VortixBots configurations reloaded and active bots rebound.", Color.green);
                    break;
                default:
                    UnturnedChat.Say(caller, "Unknown subcommand. Usage: /bot <spawn | fireteam | formation | squad | tp | bring | freeze | unfreeze | heal | drive | bail | enter | mission | path | zone | speedzone | respawn | kill | list | inspect | debug | reload | clear>", Color.red);
                    break;
            }
        }

        private void HandleSpawn(IRocketPlayer caller, string[] command, Services.BotManager manager)
        {
            if (!(caller is UnturnedPlayer player))
            {
                UnturnedChat.Say(caller, "This command can only be executed by in-game players.", Color.red);
                return;
            }

            if (command.Length < 2)
            {
                UnturnedChat.Say(caller, "Usage: /bot spawn <profileName> [hostile|neutral|passive|dummy] [player|animal|animal:<id>] [pathName] [veh:<id>] [onelife|respawn] [45s|respawn:45] [temp|persist]", Color.yellow);
                return;
            }

            var profileName = command[1];
            BotType? overrideType = null;
            BotEntityType? overrideEntityType = null;
            ushort overrideAnimalId = 0;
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
                else if (arg.Equals("animal", StringComparison.OrdinalIgnoreCase))
                {
                    overrideEntityType = BotEntityType.Animal;
                }
                else if (arg.Equals("player", StringComparison.OrdinalIgnoreCase))
                {
                    overrideEntityType = BotEntityType.Player;
                }
                else if (arg.StartsWith("animal:", StringComparison.OrdinalIgnoreCase) && ushort.TryParse(arg.Substring("animal:".Length), out var parsedAnimal))
                {
                    overrideEntityType = BotEntityType.Animal;
                    overrideAnimalId = parsedAnimal;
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

            var spawnPos = player.Position;
            var profile = manager.GetProfile(profileName);
            if (profile == null)
            {
                var available = string.Join(", ", manager.ConfigManager.Profiles.Select(p => p.Name));
                UnturnedChat.Say(caller, $"Profile '{profileName}' not found. Available profiles: {available}", Color.yellow);
                return;
            }

            var roleDef = profile.GetSquadRole(role);
            var bot = manager.SpawnBot(profileName, spawnPos, overrideType, pathName, null, makePersistent, oneLife, customRespawnSeconds, vehicleId, roleDef, role, overrideEntityType, overrideAnimalId);

            if (bot != null)
            {
                string persistInfo = "";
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
                string entityInfo = bot.IsAnimalBot ? $" [Animal:{bot.Animal.id}]" : "";
                UnturnedChat.Say(caller, $"Spawned bot '{profileName}'{roleInfo}{entityInfo} [{bot.Type}]{persistInfo} at ({spawnPos.x:F1}, {spawnPos.y:F1}, {spawnPos.z:F1}).", Color.green);
            }
            else
            {
                UnturnedChat.Say(caller, $"Failed to spawn bot '{profileName}'. Check console/Profiles.json.", Color.red);
            }
        }

        private void HandleKill(IRocketPlayer caller, string[] command, Services.BotManager manager)
        {
            if (command.Length < 2)
            {
                var lookBot = FindBotOrLookTarget(caller, command, manager, 1);
                if (lookBot != null && (lookBot.Player != null || lookBot.IsAnimalBot))
                {
                    var sId = lookBot.BotId != 0UL ? lookBot.BotId : (lookBot.Player != null ? lookBot.Player.channel.owner.playerID.steamID.m_SteamID : 0UL);
                    var bName = !string.IsNullOrEmpty(lookBot.DisplayName) ? lookBot.DisplayName : (lookBot.Player != null ? lookBot.Player.channel.owner.playerID.characterName : $"Bot_{sId}");
                    manager.DespawnBot(sId);
                    UnturnedChat.Say(caller, $"Despawned targeted bot '{bName}' [{sId}].", Color.green);
                    return;
                }

                UnturnedChat.Say(caller, "Usage: /bot kill <steamId | persistId | name | all> or aim directly at a bot.", Color.yellow);
                return;
            }

            if (command[1].Equals("all", StringComparison.OrdinalIgnoreCase))
            {
                manager.DespawnAllBots();
                UnturnedChat.Say(caller, "Killed and removed all active bots.", Color.green);
                return;
            }

            var targetId = command[1];
            var foundBot = FindBot(targetId, manager);
            if (foundBot != null && (foundBot.Player != null || foundBot.IsAnimalBot))
            {
                var sId = foundBot.BotId != 0UL ? foundBot.BotId : (foundBot.Player != null ? foundBot.Player.channel.owner.playerID.steamID.m_SteamID : 0UL);
                var bName = !string.IsNullOrEmpty(foundBot.DisplayName) ? foundBot.DisplayName : (foundBot.Player != null ? foundBot.Player.channel.owner.playerID.characterName : $"Bot_{sId}");
                manager.DespawnBot(sId);
                UnturnedChat.Say(caller, $"Despawned bot '{bName}' [{sId}].", Color.green);
                return;
            }

            if (ulong.TryParse(targetId, out var steamId))
            {
                if (manager.DespawnBot(steamId))
                {
                    UnturnedChat.Say(caller, $"Despawned bot {steamId}.", Color.green);
                    return;
                }
            }

            if (manager.DespawnPersistentBot(targetId))
            {
                UnturnedChat.Say(caller, $"Despawned persistent bot '{targetId}'.", Color.green);
                return;
            }

            UnturnedChat.Say(caller, $"No active or persistent bot found matching '{targetId}'.", Color.red);
        }

        private void HandleList(IRocketPlayer caller, string[] command, Services.BotManager manager)
        {
            var bots = manager.ActiveBots.ToList();
            var deadPersistents = manager.ConfigManager.PersistentBots.Where(b => !b.IsAlive).ToList();

            if (bots.Count == 0 && deadPersistents.Count == 0)
            {
                UnturnedChat.Say(caller, "No bots are currently active or scheduled.", Color.yellow);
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

            UnturnedChat.Say(caller, $"--- [Active Bots ({totalBots}) - Page {page}/{totalPages}] ---", Color.cyan);
            foreach (var bot in pagedBots)
            {
                var steamId = bot.BotId != 0UL ? bot.BotId : (bot.Player != null ? bot.Player.channel.owner.playerID.steamID.m_SteamID : 0UL);
                var hp = Mathf.RoundToInt(bot.HealthPercent);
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
                    var lName = !string.IsNullOrEmpty(bot.SquadLeader.DisplayName) ? bot.SquadLeader.DisplayName : (bot.SquadLeader.Player?.channel?.owner?.playerID?.characterName ?? "Leader");
                    squadInfo = $" [Member of {lName}]";
                }
                string entityTag = bot.IsAnimalBot ? $" [Animal:{bot.Animal.id}]" : "";
                string roleTag = bot.SquadRole != SquadRole.None ? $" [{bot.SquadRole}]" : "";
                string frozenTag = bot.IsFrozen ? " <color=#00D2FF>[FROZEN]</color>" : "";
                UnturnedChat.Say(caller, $"- [{bot.Type}]{entityTag}{roleTag} ID: {steamId}{pId}{squadInfo} | State: {bot.State} | HP: {hp}%{frozenTag}", Color.white);
            }

            if (page < totalPages)
            {
                UnturnedChat.Say(caller, $"Type '/bot list {page + 1}' to view the next page.", Color.yellow);
            }

            if (deadPersistents.Count > 0 && page == totalPages)
            {
                UnturnedChat.Say(caller, $"Dead Persistent Bots (Awaiting Respawn: {deadPersistents.Count}):", Color.yellow);
                foreach (var b in deadPersistents)
                {
                    var elapsed = (DateTime.UtcNow - (b.DeathTimeUtc ?? DateTime.UtcNow)).TotalSeconds;
                    var remaining = Mathf.Max(0, (int)(b.RespawnIntervalSeconds - elapsed));
                    UnturnedChat.Say(caller, $"- [{b.BotType}] ID: {b.Id} ({b.ProfileName}) | Respawning in {remaining}s (Timer: {b.RespawnIntervalSeconds:F0}s)", Color.gray);
                }
            }
        }

        private void HandleRespawn(IRocketPlayer caller, string[] command, Services.BotManager manager)
        {
            if (command.Length < 3)
            {
                UnturnedChat.Say(caller, "Usage: /bot respawn <persistId> <seconds>", Color.yellow);
                return;
            }

            var persistId = command[1];
            if (!float.TryParse(command[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds) || seconds <= 0f)
            {
                UnturnedChat.Say(caller, "Please enter a valid positive number of seconds.", Color.red);
                return;
            }

            if (manager.SetBotRespawnTimer(persistId, seconds))
            {
                UnturnedChat.Say(caller, $"Updated respawn timer for bot '{persistId}' to {seconds:F0} seconds.", Color.green);
            }
            else
            {
                UnturnedChat.Say(caller, $"No persistent bot found with ID '{persistId}'.", Color.red);
            }
        }

        private void HandlePath(IRocketPlayer caller, string[] command, Services.BotManager manager)
        {
            if (command.Length < 2)
            {
                UnturnedChat.Say(caller, "Usage: /bot path <add | clear | road | towns> ...", Color.yellow);
                return;
            }

            var action = command[1].ToLowerInvariant();
            if (action == "towns")
            {
                if (manager.RoadNetwork == null)
                {
                    UnturnedChat.Say(caller, "Road network service is not initialized.", Color.red);
                    return;
                }
                manager.RoadNetwork.EnsureBuilt(manager.ConfigManager.Settings);
                var locs = manager.RoadNetwork.Locations;
                string names = locs.Count > 0 ? string.Join(", ", locs.Select(l => l.Name)) : "None";
                UnturnedChat.Say(caller, $"Road Graph: {manager.RoadNetwork.Nodes.Count} nodes | Locations ({locs.Count}): {names}", Color.cyan);
                return;
            }

            if (!(caller is UnturnedPlayer player))
            {
                UnturnedChat.Say(caller, "This command can only be executed by in-game players.", Color.red);
                return;
            }

            if (command.Length < 3)
            {
                UnturnedChat.Say(caller, "Usage: /bot path <add | clear | road> <pathName> ...", Color.yellow);
                return;
            }

            var pathName = command[2];
            var path = manager.GetPatrolPath(pathName);

            if (action == "road")
            {
                if (command.Length < 4)
                {
                    UnturnedChat.Say(caller, "Usage: /bot path road <pathName> <locationName | x z> [loop|oneway]", Color.yellow);
                    return;
                }

                if (manager.RoadNetwork == null)
                {
                    UnturnedChat.Say(caller, "Road network service is not initialized.", Color.red);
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
                if (targetArgs.Count >= 2 && float.TryParse(targetArgs[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float tx) && float.TryParse(targetArgs[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float tz))
                {
                    destinationPos = new Vector3(tx, Services.RoadNetworkService.SampleGroundY(new Vector3(tx, player.Position.y, tz)), tz);
                    destLabel = $"({tx:F0}, {tz:F0})";
                }
                else
                {
                    string query = string.Join(" ", targetArgs);
                    if (!manager.RoadNetwork.TryFindLocation(query, out var loc))
                    {
                        UnturnedChat.Say(caller, $"Location '{query}' not found. Run '/bot path towns' to list map locations.", Color.red);
                        return;
                    }
                    destinationPos = loc.Position;
                    destLabel = loc.Name;
                }

                var points = manager.RoadNetwork.BuildRoute(player.Position, destinationPos);
                if (points.Count == 0)
                {
                    UnturnedChat.Say(caller, $"Failed to plot route to {destLabel}.", Color.red);
                    return;
                }

                var newPath = new PatrolPath(pathName, isLoop);
                for (int i = 0; i < points.Count; i++)
                {
                    newPath.Waypoints.Add(new PatrolWaypoint(points[i]));
                }
                manager.RegisterPatrolPath(newPath);
                UnturnedChat.Say(caller, $"Generated road path '{pathName}' to {destLabel} ({points.Count} waypoints, Loop: {isLoop}).", Color.green);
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

                path.Waypoints.Add(new PatrolWaypoint(player.Position, actionType, actionValue, targetParam, vehId));
                manager.ConfigManager.SavePatrolPaths();

                string actionDesc = actionType != WaypointActionType.None ? $" [Action: {actionType}]" : "";
                UnturnedChat.Say(caller, $"Added waypoint #{path.Waypoints.Count}{actionDesc} to path '{pathName}' at {player.Position}.", Color.green);
            }
            else if (action == "clear")
            {
                if (path != null)
                {
                    path.Waypoints.Clear();
                    manager.ConfigManager.SavePatrolPaths();
                    UnturnedChat.Say(caller, $"Cleared waypoints for path '{pathName}'.", Color.green);
                }
                else
                {
                    UnturnedChat.Say(caller, $"Path '{pathName}' not found.", Color.red);
                }
            }
        }

        private void HandleZone(IRocketPlayer caller, string[] command, Services.BotManager manager)
        {
            if (!(caller is UnturnedPlayer player))
            {
                UnturnedChat.Say(caller, "This command can only be executed by in-game players.", Color.red);
                return;
            }

            if (command.Length < 3)
            {
                UnturnedChat.Say(caller, "Usage: /bot zone add <name> <profile> <radius> <maxBots> [type] OR /bot zone transition <name> <mount|dismount|speed> <radius> [targetPath] [vehicleId/speed]", Color.yellow);
                return;
            }

            var sub = command[1].ToLowerInvariant();
            if (sub == "transition")
            {
                if (command.Length < 5)
                {
                    UnturnedChat.Say(caller, "Usage: /bot zone transition <name> <mount|dismount|speed> <radius> [targetPath] [vehicleId/speed]", Color.yellow);
                    return;
                }

                var zName = command[2];
                var transTypeStr = command[3].ToLowerInvariant();
                if (!float.TryParse(command[4], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var zRadius)) zRadius = 15f;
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
                    if (command.Length >= 7 && float.TryParse(command[6], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var spd))
                    {
                        zoneSpeed = Mathf.Max(0.5f, spd);
                    }
                }
                else
                {
                    UnturnedChat.Say(caller, "Unknown transition type. Use: mount, dismount, or speed.", Color.red);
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
                    Center = new SerializableVector3(player.Position)
                };

                manager.RegisterSpawnZone(tZone);
                UnturnedChat.Say(caller, $"Created transition zone '{zName}' [{zoneType}] (Radius: {zRadius}m) at your location.", Color.green);
                return;
            }

            if (command.Length < 6)
            {
                UnturnedChat.Say(caller, "Usage: /bot zone add <zoneName> <profile> <radius> <maxBots> [hostile|neutral|passive|dummy]", Color.yellow);
                return;
            }

            var zoneName = command[2];
            var profileName = command[3];
            if (!float.TryParse(command[4], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var radius)) radius = 25f;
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
                Center = new SerializableVector3(player.Position)
            };

            manager.RegisterSpawnZone(zone);
            UnturnedChat.Say(caller, $"Created spawn zone '{zoneName}' (Radius: {radius}m, Max: {maxBots}, Type: {botType}) at your location.", Color.green);
        }

        private void HandleMission(IRocketPlayer caller, string[] command, Services.BotManager manager)
        {
            if (command.Length < 2)
            {
                UnturnedChat.Say(caller, "Usage: /bot mission <list | start <botId> <missionName>>", Color.yellow);
                return;
            }

            var sub = command[1].ToLowerInvariant();
            if (sub == "list")
            {
                var missions = manager.ConfigManager.Missions;
                if (missions.Count == 0)
                {
                    UnturnedChat.Say(caller, "No missions configured in Missions.json.", Color.yellow);
                    return;
                }

                UnturnedChat.Say(caller, $"--- Configured Missions ({missions.Count}) ---", Color.cyan);
                foreach (var m in missions)
                {
                    UnturnedChat.Say(caller, $"• <b>{m.Name}</b>: {m.Stages.Count} stages (Loop: {m.LoopMission})", Color.white);
                }
            }
            else if (sub == "start")
            {
                if (command.Length < 4)
                {
                    UnturnedChat.Say(caller, "Usage: /bot mission start <botId> <missionName>", Color.yellow);
                    return;
                }

                var botId = command[2];
                var missionName = command[3];

                var bot = FindBot(botId, manager);
                if (bot == null)
                {
                    UnturnedChat.Say(caller, $"Bot '{botId}' not found.", Color.red);
                    return;
                }

                var mission = manager.GetMission(missionName);
                if (mission == null)
                {
                    UnturnedChat.Say(caller, $"Mission '{missionName}' not found in Missions.json.", Color.red);
                    return;
                }

                bot.StartMission(mission);
                UnturnedChat.Say(caller, $"Bot '{bot.Profile.Name}' started mission '{missionName}'!", Color.green);
            }
        }

        private void HandleSquad(IRocketPlayer caller, string[] command, Services.BotManager manager)
        {
            if (command.Length < 2)
            {
                UnturnedChat.Say(caller, "Usage: /bot squad <link | disband | status | mount> [parameters]", Color.yellow);
                return;
            }

            var subAction = command[1].ToLowerInvariant();

            if (subAction == "link")
            {
                if (command.Length < 4)
                {
                    UnturnedChat.Say(caller, "Usage: /bot squad link <leaderBotId> <memberBotId1> [memberBotId2...]", Color.yellow);
                    return;
                }

                var leader = FindBot(command[2], manager);
                if (leader == null)
                {
                    UnturnedChat.Say(caller, $"Leader bot '{command[2]}' not found.", Color.red);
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

                UnturnedChat.Say(caller, $"Linked {linkedCount} bots to Squad Leader '{leader.Profile.Name}' in {leader.Formation} formation.", Color.green);
                return;
            }

            if (subAction == "disband")
            {
                if (command.Length < 3)
                {
                    UnturnedChat.Say(caller, "Usage: /bot squad disband <leaderBotId>", Color.yellow);
                    return;
                }

                var leader = FindBot(command[2], manager);
                if (leader == null)
                {
                    UnturnedChat.Say(caller, $"Leader bot '{command[2]}' not found.", Color.red);
                    return;
                }

                int memberCount = leader.SquadMembers.Count;
                leader.DisbandSquad();
                UnturnedChat.Say(caller, $"Disbanded squad of {memberCount + 1} bots under '{leader.Profile.Name}'.", Color.green);
                return;
            }

            if (subAction == "status")
            {
                if (command.Length < 3)
                {
                    UnturnedChat.Say(caller, "Usage: /bot squad status <botId>", Color.yellow);
                    return;
                }

                var bot = FindBot(command[2], manager);
                if (bot == null)
                {
                    UnturnedChat.Say(caller, $"Bot '{command[2]}' not found.", Color.red);
                    return;
                }

                if (bot.IsSquadLeader)
                {
                    string leaderRole = bot.SquadRole != SquadRole.None ? $" [{bot.SquadRole}]" : "";
                    UnturnedChat.Say(caller, $"Squad Leader: {bot.Profile.Name}{leaderRole} | Formation: {bot.Formation} (Spacing: {bot.FormationSpacing:F1}m) | Members ({bot.SquadMembers.Count}):", Color.cyan);
                    for (int i = 0; i < bot.SquadMembers.Count; i++)
                    {
                        var m = bot.SquadMembers[i];
                        if (m != null && (m.Player != null || m.IsAnimalBot))
                        {
                            float dist = (m.transform.position - bot.transform.position).magnitude;
                            string rName = m.SquadRole != SquadRole.None ? $" [{m.SquadRole}]" : (m.RoleDefinition != null ? $" [{m.RoleDefinition.RoleName}]" : "");
                            string mName = !string.IsNullOrEmpty(m.DisplayName) ? m.DisplayName : (m.Player != null ? m.Player.channel.owner.playerID.characterName : "Member");
                            UnturnedChat.Say(caller, $"  - [{i + 1}] {mName}{rName} (Dist: {dist:F1}m, HP: {m.HealthPercent:F0}%)", Color.white);
                        }
                    }
                }
                else if (bot.IsSquadMember)
                {
                    var lName = !string.IsNullOrEmpty(bot.SquadLeader.DisplayName) ? bot.SquadLeader.DisplayName : (bot.SquadLeader.Player?.channel?.owner?.playerID?.characterName ?? "Leader");
                    float dist = (bot.transform.position - bot.SquadLeader.transform.position).magnitude;
                    string myRole = bot.SquadRole != SquadRole.None ? $" [{bot.SquadRole}]" : "";
                    UnturnedChat.Say(caller, $"Squad Member{myRole} of '{lName}' | Distance to Leader: {dist:F1}m | Formation: {bot.SquadLeader.Formation}", Color.cyan);
                }
                else
                {
                    UnturnedChat.Say(caller, $"Bot '{bot.Profile.Name}' is not part of any squad.", Color.yellow);
                }
                return;
            }

            if (subAction == "roles")
            {
                if (command.Length < 3)
                {
                    UnturnedChat.Say(caller, "Usage: /bot squad roles <leaderBotId>", Color.yellow);
                    return;
                }

                var leader = FindBot(command[2], manager);
                if (leader == null)
                {
                    UnturnedChat.Say(caller, $"Bot '{command[2]}' not found.", Color.red);
                    return;
                }

                UnturnedChat.Say(caller, $"Squad Equipment Roster for '{leader.Profile.Name}' Squad:", Color.cyan);
                string leaderWep = leader.IsAnimalBot ? $"Animal:{leader.Animal.id}" : (leader.SelectedWeapon != null ? $"Weapon: {leader.SelectedWeapon.WeaponId} (Ammo: {leader.SelectedWeapon.AmmoId})" : "No Weapon");
                string leaderName = !string.IsNullOrEmpty(leader.DisplayName) ? leader.DisplayName : (leader.Player != null ? leader.Player.channel.owner.playerID.characterName : "Leader");
                UnturnedChat.Say(caller, $"  - [Leader] {leaderName} (Role: {leader.SquadRole}) | {leaderWep}", Color.green);

                for (int i = 0; i < leader.SquadMembers.Count; i++)
                {
                    var m = leader.SquadMembers[i];
                    if (m != null && (m.Player != null || m.IsAnimalBot))
                    {
                        string wep = m.IsAnimalBot ? $"Animal:{m.Animal.id}" : (m.SelectedWeapon != null ? $"Weapon: {m.SelectedWeapon.WeaponId} (Ammo: {m.SelectedWeapon.AmmoId})" : "No Weapon");
                        string mName = !string.IsNullOrEmpty(m.DisplayName) ? m.DisplayName : (m.Player != null ? m.Player.channel.owner.playerID.characterName : "Member");
                        UnturnedChat.Say(caller, $"  - [Slot {i + 1}] {mName} (Role: {m.SquadRole}) | {wep} | HP: {m.HealthPercent:F0}%", Color.white);
                    }
                }
                return;
            }

            // Mount / legacy dropship behavior: /bot squad [mount] <driverBotId> <passengerCount> [pathName]
            int startIndex = subAction == "mount" ? 2 : 1;
            if (command.Length < startIndex + 2)
            {
                UnturnedChat.Say(caller, "Usage: /bot squad <link | disband | status | mount> [parameters]", Color.yellow);
                return;
            }

            var driverArg = command[startIndex];
            if (!int.TryParse(command[startIndex + 1], out var passCount)) passCount = 2;
            string pathName = command.Length >= startIndex + 3 ? command[startIndex + 2] : null;

            var driver = FindBot(driverArg, manager);
            if (driver == null || driver.Player == null)
            {
                UnturnedChat.Say(caller, $"Driver bot '{driverArg}' not found or inactive.", Color.red);
                return;
            }

            var vehicle = driver.Player.movement.getVehicle();
            if (vehicle == null)
            {
                UnturnedChat.Say(caller, $"Driver bot '{driver.Profile.Name}' is not inside a vehicle.", Color.red);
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

            UnturnedChat.Say(caller, $"Spawned and mounted {mounted} squad members into vehicle '{vehicle.asset.vehicleName}'.", Color.green);
        }

        private void HandleFireTeam(IRocketPlayer caller, string[] command, Services.BotManager manager)
        {
            if (!(caller is UnturnedPlayer player))
            {
                UnturnedChat.Say(caller, "This command can only be executed by in-game players.", Color.red);
                return;
            }

            if (command.Length < 2)
            {
                UnturnedChat.Say(caller, "Usage: /bot fireteam <profileName> [wedge|line|column|diamond|echelonleft|echelonright] [pathName] [temp|persist] [spacing:meters]", Color.yellow);
                return;
            }

            var profileName = command[1];
            var profile = manager.GetProfile(profileName);
            if (profile == null)
            {
                var available = string.Join(", ", manager.ConfigManager.Profiles.Select(p => p.Name));
                UnturnedChat.Say(caller, $"Profile '{profileName}' not found. Available profiles: {available}", Color.yellow);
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

            var spawnPos = player.Position;
            var fireteam = manager.SpawnFireTeam(profileName, spawnPos, formation, pathName, null, makePersistent, spacing);

            if (fireteam.Count > 0)
            {
                string leaderName = !string.IsNullOrEmpty(fireteam[0].DisplayName) ? fireteam[0].DisplayName : (fireteam[0].Player?.channel?.owner?.playerID?.characterName ?? profileName);
                UnturnedChat.Say(caller, $"Spawned 5-bot Fire Team '{profileName}' in {formation} formation! (Leader: {leaderName}, Spacing: {spacing:F1}m)", Color.green);
            }
            else
            {
                UnturnedChat.Say(caller, $"Failed to spawn fire team for profile '{profileName}'.", Color.red);
            }
        }

        private void HandleFormation(IRocketPlayer caller, string[] command, Services.BotManager manager)
        {
            if (command.Length < 3)
            {
                UnturnedChat.Say(caller, "Usage: /bot formation <leaderBotId> <wedge|line|column|diamond|echelonleft|echelonright> [spacing]", Color.yellow);
                return;
            }

            var botArg = command[1];
            var bot = FindBot(botArg, manager);
            if (bot == null)
            {
                UnturnedChat.Say(caller, $"Bot '{botArg}' not found.", Color.red);
                return;
            }

            if (!Enum.TryParse<SquadFormation>(command[2], true, out var formation))
            {
                UnturnedChat.Say(caller, "Invalid formation. Options: wedge, line, column, diamond, echelonleft, echelonright", Color.red);
                return;
            }

            float spacing = bot.FormationSpacing;
            if (command.Length >= 4 && float.TryParse(command[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedSpacing))
            {
                spacing = Mathf.Clamp(parsedSpacing, 1.5f, 15f);
            }

            bot.Formation = formation;
            bot.FormationSpacing = spacing;

            UnturnedChat.Say(caller, $"Squad formation for '{bot.Profile.Name}' set to {formation} (Spacing: {spacing:F1}m). Squad size: {bot.SquadMembers.Count + 1}", Color.green);
        }

        private void HandleDrive(IRocketPlayer caller, string[] command, Services.BotManager manager)
        {
            if (command.Length < 3)
            {
                UnturnedChat.Say(caller, "Usage: /bot drive <botSteamId|persistentId> <vehicleId>", Color.yellow);
                return;
            }

            var botArg = command[1];
            if (!ushort.TryParse(command[2], out var vehicleId))
            {
                UnturnedChat.Say(caller, "Invalid vehicle ID. Must be a numeric ID (e.g. 109, 1, 51).", Color.red);
                return;
            }

            var bot = FindBot(botArg, manager);
            if (bot == null || bot.Player == null)
            {
                UnturnedChat.Say(caller, $"Bot '{botArg}' not found or inactive.", Color.red);
                return;
            }

            var vehicle = SDG.Unturned.VehicleManager.spawnVehicleV2(vehicleId, bot.transform.position + Vector3.up * 0.8f, bot.transform.rotation);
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
                UnturnedChat.Say(caller, $"Bot '{bot.Profile.Name}' is now driving vehicle {vehicleId}!", Color.green);
            }
            else
            {
                UnturnedChat.Say(caller, $"Failed to spawn vehicle with ID {vehicleId}.", Color.red);
            }
        }

        private void HandleBail(IRocketPlayer caller, string[] command, Services.BotManager manager)
        {
            if (command.Length < 2)
            {
                UnturnedChat.Say(caller, "Usage: /bot bail <botSteamId|persistentId>", Color.yellow);
                return;
            }

            var botArg = command[1];
            var bot = FindBot(botArg, manager);
            if (bot == null || bot.Player == null)
            {
                UnturnedChat.Say(caller, $"Bot '{botArg}' not found or inactive.", Color.red);
                return;
            }

            var vehicle = bot.Player.movement.getVehicle();
            if (vehicle == null)
            {
                UnturnedChat.Say(caller, $"Bot '{bot.Profile.Name}' is not inside a vehicle.", Color.yellow);
                return;
            }

            bot.BailFromVehicle();
            UnturnedChat.Say(caller, $"Bot '{bot.Profile.Name}' has bailed out of their vehicle.", Color.green);
        }

        private void HandleEnter(IRocketPlayer caller, string[] command, Services.BotManager manager)
        {
            if (command.Length < 2)
            {
                UnturnedChat.Say(caller, "Usage: /bot enter <botSteamId|persistentId> [radius]", Color.yellow);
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
                UnturnedChat.Say(caller, $"Bot '{botArg}' not found or inactive.", Color.red);
                return;
            }

            SDG.Unturned.InteractableVehicle closestVehicle = null;
            lock (AI.BotAIController.s_NearbyVehiclesBuffer)
            {
                AI.BotAIController.s_NearbyVehiclesBuffer.Clear();
                SDG.Unturned.VehicleManager.getVehiclesInRadius(bot.transform.position, radius * radius, AI.BotAIController.s_NearbyVehiclesBuffer);
                closestVehicle = AI.BotAIController.FindClosestVehicle(bot.transform.position, AI.BotAIController.s_NearbyVehiclesBuffer);
            }

            if (closestVehicle == null)
            {
                UnturnedChat.Say(caller, $"No vehicles found within {radius}m of bot '{bot.Profile.Name}'.", Color.red);
                return;
            }

            bool success = AI.BotEquipmentHelper.TrySafeBoardVehicle(bot.Player, closestVehicle);

            if (success)
            {
                UnturnedChat.Say(caller, $"Bot '{bot.Profile.Name}' entered vehicle '{closestVehicle.asset.vehicleName}'.", Color.green);
            }
            else
            {
                UnturnedChat.Say(caller, $"Failed to enter vehicle (all seats full or locked).", Color.red);
            }
        }

        private void HandleSpeedZone(IRocketPlayer caller, string[] command, Services.BotManager manager)
        {
            var settings = manager.ConfigManager.Settings;
            if (command.Length < 2)
            {
                UnturnedChat.Say(caller, "Usage: /bot speedzone <status | set <radius> <vehSpeed> [footSpeed] | clear>", Color.yellow);
                return;
            }

            var action = command[1].ToLowerInvariant();
            switch (action)
            {
                case "status":
                {
                    if (!settings.EnableGlobalSpeedZone)
                    {
                        UnturnedChat.Say(caller, "Global Speed Zone: DISABLED", Color.yellow);
                    }
                    else
                    {
                        UnturnedChat.Say(caller, $"Global Speed Zone: ENABLED | Center: ({settings.GlobalSpeedZoneCenter.X:F1}, {settings.GlobalSpeedZoneCenter.Y:F1}, {settings.GlobalSpeedZoneCenter.Z:F1}) | Radius: {settings.GlobalSpeedZoneRadius}m | VehSpeed: {settings.GlobalSpeedZoneVehicleSpeed} | FootSpeed: {settings.GlobalSpeedZoneFootSpeed}", Color.green);
                    }
                    break;
                }

                case "set":
                {
                    if (!(caller is UnturnedPlayer player))
                    {
                        UnturnedChat.Say(caller, "Only in-game players can set the speed zone center position.", Color.red);
                        return;
                    }

                    if (command.Length < 4 || !float.TryParse(command[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var radius) || !float.TryParse(command[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var vehSpeed))
                    {
                        UnturnedChat.Say(caller, "Usage: /bot speedzone set <radius> <vehSpeed> [footSpeed]", Color.yellow);
                        return;
                    }

                    float footSpeed = 3.2f;
                    if (command.Length >= 5 && float.TryParse(command[4], NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedFootSpeed))
                    {
                        footSpeed = parsedFootSpeed;
                    }

                    var pos = player.Position;
                    settings.EnableGlobalSpeedZone = true;
                    settings.GlobalSpeedZoneCenter = new SerializableVector3(pos);
                    settings.GlobalSpeedZoneRadius = radius;
                    settings.GlobalSpeedZoneVehicleSpeed = vehSpeed;
                    settings.GlobalSpeedZoneFootSpeed = footSpeed;

                    manager.ConfigManager.SaveSettings();
                    UnturnedChat.Say(caller, $"Global Speed Zone ENABLED at ({pos.x:F1}, {pos.y:F1}, {pos.z:F1}) | Radius: {radius}m | VehSpeed: {vehSpeed} | FootSpeed: {footSpeed}.", Color.green);
                    break;
                }

                case "clear":
                case "disable":
                {
                    settings.EnableGlobalSpeedZone = false;
                    manager.ConfigManager.SaveSettings();
                    UnturnedChat.Say(caller, "Global Speed Zone has been DISABLED.", Color.green);
                    break;
                }

                default:
                    UnturnedChat.Say(caller, "Usage: /bot speedzone <status | set <radius> <vehSpeed> [footSpeed] | clear>", Color.yellow);
                    break;
            }
        }

        private void HandleInspect(IRocketPlayer caller, string[] command, Services.BotManager manager)
        {
            var bot = FindBotOrLookTarget(caller, command, manager, 1);

            if (bot == null || (!bot.IsAnimalBot && (bot.Player == null || bot.Player.channel == null || bot.Player.channel.owner == null)))
            {
                UnturnedChat.Say(caller, "No bot found. Specify a bot ID/name: /bot inspect <id|name> or look directly at a nearby bot.", Color.red);
                return;
            }

            string charName = !string.IsNullOrEmpty(bot.DisplayName) ? bot.DisplayName : (bot.Player != null ? bot.Player.channel.owner.playerID.characterName : "Bot");
            ulong steamId = bot.BotId != 0UL ? bot.BotId : (bot.Player != null ? bot.Player.channel.owner.playerID.steamID.m_SteamID : 0UL);
            var prof = bot.Profile ?? new BotProfile { Name = "Default" };
            var pos = bot.transform.position;

            string weaponName = bot.IsAnimalBot ? $"Animal:{bot.Animal.id} (FX:{prof.AnimalAttackEffectId})" : "Unarmed";
            ushort weaponId = 0;
            byte ammo = 0;
            string stanceText = bot.IsAnimalBot ? "Animal" : "STAND";

            if (!bot.IsAnimalBot && bot.Player != null)
            {
                var p = bot.Player;
                weaponId = p.equipment != null ? p.equipment.itemID : (ushort)0;
                if (p.equipment != null && p.equipment.asset != null)
                {
                    weaponName = p.equipment.asset.itemName;
                }
                if (p.equipment != null && p.equipment.useable is UseableGun && p.equipment.state != null && p.equipment.state.Length >= 11)
                {
                    ammo = p.equipment.state[10];
                }
                if (p.stance != null)
                {
                    stanceText = p.stance.stance.ToString();
                }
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

            string leaderName = bot.IsSquadLeader ? "Self (Leader)" : (bot.SquadLeader != null ? (!string.IsNullOrEmpty(bot.SquadLeader.DisplayName) ? bot.SquadLeader.DisplayName : (bot.SquadLeader.Player?.channel?.owner?.playerID?.characterName ?? "None")) : "None");

            UnturnedChat.Say(caller, $"--- [Bot Diagnostic: {charName}] ---", Color.cyan);
            UnturnedChat.Say(caller, $"ID: {steamId} | Type: {bot.BotType} | Entity: {(bot.IsAnimalBot ? "Animal" : "Player")} | Profile: {prof.Name}", Color.white);
            UnturnedChat.Say(caller, $"State: {bot.State} | Health: {bot.HealthPercent:F0}% ({Mathf.RoundToInt(bot.VirtualHealth)}/{Mathf.RoundToInt(bot.EffectiveMaxHealth)} HP) | Stance: {stanceText} | Vehicle: {bot.IsInVehicle}", Color.yellow);
            UnturnedChat.Say(caller, $"Weapon: {weaponName} (ID: {weaponId}) | Ammo: {ammo} | Accuracy: {prof.AimAccuracyPercent:F0}% | MissChance: {prof.MissChancePercent:F0}% (Spread: {prof.MissSpreadDegrees:F1}°)", Color.green);
            UnturnedChat.Say(caller, $"Squad Role: {bot.SquadRole} | Leader: {leaderName} | Members: {bot.SquadMembers.Count} | Formation: {bot.Formation}", Color.white);
            UnturnedChat.Say(caller, $"Target: {targetInfo} | Position: ({pos.x:F1}, {pos.y:F1}, {pos.z:F1})", Color.yellow);
        }

        private void HandleDebug(IRocketPlayer caller, string[] command, Services.BotManager manager)
        {
            var settings = manager.ConfigManager.Settings;
            var unturnedPlayer = caller as UnturnedPlayer;

            // /bot debug
            if (command.Length == 1)
            {
                if (unturnedPlayer != null)
                {
                    bool active = BotLogger.TogglePlayerDebug(unturnedPlayer.CSteamID.m_SteamID);
                    UnturnedChat.Say(caller, $"Your personal in-game live debug chat feed is now: {(active ? "ENABLED (Listening)" : "DISABLED")}.", active ? Color.green : Color.yellow);
                }
                else
                {
                    UnturnedChat.Say(caller, $"Debug Status -> Global Console: {(settings.EnableDebugLogging ? "ON" : "OFF")} | Global InGame Chat: {(settings.EnableInGameDebugChat ? "ON" : "OFF")}", Color.cyan);
                    UnturnedChat.Say(caller, "Usage: /bot debug <on | off | global [on|off] | chat [on|off] | status>", Color.yellow);
                }
                return;
            }

            var sub = command[1].ToLowerInvariant();
            switch (sub)
            {
                case "on":
                {
                    if (unturnedPlayer != null)
                    {
                        BotLogger.SetPlayerDebug(unturnedPlayer.CSteamID.m_SteamID, true);
                        UnturnedChat.Say(caller, "Your personal in-game live debug chat feed is now ENABLED.", Color.green);
                    }
                    else
                    {
                        settings.EnableDebugLogging = true;
                        manager.ConfigManager.SaveSettings();
                        UnturnedChat.Say(caller, "Global console debug logging is now ENABLED.", Color.green);
                    }
                    break;
                }

                case "off":
                {
                    if (unturnedPlayer != null)
                    {
                        BotLogger.SetPlayerDebug(unturnedPlayer.CSteamID.m_SteamID, false);
                        UnturnedChat.Say(caller, "Your personal in-game live debug chat feed is now DISABLED.", Color.yellow);
                    }
                    else
                    {
                        settings.EnableDebugLogging = false;
                        manager.ConfigManager.SaveSettings();
                        UnturnedChat.Say(caller, "Global console debug logging is now DISABLED.", Color.yellow);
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
                    UnturnedChat.Say(caller, $"Global console debug logging is now: {(settings.EnableDebugLogging ? "ENABLED" : "DISABLED")}.", settings.EnableDebugLogging ? Color.green : Color.yellow);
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
                    UnturnedChat.Say(caller, $"Global in-game debug chat broadcast is now: {(settings.EnableInGameDebugChat ? "ENABLED" : "DISABLED")}.", settings.EnableInGameDebugChat ? Color.green : Color.yellow);
                    break;
                }

                case "status":
                {
                    bool playerFeed = unturnedPlayer != null && BotLogger.ActiveDebugPlayers.Contains(unturnedPlayer.CSteamID.m_SteamID);
                    UnturnedChat.Say(caller, "--- [VortixBots Debug Status] ---", Color.cyan);
                    UnturnedChat.Say(caller, $"Global Console Logging: {(settings.EnableDebugLogging ? "ENABLED" : "DISABLED")}", settings.EnableDebugLogging ? Color.green : Color.yellow);
                    UnturnedChat.Say(caller, $"Global Chat Broadcast: {(settings.EnableInGameDebugChat ? "ENABLED" : "DISABLED")}", settings.EnableInGameDebugChat ? Color.green : Color.yellow);
                    UnturnedChat.Say(caller, $"Active Chat Listeners: {BotLogger.ActiveDebugPlayers.Count} admin(s)", Color.white);
                    if (unturnedPlayer != null)
                    {
                        UnturnedChat.Say(caller, $"Your Personal Listener Feed: {(playerFeed ? "ACTIVE" : "INACTIVE")}", playerFeed ? Color.green : Color.gray);
                    }
                    break;
                }

                default:
                    UnturnedChat.Say(caller, "Usage: /bot debug [on | off | global [on|off] | chat [on|off] | status]", Color.yellow);
                    break;
            }
        }

        private void HandleTeleport(IRocketPlayer caller, string[] command, Services.BotManager manager)
        {
            if (!(caller is UnturnedPlayer player))
            {
                UnturnedChat.Say(caller, "This command can only be executed by in-game players.", Color.red);
                return;
            }

            var bot = FindBotOrLookTarget(caller, command, manager, 1);
            if (bot == null || (bot.Player == null && !bot.IsAnimalBot))
            {
                UnturnedChat.Say(caller, "Usage: /bot tp <botId | name> or look towards a bot.", Color.yellow);
                return;
            }

            var bName = !string.IsNullOrEmpty(bot.DisplayName) ? bot.DisplayName : (bot.Player?.channel?.owner?.playerID?.characterName ?? "Bot");
            var targetPos = bot.transform.position + Vector3.up * 0.25f;
            player.Player.teleportToLocation(targetPos, bot.transform.rotation.eulerAngles.y);
            UnturnedChat.Say(caller, $"Teleported to '{bName}' at ({targetPos.x:F1}, {targetPos.y:F1}, {targetPos.z:F1}).", Color.green);
        }

        private void HandleBring(IRocketPlayer caller, string[] command, Services.BotManager manager)
        {
            if (!(caller is UnturnedPlayer player))
            {
                UnturnedChat.Say(caller, "This command can only be executed by in-game players.", Color.red);
                return;
            }

            if (command.Length < 2)
            {
                UnturnedChat.Say(caller, "Usage: /bot bring <botId | name>", Color.yellow);
                return;
            }

            var bot = FindBot(command[1], manager);
            if (bot == null || (bot.Player == null && !bot.IsAnimalBot))
            {
                UnturnedChat.Say(caller, $"Bot '{command[1]}' not found.", Color.red);
                return;
            }

            var bName = !string.IsNullOrEmpty(bot.DisplayName) ? bot.DisplayName : (bot.Player?.channel?.owner?.playerID?.characterName ?? "Bot");
            if (!bot.IsAnimalBot && Helpers.ReflectionHelper.ResolveEffectiveVehicle(bot.Player, bot.SpawnedVehicle) != null)
            {
                bot.BailFromVehicle();
            }

            var destPos = player.Position + player.Player.transform.forward * 2.5f;
            destPos.y = Services.RoadNetworkService.SampleRoadGroundY(destPos, player.Position.y + 1.5f, 8f);
            float facingYaw = (player.Player.transform.rotation.eulerAngles.y + 180f) % 360f;
            bot.TeleportBot(destPos, facingYaw);
            UnturnedChat.Say(caller, $"Teleported '{bName}' to your position.", Color.green);
        }

        private void HandleFreeze(IRocketPlayer caller, string[] command, Services.BotManager manager, bool freeze)
        {
            string actionText = freeze ? "FROZEN" : "UNFROZEN";

            if (command.Length > 1 && command[1].Equals("all", StringComparison.OrdinalIgnoreCase))
            {
                int count = manager.FreezeAllBots(freeze);
                UnturnedChat.Say(caller, $"All active bots ({count}) have been {actionText}.", freeze ? Color.yellow : Color.green);
                return;
            }

            var bot = FindBotOrLookTarget(caller, command, manager, 1);
            if (bot == null || (bot.Player == null && !bot.IsAnimalBot))
            {
                UnturnedChat.Say(caller, $"Usage: /bot {(freeze ? "freeze" : "unfreeze")} [botId | name | all] or look directly at a bot.", Color.yellow);
                return;
            }

            bot.IsFrozen = freeze;
            var bName = !string.IsNullOrEmpty(bot.DisplayName) ? bot.DisplayName : (bot.Player?.channel?.owner?.playerID?.characterName ?? "Bot");
            UnturnedChat.Say(caller, $"Bot '{bName}' is now {actionText}.", freeze ? Color.yellow : Color.green);
        }

        private void HandleHeal(IRocketPlayer caller, string[] command, Services.BotManager manager)
        {
            byte amount = 100;
            if (command.Length > 2 && byte.TryParse(command[2], out var parsedAmt))
            {
                amount = parsedAmt;
            }

            if (command.Length > 1 && command[1].Equals("all", StringComparison.OrdinalIgnoreCase))
            {
                int count = manager.HealAllBots(amount);
                UnturnedChat.Say(caller, $"Healed all active bots ({count}) by {amount} HP.", Color.green);
                return;
            }

            var bot = FindBotOrLookTarget(caller, command, manager, 1);
            if (bot == null || (bot.Player == null && !bot.IsAnimalBot))
            {
                UnturnedChat.Say(caller, "Usage: /bot heal [botId | name | all] [amount] or look directly at a bot.", Color.yellow);
                return;
            }

            bot.HealBot(amount);
            var bName = !string.IsNullOrEmpty(bot.DisplayName) ? bot.DisplayName : (bot.Player?.channel?.owner?.playerID?.characterName ?? "Bot");
            UnturnedChat.Say(caller, $"Healed bot '{bName}' by {amount}% ({Mathf.RoundToInt(bot.VirtualHealth)}/{Mathf.RoundToInt(bot.EffectiveMaxHealth)} HP).", Color.green);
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
                var charName = !string.IsNullOrEmpty(b?.DisplayName) ? b.DisplayName : b?.Player?.channel?.owner?.playerID?.characterName;
                if (!string.IsNullOrEmpty(charName) && charName.IndexOf(identifier, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return b;
                }
            }

            return null;
        }

        private AI.BotAIController FindBotOrLookTarget(IRocketPlayer caller, string[] command, Services.BotManager manager, int argIndex = 1)
        {
            if (command.Length > argIndex)
            {
                return FindBot(command[argIndex], manager);
            }

            if (caller is UnturnedPlayer player && player.Player != null && player.Player.look != null && player.Player.look.aim != null)
            {
                Vector3 eyePos = player.Player.look.aim.position;
                Vector3 lookDir = player.Player.look.aim.forward;
                float bestDot = 0.75f;
                float maxDist = 50f;
                AI.BotAIController bestBot = null;

                foreach (var b in manager.ActiveBots)
                {
                    if (b == null || (b.Player == null && !b.IsAnimalBot)) continue;
                    Vector3 toBot = b.transform.position - eyePos;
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
