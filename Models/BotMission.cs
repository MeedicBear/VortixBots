using System;
using System.Collections.Generic;

namespace VortixStudios.VortixBots.Models
{
    public enum MissionStageType
    {
        WalkPath,
        BoardVehicle,
        DrivePath,
        DismountVehicle,
        DismountPassengersOnly,
        WaitAtCheckpoint,
        Despawn
    }

    [Serializable]
    public class MissionStage
    {
        public string Name { get; set; } = "Stage";
        public MissionStageType StageType { get; set; } = MissionStageType.WalkPath;
        public string PathName { get; set; }
        public ushort VehicleId { get; set; }
        public float WaitDurationSeconds { get; set; }
        public float Speed { get; set; }
        public SerializableVector3 TargetLocation { get; set; }

        public MissionStage()
        {
        }

        public MissionStage(string name, MissionStageType type, string pathName = null, ushort vehicleId = 0, float waitSeconds = 0f, float speed = 0f)
        {
            Name = name;
            StageType = type;
            PathName = pathName;
            VehicleId = vehicleId;
            WaitDurationSeconds = waitSeconds;
            Speed = speed;
        }
    }

    [Serializable]
    public class BotMission
    {
        public string Name { get; set; } = "DefaultMission";
        public bool LoopMission { get; set; } = true;
        public List<MissionStage> Stages { get; set; } = new List<MissionStage>();

        public BotMission()
        {
        }

        public BotMission(string name, bool loop = true)
        {
            Name = name;
            LoopMission = loop;
            Stages = new List<MissionStage>();
        }
    }
}
