using System.Collections.Generic;
using SDG.Unturned;
using UnityEngine;
using VortixStudios.VortixBotCore;

namespace VortixStudios.VortixBots.Helpers
{
    public static class ReflectionHelper
    {
        public static Queue<PlayerInputPacket> GetServersidePacketsQueue(PlayerInput input) =>
            BotCoreReflection.GetServersidePacketsQueue(input);

        public static ushort[] GetInputFlags(PlayerInput input) =>
            BotCoreReflection.GetInputFlags(input);

        public static void EnqueueServerInputPacket(PlayerInput input, PlayerInputPacket packet) =>
            BotCoreReflection.EnqueueServerInputPacket(input, packet);

        public static ushort GetInputFlag(PlayerInput input, int index) =>
            BotCoreReflection.GetInputFlag(input, index);

        public static void SetPitch(PlayerLook look, float pitch) =>
            BotCoreReflection.SetPitch(look, pitch);

        public static void SetYaw(PlayerLook look, float yaw) =>
            BotCoreReflection.SetYaw(look, yaw);

        public static void SetLook(PlayerLook look, float yaw, float pitch) =>
            BotCoreReflection.SetLook(look, yaw, pitch);

        public static void TriggerGunFire(UseableGun gun) =>
            BotCoreReflection.TriggerGunFire(gun, 30);

        public static void RefillGunAmmo(UseableGun gun, byte amount = 30) =>
            BotCoreReflection.RefillGunAmmo(gun, amount);

        public static bool IsPendingVehicleChange(Player player) =>
            BotCoreReflection.IsPendingVehicleChange(player);

        public static InteractableVehicle ResolveEffectiveVehicle(Player player, InteractableVehicle preferredVehicle = null) =>
            BotCoreReflection.ResolveEffectiveVehicle(player, preferredVehicle);

        public static Vector3 GetVehicleRealPosition(InteractableVehicle vehicle) =>
            BotCoreReflection.GetVehicleRealPosition(vehicle);

        public static float ComputeChassisGroundOffset(InteractableVehicle vehicle) =>
            BotCoreReflection.ComputeChassisGroundOffset(vehicle);

        public static void SyncServerVehicleTransformAndState(InteractableVehicle vehicle, Vector3 pos, Quaternion rot) =>
            BotCoreReflection.SyncServerVehicleTransformAndState(vehicle, pos, rot);
    }
}
