using System.Xml.Serialization;
using Rocket.API;

namespace VortixStudios.VortixBots
{
    public class VortixBotsConfiguration : IRocketPluginConfiguration
    {
        public bool Enabled { get; set; } = true;

        [XmlElement("ConfigLocationNote")]
        public string ConfigLocationNote { get; set; } = "VortixBots settings, profiles, paths, and missions are stored in clean JSON format inside the 'VortixBots' folder. Open 'CONFIG_GUIDE.txt' in that directory for an in-depth reference guide.";

        public void LoadDefaults()
        {
            Enabled = true;
            ConfigLocationNote = "VortixBots settings, profiles, paths, and missions are stored in clean JSON format inside the 'VortixBots' folder. Open 'CONFIG_GUIDE.txt' in that directory for an in-depth reference guide.";
        }
    }
}
