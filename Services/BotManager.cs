using System;
using System.Collections;
using System.Collections.Generic;
using System.Security.Cryptography;
using Logger = VortixStudios.VortixBots.Helpers.PluginLogger;
using SDG.Unturned;
using Steamworks;
using UnityEngine;
using VortixStudios.VortixBotCore;
using VortixStudios.VortixBots.AI;
using VortixStudios.VortixBots.Helpers;
using VortixStudios.VortixBots.Models;
using VortixStudios.VortixBots.Network;
using VortixStudios.VortixBots.Patches;

namespace VortixStudios.VortixBots.Services
{
    public class BotManager
    {
        private readonly Dictionary<ulong, BotAIController> m_ActiveBots = new Dictionary<ulong, BotAIController>();
        private readonly Dictionary<Animal, BotAIController> m_AnimalBots = new Dictionary<Animal, BotAIController>();
        private readonly HashSet<ulong> m_ManagedBotIds = new HashSet<ulong>();
        private readonly HashSet<ulong> m_PendingDismissIds = new HashSet<ulong>();
        private readonly Dictionary<string, List<float>> m_ZoneRespawnQueue = new Dictionary<string, List<float>>(StringComparer.OrdinalIgnoreCase);
        private ulong m_BotSteamIdCounter = 76561199000000000UL;
        private readonly BotSlotHeadroom m_SlotHeadroom = new BotSlotHeadroom();
        private Coroutine m_KeepaliveCoroutine;
        private Coroutine m_ZoneMonitorCoroutine;
        private Coroutine m_PersistentLoaderCoroutine;
        private Coroutine m_RoadInitCoroutine;

        public JsonConfigManager ConfigManager { get; private set; }
        public RoadNetworkService RoadNetwork { get; private set; }
        public TransientVehicleRegistry TransientVehicles { get; private set; }
        public IReadOnlyCollection<BotAIController> ActiveBots => m_ActiveBots.Values;
        public bool HasAnyTrackedBots => m_ActiveBots.Count > 0 || m_ManagedBotIds.Count > 0 || m_PendingDismissIds.Count > 0;

        public void Initialize(string pluginDirectory)
        {
            ConfigManager = new JsonConfigManager(pluginDirectory);
            ConfigManager.Load();

            TransientVehicles = new TransientVehicleRegistry(pluginDirectory);
            RoadNetwork = new RoadNetworkService(pluginDirectory);

            m_BotSteamIdCounter = ConfigManager.Settings.BotSteamIdStart;

            m_KeepaliveCoroutine = VortixBotsPlugin.Instance.StartCoroutine(KeepaliveRoutine());
            m_ZoneMonitorCoroutine = VortixBotsPlugin.Instance.StartCoroutine(ZoneMonitorRoutine());

            m_RoadInitCoroutine = VortixBotsPlugin.Instance.StartCoroutine(RoadNetwork.InitializeForLoadedLevelCoroutine(ConfigManager.Settings));

            DamageTool.onPlayerAllowedToDamagePlayer -= OnPlayerAllowedToDamagePlayer;
            DamageTool.onPlayerAllowedToDamagePlayer += OnPlayerAllowedToDamagePlayer;
            DamageTool.damagePlayerRequested -= OnDamagePlayerRequested;
            DamageTool.damagePlayerRequested += OnDamagePlayerRequested;
            DamageTool.damageAnimalRequested -= OnDamageAnimalRequested;
            DamageTool.damageAnimalRequested += OnDamageAnimalRequested;
            PlayerLife.OnPreDeath -= OnPrePlayerDeath;
            PlayerLife.OnPreDeath += OnPrePlayerDeath;
            PlayerLife.onPlayerDied -= OnHumanPlayerDied;
            PlayerLife.onPlayerDied += OnHumanPlayerDied;
            VehicleManager.onDamageVehicleRequested -= OnVehicleDamageRequested;
            VehicleManager.onDamageVehicleRequested += OnVehicleDamageRequested;
            VehicleManager.onDamageTireRequested -= OnTireDamageRequested;
            VehicleManager.onDamageTireRequested += OnTireDamageRequested;
            VehicleManager.onEnterVehicleRequested -= OnEnterVehicleRequested;
            VehicleManager.onEnterVehicleRequested += OnEnterVehicleRequested;

            // Load and restore persistent bots across restarts
            m_PersistentLoaderCoroutine = VortixBotsPlugin.Instance.StartCoroutine(InitializePersistentBotsRoutine());

            Logger.Log($"BotManager initialized with {ConfigManager.Profiles.Count} profiles, {ConfigManager.PatrolPaths.Count} paths, {ConfigManager.SpawnZones.Count} zones, {ConfigManager.PersistentBots.Count} persistent bots.");
        }

        public void Shutdown()
        {
            DamageTool.onPlayerAllowedToDamagePlayer -= OnPlayerAllowedToDamagePlayer;
            DamageTool.damagePlayerRequested -= OnDamagePlayerRequested;
            DamageTool.damageAnimalRequested -= OnDamageAnimalRequested;
            PlayerLife.OnPreDeath -= OnPrePlayerDeath;
            PlayerLife.onPlayerDied -= OnHumanPlayerDied;
            VehicleManager.onDamageVehicleRequested -= OnVehicleDamageRequested;
            VehicleManager.onDamageTireRequested -= OnTireDamageRequested;
            VehicleManager.onEnterVehicleRequested -= OnEnterVehicleRequested;

            var plugin = VortixBotsPlugin.Instance;
            if (plugin != null)
            {
                if (m_KeepaliveCoroutine != null) plugin.StopCoroutine(m_KeepaliveCoroutine);
                if (m_ZoneMonitorCoroutine != null) plugin.StopCoroutine(m_ZoneMonitorCoroutine);
                if (m_PersistentLoaderCoroutine != null) plugin.StopCoroutine(m_PersistentLoaderCoroutine);
                if (m_RoadInitCoroutine != null) plugin.StopCoroutine(m_RoadInitCoroutine);
                plugin.StopAllCoroutines();
            }

            ConfigManager?.FlushPersistentBotsIfDirty(force: true);
            DespawnAllBots();
            TransientVehicles?.DestroyAllActiveOnShutdown(ConfigManager?.Settings?.AutoCleanupBotVehicles ?? true);
            m_ActiveBots.Clear();
            m_AnimalBots.Clear();
            m_ManagedBotIds.Clear();
            m_PendingDismissIds.Clear();
            m_ZoneRespawnQueue.Clear();
            RestoreBaseMaxPlayers();
        }

