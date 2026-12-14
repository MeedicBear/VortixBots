using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using Logger = VortixStudios.VortixBots.Helpers.PluginLogger;
using VortixStudios.VortixBots.Models;

namespace VortixStudios.VortixBots.Services
{
    public class JsonConfigManager
    {
        private readonly string m_Directory;
        private readonly string m_SettingsPath;
        private readonly string m_ProfilesPath;
        private readonly string m_SpawnZonesPath;
        private readonly string m_PatrolPathsPath;
        private readonly string m_PersistentBotsPath;
        private readonly string m_MissionsPath;
        private readonly string m_GuidePath;
        private bool m_PersistentBotsDirty;
        private float m_LastPersistentSaveTime;

        public PluginSettings Settings { get; private set; } = new PluginSettings();
        public List<BotProfile> Profiles { get; private set; } = new List<BotProfile>();
        public List<BotSpawnZone> SpawnZones { get; private set; } = new List<BotSpawnZone>();
        public List<PatrolPath> PatrolPaths { get; private set; } = new List<PatrolPath>();
        public List<PersistentBotData> PersistentBots { get; private set; } = new List<PersistentBotData>();
        public List<BotMission> Missions { get; private set; } = new List<BotMission>();

        public JsonConfigManager(string directory)
        {
            m_Directory = directory;
            m_SettingsPath = Path.Combine(directory, "Settings.json");
            m_ProfilesPath = Path.Combine(directory, "Profiles.json");
            m_SpawnZonesPath = Path.Combine(directory, "SpawnZones.json");
            m_PatrolPathsPath = Path.Combine(directory, "PatrolPaths.json");
            m_PersistentBotsPath = Path.Combine(directory, "PersistentBots.json");
            m_MissionsPath = Path.Combine(directory, "Missions.json");
            m_GuidePath = Path.Combine(directory, "CONFIG_GUIDE.txt");
        }

        public void Load()
        {
            if (!Directory.Exists(m_Directory))
            {
                Directory.CreateDirectory(m_Directory);
            }

            EnsureConfigGuideExists();
            LoadSettings();
            LoadProfiles();
            LoadSpawnZones();
            LoadPatrolPaths();
            LoadPersistentBots();
            LoadMissions();
        }

        private void LoadSettings()
        {
            if (File.Exists(m_SettingsPath))
            {
                try
                {
                    var json = File.ReadAllText(m_SettingsPath);
                    Settings = JsonConvert.DeserializeObject<PluginSettings>(json) ?? new PluginSettings();
                    return;
                }
                catch (Exception ex)
                {
                    Logger.LogException(ex, "Failed to load Settings.json, creating defaults.");
                }
            }

            Settings = new PluginSettings();
            SaveSettings();
        }

        public void SaveSettings()
        {
            var json = JsonConvert.SerializeObject(Settings, Formatting.Indented);
            WriteAllTextAtomic(m_SettingsPath, json);
        }

        private void LoadProfiles()
        {
            if (File.Exists(m_ProfilesPath))
            {
                try
                {
                    var json = File.ReadAllText(m_ProfilesPath);
                    Profiles = JsonConvert.DeserializeObject<List<BotProfile>>(json) ?? new List<BotProfile>();
                    if (Profiles.Count > 0) return;
                }
                catch (Exception ex)
                {
                    Logger.LogException(ex, "Failed to load Profiles.json, creating defaults.");
                }
            }

            Profiles = CreateDefaultProfiles();
            SaveProfiles();
        }

        public void SaveProfiles()
        {
            var json = JsonConvert.SerializeObject(Profiles, Formatting.Indented);
            WriteAllTextAtomic(m_ProfilesPath, json);
        }

        private void LoadSpawnZones()
        {
            if (File.Exists(m_SpawnZonesPath))
            {
                try
                {
                    var json = File.ReadAllText(m_SpawnZonesPath);
                    SpawnZones = JsonConvert.DeserializeObject<List<BotSpawnZone>>(json) ?? new List<BotSpawnZone>();
                    return;
                }
                catch (Exception ex)
                {
                    Logger.LogException(ex, "Failed to load SpawnZones.json.");
                }
            }

            SpawnZones = new List<BotSpawnZone>();
            SaveSpawnZones();
        }

        public void SaveSpawnZones()
        {
            var json = JsonConvert.SerializeObject(SpawnZones, Formatting.Indented);
            WriteAllTextAtomic(m_SpawnZonesPath, json);
        }

