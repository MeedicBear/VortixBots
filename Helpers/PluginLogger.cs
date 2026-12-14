#if !OPENMOD
using System;
using RocketLogger = Rocket.Core.Logging.Logger;

namespace VortixStudios.VortixBots.Helpers
{
    public static class PluginLogger
    {
        public static void Log(string message)
        {
            RocketLogger.Log(message);
        }

        public static void Log(string message, ConsoleColor color)
        {
            RocketLogger.Log(message, color);
        }

        public static void LogWarning(string message)
        {
            RocketLogger.LogWarning(message);
        }

        public static void LogError(string message)
        {
            RocketLogger.LogError(message);
        }

        public static void LogException(Exception ex, string message = null)
        {
            RocketLogger.LogException(ex, message);
        }
    }
}
#endif
