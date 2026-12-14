using System;
using UnityEngine;

namespace VortixStudios.VortixBots.Models
{
    public enum WaypointActionType
    {
        None,
        Walk,
        EnterVehicle,
        ExitVehicle,
        DismountPassengersOnly,
        Wait,
        SwitchPath,
        SetSpeed
    }

    [Serializable]
    public class PatrolWaypoint
    {
        public float X { get; set; }
        public float Y { get; set; }
        public float Z { get; set; }

        public WaypointActionType Action { get; set; } = WaypointActionType.None;
        public float ActionValue { get; set; } = 0f;
        public string TargetParameter { get; set; }
        public ushort VehicleId { get; set; }

        public PatrolWaypoint()
        {
        }

        public PatrolWaypoint(float x, float y, float z, WaypointActionType action = WaypointActionType.None, float actionValue = 0f, string targetParam = null, ushort vehicleId = 0)
        {
            X = x;
            Y = y;
            Z = z;
            Action = action;
            ActionValue = actionValue;
            TargetParameter = targetParam;
            VehicleId = vehicleId;
        }

        public PatrolWaypoint(Vector3 vec, WaypointActionType action = WaypointActionType.None, float actionValue = 0f, string targetParam = null, ushort vehicleId = 0)
            : this(vec.x, vec.y, vec.z, action, actionValue, targetParam, vehicleId)
        {
        }

        public Vector3 ToVector3()
        {
            return new Vector3(X, Y, Z);
        }
    }
}
