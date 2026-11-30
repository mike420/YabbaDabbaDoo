using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace YabbaDabbaDoo.Vehicles
{
    /// <summary>
    /// The cars' chests sized from their settings (Chest Width, Chest Height) instead of the bundle's.
    ///
    /// Shrinking a chest must not lose what is in it. The game's own load drops anything saved in a column the chest no longer has
    /// (and keeps rows beyond its height, but out of sight), and the next save makes that for good. So a car's chest is loaded wide
    /// enough for anything, then fitted: what lies outside the set size moves to free slots, and if there are not enough the chest
    /// keeps extra rows until there are.
    /// </summary>
    internal static class ChestSize
    {
        /// <summary>Wide enough for any chest's saved contents to load whole.</summary>
        internal const int LoadWidth = 64;

        /// <summary>The settings of the car (or airship) this chest belongs to, or null (not one's chest, or it has no chest settings).</summary>
        internal static VehicleSettings SettingsOf(Container container)
        {
            if (container == null)
            {
                return null;
            }
            // Its ZNetView is the car's own once it has woken (the root override): one look there, as it is asked of every chest in the
            // world each second. Before that (in its Awake), up its parents.
            VehicleSettings settings;
            if (container.m_nview != null)
            {
                FlintstoneCar car = container.m_nview.GetComponent<FlintstoneCar>();
                settings = car != null ? car.GetSettings() : container.m_nview.GetComponent<FlintstoneAirship>() != null ? MainConfig.Airship : null;
            }
            else
            {
                FlintstoneCar car = container.GetComponentInParent<FlintstoneCar>(true);
                settings = car != null ? car.GetSettings() : container.GetComponentInParent<FlintstoneAirship>(true) != null ? MainConfig.Airship : null;
            }
            return settings != null && settings.ChestWidth != null && settings.ChestHeight != null ? settings : null;
        }

        /// <summary>
        /// Every car's (and airship's) chest in this game put to the size its settings give now (the settings changed). Nothing is reloaded: what is
        /// already in each one is fitted in place, and the owner saves it (or, not up to date, when it next loads).
        /// </summary>
        internal static void ApplyAll()
        {
            foreach (MonoBehaviour vehicle in FlintstoneCar.All.Cast<MonoBehaviour>().Concat(FlintstoneAirship.All))
            {
                Container chest = vehicle != null ? vehicle.GetComponentInChildren<Container>(true) : null;
                VehicleSettings settings = SettingsOf(chest);
                if (settings == null)
                {
                    continue;
                }
                chest.m_width = settings.ChestWidth.Value;
                chest.m_height = settings.ChestHeight.Value;
                // Only a copy that is up to date with what is saved: fitting it could save it, over what the car put straight into the
                // saved contents since (refuelling, picking up). An older copy reloads within a second, and is fitted as it does.
                Inventory inventory = chest.GetInventory();
                ZNetView view = chest.m_nview;
                if (inventory != null && view != null && view.IsValid() && view.GetZDO().DataRevision == chest.m_lastRevision)
                {
                    Fit(chest, inventory);
                }
            }
        }

        /// <summary>
        /// The inventory put to the chest's size, with what lies outside it moved to the first free slots (more rows if they are all
        /// taken). If anything moved, the inventory is marked changed, so the chest's owner saves it the way it now is. Nothing moved,
        /// nothing is saved: it is fitted again every second while it has extra rows.
        /// </summary>
        internal static void Fit(Container chest, Inventory inventory) => Fit(chest.m_width, chest.m_height, inventory);

        /// <summary>
        /// The chest's saved contents (in its ZDO), in an inventory of their own fitted to the chest's size as the chest itself would
        /// be: for changing them straight in the ZDO, as the car does when it refuels or picks up what it smashed.
        /// </summary>
        internal static Inventory LoadSaved(Container chest, ZDO zdo)
        {
            Inventory contents = new Inventory("ydd_chest", null, LoadWidth, Mathf.Max(1, chest.m_height));
            byte[] saved = zdo.GetByteArray(ZDOVars.s_items);
            if (saved != null)
            {
                contents.Load(new ZPackage(saved));
            }
            Fit(chest.m_width, chest.m_height, contents);
            return contents;
        }

        private static void Fit(int setWidth, int setHeight, Inventory inventory)
        {
            int width = Mathf.Max(1, setWidth), rows = Mathf.Max(1, setHeight);   // (the set size)
            List<ItemDrop.ItemData> items = inventory.m_inventory;
            List<ItemDrop.ItemData> outside = new List<ItemDrop.ItemData>();
            HashSet<int> taken = new HashSet<int>();
            foreach (ItemDrop.ItemData item in items)
            {
                if (Inside(item.m_gridPos, width, rows))
                {
                    taken.Add(item.m_gridPos.y * width + item.m_gridPos.x);
                }
                else
                {
                    outside.Add(item);
                }
            }
            inventory.m_width = width;
            inventory.m_height = Mathf.Max(rows, (items.Count + width - 1) / width);   // (room for every item, one to a slot)

            // In the order they are kept, so the same contents always land in the same slots (fitting again moves nothing)
            bool moved = false;
            int slot = 0;
            foreach (ItemDrop.ItemData item in outside)
            {
                while (taken.Contains(slot))
                {
                    slot++;
                }
                taken.Add(slot);
                Vector2i pos = new Vector2i(slot % width, slot / width);
                if (item.m_gridPos.x != pos.x || item.m_gridPos.y != pos.y)
                {
                    item.m_gridPos = pos;
                    moved = true;
                }
            }
            if (moved)
            {
                inventory.Changed();
            }
        }

        private static bool Inside(Vector2i pos, int width, int height) => pos.x >= 0 && pos.y >= 0 && pos.x < width && pos.y < height;
    }
}