        public void Reload()
        {
            if (ConfigManager == null) return;

            float prevRoadStep = ConfigManager.Settings?.RoadSampleStepMeters ?? 22f;
            float prevInterSnap = ConfigManager.Settings?.InterRoadSnapMeters ?? 28f;

            ConfigManager.FlushPersistentBotsIfDirty(force: true);
            ConfigManager.Load();

            // Rebind all active bots to newly loaded config objects so paths, profiles, zones, and persistence stay live
            foreach (var bot in m_ActiveBots.Values)
            {
                if (bot == null) continue;
                var newProfile = bot.Profile != null ? GetProfile(bot.Profile.Name) : null;
                var newPath = bot.PatrolPath != null ? GetPatrolPath(bot.PatrolPath.Name) : null;
                var newPersist = bot.PersistentData != null ? FindPersistentBot(bot.PersistentData.Id) : null;
                BotSpawnZone newZone = null;
                if (bot.SpawnZone != null && !string.IsNullOrEmpty(bot.SpawnZone.Name))
                {
                    var zones = ConfigManager.SpawnZones;
                    for (int i = 0; i < zones.Count; i++)
                    {
                        if (zones[i] != null && string.Equals(zones[i].Name, bot.SpawnZone.Name, StringComparison.OrdinalIgnoreCase))
                        {
                            newZone = zones[i];
                            break;
                        }
                    }
                }
                bot.RebindConfigReferences(newProfile, newPath, newZone, newPersist);
            }

            m_ZoneRespawnQueue.Clear();

            if (Mathf.Abs(ConfigManager.Settings.RoadSampleStepMeters - prevRoadStep) > 0.1f ||
                Mathf.Abs(ConfigManager.Settings.InterRoadSnapMeters - prevInterSnap) > 0.1f)
            {
                RoadNetwork?.EnsureBuilt(ConfigManager.Settings, forceRescan: true);
            }

            Logger.Log($"Reloaded configs and rebound {m_ActiveBots.Count} active bot(s).");
        }

        public BotProfile GetProfile(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            var profiles = ConfigManager.Profiles;
            for (int i = 0; i < profiles.Count; i++)
            {
                var p = profiles[i];
                if (p != null && string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    return p;
                }
            }
            return null;
        }

        public BotAIController GetActiveBot(ulong steamId)
        {
            return m_ActiveBots.TryGetValue(steamId, out var bot) ? bot : null;
        }

        public bool IsBot(ulong steamId) => steamId != 0UL && (m_ActiveBots.ContainsKey(steamId) || m_ManagedBotIds.Contains(steamId) || m_PendingDismissIds.Contains(steamId));

        public bool IsBotPlayer(Player player)
        {
            if (player == null || player.channel == null || player.channel.owner == null || player.channel.owner.playerID is null)
            {
                return false;
            }
            return IsBot(player.channel.owner.playerID.steamID.m_SteamID);
        }

        public static bool IsPositionInSafezone(Vector3 point)
        {
            if (!SafezoneManager.checkPointValid(point)) return true;
            var volMgr = VolumeManager<SafezoneVolume, SafezoneVolumeManager>.Get();
            return volMgr != null && volMgr.IsPositionInsideAnyVolume(point);
        }

        public bool TryGetBot(Player player, out BotAIController bot)
        {
            bot = null;
            if (player == null || player.channel == null || player.channel.owner == null || player.channel.owner.playerID is null)
            {
                return false;
            }
            ulong steamId = player.channel.owner.playerID.steamID.m_SteamID;
            return steamId != 0UL && m_ActiveBots.TryGetValue(steamId, out bot) && bot != null;
        }

        public bool TryGetBot(Animal animal, out BotAIController bot)
        {
            bot = null;
            return animal != null && m_AnimalBots.TryGetValue(animal, out bot) && bot != null;
        }

        public void RegisterTransientVehicle(InteractableVehicle vehicle, string tag)
        {
            if (vehicle == null) return;
            if (vehicle.usesFuel && vehicle.fuel < 500) vehicle.askFillFuel(1000);
            if (vehicle.batteryCharge < 5000) vehicle.tellBatteryCharge(10000);
            TransientVehicles?.Register(vehicle, tag);
        }

        public void CleanupTransientVehicleIfUnoccupied(InteractableVehicle vehicle)
        {
            if (vehicle == null || !(ConfigManager?.Settings?.AutoCleanupBotVehicles ?? true)) return;
            if (TransientVehicles == null || !TransientVehicles.IsActiveTransient(vehicle.instanceID)) return;

            if (vehicle.passengers != null)
            {
                for (int i = 0; i < vehicle.passengers.Length; i++)
                {
                    if (vehicle.passengers[i]?.player != null)
                    {
                        return;
                    }
                }
            }

            TransientVehicles.Unregister(vehicle.instanceID);
            try
            {
                VehicleManager.askVehicleDestroy(vehicle);
            }
            catch
            {
            }
        }

        private int CountZoneBots(BotSpawnZone zone)
        {
            if (zone == null) return 0;
            int count = 0;
            foreach (var b in m_ActiveBots.Values)
            {
                if (b != null && b.SpawnZone != null && string.Equals(b.SpawnZone.Name, zone.Name, StringComparison.OrdinalIgnoreCase))
                {
                    count++;
                }
            }
            return count;
        }

        public PatrolPath GetPatrolPath(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            var paths = ConfigManager.PatrolPaths;
            for (int i = 0; i < paths.Count; i++)
            {
                var p = paths[i];
                if (p != null && string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    return p;
                }
            }
            return null;
        }

        public void RegisterPatrolPath(PatrolPath path)
        {
            if (path == null || string.IsNullOrEmpty(path.Name)) return;

            var existing = GetPatrolPath(path.Name);
            if (existing != null)
            {
                ConfigManager.PatrolPaths.Remove(existing);
            }

            ConfigManager.PatrolPaths.Add(path);
            ConfigManager.SavePatrolPaths();
        }

        public void RegisterSpawnZone(BotSpawnZone zone)
        {
            if (zone == null || string.IsNullOrEmpty(zone.Name)) return;

            var zones = ConfigManager.SpawnZones;
            for (int i = zones.Count - 1; i >= 0; i--)
            {
                var z = zones[i];
                if (z != null && string.Equals(z.Name, zone.Name, StringComparison.OrdinalIgnoreCase))
                {
                    zones.RemoveAt(i);
                }
            }

            zones.Add(zone);
            ConfigManager.SaveSpawnZones();
        }

        public BotMission GetMission(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            var missions = ConfigManager.Missions;
            for (int i = 0; i < missions.Count; i++)
            {
                var m = missions[i];
                if (m != null && string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    return m;
                }
            }
            return null;
        }

        public void RegisterMission(BotMission mission)
        {
            if (mission == null || string.IsNullOrEmpty(mission.Name)) return;

            var existing = GetMission(mission.Name);
            if (existing != null)
            {
                ConfigManager.Missions.Remove(existing);
            }

            ConfigManager.Missions.Add(mission);
            ConfigManager.SaveMissions();
        }

        public void ExecuteSquadDismount(InteractableVehicle vehicle, bool dismountDriver = false, string passengerPathName = null)
        {
            if (vehicle == null || vehicle.passengers == null) return;

            var passengerPath = !string.IsNullOrEmpty(passengerPathName) ? GetPatrolPath(passengerPathName) : null;

            for (byte i = 0; i < vehicle.passengers.Length; i++)
            {
                if (i == 0 && !dismountDriver) continue;

                var p = vehicle.passengers[i];
                if (p?.player?.player != null && TryGetBot(p.player.player, out var bot))
                {
                    bot.BailFromVehicle();
                    if (passengerPath != null)
                    {
                        bot.SetPatrolPath(passengerPath);
                    }
                }
            }
        }

