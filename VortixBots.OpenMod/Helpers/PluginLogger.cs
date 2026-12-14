using System;
using Microsoft.Extensions.Logging;
using SDG.Unturned;

namespace VortixStudios.VortixBots.Helpers
{
    public static class PluginLogger
    {
        public static ILogger LoggerInstance { get; set; }

        public static void Log(string message)
        {
            if (LoggerInstance != null)
            {
                LoggerInstance.LogInformation(message);
            }
            else
            {
                CommandWindow.Log($"[VortixBots] {message}");
            }
        }

        public static void Log(string message, ConsoleColor color)
        {
            if (LoggerInstance != null)
            {
                LoggerInstance.LogInformation(message);
            }
            else
            {
                CommandWindow.Log($"[VortixBots] {message}");
            }
        }

        public static void LogWarning(string message)
        {
            if (LoggerInstance != null)
            {
                LoggerInstance.LogWarning(message);
            }
            else
            {
                CommandWindow.LogWarning($"[VortixBots] {message}");
            }
        }

        public static void LogError(string message)
        {
            if (LoggerInstance != null)
            {
                LoggerInstance.LogError(message);
            }
            else
            {
                CommandWindow.LogError($"[VortixBots] {message}");
            }
        }

        public static void LogException(Exception ex, string message = null)
        {
            if (LoggerInstance != null)
            {
                LoggerInstance.LogError(ex, message ?? "An exception occurred in VortixBots.");
            }
            else
            {
                CommandWindow.LogError($"[VortixBots] {message}: {ex}");
            }
        }
    }
}
