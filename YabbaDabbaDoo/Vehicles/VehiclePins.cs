using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;

namespace YabbaDabbaDoo.Vehicles
{
    /// <summary>
    /// A pin on this player's map for each vehicle (the settings in Map Pins choose which), with the vehicle's own hammer icon and name.
    /// The server can turn them off for everyone (Allow Map Pins).
    ///
    /// Each vehicle is found by its saved object (ZDO), so it needs no one nearby: the host and a single-player game know every one, and
    /// a client knows the ones it has been near, where it last saw them. The objects are looked through a slice each frame, the whole
    /// world about once a second; between those passes the pins follow their vehicles every frame. The pins are not saved with the map,
    /// can't be removed by hand, and the one for the vehicle this player sits in is left off (their own marker is there).
    /// </summary>
    internal static class VehiclePins
    {
        private const float PassSeconds = 1f;   // about how long one look through the whole world takes

        private sealed class Kind
        {
            internal string Prefab;
            internal ConfigEntry<bool> Show;
            internal Sprite Icon;
            internal bool IconLooked;
        }

        private static Dictionary<int, Kind> s_kinds;   // by prefab hash
        private static readonly Dictionary<ZDOID, Minimap.PinData> s_pins = new Dictionary<ZDOID, Minimap.PinData>();
        private static readonly List<ZDO> s_found = new List<ZDO>();   // this pass's vehicles so far
        private static readonly List<ZDOID> s_drop = new List<ZDOID>();
        private static Minimap s_map;
        private static int s_sector;

        internal static void Tick()
        {
            Minimap map = Minimap.instance;
            if (!ReferenceEquals(map, s_map))
            {
                s_pins.Clear();   // (they were the old map's, and went with it)
                s_map = map;
                Restart();
            }
            ZDOMan zdos = ZDOMan.instance;
            if (map == null || zdos == null || zdos.m_objectsBySector == null || Player.m_localPlayer == null || !MainConfig.modEnabled.Value
                || !MainConfig.allowPins.Value || !AnyShown())
            {
                RemoveAll();
                return;
            }
            LookUpKinds();
            Scan(zdos);
            Follow(zdos);
        }

        private static bool AnyShown() => MainConfig.pinCar.Value || MainConfig.pinSingle.Value || MainConfig.pinFourByFour.Value || MainConfig.pinBike.Value
            || MainConfig.pinAirship.Value;

        private static void LookUpKinds()
        {
            if (s_kinds == null)
            {
                s_kinds = new Dictionary<int, Kind>();
                AddKind(CarPrefab.PrefabName, MainConfig.pinCar);
                AddKind(CarPrefab.SinglePrefabName, MainConfig.pinSingle);
                AddKind(CarPrefab.FourByFourPrefabName, MainConfig.pinFourByFour);
                AddKind(BikePrefab.PrefabName, MainConfig.pinBike);
                AddKind(AirshipPrefab.PrefabName, MainConfig.pinAirship);
            }
            if (ZNetScene.instance == null)
            {
                return;
            }
            foreach (Kind kind in s_kinds.Values)
            {
                if (!kind.IconLooked)
                {
                    GameObject prefab = ZNetScene.instance.GetPrefab(kind.Prefab);
                    Piece piece = prefab != null ? prefab.GetComponent<Piece>() : null;
                    kind.Icon = piece != null ? piece.m_icon : null;
                    kind.IconLooked = prefab != null;   // (not registered yet: looked for again)
                }
            }
        }

        private static void AddKind(string prefab, ConfigEntry<bool> show) => s_kinds[prefab.GetStableHashCode()] = new Kind { Prefab = prefab, Show = show };

        /// <summary>This frame's slice of the world's objects looked through; at the end of a pass, pins added for what it found.</summary>
        private static void Scan(ZDOMan zdos)
        {
            List<ZDO>[] sectors = zdos.m_objectsBySector;
            int step = Mathf.Max(256, Mathf.CeilToInt(sectors.Length * Time.unscaledDeltaTime / PassSeconds));
            int end = Mathf.Min(sectors.Length, s_sector + step);
            for (; s_sector < end; s_sector++)
            {
                List<ZDO> list = sectors[s_sector];
                if (list == null)
                {
                    continue;
                }
                foreach (ZDO zdo in list)
                {
                    if (s_kinds.ContainsKey(zdo.GetPrefab()))
                    {
                        s_found.Add(zdo);
                    }
                }
            }
            if (s_sector >= sectors.Length)
            {
                Apply();
                Restart();
            }
        }