        public BotAIController SpawnBot(string profileName, Vector3 position, BotType? overrideType = null, string patrolPathName = null, BotSpawnZone zone = null, bool makePersistent = false, bool? oneLife = null, float? customRespawnSeconds = null, ushort vehicleId = 0, SquadRoleDefinition roleDef = null, SquadRole role = SquadRole.None, BotEntityType? overrideEntityType = null, ushort overrideAnimalId = 0)
        {
            var profile = GetProfile(profileName) ?? new BotProfile { Name = profileName };
            var botType = overrideType ?? profile.DefaultType;
            ushort effectiveVehicleId = vehicleId > 0 ? vehicleId : profile.VehicleId;
            BotEntityType effectiveEntityType = effectiveVehicleId > 0
                ? BotEntityType.Player
                : (overrideEntityType ?? profile.EntityType ?? (ConfigManager?.Settings?.DefaultEntityType ?? BotEntityType.Player));
            ushort effectiveAnimalId = effectiveEntityType == BotEntityType.Animal
                ? (overrideAnimalId > 0 ? overrideAnimalId : (profile.AnimalId > 0 ? profile.AnimalId : (ConfigManager?.Settings?.DefaultAnimalId ?? 3)))
                : (ushort)0;

            PersistentBotData persistentData = null;
            if (makePersistent && zone == null)
            {
                bool isOneLife = oneLife ?? (profile.OneLife || ConfigManager.Settings.DefaultBotsOneLife);
                float respawnSeconds = customRespawnSeconds ?? (profile.RespawnIntervalSeconds > 0 ? profile.RespawnIntervalSeconds : ConfigManager.Settings.DefaultBotRespawnSeconds);
                persistentData = new PersistentBotData(profile.Name, botType, new SerializableVector3(position), patrolPathName, respawnSeconds, isOneLife, effectiveVehicleId, effectiveEntityType, effectiveAnimalId);
                ConfigManager.PersistentBots.Add(persistentData);
                ConfigManager.SavePersistentBots();
            }

            return SpawnBotInternal(profile, botType, position, patrolPathName, zone, persistentData, effectiveVehicleId, roleDef, role, effectiveEntityType, effectiveAnimalId);
        }

        public List<BotAIController> SpawnFireTeam(string profileName, Vector3 leaderPosition, SquadFormation formation = SquadFormation.Wedge, string patrolPathName = null, BotType? overrideType = null, bool makePersistent = false, float spacing = 3.5f)
        {
            var fireteam = new List<BotAIController>(5);
            var profile = GetProfile(profileName) ?? new BotProfile { Name = profileName };

            // 1. Spawn Squad Leader (Slot 0)
            var leaderRoleDef = profile.GetSquadRoleForSlot(0);
            var leader = SpawnBot(profileName, leaderPosition, overrideType, patrolPathName, null, makePersistent, null, null, 0, leaderRoleDef, SquadRole.Leader);
            if (leader == null) return fireteam;

            leader.Formation = formation;
            leader.FormationSpacing = spacing;
            fireteam.Add(leader);

            // 2. Spawn 4 Squad Members with specialized roles (Rifleman, Support, Marksman, Medic)
            SquadRole[] defaultRoles = new SquadRole[] { SquadRole.Rifleman, SquadRole.Support, SquadRole.Marksman, SquadRole.Medic };

            for (int i = 0; i < 4; i++)
            {
                int slotIndex = i + 1;
                var roleDef = profile.GetSquadRoleForSlot(slotIndex);
                var assignedRole = defaultRoles[i];

                Vector3 memberSpawnPos = leader.GetSquadMemberFormationPosition(i);
                var member = SpawnBot(profileName, memberSpawnPos, overrideType, null, null, makePersistent, null, null, 0, roleDef, assignedRole);
                if (member != null)
                {
                    leader.AddSquadMember(member);
                    fireteam.Add(member);
                }
            }

            Logger.Log($"Spawned 5-bot Fire Team '{profileName}' in {formation} formation with specialized roles (Leader, Rifleman, Support, Marksman, Medic).");
            return fireteam;
        }

        public bool SetBotRespawnTimer(string persistentId, float seconds)
        {
            var botData = FindPersistentBot(persistentId);
            if (botData == null) return false;

            botData.RespawnIntervalSeconds = Mathf.Max(1f, seconds);
            ConfigManager.SavePersistentBots();
            return true;
        }

        private PersistentBotData FindPersistentBot(string persistentId)
        {
            if (string.IsNullOrEmpty(persistentId)) return null;
            var bots = ConfigManager.PersistentBots;
            for (int i = 0; i < bots.Count; i++)
            {
                var b = bots[i];
                if (b != null && string.Equals(b.Id, persistentId, StringComparison.OrdinalIgnoreCase))
                {
                    return b;
                }
            }
            return null;
        }