        private void LoadPatrolPaths()
        {
            if (File.Exists(m_PatrolPathsPath))
            {
                try
                {
                    var json = File.ReadAllText(m_PatrolPathsPath);
                    PatrolPaths = JsonConvert.DeserializeObject<List<PatrolPath>>(json) ?? new List<PatrolPath>();
                    return;
                }
                catch (Exception ex)
                {
                    Logger.LogException(ex, "Failed to load PatrolPaths.json.");
                }
            }

            PatrolPaths = new List<PatrolPath>();
            SavePatrolPaths();
        }

        public void SavePatrolPaths()
        {
            var json = JsonConvert.SerializeObject(PatrolPaths, Formatting.Indented);
            WriteAllTextAtomic(m_PatrolPathsPath, json);
        }

        private void LoadPersistentBots()
        {
            if (File.Exists(m_PersistentBotsPath))
            {
                try
                {
                    var json = File.ReadAllText(m_PersistentBotsPath);
                    PersistentBots = JsonConvert.DeserializeObject<List<PersistentBotData>>(json) ?? new List<PersistentBotData>();
                    return;
                }
                catch (Exception ex)
                {
                    Logger.LogException(ex, "Failed to load PersistentBots.json.");
                }
            }

            PersistentBots = new List<PersistentBotData>();
            SavePersistentBots();
        }

        public void SavePersistentBots()
        {
            m_PersistentBotsDirty = false;
            m_LastPersistentSaveTime = UnityEngine.Time.realtimeSinceStartup;
            var json = JsonConvert.SerializeObject(PersistentBots, Formatting.Indented);
            WriteAllTextAtomic(m_PersistentBotsPath, json);
        }

        public void MarkPersistentBotsDirty()
        {
            m_PersistentBotsDirty = true;
        }

        public void FlushPersistentBotsIfDirty(bool force = false)
        {
            if (!m_PersistentBotsDirty) return;
            if (!force && UnityEngine.Time.realtimeSinceStartup - m_LastPersistentSaveTime < 5f) return;
            SavePersistentBots();
        }

        private void LoadMissions()
        {
            if (File.Exists(m_MissionsPath))
            {
                try
                {
                    var json = File.ReadAllText(m_MissionsPath);
                    Missions = JsonConvert.DeserializeObject<List<BotMission>>(json) ?? new List<BotMission>();
                    return;
                }
                catch (Exception ex)
                {
                    Logger.LogException(ex, "Failed to load Missions.json.");
                }
            }

            Missions = CreateDefaultMissions();
            SaveMissions();
        }

        public void SaveMissions()
        {
            var json = JsonConvert.SerializeObject(Missions, Formatting.Indented);
            WriteAllTextAtomic(m_MissionsPath, json);
        }

        private static void WriteAllTextAtomic(string path, string content)
        {
            try
            {
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, content);
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
                File.Move(tmp, path);
            }
            catch (Exception ex)
            {
                Logger.LogException(ex, $"Failed atomic write to {path}");
            }
        }

        private List<BotMission> CreateDefaultMissions()
        {
            var list = new List<BotMission>();

            var patrolMission = new BotMission("TownToHighway", true);
            patrolMission.Stages.Add(new MissionStage("WalkOutpost", MissionStageType.WalkPath, "TownPatrol", 0, 0f, 3.8f));
            patrolMission.Stages.Add(new MissionStage("MountConvoy", MissionStageType.BoardVehicle, null, 51, 2f, 0f));
            patrolMission.Stages.Add(new MissionStage("HighwayDrive", MissionStageType.DrivePath, "Highway1", 0, 0f, 15f));
            patrolMission.Stages.Add(new MissionStage("DismountBase", MissionStageType.DismountVehicle, null, 0, 3f, 0f));
            patrolMission.Stages.Add(new MissionStage("GuardBase", MissionStageType.WalkPath, "BasePerimeter", 0, 0f, 3.8f));
            list.Add(patrolMission);

            return list;
        }

