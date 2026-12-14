using System;
using System.Collections.Generic;

namespace VortixStudios.VortixBots.Models
{
    [Serializable]
    public class BotWeaponOption
    {
        public ushort WeaponId { get; set; }
        public ushort AmmoId { get; set; }
        public byte AmmoCount { get; set; }
        public float Weight { get; set; } = 1.0f;

        public BotWeaponOption()
        {
        }

        public BotWeaponOption(ushort weaponId, ushort ammoId, byte ammoCount, float weight = 1.0f)
        {
            WeaponId = weaponId;
            AmmoId = ammoId;
            AmmoCount = ammoCount;
            Weight = weight;
        }

        public static BotWeaponOption PickWeightedRandom(IList<BotWeaponOption> weapons)
        {
            if (weapons == null || weapons.Count == 0) return null;

            float totalWeight = 0f;
            for (int i = 0; i < weapons.Count; i++)
            {
                var opt = weapons[i];
                if (opt != null && opt.Weight > 0f)
                {
                    totalWeight += opt.Weight;
                }
            }

            if (totalWeight <= 0f)
            {
                return weapons[UnityEngine.Random.Range(0, weapons.Count)];
            }

            float roll = UnityEngine.Random.Range(0f, totalWeight);
            float cumulative = 0f;
            for (int i = 0; i < weapons.Count; i++)
            {
                var opt = weapons[i];
                if (opt == null || opt.Weight <= 0f) continue;
                cumulative += opt.Weight;
                if (roll <= cumulative)
                {
                    return opt;
                }
            }

            return weapons[0];
        }
    }
}