        private BotAIController SpawnBotInternal(BotProfile profile, BotType botType, Vector3 position, string patrolPathName, BotSpawnZone zone, PersistentBotData persistentData, ushort vehicleId = 0, SquadRoleDefinition roleDef = null, SquadRole role = SquadRole.None, BotEntityType? entityTypeOverride = null, ushort animalIdOverride = 0)
        {
            var path = !string.IsNullOrEmpty(patrolPathName) ? GetPatrolPath(patrolPathName) : null;
            var steamId = GetNextAvailableSteamId();
            var effectiveRole = role != SquadRole.None ? role : (roleDef != null ? roleDef.Role : SquadRole.None);
            var roleTag = effectiveRole != SquadRole.None ? $"_{effectiveRole}" : "";
            var botName = $"{profile.Name}{roleTag}_{steamId.m_SteamID % 1000}";

            ushort requestedVid = vehicleId > 0 ? vehicleId : (persistentData != null && persistentData.VehicleId > 0 ? persistentData.VehicleId : profile.VehicleId);
            BotEntityType effectiveEntityType = requestedVid > 0
                ? BotEntityType.Player
                : (entityTypeOverride ?? profile.EntityType ?? (ConfigManager?.Settings?.DefaultEntityType ?? BotEntityType.Player));

            if (effectiveEntityType == BotEntityType.Animal)
            {
                ushort effectiveAnimalId = animalIdOverride > 0
                    ? animalIdOverride
                    : (profile.AnimalId > 0 ? profile.AnimalId : (ConfigManager?.Settings?.DefaultAnimalId ?? 3));

                Animal animal = BotAnimalEngine.SpawnOrReuseManagedAnimal(effectiveAnimalId, position, 0f);
                if (animal != null)
                {
                    BotAIController animalAi = animal.GetComponent<BotAIController>();
                    if (animalAi != null)
                    {
                        UnityEngine.Object.Destroy(animalAi);
                    }
                    animalAi = animal.gameObject.AddComponent<BotAIController>();
                    animalAi.InitializeAnimal(steamId.m_SteamID, botName, profile, botType, zone, path, persistentData, roleDef, effectiveRole);

                    if (persistentData != null)
                    {
                        persistentData.EntityType = BotEntityType.Animal;
                        persistentData.AnimalId = effectiveAnimalId;
                        persistentData.RuntimeSteamId = steamId.m_SteamID;
                        persistentData.IsAlive = true;
                        persistentData.DeathTimeUtc = null;
                        ConfigManager.MarkPersistentBotsDirty();
                    }

                    m_ActiveBots[steamId.m_SteamID] = animalAi;
                    m_AnimalBots[animal] = animalAi;
                    if (BotLogger.ShouldLog)
                    {
                        BotLogger.LogSpawn(botName, steamId.m_SteamID, profile.Name, $"{effectiveRole} [Animal:{effectiveAnimalId}]", animal.transform.position);
                    }
                    Logger.Log($"Spawned animal bot '{botName}' (AnimalId: {effectiveAnimalId}) [{botType}] at {animal.transform.position} (Persistent: {persistentData != null}).");
                    return animalAi;
                }

                Logger.LogWarning($"AnimalId {effectiveAnimalId} could not be resolved for '{botName}'; falling back to Player bot.");
            }

            var playerId = new SteamPlayerID(
                steamId,
                0,
                botName,
                botName,
                botName,
                CSteamID.Nil,
                GenerateFakeHwid()
            );

            var transport = new BotTransportConnection((int)(steamId.m_SteamID % 100000));

            // 1. Dynamic Appearance
            byte face = (byte)UnityEngine.Random.Range(0, Customization.FACES_FREE + Customization.FACES_PRO);
            byte hair = (byte)UnityEngine.Random.Range(0, Customization.HAIRS_FREE + Customization.HAIRS_PRO);
            byte beard = (byte)UnityEngine.Random.Range(0, Customization.BEARDS_FREE + Customization.BEARDS_PRO);

            Color skin = Customization.SKINS != null && Customization.SKINS.Length > 0
                ? Customization.SKINS[UnityEngine.Random.Range(0, Customization.SKINS.Length)]
                : Color.white;

            Color hairColor = Customization.COLORS != null && Customization.COLORS.Length > 0
                ? Customization.COLORS[UnityEngine.Random.Range(0, Customization.COLORS.Length)]
                : Color.black;

            bool isLeftHanded = UnityEngine.Random.value < 0.12f;

            // 2. Dynamic Clothing Pool (Uses role-specific pool if defined)
            var pool = roleDef?.ClothingPool ?? profile.ClothingPool ?? new BotClothingPool();
            ushort hatId = pool.PickRandom(pool.Hats);
            ushort shirtId = pool.PickRandom(pool.Shirts);
            ushort pantsId = pool.PickRandom(pool.Pants);
            ushort vestId = pool.PickRandom(pool.Vests);
            ushort backpackId = pool.PickRandom(pool.Backpacks);
            ushort maskId = pool.PickRandom(pool.Masks);
            ushort glassesId = pool.PickRandom(pool.Glasses);

            var pending = new SteamPending(
                transport,
                playerId,
                true,
                face,
                hair,
                beard,
                skin,
                hairColor,
                hairColor,
                hairColor,
                isLeftHanded,
                0,
                0,
                0,
                0,
                0,
                0,
                0,
                new ulong[0],
                EPlayerSkillset.NONE,
                "english",
                CSteamID.Nil,
                EClientPlatform.Windows
            );

            pending.shirtItem = 0;
            pending.pantsItem = 0;
            pending.hatItem = 0;
            pending.backpackItem = 0;
            pending.vestItem = 0;
            pending.maskItem = 0;
            pending.glassesItem = 0;
            pending.skinItems = new int[0];
            pending.skinTags = new string[0];
            pending.skinDynamicProps = new string[0];

            bool autoExpandMaxPlayers = ConfigManager?.Settings?.AutoExpandMaxPlayersForBots ?? true;
            if (autoExpandMaxPlayers)
            {
                EnsureMaxPlayersHeadroom();
            }

            m_ManagedBotIds.Add(steamId.m_SteamID);
            BotLifecycleCoordinator.RegisterBotSteamId(steamId.m_SteamID);
            Provider.pending.Add(pending);

            bool suppressJoin = ConfigManager?.Settings?.SuppressBotJoinMessages ?? true;
            bool prevLogJoinLeave = CommandWindow.shouldLogJoinLeave;
            Provider.ServerConnected savedConnected = null;
            if (suppressJoin)
            {
                CommandWindow.shouldLogJoinLeave = false;
                savedConnected = Provider.onServerConnected;
                Provider.onServerConnected = null;
                BotHarmonyPatches.BeginLogSuppress();
            }
            try
            {
                Provider.accept(pending);
            }
            catch (Exception ex)
            {
                Provider.pending.Remove(pending);
                Logger.LogException(ex, $"Exception accepting bot {botName}");
            }
            finally
            {
                if (suppressJoin)
                {
                    BotHarmonyPatches.EndLogSuppress();
                    Provider.onServerConnected = savedConnected;
                    CommandWindow.shouldLogJoinLeave = prevLogJoinLeave;
                }
            }

            SteamPlayer steamPlayer = null;
            for (int i = 0; i < Provider.clients.Count; i++)
            {
                var c = Provider.clients[i];
                if (c != null && !(c.playerID is null) && c.playerID.steamID == steamId)
                {
                    steamPlayer = c;
                    break;
                }
            }

            if (steamPlayer == null || steamPlayer.player == null)
            {
                m_ManagedBotIds.Remove(steamId.m_SteamID);
                BotLifecycleCoordinator.UnregisterBotSteamId(steamId.m_SteamID);
                UpdateMaxPlayersCapacity();
                Logger.LogError($"Failed to spawn bot {botName} (ID: {steamId.m_SteamID}).");
                return null;
            }

            steamPlayer.isAdmin = false;

            var player = steamPlayer.player;
            BotEquipmentHelper.ApplyClothingLoadout(player, hatId, shirtId, pantsId, vestId, backpackId, maskId, glassesId);
            player.teleportToLocationUnsafe(position, 0f);

            // Role-specific weapon selection or fallback to profile
            var selectedWeapon = (roleDef != null && roleDef.Weapons != null && roleDef.Weapons.Count > 0)
                ? roleDef.PickRandomWeapon()
                : profile.PickRandomWeapon();

            var ai = player.gameObject.AddComponent<BotAIController>();
            ai.Initialize(profile, botType, selectedWeapon, zone, path, persistentData, roleDef, effectiveRole);

            // Vehicle Spawning & Mounting
            ushort vid = vehicleId > 0 ? vehicleId : (persistentData != null && persistentData.VehicleId > 0 ? persistentData.VehicleId : profile.VehicleId);
            if (vid > 0)
            {
                var vehicle = VehicleManager.spawnVehicleV2(vid, position + Vector3.up * 0.8f, Quaternion.identity);
                if (vehicle != null)
                {
                    float groundOffset = ReflectionHelper.ComputeChassisGroundOffset(vehicle);
                    Vector3 vehPos = position;
                    vehPos.y = RoadNetworkService.SampleRoadGroundY(position, position.y + 8f, 36f, vehicle.transform) + groundOffset;
                    ReflectionHelper.SyncServerVehicleTransformAndState(vehicle, vehPos, Quaternion.identity);
                    RegisterTransientVehicle(vehicle, $"Bot:{botName}");
                    ai.SpawnedVehicle = vehicle;
                    ai.ChassisGroundOffset = groundOffset;
                    BotEquipmentHelper.TrySafeBoardVehicle(player, vehicle);
                }
            }

            if (persistentData != null)
            {
                persistentData.RuntimeSteamId = steamId.m_SteamID;
                persistentData.IsAlive = true;
                persistentData.DeathTimeUtc = null;
                ConfigManager.MarkPersistentBotsDirty();
            }

            m_ActiveBots[steamId.m_SteamID] = ai;
            if (BotLogger.ShouldLog)
            {
                BotLogger.LogSpawn(botName, steamId.m_SteamID, profile.Name, effectiveRole.ToString(), position);
            }
            Logger.Log($"Spawned bot '{botName}' [{botType}] at {position} (Persistent: {persistentData != null}, Vehicle: {vid}).");

            return ai;
        }