        private List<BotProfile> CreateDefaultProfiles()
        {
            var list = new List<BotProfile>();

            // 1. Bandit (Hostile)
            var bandit = new BotProfile
            {
                Name = "Bandit",
                DefaultType = BotType.Hostile,
                MaxHealth = 100f,
                WalkSpeed = 3.8f,
                RunSpeed = 6.2f,
                DetectionRange = 35f,
                AttackRange = 25f,
                AttackDamage = 18f,
                AttackCooldownSeconds = 0.75f,
                AimAccuracyPercent = 75f,
                MissSpreadDegrees = 5.0f,
                LeashDistance = 50f,
                OneLife = false,
                RespawnIntervalSeconds = 45f,
                Faction = "Bandits",
                HostileFactions = new List<string> { "Military", "Police", "Civilians" },
                TargetZombies = true,
                RewardExp = 35,
                RewardReputation = 5,
                KillBroadcast = false,
                KillBroadcastMessage = "<color=#FF4444>[VortixBots]</color> <b><color=#00FF88>{KillerName}</color></b> eliminated <b><color=#FF8800>{BotName}</color></b> ({ProfileName})!",
                CalloutsEnabled = true,
                CalloutSpot = new List<string> { "Enemy spotted!", "Drop your gear!", "Get him!", "Look who stumbled into our turf!" },
                CalloutDamage = new List<string> { "I'm taking fire!", "Cover me!", "Watch the flanks!" },
                CalloutKill = new List<string> { "Target eliminated!", "That's what you get!", "Area clear." },
                CalloutLeash = new List<string> { "You got lucky, runner! Fall back!", "Lost visual, return to post." },
                ClothingPool = new BotClothingPool
                {
                    Hats = new List<ushort> { 12, 13, 114, 0 },
                    Shirts = new List<ushort> { 211, 212, 181, 159 },
                    Pants = new List<ushort> { 213, 214, 160 },
                    Vests = new List<ushort> { 215, 1168, 0 },
                    Backpacks = new List<ushort> { 9, 2004, 0 },
                    Masks = new List<ushort> { 11, 185, 0 },
                    Glasses = new List<ushort> { 0 }
                },
                Weapons = new List<BotWeaponOption>
                {
                    new BotWeaponOption(363, 17, 3, 2.0f),
                    new BotWeaponOption(122, 123, 3, 2.0f),
                    new BotWeaponOption(112, 113, 15, 1.5f),
                    new BotWeaponOption(16, 0, 0, 1.0f)
                },
                Drops = new List<BotItemDrop>
                {
                    new BotItemDrop(363, 1, 1, 25f),
                    new BotItemDrop(17, 1, 2, 70f),
                    new BotItemDrop(15, 1, 2, 60f),
                    new BotItemDrop(81, 1, 1, 80f)
                },
                SquadRoles = new List<SquadRoleDefinition>
                {
                    new SquadRoleDefinition
                    {
                        Role = SquadRole.Leader,
                        RoleName = "Bandit Boss",
                        Weapons = new List<BotWeaponOption> { new BotWeaponOption(122, 123, 4, 1.0f) },
                        ClothingPool = new BotClothingPool { Hats = new List<ushort> { 114 }, Shirts = new List<ushort> { 211 }, Pants = new List<ushort> { 213 }, Vests = new List<ushort> { 215 }, Backpacks = new List<ushort> { 2004 }, Masks = new List<ushort> { 11 }, Glasses = new List<ushort> { 0 } }
                    },
                    new SquadRoleDefinition
                    {
                        Role = SquadRole.Rifleman,
                        RoleName = "Raider",
                        Weapons = new List<BotWeaponOption> { new BotWeaponOption(363, 17, 3, 1.0f) },
                        ClothingPool = new BotClothingPool { Hats = new List<ushort> { 12 }, Shirts = new List<ushort> { 212 }, Pants = new List<ushort> { 214 }, Vests = new List<ushort> { 1168 }, Backpacks = new List<ushort> { 9 }, Masks = new List<ushort> { 185 }, Glasses = new List<ushort> { 0 } }
                    },
                    new SquadRoleDefinition
                    {
                        Role = SquadRole.Support,
                        RoleName = "Enforcer",
                        Weapons = new List<BotWeaponOption> { new BotWeaponOption(132, 133, 2, 1.0f) },
                        HealthMultiplier = 1.25f,
                        ClothingPool = new BotClothingPool { Hats = new List<ushort> { 13 }, Shirts = new List<ushort> { 181 }, Pants = new List<ushort> { 160 }, Vests = new List<ushort> { 1168 }, Backpacks = new List<ushort> { 2004 }, Masks = new List<ushort> { 0 }, Glasses = new List<ushort> { 0 } }
                    },
                    new SquadRoleDefinition
                    {
                        Role = SquadRole.Marksman,
                        RoleName = "Sharpshooter",
                        Weapons = new List<BotWeaponOption> { new BotWeaponOption(300, 301, 4, 1.0f) },
                        AccuracyModifier = 12f,
                        RangeMultiplier = 1.35f,
                        ClothingPool = new BotClothingPool { Hats = new List<ushort> { 12 }, Shirts = new List<ushort> { 159 }, Pants = new List<ushort> { 160 }, Vests = new List<ushort> { 0 }, Backpacks = new List<ushort> { 0 }, Masks = new List<ushort> { 11 }, Glasses = new List<ushort> { 0 } }
                    },
                    new SquadRoleDefinition
                    {
                        Role = SquadRole.Medic,
                        RoleName = "Field Scavenger",
                        Weapons = new List<BotWeaponOption> { new BotWeaponOption(112, 113, 12, 1.0f) },
                        CanHealSquadMembers = true,
                        HealAmount = 25,
                        ClothingPool = new BotClothingPool { Hats = new List<ushort> { 12 }, Shirts = new List<ushort> { 211 }, Pants = new List<ushort> { 213 }, Vests = new List<ushort> { 215 }, Backpacks = new List<ushort> { 9 }, Masks = new List<ushort> { 0 }, Glasses = new List<ushort> { 0 } }
                    }
                }
            };

            // 2. Guard (Neutral / Military)
            var guard = new BotProfile
            {
                Name = "Guard",
                DefaultType = BotType.Neutral,
                MaxHealth = 150f,
                WalkSpeed = 3.5f,
                RunSpeed = 6.5f,
                DetectionRange = 40f,
                AttackRange = 30f,
                AttackDamage = 22f,
                AttackCooldownSeconds = 0.6f,
                AimAccuracyPercent = 85f,
                MissSpreadDegrees = 3.5f,
                LeashDistance = 60f,
                OneLife = false,
                RespawnIntervalSeconds = 90f,
                Faction = "Military",
                HostileFactions = new List<string> { "Bandits" },
                TargetZombies = true,
                CheckReputation = true,
                ReputationThreshold = 0,
                RewardExp = 50,
                RewardReputation = -15,
                KillBroadcast = false,
                CalloutsEnabled = true,
                CalloutSpot = new List<string> { "Halt! Authorized personnel only!", "Criminal detected! Engaging!", "Put your hands up!" },
                CalloutDamage = new List<string> { "Officer under fire!", "Requesting immediate backup!" },
                CalloutKill = new List<string> { "Suspect neutralized.", "Threat eliminated." },
                CalloutLeash = new List<string> { "Lost suspect. Resuming standard patrol.", "Fall back to security perimeter." },
                ClothingPool = new BotClothingPool
                {
                    Hats = new List<ushort> { 309, 433 },
                    Shirts = new List<ushort> { 303, 1156 },
                    Pants = new List<ushort> { 304, 1157 },
                    Vests = new List<ushort> { 310, 1169 },
                    Backpacks = new List<ushort> { 253, 0 },
                    Masks = new List<ushort> { 0 },
                    Glasses = new List<ushort> { 334, 0 }
                },
                Weapons = new List<BotWeaponOption>
                {
                    new BotWeaponOption(1037, 17, 4, 3.0f),
                    new BotWeaponOption(1027, 17, 4, 2.0f),
                    new BotWeaponOption(122, 123, 4, 1.5f)
                },
                Drops = new List<BotItemDrop>
                {
                    new BotItemDrop(1037, 1, 1, 35f),
                    new BotItemDrop(17, 2, 4, 85f),
                    new BotItemDrop(15, 2, 3, 90f)
                },
                SquadRoles = new List<SquadRoleDefinition>
                {
                    new SquadRoleDefinition
                    {
                        Role = SquadRole.Leader,
                        RoleName = "Squad Leader",
                        Weapons = new List<BotWeaponOption> { new BotWeaponOption(363, 17, 4, 1.0f) },
                        ClothingPool = new BotClothingPool { Hats = new List<ushort> { 433 }, Shirts = new List<ushort> { 303 }, Pants = new List<ushort> { 304 }, Vests = new List<ushort> { 310 }, Backpacks = new List<ushort> { 253 }, Masks = new List<ushort> { 0 }, Glasses = new List<ushort> { 334 } }
                    },
                    new SquadRoleDefinition
                    {
                        Role = SquadRole.Rifleman,
                        RoleName = "Point Rifleman",
                        Weapons = new List<BotWeaponOption> { new BotWeaponOption(1037, 17, 4, 1.0f) },
                        ClothingPool = new BotClothingPool { Hats = new List<ushort> { 309 }, Shirts = new List<ushort> { 303 }, Pants = new List<ushort> { 304 }, Vests = new List<ushort> { 310 }, Backpacks = new List<ushort> { 0 }, Masks = new List<ushort> { 0 }, Glasses = new List<ushort> { 0 } }
                    },
                    new SquadRoleDefinition
                    {
                        Role = SquadRole.Support,
                        RoleName = "Heavy Gunner",
                        Weapons = new List<BotWeaponOption> { new BotWeaponOption(126, 127, 3, 1.0f) },
                        HealthMultiplier = 1.3f,
                        AttackCooldownMultiplier = 0.7f,
                        ClothingPool = new BotClothingPool { Hats = new List<ushort> { 309 }, Shirts = new List<ushort> { 1156 }, Pants = new List<ushort> { 1157 }, Vests = new List<ushort> { 1169 }, Backpacks = new List<ushort> { 253 }, Masks = new List<ushort> { 0 }, Glasses = new List<ushort> { 0 } }
                    },
                    new SquadRoleDefinition
                    {
                        Role = SquadRole.Marksman,
                        RoleName = "DMR Sniper",
                        Weapons = new List<BotWeaponOption> { new BotWeaponOption(18, 20, 4, 1.0f) },
                        AccuracyModifier = 15f,
                        RangeMultiplier = 1.45f,
                        AttackDamageMultiplier = 1.6f,
                        ClothingPool = new BotClothingPool { Hats = new List<ushort> { 309 }, Shirts = new List<ushort> { 303 }, Pants = new List<ushort> { 304 }, Vests = new List<ushort> { 310 }, Backpacks = new List<ushort> { 0 }, Masks = new List<ushort> { 0 }, Glasses = new List<ushort> { 334 } }
                    },
                    new SquadRoleDefinition
                    {
                        Role = SquadRole.Medic,
                        RoleName = "Combat Medic",
                        Weapons = new List<BotWeaponOption> { new BotWeaponOption(1024, 1026, 4, 1.0f) },
                        CanHealSquadMembers = true,
                        HealAmount = 35,
                        HealCooldownSeconds = 6.0f,
                        ClothingPool = new BotClothingPool { Hats = new List<ushort> { 309 }, Shirts = new List<ushort> { 311 }, Pants = new List<ushort> { 312 }, Vests = new List<ushort> { 310 }, Backpacks = new List<ushort> { 253 }, Masks = new List<ushort> { 0 }, Glasses = new List<ushort> { 0 } }
                    }
                }
            };

            // 3. Civilian (Passive)
            var civilian = new BotProfile
            {
                Name = "Civilian",
                DefaultType = BotType.Passive,
                MaxHealth = 80f,
                WalkSpeed = 3.0f,
                RunSpeed = 7.0f,
                DetectionRange = 20f,
                AttackRange = 0f,
                AttackDamage = 0f,
                AttackCooldownSeconds = 1f,
                AimAccuracyPercent = 0f,
                LeashDistance = 35f,
                OneLife = false,
                RespawnIntervalSeconds = 120f,
                Faction = "Civilians",
                HostileFactions = new List<string>(),
                TargetZombies = false,
                RewardExp = 0,
                RewardReputation = -25,
                KillBroadcast = false,
                CalloutsEnabled = true,
                CalloutSpot = new List<string> { "Hello there!", "Stay safe out there." },
                CalloutDamage = new List<string> { "Help! I'm being attacked!", "Please don't shoot!", "Run!" },
                CalloutKill = new List<string>(),
                CalloutLeash = new List<string> { "I think I lost them...", "That was close." },
                ClothingPool = new BotClothingPool
                {
                    Hats = new List<ushort> { 425, 426, 0 },
                    Shirts = new List<ushort> { 159, 161, 163 },
                    Pants = new List<ushort> { 160, 162, 164 },
                    Vests = new List<ushort> { 0 },
                    Backpacks = new List<ushort> { 9, 0 },
                    Masks = new List<ushort> { 0 },
                    Glasses = new List<ushort> { 0 }
                },
                Weapons = new List<BotWeaponOption>(),
                Drops = new List<BotItemDrop>
                {
                    new BotItemDrop(81, 1, 2, 90f),
                    new BotItemDrop(14, 1, 3, 85f)
                }
            };

            // 4. Dummy
            var dummy = new BotProfile
            {
                Name = "Dummy",
                DefaultType = BotType.Dummy,
                MaxHealth = 500f,
                WalkSpeed = 0f,
                RunSpeed = 0f,
                DetectionRange = 0f,
                AttackRange = 0f,
                AttackDamage = 0f,
                AttackCooldownSeconds = 0f,
                AimAccuracyPercent = 0f,
                LeashDistance = 0f,
                OneLife = false,
                Faction = "Neutral",
                HostileFactions = new List<string>(),
                TargetZombies = false,
                RewardExp = 0,
                RewardReputation = 0,
                KillBroadcast = false,
                CalloutsEnabled = false,
                ClothingPool = new BotClothingPool
                {
                    Hats = new List<ushort> { 12 },
                    Shirts = new List<ushort> { 211 },
                    Pants = new List<ushort> { 212 },
                    Vests = new List<ushort> { 0 },
                    Backpacks = new List<ushort> { 0 },
                    Masks = new List<ushort> { 0 },
                    Glasses = new List<ushort> { 0 }
                },
                Weapons = new List<BotWeaponOption>(),
                Drops = new List<BotItemDrop>()
            };

            list.Add(bandit);
            list.Add(guard);
            list.Add(civilian);
            list.Add(dummy);

            return list;
        }

