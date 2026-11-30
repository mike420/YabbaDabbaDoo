using System;
using System.Collections.Generic;
using UnityEngine;

namespace YabbaDabbaDoo.Vehicles
{
    /// <summary>
    /// A car's own: what drops from what it smashes (trees, logs, stumps, stone) and the creatures it runs over, picked up into its chest
    /// (each car's Collect Smashed Drops setting).
    ///
    /// The drops can't be caught as the car hits: the hit goes to whichever game owns the tree or the rock, which drops them a moment
    /// later, and creatures drop theirs when their body goes. So the car notes where it smashed, and for a while after (10 seconds,
    /// 30 for a creature) takes the drops that appear there: near the spot, and made after the hit (by their spawn time, which every
    /// game shares). Anything lying there before is left alone, and so is what this player dropped themselves.
    ///
    /// Multiplayer: the car's owner does it (the driver's game, while someone drives). As the player's own pickup does, it asks for
    /// each drop first and takes it once it is theirs. It works on the chest's saved contents (see FlintstoneCar.RefuelFromChest):
    /// they are written back first and the drops taken after, so nothing is lost or doubled. Never while someone has the chest open.
    /// What doesn't fit is left on the ground.
    /// </summary>
    internal sealed class SmashCollector
    {
        internal const float Window = 10f;          // seconds a smash's drops are looked for
        internal const float CreatureWindow = 30f;  // a creature's: its body drops them only when it goes, after a while of its own
        private const int MaxSpots = 128;
        private const float SameSpot = 2f;          // metres: hits closer than this to a spot already noted are that spot
        private const float Reach = 10f;       // metres from the smash (a log drops along its length; a body is knocked a way)
        private const float CarReach = 40f;    // metres from the car, at most
        private const float Every = 0.25f;     // seconds between looks
        private const float FullMessageEvery = 10f;
        private static readonly long Slack = TimeSpan.TicksPerSecond;   // (the spawn time and the hit's time come from different games' clocks)

        private struct Spot
        {
            internal Vector3 Point;
            internal long Ticks;    // when, by the network's time
            internal float Until;   // until when it is looked at, by this game's time
        }

        private readonly FlintstoneCar m_car;
        private readonly List<Spot> m_spots = new List<Spot>();
        private readonly List<ItemDrop> m_take = new List<ItemDrop>();
        private readonly List<ItemDrop> m_taken = new List<ItemDrop>();
        private readonly List<int> m_takenStacks = new List<int>();   // each one's stack before it went in (adding can change it)
        private readonly HashSet<int> m_skip = new HashSet<int>();   // drops that would not go in whole (by instance id): not tried again
        private float m_lookAt, m_fullMessageAt;

        internal SmashCollector(FlintstoneCar car)
        {
            m_car = car;
        }

        private bool On
        {
            get
            {
                VehicleSettings settings = m_car.GetSettings();
                return settings.CollectDrops != null && settings.CollectDrops.Value;
            }
        }

        /// <summary>
        /// Something was smashed (or run over) here: its drops are looked for a while (seconds). A hit on a spot already noted makes it
        /// last longer, and keeps its first hit's time (what that hit dropped since still counts).
        /// </summary>
        internal void Note(Vector3 point, float seconds)
        {
            if (!On || ZNet.instance == null)
            {
                return;
            }
            float until = Time.time + seconds;
            for (int i = 0; i < m_spots.Count; i++)
            {
                Spot spot = m_spots[i];
                if (Time.time <= spot.Until && (spot.Point - point).sqrMagnitude < SameSpot * SameSpot)
                {
                    spot.Until = Mathf.Max(spot.Until, until);
                    m_spots[i] = spot;
                    return;
                }
            }
            if (m_spots.Count >= MaxSpots)
            {
                m_spots.RemoveAt(0);   // (the oldest)
            }
            m_spots.Add(new Spot { Point = point, Ticks = ZNet.instance.GetTime().Ticks, Until = until });
        }

        /// <summary>The owner's, every physics step: now and then, the drops from what it smashed lately picked up into the chest.</summary>
        internal void Tick(ZNetView carView, Container chest)
        {
            if (m_spots.Count == 0 || Time.time < m_lookAt)
            {
                return;
            }
            m_lookAt = Time.time + Every;
            m_spots.RemoveAll(spot => Time.time > spot.Until);
            if (m_spots.Count == 0)
            {
                m_skip.Clear();
            }
            if (m_spots.Count == 0 || !On || chest == null || ZNetScene.instance == null || !carView.IsValid() || !carView.IsOwner())
            {
                return;
            }

            // The drops from those smashes: asked for where they are not this game's yet (taken at a later look)
            m_take.Clear();
            Vector3 carPos = m_car.transform.position;
            foreach (ItemDrop drop in ItemDrop.s_instances)
            {
                // (m_autoPickup: off for what this player dropped themselves, as for their own pickup)
                if (drop == null || drop.m_nview == null || !drop.m_nview.IsValid() || !drop.m_autoPickup || drop.IsPiece()
                    || drop.m_itemData.m_shared.m_questItem || m_skip.Contains(drop.GetInstanceID())
                    || (drop.transform.position - carPos).sqrMagnitude > CarReach * CarReach
                    || !FromSmash(drop.transform.position, drop.m_nview.GetZDO().GetLong(ZDOVars.s_spawnTime, 0L)))
                {
                    continue;
                }
                if (drop.CanPickup())
                {
                    m_take.Add(drop);
                }
                else
                {
                    drop.RequestOwn();
                }
            }
            if (m_take.Count > 0)
            {
                Store(chest);
            }
            m_take.Clear();
        }

