using System;
using System.Collections.Generic;
using UnityEngine;

namespace VortixStudios.VortixBots.Models
{
    [Serializable]
    public class BotProfile
    {
        public string Name { get; set; } = "Default";
        public BotType DefaultType { get; set; } = BotType.Hostile;
        public BotEntityType? EntityType { get; set; } = null;
        public ushort AnimalId { get; set; } = 0;
        public ushort AnimalAttackEffectId { get; set; } = 0;
        public float MaxHealth { get; set; } = 100f;
        public float WalkSpeed { get; set; } = 3.8f;
        public float RunSpeed { get; set; } = 6.2f;
        public float DetectionRange { get; set; } = 35f;
        public float AttackRange { get; set; } = 25f;
        public float AttackDamage { get; set; } = 18f;
        public float AttackCooldownSeconds { get; set; } = 0.75f;
        
        // Combat Accuracy & Miss Mechanics
        public float AimAccuracyPercent { get; set; } = 75f;
        public float MissChancePercent
        {
            get => Mathf.Clamp(100f - AimAccuracyPercent, 0f, 100f);
            set => AimAccuracyPercent = Mathf.Clamp(100f - value, 0f, 100f);
        }
        public float MissSpreadDegrees { get; set; } = 5.0f;
        public float HeadshotChancePercent { get; set; } = 15f;

        public float LeashDistance { get; set; } = 45f;
        public bool OneLife { get; set; } = false;
        public float RespawnIntervalSeconds { get; set; } = 60f;
        public bool DropLoot { get; set; } = true;

        // Vehicle Driving & Combat System
        public ushort VehicleId { get; set; } = 0;
        public float VehicleSpeed { get; set; } = 14.0f;
        public VehicleCombatBehavior VehicleBehavior { get; set; } = VehicleCombatBehavior.DismountAndEngage;
        public bool CanUseVehicleTurret { get; set; } = true;
        public bool CanShootFromVehicle { get; set; } = true;
        public float VehicleBailHealthPercentage { get; set; } = 0.25f;
        public float VehicleRamDamage { get; set; } = 60.0f;
        public float VehicleArrivalDistance { get; set; } = 7.0f;
        public bool AutoEnterNearbyVehicles { get; set; } = false;
        public float AutoEnterVehicleDistance { get; set; } = 4.5f;
        public bool DismountAtEndOfPath { get; set; } = true;

        // Scripted Missions
        public string DefaultMissionName { get; set; } = null;

        // Squad & Formation Settings
        public SquadFormation DefaultFormation { get; set; } = SquadFormation.Wedge;
        public float DefaultFormationSpacing { get; set; } = 3.5f;
        public List<SquadRoleDefinition> SquadRoles { get; set; } = new List<SquadRoleDefinition>();

        public SquadRoleDefinition GetSquadRole(SquadRole role)
        {
            if (SquadRoles == null || SquadRoles.Count == 0) return null;
            return SquadRoles.Find(r => r.Role == role);
        }

        public SquadRoleDefinition GetSquadRoleForSlot(int slotIndex)
        {
            if (SquadRoles == null || SquadRoles.Count == 0) return null;

            SquadRole targetRole;
            switch (slotIndex)
            {
                case 0: targetRole = SquadRole.Leader; break;
                case 1: targetRole = SquadRole.Rifleman; break;
                case 2: targetRole = SquadRole.Support; break;
                case 3: targetRole = SquadRole.Marksman; break;
                case 4: targetRole = SquadRole.Medic; break;
                default: targetRole = SquadRole.Breacher; break;
            }

            var def = GetSquadRole(targetRole);
            if (def != null) return def;

            return SquadRoles[slotIndex % SquadRoles.Count];
        }

        // Faction & Target System
        public string Faction { get; set; } = "Neutral";
        public List<string> HostileFactions { get; set; } = new List<string>();
        public bool TargetZombies { get; set; } = true;

        // Reputation system (for Guards/Police)
        public bool CheckReputation { get; set; } = false;
        public int ReputationThreshold { get; set; } = 0;

        // Rewards & Killfeed
        public uint RewardExp { get; set; } = 25;
        public int RewardReputation { get; set; } = 5;
        public bool KillBroadcast { get; set; } = false;
        public string KillBroadcastMessage { get; set; } = "<color=#FF4444>[VortixBots]</color> <b><color=#00FF88>{KillerName}</color></b> eliminated <b><color=#FF8800>{BotName}</color></b> ({ProfileName})!";
        public string KillBroadcastIconUrl { get; set; } = null;
        public string CalloutIconUrl { get; set; } = null;

        // Tactical Callouts
        public bool CalloutsEnabled { get; set; } = true;
        public List<string> CalloutSpot { get; set; } = new List<string>();
        public List<string> CalloutDamage { get; set; } = new List<string>();
        public List<string> CalloutKill { get; set; } = new List<string>();
        public List<string> CalloutLeash { get; set; } = new List<string>();

        // Loadout Pools
        public BotClothingPool ClothingPool { get; set; } = new BotClothingPool();
        public List<BotWeaponOption> Weapons { get; set; } = new List<BotWeaponOption>();
        public List<BotItemDrop> Drops { get; set; } = new List<BotItemDrop>();

        public BotWeaponOption PickRandomWeapon()
        {
            return BotWeaponOption.PickWeightedRandom(Weapons);
        }

        public string PickRandomCallout(List<string> list)
        {
            if (!CalloutsEnabled || list == null || list.Count == 0) return null;
            return list[UnityEngine.Random.Range(0, list.Count)];
        }

        public bool IsFactionHostile(string otherFaction)
        {
            if (string.IsNullOrEmpty(otherFaction) || HostileFactions == null) return false;
            for (int i = 0; i < HostileFactions.Count; i++)
            {
                if (string.Equals(HostileFactions[i], otherFaction, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