        public bool MountBotInVehicle(ulong steamId, InteractableVehicle vehicle)
        {
            if (vehicle == null) return false;
            if (m_ActiveBots.TryGetValue(steamId, out var bot) && bot.Player != null)
            {
                return BotEquipmentHelper.TrySafeBoardVehicle(bot.Player, vehicle);
            }
            return false;
        }

        public bool DismountBot(ulong steamId)
        {
            if (m_ActiveBots.TryGetValue(steamId, out var bot) && bot.Player != null)
            {
                bot.BailFromVehicle();
                return true;
            }
            return false;
        }

        public bool DespawnBot(ulong steamId)
        {
            CSteamID cSteamId = new CSteamID(steamId);
            if (m_ActiveBots.TryGetValue(steamId, out var bot))
            {
                m_ActiveBots.Remove(steamId);
                var trackedVehicle = bot.SpawnedVehicle;

                if (BotLogger.ShouldLog)
                {
                    var botName = !string.IsNullOrEmpty(bot.DisplayName) ? bot.DisplayName : (bot.Player != null ? bot.Player.channel.owner.playerID.characterName : $"Bot_{steamId}");
                    BotLogger.LogDespawn(botName, steamId, "Manual / Command Despawn");
                }

                // If persistent, remove permanently from JSON storage on explicit despawn
                if (bot.PersistentData != null)
                {
                    ConfigManager.PersistentBots.Remove(bot.PersistentData);
                    ConfigManager.SavePersistentBots();
                }

                if (bot.IsAnimalBot)
                {
                    if (bot.Animal != null)
                    {
                        m_AnimalBots.Remove(bot.Animal);
                        BotAnimalEngine.ReleaseManagedAnimal(bot.Animal, killIfAlive: true, Vector3.zero);
                    }
                    return true;
                }

                if (bot.Player != null)
                {
                    bot.BailFromVehicle();
                    DismissBotSilentCore(cSteamId);
                }
                m_ManagedBotIds.Remove(steamId);
                BotLifecycleCoordinator.UnregisterBotSteamId(steamId);
                m_PendingDismissIds.Remove(steamId);
                UpdateMaxPlayersCapacity();
                CleanupTransientVehicleIfUnoccupied(trackedVehicle);
                return true;
            }

            if (PlayerTool.getSteamPlayer(cSteamId) != null)
            {
                DismissBotSilentCore(cSteamId);
                m_ManagedBotIds.Remove(steamId);
                BotLifecycleCoordinator.UnregisterBotSteamId(steamId);
                m_PendingDismissIds.Remove(steamId);
                UpdateMaxPlayersCapacity();
                return true;
            }

            m_ManagedBotIds.Remove(steamId);
            BotLifecycleCoordinator.UnregisterBotSteamId(steamId);
            m_PendingDismissIds.Remove(steamId);
            return false;
        }

        public bool DespawnPersistentBot(string persistentId)
        {
            var botData = FindPersistentBot(persistentId);
            if (botData == null) return false;

            if (botData.RuntimeSteamId != 0)
            {
                DespawnBot(botData.RuntimeSteamId);
            }
            else
            {
                ConfigManager.PersistentBots.Remove(botData);
                ConfigManager.SavePersistentBots();
            }

            return true;
        }

        public void DespawnAllBots()
        {
            var botIds = new List<ulong>(m_ActiveBots.Keys);
            for (int i = 0; i < botIds.Count; i++)
            {
                ulong id = botIds[i];
                if (m_ActiveBots.TryGetValue(id, out var bot))
                {
                    if (bot.IsAnimalBot && bot.Animal != null)
                    {
                        m_AnimalBots.Remove(bot.Animal);
                        BotAnimalEngine.ReleaseManagedAnimal(bot.Animal, killIfAlive: true, Vector3.zero);
                    }
                    else if (bot.Player != null)
                    {
                        bot.BailFromVehicle();
                        DismissBotSilentCore(new CSteamID(id));
                    }
                }
                m_ManagedBotIds.Remove(id);
                BotLifecycleCoordinator.UnregisterBotSteamId(id);
                m_PendingDismissIds.Remove(id);
            }
            foreach (ulong mid in new List<ulong>(m_ManagedBotIds))
            {
                DismissBotSilentCore(new CSteamID(mid));
                m_ManagedBotIds.Remove(mid);
                BotLifecycleCoordinator.UnregisterBotSteamId(mid);
            }
            foreach (ulong pid in new List<ulong>(m_PendingDismissIds))
            {
                DismissBotSilentCore(new CSteamID(pid));
                m_PendingDismissIds.Remove(pid);
                BotLifecycleCoordinator.UnregisterBotSteamId(pid);
            }
            m_ActiveBots.Clear();
            m_ZoneRespawnQueue.Clear();
            UpdateMaxPlayersCapacity();
            TransientVehicles?.ClearActiveRuntimeVehicles(ConfigManager?.Settings?.AutoCleanupBotVehicles ?? true);
        }

        public int FreezeAllBots(bool freeze)
        {
            int count = 0;
            foreach (var bot in m_ActiveBots.Values)
            {
                if (bot != null)
                {
                    bot.IsFrozen = freeze;
                    count++;
                }
            }
            return count;
        }

        public int HealAllBots(byte amount = 100)
        {
            int count = 0;
            foreach (var bot in m_ActiveBots.Values)
            {
                if (bot != null && bot.Player != null && !bot.Player.life.isDead)
                {
                    bot.HealBot(amount);
                    count++;
                }
            }
            return count;
        }

        private void OnPlayerAllowedToDamagePlayer(Player instigator, Player victim, ref bool isAllowed)
        {
            if (instigator == null || victim == null) return;

            bool instIsBot = TryGetBot(instigator, out var attackerBot);
            bool vicIsBot = TryGetBot(victim, out var victimBot);

            if (!instIsBot && !vicIsBot) return;

            if (instIsBot && vicIsBot && victimBot.IsAlliedWith(attackerBot))
            {
                isAllowed = false;
                return;
            }

            var settings = ConfigManager?.Settings;
            bool respectSafezones = settings?.RespectSafezones ?? true;
            bool allowPvE = settings?.AllowBotCombatInPvE ?? true;

            if (respectSafezones &&
                ((victim.movement != null && victim.movement.isSafe) ||
                 (instigator.movement != null && instigator.movement.isSafe)))
            {
                isAllowed = false;
                return;
            }

            if (vicIsBot && (victimBot.Type == BotType.Dummy || allowPvE))
            {
                isAllowed = true;
                return;
            }

            if (instIsBot && attackerBot.Type != BotType.Passive && allowPvE)
            {
                isAllowed = true;
            }
        }

