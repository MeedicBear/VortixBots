using System;
using System.Collections.Generic;
using UnityEngine;

namespace VortixStudios.VortixBots.Models
{
    [Serializable]
    public class BotClothingPool
    {
        public List<ushort> Hats { get; set; } = new List<ushort>();
        public List<ushort> Shirts { get; set; } = new List<ushort>();
        public List<ushort> Pants { get; set; } = new List<ushort>();
        public List<ushort> Vests { get; set; } = new List<ushort>();
        public List<ushort> Backpacks { get; set; } = new List<ushort>();
        public List<ushort> Masks { get; set; } = new List<ushort>();
        public List<ushort> Glasses { get; set; } = new List<ushort>();

        public ushort PickRandom(List<ushort> list)
        {
            if (list == null || list.Count == 0) return 0;
            return list[UnityEngine.Random.Range(0, list.Count)];
        }
    }
}
