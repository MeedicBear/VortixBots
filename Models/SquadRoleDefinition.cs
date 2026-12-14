using System;
using System.Collections.Generic;

namespace VortixStudios.VortixBots.Models
{
    [Serializable]
    public class SquadRoleDefinition
    {
        public SquadRole Role { get; set; } = SquadRole.Rifleman;
        public string RoleName { get; set; } = "Rifleman";
        public List<BotWeaponOption> Weapons { get; set; } = new List<BotWeaponOption>();
        public BotClothingPool ClothingPool { get; set; }
        public float HealthMultiplier { get; set; } = 1.0f;
        public float AccuracyModifier { get; set; } = 0f;
        public float RangeMultiplier { get; set; } = 1.0f;
        public float AttackCooldownMultiplier { get; set; } = 1.0f;
        public float AttackDamageMultiplier { get; set; } = 1.0f;
        public bool CanHealSquadMembers { get; set; } = false;
        public float HealCooldownSeconds { get; set; } = 8.0f;
        public byte HealAmount { get; set; } = 30;

        public BotWeaponOption PickRandomWeapon()
        {
            return BotWeaponOption.PickWeightedRandom(Weapons);
        }
    }
}