        private void OnDamagePlayerRequested(ref DamagePlayerParameters parameters, ref bool shouldAllow)
        {
            if (parameters.player == null) return;

            bool vicIsBot = TryGetBot(parameters.player, out var victimBot);
            Player instigator = parameters.killer != CSteamID.Nil ? PlayerTool.getPlayer(parameters.killer) : null;
            if (instigator == parameters.player)
            {
                instigator = null;
            }

            BotAIController attackerBot = null;
            bool instIsBot = instigator != null && TryGetBot(instigator, out attackerBot);
            if (!vicIsBot && !instIsBot)
            {
                return;
            }

            var settings = ConfigManager?.Settings;
            bool respectSafezones = settings?.RespectSafezones ?? true;
            bool allowPvE = settings?.AllowBotCombatInPvE ?? true;

            if (instIsBot && vicIsBot && victimBot.IsAlliedWith(attackerBot))
            {
                shouldAllow = false;
                return;
            }

            if (respectSafezones &&
                ((parameters.player.movement != null && parameters.player.movement.isSafe) ||
                 (instigator != null && instigator.movement != null && instigator.movement.isSafe)))
            {
                if (instIsBot || vicIsBot)
                {
                    shouldAllow = false;
                    return;
                }
            }

            if (!shouldAllow)
            {
                if (!Provider.isPvP && allowPvE && instigator != null &&
                    (!respectSafezones || ((parameters.player.movement == null || !parameters.player.movement.isSafe) && (instigator.movement == null || !instigator.movement.isSafe))) &&
                    (!instIsBot || attackerBot.Type != BotType.Passive))
                {
                    shouldAllow = true;
                }
                else
                {
                    return;
                }
            }

            if (vicIsBot)
            {
                if (victimBot.Type == BotType.Dummy)
                {
                    parameters.trackKill = false;
                    float armor = parameters.respectArmor ? DamageTool.getPlayerArmor(parameters.limb, parameters.player) : 1f;
                    float globalMult = parameters.applyGlobalArmorMultiplier ? Provider.modeConfigData.Players.Armor_Multiplier : 1f;
                    float baseDamage = parameters.damage * parameters.times * armor * globalMult;
                    victimBot.RecordIncomingDamage(instigator, parameters.cause, baseDamage);
                    parameters.respectArmor = false;
                    parameters.applyGlobalArmorMultiplier = false;
                    parameters.bleedingModifier = DamagePlayerParameters.Bleeding.Never;
                    parameters.bonesModifier = DamagePlayerParameters.Bones.None;
                    parameters.damage = 1f;
                    parameters.times = 1f;
                    return;
                }

                float virtualHp = victimBot.VirtualHealth;
                BotVirtualHealth.ApplyScaledVirtualDamage(
                    ref parameters,
                    ref shouldAllow,
                    ref virtualHp,
                    victimBot.EffectiveMaxHealth,
                    out float dealtBaseDamage);
                victimBot.VirtualHealth = virtualHp;
                victimBot.RecordIncomingDamage(instigator, parameters.cause, dealtBaseDamage);
            }
        }

        private void OnDamageAnimalRequested(ref DamageAnimalParameters parameters, ref bool shouldAllow)
        {
            if (parameters.animal == null || !TryGetBot(parameters.animal, out var victimBot))
            {
                return;
            }

            Player attacker = BotAnimalEngine.ResolveDamageInstigatorPlayer(parameters.instigator);
            if (attacker != null && TryGetBot(attacker, out var attackerBot) && victimBot.IsAlliedWith(attackerBot))
            {
                shouldAllow = false;
                return;
            }

            var settings = ConfigManager?.Settings;
            bool respectSafezones = settings?.RespectSafezones ?? true;
            bool allowPvE = settings?.AllowBotCombatInPvE ?? true;

            if (respectSafezones &&
                (IsPositionInSafezone(parameters.animal.transform.position) ||
                 (attacker != null && attacker.movement != null && attacker.movement.isSafe)))
            {
                shouldAllow = false;
                return;
            }

            if (!shouldAllow)
            {
                if (!Provider.isPvP && allowPvE)
                {
                    shouldAllow = true;
                }
                else
                {
                    return;
                }
            }

            if (victimBot.Type == BotType.Dummy)
            {
                float raw = parameters.damage * parameters.times;
                parameters.applyGlobalArmorMultiplier = false;
                parameters.damage = 1f;
                parameters.times = 1f;
                victimBot.OnAnimalDamaged(attacker, EDeathCause.GUN, raw);
                return;
            }

            float virtualHp = victimBot.VirtualHealth;
            BotAnimalEngine.ApplyScaledAnimalDamage(
                ref parameters,
                ref shouldAllow,
                ref virtualHp,
                victimBot.EffectiveMaxHealth,
                out float dealtBaseDamage);
            victimBot.VirtualHealth = virtualHp;

            if (shouldAllow)
            {
                victimBot.OnAnimalDamaged(attacker, EDeathCause.GUN, dealtBaseDamage);
            }
        }

        private void OnPrePlayerDeath(PlayerLife sender)
        {
            if (sender == null || sender.player == null || !TryGetBot(sender.player, out var bot)) return;

            var settings = ConfigManager?.Settings;
            bool canDrop = (settings == null || settings.EnableBotLootDrops) && (bot.Profile != null && bot.Profile.DropLoot);
            bool stripGear = !canDrop || !(settings?.DropEquippedGearOnDeath ?? false);

            if (stripGear)
            {
                BotEquipmentHelper.PrepareCleanDeathCleanup(bot.Player, clearClothing: true);
            }
        }

        public void OnBotDied(BotAIController bot)
        {
            if (bot == null) return;

            var plugin = VortixBotsPlugin.Instance;
            if (bot.IsAnimalBot)
            {
                ulong animalBotId = bot.BotId;
                if (animalBotId != 0UL) m_ActiveBots.Remove(animalBotId);
                if (bot.Animal != null) m_AnimalBots.Remove(bot.Animal);

                if (BotLogger.ShouldLog)
                {
                    BotLogger.LogDespawn(bot.DisplayName ?? $"Animal_{animalBotId}", animalBotId, "Killed in Combat");
                }
            }
            else
            {
                if (bot.Player == null) return;

                var steamId = bot.Player.channel.owner.playerID.steamID.m_SteamID;
                m_ActiveBots.Remove(steamId);
                var trackedVehicle = bot.SpawnedVehicle;

                if (BotLogger.ShouldLog)
                {
                    var botName = bot.Player.channel?.owner?.playerID?.characterName ?? $"Bot_{steamId}";
                    BotLogger.LogDespawn(botName, steamId, "Killed in Combat");
                }

                m_PendingDismissIds.Add(steamId);
                if (plugin != null)
                {
                    plugin.StartCoroutine(DelayedDismissRoutine(bot.Player.channel.owner.playerID.steamID, 4.5f, trackedVehicle));
                }
                else
                {
                    DismissBotSilentCore(bot.Player.channel.owner.playerID.steamID);
                    m_PendingDismissIds.Remove(steamId);
                    m_ManagedBotIds.Remove(steamId);
                    BotLifecycleCoordinator.UnregisterBotSteamId(steamId);
                    UpdateMaxPlayersCapacity();
                    CleanupTransientVehicleIfUnoccupied(trackedVehicle);
                }
            }

            // 1. Zone Respawn cooldown queue (strictly enforces zone.RespawnIntervalSeconds in ZoneMonitorRoutine)
            if (bot.SpawnZone != null && bot.SpawnZone.ZoneType == SpawnZoneType.Spawn && bot.SpawnZone.MaxBots > 0 && !string.IsNullOrEmpty(bot.SpawnZone.Name))
            {
                if (!m_ZoneRespawnQueue.TryGetValue(bot.SpawnZone.Name, out var list))
                {
                    list = new List<float>(4);
                    m_ZoneRespawnQueue[bot.SpawnZone.Name] = list;
                }
                list.Add(Time.time + Mathf.Max(1f, bot.SpawnZone.RespawnIntervalSeconds));
            }

            // 2. Persistent Bot Respawn handling
            if (bot.PersistentData != null)
            {
                if (bot.PersistentData.OneLife)
                {
                    Logger.Log($"Persistent OneLife bot '{bot.PersistentData.ProfileName}' [ID: {bot.PersistentData.Id}] died and has been permanently removed.");
                    ConfigManager.PersistentBots.Remove(bot.PersistentData);
                    ConfigManager.MarkPersistentBotsDirty();
                }
                else
                {
                    bot.PersistentData.IsAlive = false;
                    bot.PersistentData.DeathTimeUtc = DateTime.UtcNow;
                    ConfigManager.MarkPersistentBotsDirty();

                    plugin?.StartCoroutine(RespawnPersistentBotRoutine(bot.PersistentData, bot.PersistentData.RespawnIntervalSeconds));
                }
            }
        }

