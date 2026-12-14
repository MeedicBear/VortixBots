using System;
using System.Xml.Serialization;

namespace VortixStudios.VortixBots.Models
{
    [Serializable]
    public class BotItemDrop
    {
        [XmlAttribute] public ushort ItemId { get; set; }
        [XmlAttribute] public byte MinAmount { get; set; }
        [XmlAttribute] public byte MaxAmount { get; set; }
        [XmlAttribute] public float ChancePercent { get; set; }

        public BotItemDrop()
        {
            MinAmount = 1;
            MaxAmount = 1;
            ChancePercent = 100f;
        }

        public BotItemDrop(ushort itemId, byte minAmount, byte maxAmount, float chancePercent)
        {
            ItemId = itemId;
            MinAmount = minAmount;
            MaxAmount = maxAmount;
            ChancePercent = chancePercent;
        }
    }
}