        /// <summary>Made after a smash near it (on the flat: a log's drops fall from up its length).</summary>
        private bool FromSmash(Vector3 pos, long spawned)
        {
            if (spawned == 0L)
            {
                return false;   // (no spawn time: not a fresh drop)
            }
            foreach (Spot spot in m_spots)
            {
                if (spawned >= spot.Ticks - Slack && Utils.DistanceXZ(pos, spot.Point) <= Reach)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>The whole stack fits: onto stacks of it with room, and into the free slots within the chest's set size.</summary>
        private static bool Fits(Inventory contents, ItemDrop.ItemData item, int slots)
        {
            int free = Mathf.Max(0, slots - contents.m_inventory.Count);
            return contents.FindFreeStackSpace(item.m_shared.m_name, item.m_worldLevel) + free * item.m_shared.m_maxStackSize >= item.m_stack;
        }

        private void Store(Container chest)
        {
            ZNetView chestView = chest.m_rootObjectOverride != null ? chest.m_rootObjectOverride : chest.GetComponent<ZNetView>();
            if (chestView == null || !chestView.IsValid() || !chestView.IsOwner()
                || chest.IsInUse() || chestView.GetZDO().GetInt(ZDOVars.s_inUse) == 1)
            {
                return;   // (someone has it open: hands off, they stay on the ground for now)
            }
            ZDO chestZdo = chestView.GetZDO();
            Inventory contents = ChestSize.LoadSaved(chest, chestZdo);
            int slots = Mathf.Max(1, chest.m_width) * Mathf.Max(1, chest.m_height);   // (its set size: a chest kept bigger to hold what it has gets no more)
            Dictionary<string, int> added = new Dictionary<string, int>();
            Dictionary<string, Sprite> icons = new Dictionary<string, Sprite>();
            bool full = false;
            m_taken.Clear();
            m_takenStacks.Clear();
            foreach (ItemDrop drop in m_take)
            {
                drop.Load();   // (its stack, quality and so on, as its owner saved them)
                ItemDrop.ItemData item = drop.m_itemData;
                string name = item.m_shared.m_name;
                int stack = item.m_stack;
                if (!Fits(contents, item, slots))
                {
                    full = true;
                    continue;
                }
                if (!contents.AddItem(item))
                {
                    // Part of it may have gone onto a stack before the rest found no room (a stack of another quality the room check
                    // counted): nothing is written and nothing taken this time, and this drop is left out of the next tries. Adding
                    // also changes the stack of what goes in partly onto stacks: each drop's put back as its owner has it.
                    item.m_stack = stack;
                    for (int i = 0; i < m_taken.Count; i++)
                    {
                        m_taken[i].m_itemData.m_stack = m_takenStacks[i];
                    }
                    m_skip.Add(drop.GetInstanceID());
                    m_taken.Clear();
                    m_takenStacks.Clear();
                    return;
                }
                m_taken.Add(drop);
                m_takenStacks.Add(stack);
                added[name] = (added.TryGetValue(name, out int had) ? had : 0) + stack;
                if (!icons.ContainsKey(name))
                {
                    icons[name] = item.GetIcon();
                }
            }
            if (m_taken.Count > 0)
            {
                // The chest first, then the drops: if anything went wrong between, they would be on the ground still, not lost
                ZPackage package = new ZPackage();
                contents.Save(package);
                chestZdo.Set(ZDOVars.s_items, package.GetArray());
                foreach (ItemDrop drop in m_taken)
                {
                    ZNetScene.instance.Destroy(drop.gameObject);
                }
            }
            m_taken.Clear();
            m_takenStacks.Clear();

            Player me = Player.m_localPlayer;
            if (me == null || FlintstoneCar.SatIn(me) != m_car)
            {
                return;
            }
            foreach (KeyValuePair<string, int> entry in added)
            {
                me.Message(MessageHud.MessageType.TopLeft, "$msg_added " + entry.Key, entry.Value, icons[entry.Key]);
            }
            if (full && Time.time >= m_fullMessageAt)
            {
                m_fullMessageAt = Time.time + FullMessageEvery;
                me.Message(MessageHud.MessageType.Center, "$ydd_chest: $msg_noroom");
            }
        }
    }
}