        private IEnumerator DelayedDismissRoutine(CSteamID steamId, float delaySeconds, InteractableVehicle trackedVehicle)
        {
            yield return new WaitForSeconds(delaySeconds);
            DismissBotSilentCore(steamId);
            m_PendingDismissIds.Remove(steamId.m_SteamID);
            m_ManagedBotIds.Remove(steamId.m_SteamID);
            BotLifecycleCoordinator.UnregisterBotSteamId(steamId.m_SteamID);
            UpdateMaxPlayersCapacity();
            CleanupTransientVehicleIfUnoccupied(trackedVehicle);
        }

        private Vector3 GetZoneSpawnPoint(BotSpawnZone zone)
        {
            Vector3 center = zone.Center != null ? zone.Center.ToVector3() : Vector3.zero;
            bool respectSafezones = ConfigManager?.Settings?.RespectSafezones ?? true;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                var randomOffset = UnityEngine.Random.insideUnitSphere * zone.Radius;
                randomOffset.y = 0f;
                Vector3 cand = center + randomOffset;
                cand.y = RoadNetworkService.SampleRoadGroundY(cand, center.y + 8f, 48f);
                if (!RoadNetworkService.IsPointSubmerged(cand) && (!respectSafezones || !IsPositionInSafezone(cand)))
                {
                    return cand;
                }
            }
            center.y = RoadNetworkService.SampleRoadGroundY(center, center.y + 8f, 48f);
            return center;
        }

        private IEnumerator RespawnPersistentBotRoutine(PersistentBotData botData, float delaySeconds)
        {
            if (botData == null) yield break;
            if (delaySeconds > 0)
            {
                yield return new WaitForSeconds(delaySeconds);
            }

            // Look up by ID so /bot reload does not break in-flight respawns
            var latestData = FindPersistentBot(botData.Id);
            if (latestData == null || latestData.IsAlive) yield break;

            var profile = GetProfile(latestData.ProfileName) ?? new BotProfile { Name = latestData.ProfileName };
            Vector3 spawnPos = latestData.SpawnPosition != null ? latestData.SpawnPosition.ToVector3() : Vector3.zero;
            SpawnBotInternal(profile, latestData.BotType, spawnPos, latestData.PatrolPathName, null, latestData, latestData.VehicleId, null, SquadRole.None, latestData.EntityType, latestData.AnimalId);
        }

        private IEnumerator InitializePersistentBotsRoutine()
        {
            // Wait for map and level to be fully loaded
            while (!Level.isLoaded)
            {
                yield return new WaitForSeconds(1f);
            }

            if (TransientVehicles != null && VortixBotsPlugin.Instance != null)
            {
                yield return VortixBotsPlugin.Instance.StartCoroutine(
                    TransientVehicles.CleanupOrphansOnLoadCoroutine(Level.info?.name ?? string.Empty));
            }

            yield return new WaitForSeconds(2.5f);

            var list = new List<PersistentBotData>(ConfigManager.PersistentBots);
            for (int i = 0; i < list.Count; i++)
            {
                var botData = list[i];
                if (botData == null) continue;
                Vector3 spawnPos = botData.SpawnPosition != null ? botData.SpawnPosition.ToVector3() : Vector3.zero;
                if (botData.IsAlive)
                {
                    // Bot was alive before restart - respawn immediately
                    var profile = GetProfile(botData.ProfileName) ?? new BotProfile { Name = botData.ProfileName };
                    SpawnBotInternal(profile, botData.BotType, spawnPos, botData.PatrolPathName, null, botData, botData.VehicleId, null, SquadRole.None, botData.EntityType, botData.AnimalId);
                }
                else
                {
                    // Bot died before restart - check if respawn timer has elapsed
                    var deathTime = botData.DeathTimeUtc ?? DateTime.UtcNow;
                    var elapsed = (DateTime.UtcNow - deathTime).TotalSeconds;
                    var remaining = botData.RespawnIntervalSeconds - (float)elapsed;

                    if (remaining <= 0f)
                    {
                        var profile = GetProfile(botData.ProfileName) ?? new BotProfile { Name = botData.ProfileName };
                        SpawnBotInternal(profile, botData.BotType, spawnPos, botData.PatrolPathName, null, botData, botData.VehicleId, null, SquadRole.None, botData.EntityType, botData.AnimalId);
                    }
                    else
                    {
                        VortixBotsPlugin.Instance?.StartCoroutine(RespawnPersistentBotRoutine(botData, remaining));
                    }
                }
            }
        }

        private IEnumerator KeepaliveRoutine()
        {
            while (true)
            {
                float interval = Mathf.Clamp(ConfigManager?.Settings?.KeepaliveIntervalSeconds ?? 10f, 2f, 30f);
                yield return new WaitForSeconds(interval);
                RefreshBotKeepalives(Time.realtimeSinceStartup);
            }
        }

        public void RefreshBotKeepalives(float realtimeNow)
        {
            foreach (var bot in m_ActiveBots.Values)
            {
                if (bot != null && bot.Player != null && bot.Player.channel != null && bot.Player.channel.owner != null)
                {
                    BotLifecycleCoordinator.RefreshSingleBotKeepalive(bot.Player.channel.owner);
                }
            }

            if (m_PendingDismissIds.Count > 0)
            {
                foreach (ulong sid in m_PendingDismissIds)
                {
                    SteamPlayer sp = PlayerTool.getSteamPlayer(new CSteamID(sid));
                    if (sp != null)
                    {
                        BotLifecycleCoordinator.RefreshSingleBotKeepalive(sp);
                    }
                }
            }
        }

