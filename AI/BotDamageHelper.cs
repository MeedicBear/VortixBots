using SDG.Unturned;
using Steamworks;
using UnityEngine;

namespace VortixStudios.VortixBots.AI
{
    public static class BotDamageHelper
    {
        private static ELimb RollLimb(float headshotChancePercent)
        {
            return (headshotChancePercent > 0f && Random.Range(0f, 100f) <= headshotChancePercent)
                ? ELimb.SKULL
                : ELimb.SPINE;
        }

        public static void DamageTarget(
            Player attacker,
            Player victim,
            float damage,
            Vector3 direction,
            float headshotChancePercent = 15f,
            EDeathCause? overrideCause = null)
        {
            if (attacker == null || victim == null || victim.life.isDead) return;

            var cause = overrideCause ?? ((attacker.equipment != null && attacker.equipment.asset is ItemGunAsset)
                ? EDeathCause.GUN
                : EDeathCause.MELEE);

            var parameters = new DamagePlayerParameters(victim)
            {
                damage = damage,
                direction = direction,
                killer = attacker.channel.owner.playerID.steamID,
                cause = cause,
                limb = RollLimb(headshotChancePercent),
                times = 1f,
                respectArmor = true
            };

            DamageTool.damagePlayer(parameters, out _);
        }

        public static void DamageTargetFromAnimal(
            Animal attacker,
            Player victim,
            float damage,
            Vector3 direction,
            float headshotChancePercent = 15f,
            EDeathCause cause = EDeathCause.ANIMAL)
        {
            if (attacker == null || victim == null || victim.life == null || victim.life.isDead) return;

            var parameters = new DamagePlayerParameters(victim)
            {
                damage = damage,
                direction = direction,
                killer = CSteamID.Nil,
                cause = cause,
                limb = RollLimb(headshotChancePercent),
                times = 1f,
                respectArmor = true,
                applyGlobalArmorMultiplier = true,
                trackKill = false
            };

            DamageTool.damagePlayer(parameters, out _);
        }

        public static void DamageTargetWithVehicle(Player driver, Player victim, float damage, Vector3 direction)
        {
            if (victim == null || victim.life.isDead) return;

            var parameters = new DamagePlayerParameters(victim)
            {
                damage = damage,
                direction = direction,
                killer = driver != null ? driver.channel.owner.playerID.steamID : CSteamID.Nil,
                cause = EDeathCause.ROADKILL,
                limb = ELimb.SPINE,
                times = 1f,
                respectArmor = true
            };

            DamageTool.damagePlayer(parameters, out _);
        }

        public static void DamageTargetWithTurret(
            Player gunner,
            Player victim,
            float damage,
            Vector3 direction,
            float headshotChancePercent = 15f)
        {
            if (victim == null || victim.life.isDead) return;

            var parameters = new DamagePlayerParameters(victim)
            {
                damage = damage,
                direction = direction,
                killer = gunner != null ? gunner.channel.owner.playerID.steamID : CSteamID.Nil,
                cause = EDeathCause.VEHICLE,
                limb = RollLimb(headshotChancePercent),
                times = 1f,
                respectArmor = true
            };

            DamageTool.damagePlayer(parameters, out _);
        }

        public static void DamageZombieWithVehicle(Zombie zombie, float damage, Vector3 direction)
        {
            if (zombie == null || zombie.isDead) return;

            var param = new DamageZombieParameters(zombie, direction, damage)
            {
                limb = ELimb.SPINE,
                times = 1f,
                respectArmor = false
            };

            DamageTool.damageZombie(param, out _, out _);
        }

        public static void DamageZombieWithTurret(Zombie zombie, float damage, Vector3 direction)
        {
            if (zombie == null || zombie.isDead) return;

            var param = new DamageZombieParameters(zombie, direction, damage)
            {
                limb = ELimb.SKULL,
                times = 1f,
                respectArmor = true
            };

            DamageTool.damageZombie(param, out _, out _);
        }
    }
}
