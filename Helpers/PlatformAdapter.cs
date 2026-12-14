using SDG.Unturned;
#if !OPENMOD
using Rocket.Unturned.Player;
#endif

namespace VortixStudios.VortixBots.Helpers
{
    internal static class PlatformAdapter
    {
        public static bool IsPlayerVanishedOrGod(Player player)
        {
            if (player == null) return false;
#if !OPENMOD
            var uPlayer = UnturnedPlayer.FromPlayer(player);
            return uPlayer != null && (uPlayer.VanishMode || uPlayer.GodMode);
#else
            return false;
#endif
        }
    }
}
