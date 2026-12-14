using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Reflection;
using SDG.Unturned;
using UnityEngine;

namespace VortixStudios.VortixBots.Helpers
{
    public static class ReflectionHelper
    {
        private static readonly FieldInfo s_ServersidePacketsField =
            typeof(PlayerInput).GetField("serversidePackets", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        private static readonly FieldInfo s_InputFlagsField =
            typeof(PlayerInput).GetField("flags", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        private static readonly FieldInfo s_LookPitchField =
            typeof(PlayerLook).GetField("_pitch", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        private static readonly FieldInfo s_LookYawField =
            typeof(PlayerLook).GetField("_yaw", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        private static readonly MethodInfo s_GunFireMethod =
            typeof(UseableGun).GetMethod("fire", BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly FieldInfo s_GunAmmoField =
            typeof(UseableGun).GetField("ammo", BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly FieldInfo s_HasPendingVehicleChangeField =
            typeof(PlayerMovement).GetField("hasPendingVehicleChange", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        private static readonly FieldInfo s_PendingVehicleField =
            typeof(PlayerMovement).GetField("pendingVehicle", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        private static readonly FieldInfo s_VehRealField =
            typeof(InteractableVehicle).GetField("real", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        private static readonly FieldInfo s_VehLastUpdatedPosField =
            typeof(InteractableVehicle).GetField("lastUpdatedPos", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        private static readonly FieldInfo s_VehInterpPosField =
            typeof(InteractableVehicle).GetField("interpTargetPosition", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        private static readonly FieldInfo s_VehInterpRotField =
            typeof(InteractableVehicle).GetField("interpTargetRotation", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        private static readonly FieldInfo s_VehRecoveringField =
            typeof(InteractableVehicle).GetField("isRecovering", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        private static readonly Func<Wheel, Transform> s_GetWheelColliderTransform;
        private static readonly Func<Wheel, Vector3> s_GetWheelColliderLocalCenter;
        private static readonly Func<Wheel, float> s_GetWheelColliderRadius;
        private static readonly Func<Wheel, float> s_GetWheelSuspensionDist;

        private static readonly Action<PlayerLook, float> s_SetLookPitch;
        private static readonly Action<PlayerLook, float> s_SetLookYaw;
        private static readonly Action<UseableGun, byte> s_SetGunAmmo;
        private static readonly Action<UseableGun> s_FireGun;
        private static readonly Func<InteractableVehicle, Vector3> s_GetVehReal;
        private static readonly Action<InteractableVehicle, Vector3> s_SetVehReal;
        private static readonly Action<InteractableVehicle, Vector3> s_SetVehLastUpdatedPos;
        private static readonly Action<InteractableVehicle, Vector3> s_SetVehInterpPos;
        private static readonly Action<InteractableVehicle, Quaternion> s_SetVehInterpRot;
        private static readonly Action<InteractableVehicle, bool> s_SetVehRecovering;
        private static readonly Func<PlayerMovement, bool> s_GetHasPendingVehicleChange;
        private static readonly Func<PlayerMovement, InteractableVehicle> s_GetPendingVehicle;

        static ReflectionHelper()
        {
            s_SetLookPitch = CompileFieldSetter<PlayerLook, float>(s_LookPitchField);
            s_SetLookYaw = CompileFieldSetter<PlayerLook, float>(s_LookYawField);
            s_SetGunAmmo = CompileFieldSetter<UseableGun, byte>(s_GunAmmoField);

            s_GetWheelColliderTransform = CompileFieldGetter<Wheel, Transform>(typeof(Wheel).GetField("colliderTransform", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public));
            s_GetWheelColliderLocalCenter = CompileFieldGetter<Wheel, Vector3>(typeof(Wheel).GetField("colliderLocalCenter", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public));
            s_GetWheelColliderRadius = CompileFieldGetter<Wheel, float>(typeof(Wheel).GetField("colliderRadius", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public));
            s_GetWheelSuspensionDist = CompileFieldGetter<Wheel, float>(typeof(Wheel).GetField("colliderSuspensionDistance", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public));

            s_GetVehReal = CompileFieldGetter<InteractableVehicle, Vector3>(s_VehRealField);
            s_SetVehReal = CompileFieldSetter<InteractableVehicle, Vector3>(s_VehRealField);
            s_SetVehLastUpdatedPos = CompileFieldSetter<InteractableVehicle, Vector3>(s_VehLastUpdatedPosField);
            s_SetVehInterpPos = CompileFieldSetter<InteractableVehicle, Vector3>(s_VehInterpPosField);
            s_SetVehInterpRot = CompileFieldSetter<InteractableVehicle, Quaternion>(s_VehInterpRotField);
            s_SetVehRecovering = CompileFieldSetter<InteractableVehicle, bool>(s_VehRecoveringField);
            s_GetHasPendingVehicleChange = CompileFieldGetter<PlayerMovement, bool>(s_HasPendingVehicleChangeField);
            s_GetPendingVehicle = CompileFieldGetter<PlayerMovement, InteractableVehicle>(s_PendingVehicleField);

            try
            {
                if (s_GunFireMethod != null)
                {
                    s_FireGun = (Action<UseableGun>)Delegate.CreateDelegate(typeof(Action<UseableGun>), s_GunFireMethod);
                }
            }
            catch
            {
                s_FireGun = null;
            }
        }

        private static Func<TTarget, TValue> CompileFieldGetter<TTarget, TValue>(FieldInfo field)
        {
            if (field == null) return null;
            try
            {
                var targetParam = Expression.Parameter(typeof(TTarget), "target");
                return Expression.Lambda<Func<TTarget, TValue>>(Expression.Field(targetParam, field), targetParam).Compile();
            }
            catch
            {
                return null;
            }
        }

        private static Action<TTarget, TValue> CompileFieldSetter<TTarget, TValue>(FieldInfo field)
        {
            if (field == null || field.IsInitOnly) return null;
            try
            {
                var targetParam = Expression.Parameter(typeof(TTarget), "target");
                var valueParam = Expression.Parameter(typeof(TValue), "value");
                var assign = Expression.Assign(Expression.Field(targetParam, field), valueParam);
                return Expression.Lambda<Action<TTarget, TValue>>(assign, targetParam, valueParam).Compile();
            }
            catch
            {
                return null;
            }
        }

        public static Queue<PlayerInputPacket> GetServersidePacketsQueue(PlayerInput input)
        {
            if (input == null || s_ServersidePacketsField == null) return null;
            return s_ServersidePacketsField.GetValue(input) as Queue<PlayerInputPacket>;
        }

        public static ushort[] GetInputFlags(PlayerInput input)
        {
            if (input == null || s_InputFlagsField == null) return null;
            return s_InputFlagsField.GetValue(input) as ushort[];
        }

        public static void EnqueueServerInputPacket(PlayerInput input, PlayerInputPacket packet)
        {
            if (input == null || packet == null || s_ServersidePacketsField == null) return;
            var queue = s_ServersidePacketsField.GetValue(input) as Queue<PlayerInputPacket>;
            queue?.Enqueue(packet);
        }

        public static ushort GetInputFlag(PlayerInput input, int index)
        {
            if (input == null || s_InputFlagsField == null) return 0;
            var flags = s_InputFlagsField.GetValue(input) as ushort[];
            if (flags != null && index >= 0 && index < flags.Length)
            {
                return flags[index];
            }
            return 0;
        }

        public static void SetPitch(PlayerLook look, float pitch)
        {
            if (look == null) return;
            pitch = Mathf.Clamp(pitch, 0f, 180f);
            if (Mathf.Abs(look.pitch - pitch) < 0.05f) return;

            if (s_SetLookPitch != null)
            {
                s_SetLookPitch(look, pitch);
            }
            else if (s_LookPitchField != null)
            {
                s_LookPitchField.SetValue(look, pitch);
            }
            else
            {
                return;
            }
            look.updateRot();
        }

        public static void SetYaw(PlayerLook look, float yaw)
        {
            if (look == null) return;
            yaw = (yaw % 360f + 360f) % 360f;
            if (Mathf.Abs(Mathf.DeltaAngle(look.yaw, yaw)) < 0.05f) return;

            if (s_SetLookYaw != null)
            {
                s_SetLookYaw(look, yaw);
            }
            else if (s_LookYawField != null)
            {
                s_LookYawField.SetValue(look, yaw);
            }
            else
            {
                return;
            }
            look.updateRot();
        }

        public static void SetLook(PlayerLook look, float yaw, float pitch)
        {
            if (look == null) return;
            pitch = Mathf.Clamp(pitch, 0f, 180f);
            yaw = (yaw % 360f + 360f) % 360f;
            if (Mathf.Abs(look.pitch - pitch) < 0.05f && Mathf.Abs(Mathf.DeltaAngle(look.yaw, yaw)) < 0.05f)
            {
                return;
            }

            if (s_SetLookPitch != null)
            {
                s_SetLookPitch(look, pitch);
            }
            else
            {
                s_LookPitchField?.SetValue(look, pitch);
            }

            if (s_SetLookYaw != null)
            {
                s_SetLookYaw(look, yaw);
            }
            else
            {
                s_LookYawField?.SetValue(look, yaw);
            }

            look.updateRot();
        }

        public static void TriggerGunFire(UseableGun gun)
        {
            if (gun == null) return;
            try
            {
                RefillGunAmmo(gun, 30);
                if (s_FireGun != null)
                {
                    s_FireGun(gun);
                }
                else
                {
                    s_GunFireMethod?.Invoke(gun, null);
                }
            }
            catch
            {
            }
        }

        public static void RefillGunAmmo(UseableGun gun, byte amount = 30)
        {
            if (gun == null) return;
            try
            {
                if (s_SetGunAmmo != null)
                {
                    s_SetGunAmmo(gun, amount);
                }
                else if (s_GunAmmoField != null)
                {
                    s_GunAmmoField.SetValue(gun, amount);
                }

                var equipment = gun.player != null ? gun.player.equipment : null;
                if (equipment != null && equipment.state != null && equipment.state.Length > 10)
                {
                    byte prevAmmo = equipment.state[10];
                    if (prevAmmo <= 5)
                    {
                        equipment.state[10] = amount;
                        equipment.updateState();
                    }
                }
            }
            catch
            {
            }
        }

        public static bool IsPendingVehicleChange(Player player)
        {
            if (player == null || player.movement == null) return false;
            if (s_GetHasPendingVehicleChange != null)
            {
                return s_GetHasPendingVehicleChange(player.movement);
            }
            if (s_HasPendingVehicleChangeField == null) return false;
            object raw = s_HasPendingVehicleChangeField.GetValue(player.movement);
            return raw is bool b && b;
        }

        public static InteractableVehicle ResolveEffectiveVehicle(Player player, InteractableVehicle preferredVehicle = null)
        {
            if (player == null || player.movement == null) return null;

            InteractableVehicle current = player.movement.getVehicle();
            if (current != null) return current;

            if (preferredVehicle != null && preferredVehicle.findPlayerSeat(player, out _))
                return preferredVehicle;

            if (IsPendingVehicleChange(player))
            {
                if (s_GetPendingVehicle != null)
                {
                    return s_GetPendingVehicle(player.movement);
                }
                if (s_PendingVehicleField != null)
                {
                    return s_PendingVehicleField.GetValue(player.movement) as InteractableVehicle;
                }
            }

            return null;
        }

        public static Vector3 GetVehicleRealPosition(InteractableVehicle vehicle)
        {
            if (vehicle == null) return Vector3.zero;
            return s_GetVehReal != null ? s_GetVehReal(vehicle) : vehicle.transform.position;
        }

        public static float ComputeChassisGroundOffset(InteractableVehicle vehicle)
        {
            if (vehicle == null || vehicle.tires == null || vehicle.tires.Length == 0 ||
                s_GetWheelColliderTransform == null || s_GetWheelColliderLocalCenter == null || s_GetWheelColliderRadius == null)
            {
                return 0.05f;
            }

            float sumBottomLocalY = 0f;
            int count = 0;
            Transform vt = vehicle.transform;
            for (int i = 0; i < vehicle.tires.Length; i++)
            {
                Wheel w = vehicle.tires[i];
                if (w == null) continue;
                Transform wt = s_GetWheelColliderTransform(w);
                if (wt == null) continue;

                Vector3 center = s_GetWheelColliderLocalCenter(w);
                float radius = s_GetWheelColliderRadius(w);
                float susp = s_GetWheelSuspensionDist != null ? s_GetWheelSuspensionDist(w) : 0f;

                Vector3 contactWorld = wt.TransformPoint(center - new Vector3(0f, radius + susp * 0.4f, 0f));
                Vector3 contactLocal = vt.InverseTransformPoint(contactWorld);
                sumBottomLocalY += contactLocal.y;
                count++;
            }

            if (count == 0) return 0.05f;
            return Mathf.Clamp(-(sumBottomLocalY / count), 0.02f, 1.35f);
        }

        public static void SyncServerVehicleTransformAndState(InteractableVehicle vehicle, Vector3 pos, Quaternion rot)
        {
            if (vehicle == null) return;
            vehicle.transform.SetPositionAndRotation(pos, rot);
            Rigidbody rb = vehicle.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.position = pos;
                rb.rotation = rot;
            }
            s_SetVehReal?.Invoke(vehicle, pos);
            s_SetVehLastUpdatedPos?.Invoke(vehicle, pos);
            s_SetVehInterpPos?.Invoke(vehicle, pos);
            s_SetVehInterpRot?.Invoke(vehicle, rot);
            s_SetVehRecovering?.Invoke(vehicle, false);
            vehicle.tellState(pos, rot, 0f, 0f, 0f, 0f);
            vehicle.MarkForReplicationUpdate();
        }
    }
}
