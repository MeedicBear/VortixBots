using System;
using Logger = VortixStudios.VortixBots.Helpers.PluginLogger;
using SDG.Unturned;
using VortixStudios.VortixBots.Helpers;

namespace VortixStudios.VortixBots.AI
{
    public static class BotEquipmentHelper
    {
        public static bool EquipItem(Player player, ushort itemId)
        {
            if (player == null || itemId == 0) return false;

            // 1. If item is already equipped in hands, do nothing (calling ServerEquip would dequip it!)
            if (player.equipment != null && player.equipment.itemID == itemId)
            {
                return true;
            }

            if (player.equipment != null && player.equipment.isBusy)
            {
                return false;
            }

            // 2. Check if item is already in player inventory before creating a duplicate
            for (byte page = 0; page < PlayerInventory.PAGES - 2; page++)
            {
                var count = player.inventory.getItemCount(page);
                for (byte index = 0; index < count; index++)
                {
                    var jar = player.inventory.getItem(page, index);
                    if (jar != null && jar.item != null && jar.item.id == itemId)
                    {
                        if (player.equipment != null && (player.equipment.equippedPage != page || player.equipment.equipped_x != jar.x || player.equipment.equipped_y != jar.y))
                        {
                            player.equipment.ServerEquip(page, jar.x, jar.y);
                        }
                        return true;
                    }
                }
            }

            // 3. Not in inventory yet - instantiate and add to inventory
            if (!(Assets.find(EAssetType.ITEM, itemId) is ItemAsset asset))
            {
                return false;
            }

            // Create item with full magazine/durability state
            byte[] state = (asset is ItemGunAsset gunAsset) ? gunAsset.getState(true) : asset.getState(true);
            var item = new Item(itemId, 1, 100, state);

            // tryAddItem(item, true) automatically equips weapons to primary/secondary slot via tryAddItemAuto
            if (player.inventory.tryAddItem(item, true))
            {
                // Verify if it was automatically equipped
                if (player.equipment != null && player.equipment.itemID == itemId)
                {
                    return true;
                }

                // If not equipped automatically, find it and equip it
                for (byte page = 0; page < PlayerInventory.PAGES - 2; page++)
                {
                    var count = player.inventory.getItemCount(page);
                    for (byte index = 0; index < count; index++)
                    {
                        var jar = player.inventory.getItem(page, index);
                        if (jar != null && jar.item != null && jar.item.id == itemId)
                        {
                            if (player.equipment != null && (player.equipment.equippedPage != page || player.equipment.equipped_x != jar.x || player.equipment.equipped_y != jar.y))
                            {
                                player.equipment.ServerEquip(page, jar.x, jar.y);
                            }
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        public static void ApplyClothingLoadout(
            Player player,
            ushort hatId,
            ushort shirtId,
            ushort pantsId,
            ushort vestId,
            ushort backpackId,
            ushort maskId,
            ushort glassesId)
        {
            if (player == null || player.clothing == null) return;

            PlayerClothing c = player.clothing;
            TryWearClothingSlot<ItemShirtAsset>(shirtId, c.askWearShirt, "Shirt");
            TryWearClothingSlot<ItemPantsAsset>(pantsId, c.askWearPants, "Pants");
            TryWearClothingSlot<ItemHatAsset>(hatId, c.askWearHat, "Hat");
            TryWearClothingSlot<ItemVestAsset>(vestId, c.askWearVest, "Vest");
            TryWearClothingSlot<ItemBackpackAsset>(backpackId, c.askWearBackpack, "Backpack");
            TryWearClothingSlot<ItemMaskAsset>(maskId, c.askWearMask, "Mask");
            TryWearClothingSlot<ItemGlassesAsset>(glassesId, c.askWearGlasses, "Glasses");
        }

        private static void TryWearClothingSlot<TAsset>(
            ushort itemId,
            Action<TAsset, byte, byte[], bool> wearAction,
            string slotName) where TAsset : ItemAsset
        {
            if (itemId == 0) return;

            if (Assets.find(EAssetType.ITEM, itemId) is TAsset asset)
            {
                byte[] state = asset.getState(true) ?? Array.Empty<byte>();
                wearAction(asset, 100, state, false);
            }
            else
            {
                Logger.LogWarning($"[VortixBots] Clothing item ID {itemId} for slot '{slotName}' was not found or is not a valid {typeof(TAsset).Name}.");
            }
        }

        public static bool TrySafeBoardVehicle(Player player, InteractableVehicle vehicle)
        {
            if (player == null || vehicle == null || vehicle.isDead || vehicle.isExploded || vehicle.isLocked)
            {
                return false;
            }

            if (ReflectionHelper.IsPendingVehicleChange(player))
            {
                return false;
            }

            if (player.equipment != null &&
                (player.equipment.isBusy ||
                 (player.equipment.HasValidUseable && !player.equipment.IsEquipAnimationFinished)))
            {
                player.equipment.dequip();
            }

            if (player.equipment == null || !player.equipment.isBusy)
            {
                return VehicleManager.ServerForcePassengerIntoVehicle(player, vehicle);
            }

            return false;
        }

        public static void PrepareCleanDeathCleanup(Player player, bool clearClothing)
        {
            if (player == null) return;

            try
            {
                player.equipment?.dequip();
            }
            catch
            {
            }

            if (player.inventory != null)
            {
                try
                {
                    for (byte page = 0; page < PlayerInventory.PAGES - 2; page++)
                    {
                        byte count = player.inventory.getItemCount(page);
                        for (int i = count - 1; i >= 0; i--)
                        {
                            player.inventory.removeItem(page, (byte)i);
                        }
                    }
                }
                catch
                {
                }
            }

            if (clearClothing)
            {
                HumanClothes third = player.clothing?.thirdClothes;
                if (third != null)
                {
                    try
                    {
                        third.shirtGuid = Guid.Empty;
                        third.pantsGuid = Guid.Empty;
                        third.hatGuid = Guid.Empty;
                        third.backpackGuid = Guid.Empty;
                        third.vestGuid = Guid.Empty;
                        third.maskGuid = Guid.Empty;
                        third.glassesGuid = Guid.Empty;
                    }
                    catch
                    {
                    }
                }
            }
        }
    }
}
