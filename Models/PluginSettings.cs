using System.Collections.Generic;
using Newtonsoft.Json;

namespace VortixStudios.VortixBots.Models
{
    public class PluginSettings
    {
        [JsonProperty(Order = -100)]
        public string _ConfigNote { get; set; } = "VortixBots Global Configuration. Edit settings below, then run '/bot reload' in-game to apply changes without restarting the server.";

        public bool EnableAutomaticZones { get; set; } = true;
        public bool EnableDummyDamageTracker { get; set; } = true;
        public bool EnableProximityCallouts { get; set; } = true;
        public bool EnableDebugLogging { get; set; } = false;
        public bool EnableInGameDebugChat { get; set; } = false;
        public float CalloutDistance { get; set; } = 25f;
        public float NightPerceptionMultiplier { get; set; } = 0.5f;
        public float KeepaliveIntervalSeconds { get; set; } = 10f;
        public ulong BotSteamIdStart { get; set; } = 76561199000000000UL;
        public BotEntityType DefaultEntityType { get; set; } = BotEntityType.Player;
        public ushort DefaultAnimalId { get; set; } = 3;

        // Persistence settings
        public bool DefaultBotsPersistent { get; set; } = true;
        public bool DefaultBotsOneLife { get; set; } = false;
        public float DefaultBotRespawnSeconds { get; set; } = 60f;

        // Loot & Inventory settings
        public bool EnableBotLootDrops { get; set; } = true;
        public bool DropEquippedGearOnDeath { get; set; } = false;

        // Combat, PvE, Vitals & Lifecycle (Convoys+ / Reanimate parity)
        public bool AllowBotCombatInPvE { get; set; } = true;
        public bool RespectSafezones { get; set; } = true;
        public bool MaintainBotVitals { get; set; } = true;
        public bool SuppressBotJoinMessages { get; set; } = true;
        public bool AutoCleanupBotVehicles { get; set; } = true;
        public bool AutoExpandMaxPlayersForBots { get; set; } = true;
        public bool EnablePvEExplosiveDamage { get; set; } = true;
        public float NeutralAggroDurationSeconds { get; set; } = 90f;
        public bool ProtectBotVehiclesFromHijack { get; set; } = false;
        public bool EnableHarmonyIsolation { get; set; } = true;

        // Road Graph Navigation Settings
        public float RoadSampleStepMeters { get; set; } = 22f;
        public float InterRoadSnapMeters { get; set; } = 28f;

        // Global Speed Zone Settings
        public bool EnableGlobalSpeedZone { get; set; } = false;
        public SerializableVector3 GlobalSpeedZoneCenter { get; set; } = new SerializableVector3(0f, 0f, 0f);
        public float GlobalSpeedZoneRadius { get; set; } = 100f;
        public float GlobalSpeedZoneVehicleSpeed { get; set; } = 8.0f;
        public float GlobalSpeedZoneFootSpeed { get; set; } = 3.2f;
        public float GlobalSpeedMultiplier { get; set; } = 1.0f;
    }
}
