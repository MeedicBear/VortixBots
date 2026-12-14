using System;
using Newtonsoft.Json;

namespace VortixStudios.VortixBots.Models
{
    [Serializable]
    public class PersistentBotData
    {
        public string Id { get; set; }
        public string ProfileName { get; set; }
        public BotType BotType { get; set; }
        public BotEntityType EntityType { get; set; } = BotEntityType.Player;
        public ushort AnimalId { get; set; } = 0;
        public SerializableVector3 SpawnPosition { get; set; }
        public string PatrolPathName { get; set; }
        public ushort VehicleId { get; set; }
        public float RespawnIntervalSeconds { get; set; }
        public bool OneLife { get; set; }
        public bool IsAlive { get; set; }
        public DateTime? DeathTimeUtc { get; set; }

        [JsonIgnore]
        public ulong RuntimeSteamId { get; set; }

        public PersistentBotData()
        {
            Id = Guid.NewGuid().ToString("N").Substring(0, 8);
            ProfileName = "Bandit";
            BotType = BotType.Hostile;
            RespawnIntervalSeconds = 60f;
            OneLife = false;
            IsAlive = true;
            DeathTimeUtc = null;
        }

        public PersistentBotData(string profileName, BotType botType, SerializableVector3 position, string patrolPathName = null, float respawnSeconds = 60f, bool oneLife = false, ushort vehicleId = 0, BotEntityType entityType = BotEntityType.Player, ushort animalId = 0)
        {
            Id = Guid.NewGuid().ToString("N").Substring(0, 8);
            ProfileName = profileName;
            BotType = botType;
            EntityType = entityType;
            AnimalId = animalId;
            SpawnPosition = position;
            PatrolPathName = patrolPathName;
            VehicleId = vehicleId;
            RespawnIntervalSeconds = respawnSeconds;
            OneLife = oneLife;
            IsAlive = true;
            DeathTimeUtc = null;
        }
    }
}
