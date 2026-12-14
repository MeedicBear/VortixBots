using System;
using System.Collections.Generic;
using System.Xml.Serialization;
using UnityEngine;

namespace VortixStudios.VortixBots.Models
{
    [Serializable]
    public class SerializableVector3
    {
        [XmlAttribute] public float X { get; set; }
        [XmlAttribute] public float Y { get; set; }
        [XmlAttribute] public float Z { get; set; }

        public SerializableVector3()
        {
        }

        public SerializableVector3(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public SerializableVector3(Vector3 vec)
        {
            X = vec.x;
            Y = vec.y;
            Z = vec.z;
        }

        public Vector3 ToVector3()
        {
            return new Vector3(X, Y, Z);
        }
    }

    [Serializable]
    public class PatrolPath
    {
        [XmlAttribute] public string Name { get; set; }
        [XmlAttribute] public bool IsLoop { get; set; }

        [XmlArrayItem("Waypoint")]
        public List<PatrolWaypoint> Waypoints { get; set; }

        public PatrolPath()
        {
            Name = "DefaultPath";
            IsLoop = true;
            Waypoints = new List<PatrolWaypoint>();
        }

        public PatrolPath(string name, bool isLoop = true)
        {
            Name = name;
            IsLoop = isLoop;
            Waypoints = new List<PatrolWaypoint>();
        }
    }

    public enum SpawnZoneType
    {
        Spawn,
        VehicleMount,
        VehicleDismount,
        SpeedZone
    }

    [Serializable]
    public class BotSpawnZone
    {
        [XmlAttribute] public string Name { get; set; }
        [XmlAttribute] public string ProfileName { get; set; }
        [XmlAttribute] public BotType BotType { get; set; }
        [XmlAttribute] public float Radius { get; set; }
        [XmlAttribute] public int MaxBots { get; set; }
        [XmlAttribute] public float RespawnIntervalSeconds { get; set; }
        [XmlAttribute] public string PatrolPathName { get; set; }

        public SpawnZoneType ZoneType { get; set; } = SpawnZoneType.Spawn;
        public string TargetPathName { get; set; }
        public ushort TargetVehicleId { get; set; }
        public float ZoneSpeed { get; set; }

        public SerializableVector3 Center { get; set; }

        public BotSpawnZone()
        {
            Name = "Zone_1";
            ProfileName = "Bandit";
            BotType = BotType.Hostile;
            Radius = 25f;
            MaxBots = 3;
            RespawnIntervalSeconds = 60f;
            PatrolPathName = null;
            ZoneType = SpawnZoneType.Spawn;
            Center = new SerializableVector3(0, 0, 0);
        }
    }
}