        /// <summary>
        /// The end of a pass: a pin added for each vehicle it found that should have one. It only adds: a vehicle driven from a sector
        /// the pass had not reached into one it had is missed for that pass, and its pin must not blink off for it. Follow, every
        /// frame, takes off the ones that should go.
        /// </summary>
        private static void Apply()
        {
            long me = Player.m_localPlayer.GetPlayerID();
            ZDOID riding = Riding();
            foreach (ZDO zdo in s_found)
            {
                if (s_pins.ContainsKey(zdo.m_uid) || !Wanted(zdo, riding, me, out Kind kind))
                {
                    continue;   // (also a vehicle found twice, driven the other way across a sector line)
                }
                Minimap.PinData pin = s_map.AddPin(zdo.GetPosition(), Minimap.PinType.None, Localization.instance.Localize("$piece_" + kind.Prefab), save: false, isChecked: false);
                pin.m_icon = kind.Icon != null ? kind.Icon : s_map.GetSprite(Minimap.PinType.Icon3);   // (None has no icon of its own)
                s_pins[zdo.m_uid] = pin;
            }
        }

        /// <summary>
        /// Every frame: the pins moved with their vehicles, and taken off for any that is gone (destroyed), turned off in the settings,
        /// not built by this player with Only Ones I Built on, or that this player sits in, and any the map itself let go of.
        /// </summary>
        private static void Follow(ZDOMan zdos)
        {
            if (s_pins.Count == 0)
            {
                return;
            }
            long me = Player.m_localPlayer.GetPlayerID();
            ZDOID riding = Riding();
            bool moved = false;
            s_drop.Clear();
            foreach (KeyValuePair<ZDOID, Minimap.PinData> pair in s_pins)
            {
                ZDO zdo = zdos.GetZDO(pair.Key);
                // (the map clears all its pins when a character's map is loaded: ours with them, added again at the next pass)
                if (zdo == null || !Wanted(zdo, riding, me, out _) || !s_map.m_pins.Contains(pair.Value))
                {
                    s_drop.Add(pair.Key);
                    continue;
                }
                Vector3 pos = zdo.GetPosition();
                if (pair.Value.m_pos != pos)
                {
                    pair.Value.m_pos = pos;
                    moved = true;
                }
            }
            Drop();
            if (moved)
            {
                s_map.m_pinUpdateRequired = true;   // (the map only places its pins again when something asks it to)
            }
        }

        /// <summary>The vehicle should have a pin: still there, its kind shown, built by this player if only theirs are, and not ridden by them.</summary>
        private static bool Wanted(ZDO zdo, ZDOID riding, long me, out Kind kind)
        {
            kind = null;
            return zdo.IsValid() && zdo.m_uid != riding && s_kinds.TryGetValue(zdo.GetPrefab(), out kind) && kind.Show.Value
                && (!MainConfig.pinsOnlyMine.Value || zdo.GetLong(ZDOVars.s_creator) == me);
        }

        /// <summary>The vehicle this player sits in: a car's seat, or the airship's (the captain's or a passenger's).</summary>
        private static ZDOID Riding()
        {
            Player me = Player.m_localPlayer;
            Component vehicle = FlintstoneCar.SatIn(me);
            if (vehicle == null && me.IsAttached() && me.m_attachPoint != null)
            {
                vehicle = me.m_attachPoint.GetComponentInParent<FlintstoneAirship>();
            }
            ZNetView view = vehicle != null ? vehicle.GetComponent<ZNetView>() : null;
            return view != null && view.IsValid() ? view.GetZDO().m_uid : ZDOID.None;
        }

        private static void Drop()
        {
            foreach (ZDOID id in s_drop)
            {
                if (s_map != null)
                {
                    s_map.RemovePin(s_pins[id]);
                }
                s_pins.Remove(id);
            }
            s_drop.Clear();
        }

        private static void RemoveAll()
        {
            if (s_pins.Count > 0)
            {
                s_drop.Clear();
                s_drop.AddRange(s_pins.Keys);
                Drop();
            }
            Restart();
        }

        private static void Restart()
        {
            s_sector = 0;
            s_found.Clear();
        }
    }
}