        private IEnumerator ZoneMonitorRoutine()
        {
            var wait = new WaitForSeconds(5f);
            while (true)
            {
                yield return wait;

                ConfigManager?.FlushPersistentBotsIfDirty(force: false);

                if (ConfigManager?.Settings?.EnableAutomaticZones ?? true)
                {
                    float now = Time.time;
                    var zones = ConfigManager.SpawnZones;
                    for (int zi = 0; zi < zones.Count; zi++)
                    {
                        var zone = zones[zi];
                        if (zone == null || zone.ZoneType != SpawnZoneType.Spawn || zone.MaxBots <= 0) continue;

                        int pendingRespawns = 0;
                        if (!string.IsNullOrEmpty(zone.Name) && m_ZoneRespawnQueue.TryGetValue(zone.Name, out var queue))
                        {
                            for (int qi = queue.Count - 1; qi >= 0; qi--)
                            {
                                if (now >= queue[qi])
                                {
                                    queue.RemoveAt(qi);
                                }
                            }
                            pendingRespawns = queue.Count;
                        }

                        int activeCount = CountZoneBots(zone);
                        while (activeCount + pendingRespawns < zone.MaxBots)
                        {
                            if (SpawnBot(zone.ProfileName, GetZoneSpawnPoint(zone), zone.BotType, zone.PatrolPathName, zone, false) == null)
                            {
                                break;
                            }
                            activeCount++;
                        }
                    }
                }

                CleanupAbandonedTransientVehicles();
            }
        }

        private void OnHumanPlayerDied(PlayerLife sender, EDeathCause cause, ELimb limb, CSteamID instigator)
        {
            if (sender == null || sender.player == null || sender.player.channel == null ||
                sender.player.channel.owner == null || sender.player.channel.owner.playerID is null)
            {
                return;
            }

            ulong victimId = sender.player.channel.owner.playerID.steamID.m_SteamID;
            if (victimId == 0UL || IsBot(victimId)) return;

            foreach (var bot in m_ActiveBots.Values)
            {
                if (bot != null)
                {
                    bot.ClearTargetIfPlayer(victimId);
                }
            }
        }

        private void OnEnterVehicleRequested(Player player, InteractableVehicle vehicle, ref bool shouldAllow)
        {
            if (!shouldAllow || player == null || vehicle == null) return;
            if (!(ConfigManager?.Settings?.ProtectBotVehiclesFromHijack ?? false)) return;
            if (IsBotPlayer(player)) return;

            if (TransientVehicles != null && TransientVehicles.IsActiveTransient(vehicle.instanceID))
            {
                shouldAllow = false;
            }
        }

        private void OnVehicleDamageRequested(CSteamID instigatorSteamID, InteractableVehicle vehicle, ref ushort pendingTotalDamage, ref bool canRepair, ref bool shouldAllow, EDamageOrigin damageOrigin)
        {
            if (shouldAllow && pendingTotalDamage > 0)
            {
                AlertVehicleOccupantBots(vehicle, instigatorSteamID);
            }
        }

        private void OnTireDamageRequested(CSteamID instigatorSteamID, InteractableVehicle vehicle, int tireIndex, ref bool shouldAllow, EDamageOrigin damageOrigin)
        {
            if (shouldAllow)
            {
                AlertVehicleOccupantBots(vehicle, instigatorSteamID);
            }
        }

        private void AlertVehicleOccupantBots(InteractableVehicle vehicle, CSteamID instigatorSteamID)
        {
            if (vehicle == null || vehicle.passengers == null || instigatorSteamID == CSteamID.Nil) return;
            if (IsBot(instigatorSteamID.m_SteamID)) return;

            Player attacker = PlayerTool.getPlayer(instigatorSteamID);
            if (attacker == null || attacker.life == null || attacker.life.isDead) return;

            for (int i = 0; i < vehicle.passengers.Length; i++)
            {
                var p = vehicle.passengers[i];
                if (p?.player?.player != null && TryGetBot(p.player.player, out var bot))
                {
                    bot.OnVehicleAttacked(attacker);
                }
            }
        }

        private void DismissBotSilentCore(CSteamID steamId)
        {
            if (steamId == CSteamID.Nil || PlayerTool.getSteamPlayer(steamId) == null) return;

            bool suppress = ConfigManager?.Settings?.SuppressBotJoinMessages ?? true;
            bool prevLogJoinLeave = CommandWindow.shouldLogJoinLeave;
            if (suppress)
            {
                CommandWindow.shouldLogJoinLeave = false;
            }
            try
            {
                BotLifecycleCoordinator.DismissSilent(
                    steamId,
                    suppress ? (System.Action)BotHarmonyPatches.BeginLogSuppress : null,
                    suppress ? (System.Action)BotHarmonyPatches.EndLogSuppress : null);
            }
            finally
            {
                if (suppress)
                {
                    CommandWindow.shouldLogJoinLeave = prevLogJoinLeave;
                }
            }
        }

        private void EnsureMaxPlayersHeadroom()
        {
            m_SlotHeadroom.EnsureCapturedBase();
            int trackedCount = Math.Max(m_ManagedBotIds.Count, m_ActiveBots.Count);
            m_SlotHeadroom.EnsureHeadroomForSpawn(Math.Max(1, trackedCount + 1));
        }

        private void UpdateMaxPlayersCapacity()
        {
            bool autoExpand = ConfigManager?.Settings?.AutoExpandMaxPlayersForBots ?? true;
            int trackedCount = Math.Max(m_ManagedBotIds.Count, m_ActiveBots.Count);
            m_SlotHeadroom.UpdateCapacity(trackedCount, autoExpand);
        }

        private void RestoreBaseMaxPlayers()
        {
            m_SlotHeadroom.RestoreBase();
        }

        private void CleanupAbandonedTransientVehicles()
        {
            if (TransientVehicles == null || !(ConfigManager?.Settings?.AutoCleanupBotVehicles ?? true)) return;
            var vehicles = VehicleManager.vehicles;
            if (vehicles == null || vehicles.Count == 0) return;

            for (int i = vehicles.Count - 1; i >= 0; i--)
            {
                var veh = vehicles[i];
                if (veh == null || !TransientVehicles.IsActiveTransient(veh.instanceID)) continue;

                bool ownerAlive = false;
                foreach (var bot in m_ActiveBots.Values)
                {
                    if (bot != null && bot.SpawnedVehicle == veh)
                    {
                        ownerAlive = true;
                        break;
                    }
                }

                if (!ownerAlive)
                {
                    CleanupTransientVehicleIfUnoccupied(veh);
                }
            }
        }

        private bool IsSteamIdTaken(ulong id)
        {
            if (m_ActiveBots.ContainsKey(id) || m_ManagedBotIds.Contains(id)) return true;
            return BotLifecycleCoordinator.IsSteamIdInUseGlobal(id);
        }

        private CSteamID GetNextAvailableSteamId()
        {
            while (IsSteamIdTaken(m_BotSteamIdCounter))
            {
                m_BotSteamIdCounter++;
            }

            return new CSteamID(m_BotSteamIdCounter++);
        }

        private static readonly RNGCryptoServiceProvider s_Rng = new RNGCryptoServiceProvider();

        private static byte[] GenerateFakeHwid()
        {
            var bytes = new byte[20];
            lock (s_Rng)
            {
                s_Rng.GetBytes(bytes);
            }
            return bytes;
        }
    }
}
