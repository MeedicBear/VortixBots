using SDG.Unturned;
using Steamworks;
using UnityEngine;

namespace VortixStudios.VortixBots.Helpers
{
    public static class ChatHelper
    {
        public static void Broadcast(string message, Color color, string iconUrl = null)
        {
            if (string.IsNullOrEmpty(message)) return;
            ChatManager.serverSendMessage(message, color, null, null, EChatMode.GLOBAL, iconUrl, true);
        }

        public static void SendToPlayer(CSteamID steamId, string message, Color color, string iconUrl = null)
        {
            if (string.IsNullOrEmpty(message) || Provider.clients == null) return;

            for (int i = 0; i < Provider.clients.Count; i++)
            {
                var c = Provider.clients[i];
                if (c != null && !(c.playerID is null) && c.playerID.steamID == steamId)
                {
                    ChatManager.serverSendMessage(message, color, null, c, EChatMode.SAY, iconUrl, true);
                    break;
                }
            }
        }

        public static void SendToPlayer(Player player, string message, Color color, string iconUrl = null)
        {
            if (player == null || player.channel == null || string.IsNullOrEmpty(message)) return;

            ChatManager.serverSendMessage(message, color, null, player.channel.owner, EChatMode.SAY, iconUrl, true);
        }
    }
}