        private void EnsureConfigGuideExists()
        {
            if (File.Exists(m_GuidePath)) return;

            try
            {
                var content = @"================================================================================
                    VORTIXBOTS - COMPLETE CONFIGURATION GUIDE
================================================================================

Welcome to VortixBots! All plugin configurations are organized in human-readable
JSON files located directly in this folder. Changes made to any JSON file can be
applied live in-game without restarting the server by running:
  /bot reload

--------------------------------------------------------------------------------
1. FILES OVERVIEW
--------------------------------------------------------------------------------
- Settings.json        : Global server settings, persistence, loot, and speed zones.
- Profiles.json        : Bot archetypes (stats, weapons, clothing, squad roles).
- SpawnZones.json      : Automated respawning areas and vehicle mount/dismount zones.
- PatrolPaths.json     : Plotted patrol routes and road waypoints.
- Missions.json        : Multi-stage scripted missions (walk -> drive -> patrol).
- PersistentBots.json  : Auto-saved state of all active and respawning bots.

--------------------------------------------------------------------------------
2. SETTINGS.JSON EXPLANATION
--------------------------------------------------------------------------------
- EnableAutomaticZones         : Automatically spawns bots in zones from SpawnZones.json.
- EnableBotLootDrops           : When false, clears bot inventories on death so no items drop.
- DefaultBotsPersistent       : When true, bots spawned via /bot spawn survive server restarts.
- DefaultBotsOneLife          : When true, bots are permanently deleted once killed.
- DefaultBotRespawnSeconds    : Default cooldown before a dead bot respawns (default 60s).
- EnableGlobalSpeedZone       : Enables a speed regulation bubble around a world coordinate.
- GlobalSpeedZoneRadius       : Radius of the speed bubble in meters.
- GlobalSpeedZoneVehicleSpeed : Maximum driving speed inside the speed zone.
- GlobalSpeedZoneFootSpeed    : Maximum walking/sprinting speed inside the speed zone.
- GlobalSpeedMultiplier       : Global speed scaling factor applied to all bots.
- NightPerceptionMultiplier   : Perception multiplier during night (0.5 = 50% vision).
- EnableDebugLogging          : Full structured diagnostic logging to server console.
- EnableInGameDebugChat       : Broadcasts live bot debug events into in-game admin chat.

--------------------------------------------------------------------------------
3. PROFILES.JSON & ACCURACY / MISS MECHANICS
--------------------------------------------------------------------------------
Profiles define how bots look, fight, and behave. You can configure:
- AimAccuracyPercent   : Hit chance percentage (0 - 100%). Default: 75% for bandits.
- MissChancePercent    : Convenience inverse of AimAccuracy (100 - Accuracy).
- MissSpreadDegrees    : When a bot misses, its shot angle deviates by this many
                         degrees (default: 5.0 deg), making missed bullets realistically
                         whiz past players and zombies.
- AccuracyModifier     : Per-squad-role aim bonus (e.g. +15% for Marksman).

Available Squad Roles:
- Leader   : Pointman / Officer (Carbine/Rifle + Tactical Vest + Beret/Hat).
- Rifleman : Standard assault infantry (Assault rifle + Helmet + Armor).
- Support  : Heavy Gunner (LMG + Heavy Armor + 30% more HP + fast fire rate).
- Marksman : Sniper / DMR (Precision rifle + 15% better aim + 45% more range).
- Medic    : Combat Medic (SMG/Shotgun + Medic uniform + heals nearby squadmates).
- Breacher : Shotgun / CQB specialist.

--------------------------------------------------------------------------------
4. SQUAD FORMATIONS
--------------------------------------------------------------------------------
When using /bot fireteam or /bot formation, bots assemble into tactical shapes:
- Wedge         : Chevron V-formation with Leader at point (optimal all-around).
- Line          : Broad skirmish line abreast with Leader in center (max firepower).
- Column        : Single-file line behind Leader (ideal for roads and trails).
- Diamond       : 360-degree security perimeter (VIP / convoy escort).
- EchelonLeft   : Diagonal steps stepped to the left.
- EchelonRight  : Diagonal steps stepped to the right.

--------------------------------------------------------------------------------
5. COMMON UNTURNED ITEM IDS (FOR COPY-PASTING)
--------------------------------------------------------------------------------
Firearms:
  363 = Maplestrike      (Ammo: 17)      122 = Zubeknakov     (Ammo: 123)
  1037 = Heartbreaker    (Ammo: 17)      18  = Timberwolf     (Ammo: 20)
  126 = Dragonfang LMG   (Ammo: 127)     132 = Nykorev LMG    (Ammo: 133)
  1024 = Peacemaker SMG  (Ammo: 1026)    112 = Bluntforce     (Ammo: 113)
  300 = Snayperskya DMR  (Ammo: 301)     4   = Eaglefire      (Ammo: 17)

Military Clothing:
  309 = Military Helmet  310 = Military Vest  303 = Military Shirt  304 = Military Pants
  433 = Military Beret   1169 = Heavy Vest   253 = Alicepack       334 = Nightvision
  311 = Medic Top        312 = Medic Pants

Vehicles:
  1   = Black Offroader  51  = Forest Ural    109 = Rainbow Hatchback
  106 = Police Car       107 = Ambulance      57  = Forest APC

--------------------------------------------------------------------------------
6. COMMAND CHEAT SHEET
--------------------------------------------------------------------------------
- /bot spawn <profile> [type] [path] [veh:id] [onelife|respawn] [role:medic|marksman|support]
- /bot fireteam <profile> [formation] [path] [persist|temp] [spacing:meters]
- /bot formation <leaderBotId> <wedge|line|column|diamond|echelonleft|echelonright> [spacing]
- /bot squad <link|disband|status|roles|mount>
- /bot speedzone <status|set <radius> <vehSpeed> [footSpeed]|clear>
- /bot mission <list|start <botId> <missionName>>
- /bot path <name> <add|clear> [enter|exit|dropship|wait:s|switch:path|speed:v]
- /bot zone <add|transition> ...
- /bot kill [botId|name|all] : Despawns targeted bot or bot by ID/name, or all bots.
- /bot tp <botId|name>        : Teleports you directly to a bot.
- /bot bring <botId|name>     : Teleports a bot directly to your position.
- /bot freeze [botId|all]     : Freezes bot AI for testing, screenshots, and hitbox inspection.
- /bot unfreeze [botId|all]   : Resumes bot AI.
- /bot heal [botId|all] [amt] : Restores bot health to full or by specified amount.
- /bot inspect [botId|name]   : Displays live state, health, weapon, ammo, target, and accuracy stats.
- /bot debug [on|off|global|status] : Live in-game debug chat feed or global console logging.
- /bot list [page]            : Paged list of active bots (6 per page) and respawn timers.
- /bot reload
================================================================================
";
                File.WriteAllText(m_GuidePath, content);
            }
            catch (Exception ex)
            {
                Logger.LogException(ex, "Failed to write CONFIG_GUIDE.txt");
            }
        }
    }
}
