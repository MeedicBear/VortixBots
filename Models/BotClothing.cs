using System;
using System.Xml.Serialization;

namespace VortixStudios.VortixBots.Models
{
    [Serializable]
    public class BotClothing
    {
        [XmlAttribute] public ushort Hat { get; set; }
        [XmlAttribute] public ushort Shirt { get; set; }
        [XmlAttribute] public ushort Pants { get; set; }
        [XmlAttribute] public ushort Vest { get; set; }
        [XmlAttribute] public ushort Backpack { get; set; }
        [XmlAttribute] public ushort Mask { get; set; }
        [XmlAttribute] public ushort Glasses { get; set; }

        public BotClothing()
        {
        }

        public BotClothing(ushort hat, ushort shirt, ushort pants, ushort vest, ushort backpack, ushort mask, ushort glasses)
        {
            Hat = hat;
            Shirt = shirt;
            Pants = pants;
            Vest = vest;
            Backpack = backpack;
            Mask = mask;
            Glasses = glasses;
        }
    }
}
