using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using BepInEx;
using BepInEx.Configuration;
using UnityEngine;
using Jotunn.Configs;
using Jotunn.Extensions;

namespace YabbaDabbaDoo
{
    internal class MainConfig
    {
        internal const string DefaultCost = "Wood:20, Stone:20, LeatherScraps:6, Iron:4";
        internal const string DefaultBikeCost = "Wood:8, Stone:10, Iron:2";
        internal const string DefaultGliderCost = "Wood:10, LeatherScraps:10, Resin:5";
        internal const string DefaultSingleCost = "Wood:14, Stone:14, LeatherScraps:4, Iron:3";
        internal const string DefaultFourByFourCost = "Wood:30, Stone:30, LeatherScraps:8, Iron:8";
        internal const string DefaultAirshipCost = "Wood:30, LeatherScraps:20, Iron:2";

        public static ConfigEntry<string> GliderCost, GliderStation;
        public static ConfigEntry<float> GliderCruiseSpeed, GliderMaxSpeed;
        public static ConfigEntry<bool> modEnabled;
        public static ConfigEntry<bool> showControls;
        public static ConfigEntry<float> controlsTime;
        public static ConfigEntry<bool> bikeCameraLean;
        public static ConfigEntry<bool> debugLogging;
        public static ConfigEntry<float> engineVolume;
        public static ConfigEntry<KeyboardShortcut> hornKey;
        public static ConfigEntry<float> hornVolume;
        public static ConfigEntry<float> reverseBeepVolume;
        public static ConfigEntry<bool> speedometer;
        public static ConfigEntry<bool> speedometerKmh;
        public static ConfigEntry<float> speedometerScale;
        public static ConfigEntry<float> speedometerOffset;
        public static ConfigEntry<float> cruiseSpeed;
        public static ConfigEntry<float> runSpeed;
        public static ConfigEntry<float> reverseSpeed;
        public static ConfigEntry<float> acceleration;
        public static ConfigEntry<float> hillPower;
        public static ConfigEntry<float> coasting;
        public static ConfigEntry<float> turnRate;
        public static ConfigEntry<float> turnInPlace;
        public static ConfigEntry<float> grip;
        public static ConfigEntry<float> slideGrip;
        public static ConfigEntry<string> buildCost;
        public static ConfigEntry<string> craftingStation;
        public static ConfigEntry<bool> smashEnabled;
        public static ConfigEntry<float> smashSpeed;
        public static ConfigEntry<bool> smashCreatures;
        public static ConfigEntry<bool> driveOnWater;
        public static ConfigEntry<bool> allowMoving;
        public static ConfigEntry<KeyboardShortcut> moveKey;
        public static ConfigEntry<bool> allowPins, pinCar, pinSingle, pinFourByFour, pinBike, pinAirship, pinsOnlyMine;

        /// <summary>Each vehicle's own driving (or flying) and building settings: the car's, the one-seat car's, the bike's, the 4x4's and the airship's.</summary>
        internal static VehicleSettings Car, Single, Bike, FourByFour, Airship;

        public static void InitConfigs(ConfigFile config)
        {
            modEnabled = config.BindConfigInOrder("General Settings", "Enable Plugin", defaultValue: true, "Enable the YabbaDabbaDoo plugin.\n(Restart required. It is read before connecting to a server, so it is a local setting).\n", synced: false, sectionOrder: true, settingOrder: true);
            engineVolume = config.BindConfigInOrder("General Settings", "Engine Volume", defaultValue: 1f, "How loud the vehicles engine is, from 0 (silent) to 2 (twice as loud). The game's own volume settings apply on top.", synced: false, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(0f, 2f));
            hornKey = config.BindConfigInOrder("General Settings", "Horn Key", defaultValue: new KeyboardShortcut(KeyCode.H), "Hold this key while driving to sound the horn. Everyone nearby hears it.", synced: false, sectionOrder: true, settingOrder: true);
            hornVolume = config.BindConfigInOrder("General Settings", "Horn Volume", defaultValue: 0.5f, "How loud the vehicles horn is, from 0 (silent) to 2 (twice as loud). The game's own volume settings apply on top.", synced: false, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(0f, 2f));
            reverseBeepVolume = config.BindConfigInOrder("General Settings", "Reversing Beep Volume", defaultValue: 0.5f, "How loud the beep is while the vehicle backs up, from 0 (off) to 2 (twice as loud). The game's own volume settings apply on top.", synced: false, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(0f, 2f));

            speedometer = config.BindConfigInOrder("Speedometer", "Show Speedometer", defaultValue: true, "Show a speedometer at the bottom of the screen while you use the vehicles.", synced: false, sectionOrder: true, settingOrder: true);
            speedometerKmh = config.BindConfigInOrder("Speedometer", "Kilometres Per Hour", defaultValue: false, "On: the speedometer reads in km/h. Off: in miles per hour.", synced: false, sectionOrder: true, settingOrder: true);
            speedometerScale = config.BindConfigInOrder("Speedometer", "Size", defaultValue: 1f, "How big the speedometer is. It is sized from the height of your screen, so this is only needed if the default is not to your taste.", synced: false, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(0.4f, 2.5f));
            speedometerOffset = config.BindConfigInOrder("Speedometer", "Height", defaultValue: 0f, "Moves the speedometer up the screen, in pixels (raise it if another mod has put something at the bottom of the screen).", synced: false, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(-200f, 600f));
            moveKey = config.BindConfigInOrder("General Settings", "Move Key", defaultValue: new KeyboardShortcut(KeyCode.U), "Look at the vehicle (with no one using it) and press this key to pick it up and put it down somewhere else: aim where it should go, scroll to turn it, attack to put it down, block or this key again to leave it where it was.", synced: false, sectionOrder: true, settingOrder: true);
            showControls = config.BindConfigInOrder("General Settings", "Show Controls", defaultValue: true, "Show the driving controls each time you take the driver's seat.", synced: false, sectionOrder: true, settingOrder: true);
            controlsTime = config.BindConfigInOrder("General Settings", "Controls Time", defaultValue: 12f, "How many seconds the driving controls stay on screen (the last two fading out). They go sooner if you get out or another message takes their place.", synced: false, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(4f, 60f));
            bikeCameraLean = config.BindConfigInOrder("General Settings", "Lean Camera On Bike", defaultValue: true, "On: with the game's camera tilt turned on, the camera leans with the bike in a turn. Off: it stays level while you ride the bike (the bike and rider still lean).", synced: false, sectionOrder: true, settingOrder: true);
            debugLogging = config.BindConfigInOrder("General Settings", "Debug Logging", defaultValue: false, "On: each airship near you writes what this game knows of it (who runs it, where it is, how it is moving and turning) to the BepInEx log once a second. For tracking down problems; leave it off otherwise.", synced: false, sectionOrder: true, settingOrder: true);

            // The bike's: all of its own, in a section of its own
            Bike = new VehicleSettings { What = "bike", DefaultCost = DefaultBikeCost };
            Bike.CruiseSpeed = config.BindConfigInOrder("Bike", "Cruise Speed", defaultValue: 7f, "How fast the bike goes holding W, in metres per second (a running player does about 7). Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(2f, 25f));
            Bike.RunSpeed = config.BindConfigInOrder("Bike", "Full Speed", defaultValue: 11f, "How fast the bike goes holding Shift+W, in metres per second. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(2f, 30f));
            Bike.ReverseSpeed = config.BindConfigInOrder("Bike", "Reverse Speed", defaultValue: 3f, "How fast the bike backs up holding S once stopped, in metres per second. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(1f, 10f));
            Bike.Acceleration = config.BindConfigInOrder("Bike", "Acceleration", defaultValue: 5f, "How quickly the bike picks up speed, in metres per second each second. Braking is twice as strong. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(1f, 20f));
            Bike.HillPower = config.BindConfigInOrder("Bike", "Hill Power", defaultValue: 1f, "Extra pull on hills. 0: the slope slows it as plain physics would (it struggles up steep hills). 1: it climbs (and brakes going down) much as it rides on the flat. Above 1: it even speeds up going uphill. Slopes steeper than 45 degrees get less of it, and none past 67. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(0f, 2f));
            Bike.Coasting = config.BindConfigInOrder("Bike", "Coasting", defaultValue: 3f, "How quickly the bike slows down with nothing held, in metres per second each second. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(0.5f, 10f));
            Bike.TurnRate = config.BindConfigInOrder("Bike", "Turn Rate", defaultValue: 70f, "The fastest the bike can turn while moving, in degrees per second. At speed it turns on a wider circle. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(10f, 180f));
            Bike.TurnInPlace = config.BindConfigInOrder("Bike", "Turn On The Spot", defaultValue: 35f, "How fast the bike can turn while standing still, in degrees per second (0: only while moving). Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(0f, 120f));
            Bike.Grip = config.BindConfigInOrder("Bike", "Grip", defaultValue: 6f, "How much the bike holds its line in a turn instead of sliding sideways (higher grips more). Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(0.5f, 10f));
            Bike.SmashCreatures = config.BindConfigInOrder("Bike", "Run Over Creatures", defaultValue: false, "On: creatures smaller than the bike (shorter and narrower than it) in its path are killed when it hits them at 3 metres per second or faster. Players, tamed animals, bosses and anything as big as the bike are never hurt. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true);
            Bike.AllowMoving = config.BindConfigInOrder("Bike", "Allow Moving", defaultValue: true, "On: players can pick the bike up with the move key and put it down somewhere else nearby (not inside a ward they have no access to). Synced from the server.", synced: true, sectionOrder: true, settingOrder: true);
            Bike.Cost = config.BindConfigInOrder("Bike", "Cost", defaultValue: DefaultBikeCost, "What the bike costs to build with the hammer, as Item:Amount pairs separated by commas (item prefab names, e.g. Wood, Stone, Iron). Bikes already built keep what they cost. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true);
            Bike.Station = config.BindConfigInOrder("Bike", "Crafting Station", defaultValue: "Stonecutter", "The crafting station the bike must be built near: Workbench, Forge, Stonecutter, ArtisanTable, BlackForge, GaldrTable, Cauldron, MeadKetill or FoodPreparationTable, a modded station's prefab name, or None to build it anywhere. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true);
            Bike.HornSound = config.BindConfigInOrder("Bike", "Horn Sound", defaultValue: Vehicles.CarSound.BuiltInHorn, "The bike's horn: Built-in (the horn it has always had), or Horn 1 to Horn 6 (the mod's recorded horns). Everyone hears the one the server has. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueList<string>(Vehicles.CarSound.HornChoices));
            Bike.HeadlightRange = config.BindConfigInOrder("Bike", "Headlight Range", defaultValue: 30f, "How far the bike's headlights reach, in metres. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(5f, 100f));
            Bike.HeadlightAngle = config.BindConfigInOrder("Bike", "Headlight Spot Angle", defaultValue: 30f, "How wide the bike's headlight beams are, in degrees. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(10f, 120f));
            Bike.FuelItem = config.BindConfigInOrder("Bike", "Fuel Item", defaultValue: "Resin", "What the bike runs on: an item's prefab name (e.g. Resin, Coal, SurtlingCore, BlackCore), or None to drive it without fuel. Add it with Shift+E on the bike, or by using the item on it from the hotbar. Out of fuel, it only rolls and brakes. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true);
            Bike.FuelCapacity = config.BindConfigInOrder("Bike", "Fuel Capacity", defaultValue: 20, "How many of its fuel item the bike holds when full. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<int>(1, 200));
            Bike.FuelDistance = config.BindConfigInOrder("Bike", "Distance Per Fuel", defaultValue: 200f, "How far the bike goes on one of its fuel item, in metres, while you drive it (coasting and standing still use none). Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(10f, 10000f));

            // The one-seat car's: all of its own too, in a section of its own. Like the bike it never drives on water and smashes nothing.
            Single = new VehicleSettings { What = "one-seat car", DefaultCost = DefaultSingleCost };
            Single.CruiseSpeed = config.BindConfigInOrder("Single Seat Car", "Cruise Speed", defaultValue: 8f, "How fast the one-seat car goes holding W, in metres per second (a running player does about 7). Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(2f, 25f));
            Single.RunSpeed = config.BindConfigInOrder("Single Seat Car", "Full Speed", defaultValue: 13f, "How fast the one-seat car goes holding Shift+W, in metres per second. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(2f, 30f));
            Single.ReverseSpeed = config.BindConfigInOrder("Single Seat Car", "Reverse Speed", defaultValue: 4f, "How fast the one-seat car backs up holding S once stopped, in metres per second. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(1f, 10f));
            Single.Acceleration = config.BindConfigInOrder("Single Seat Car", "Acceleration", defaultValue: 5f, "How quickly the one-seat car picks up speed, in metres per second each second. Braking is twice as strong. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(1f, 20f));
            Single.HillPower = config.BindConfigInOrder("Single Seat Car", "Hill Power", defaultValue: 1f, "Extra pull on hills. 0: the slope slows it as plain physics would (it struggles up steep hills). 1: it climbs (and brakes going down) much as it drives on the flat. Above 1: it even speeds up going uphill. Slopes steeper than 45 degrees get less of it, and none past 67. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(0f, 2f));
            Single.Coasting = config.BindConfigInOrder("Single Seat Car", "Coasting", defaultValue: 3f, "How quickly the one-seat car slows down with nothing held, in metres per second each second. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(0.5f, 10f));
            Single.TurnRate = config.BindConfigInOrder("Single Seat Car", "Turn Rate", defaultValue: 70f, "The fastest the one-seat car can turn while moving, in degrees per second. At speed it turns on a wider circle. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(10f, 180f));
            Single.TurnInPlace = config.BindConfigInOrder("Single Seat Car", "Turn On The Spot", defaultValue: 35f, "How fast the one-seat car can turn while standing still, in degrees per second (0: only while moving). Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(0f, 120f));
            Single.Grip = config.BindConfigInOrder("Single Seat Car", "Grip", defaultValue: 6f, "How much the one-seat car holds its line in a turn instead of sliding sideways (higher grips more). Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(0.5f, 10f));
            Single.SlideGrip = config.BindConfigInOrder("Single Seat Car", "Handbrake Grip", defaultValue: 1f, "How much the one-seat car still holds its line while it slides on the handbrake (Jump, Space by default) at speed. Lower slides further; as high as Grip and it hardly slides at all. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(0.1f, 10f));
            Single.SmashCreatures = config.BindConfigInOrder("Single Seat Car", "Run Over Creatures", defaultValue: false, "On: creatures smaller than the one-seat car (shorter and narrower than it) in its path are killed when it hits them at 3 metres per second or faster. Players, tamed animals, bosses and anything as big as the car are never hurt. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true);
            Single.AllowMoving = config.BindConfigInOrder("Single Seat Car", "Allow Moving", defaultValue: true, "On: players can pick the one-seat car up with the move key and put it down somewhere else nearby (not inside a ward they have no access to). Synced from the server.", synced: true, sectionOrder: true, settingOrder: true);
            Single.Cost = config.BindConfigInOrder("Single Seat Car", "Cost", defaultValue: DefaultSingleCost, "What the one-seat car costs to build with the hammer, as Item:Amount pairs separated by commas (item prefab names, e.g. Wood, Stone, FineWood). Cars already built keep what they cost. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true);
            Single.Station = config.BindConfigInOrder("Single Seat Car", "Crafting Station", defaultValue: "Forge", "The crafting station the one-seat car must be built near: Workbench, Forge, Stonecutter, ArtisanTable, BlackForge, GaldrTable, Cauldron, MeadKetill or FoodPreparationTable, a modded station's prefab name, or None to build it anywhere. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true);
            Single.HornSound = config.BindConfigInOrder("Single Seat Car", "Horn Sound", defaultValue: Vehicles.CarSound.BuiltInHorn, "The one-seat car's horn: Built-in (the horn it has always had), or Horn 1 to Horn 6 (the mod's recorded horns). Everyone hears the one the server has. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueList<string>(Vehicles.CarSound.HornChoices));
            Single.HeadlightRange = config.BindConfigInOrder("Single Seat Car", "Headlight Range", defaultValue: 30f, "How far the one-seat car's headlights reach, in metres. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(5f, 100f));
            Single.HeadlightAngle = config.BindConfigInOrder("Single Seat Car", "Headlight Spot Angle", defaultValue: 30f, "How wide the one-seat car's headlight beams are, in degrees. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(10f, 120f));
            Single.FuelItem = config.BindConfigInOrder("Single Seat Car", "Fuel Item", defaultValue: "SurtlingCore", "What the one-seat car runs on: an item's prefab name (e.g. Resin, Coal, SurtlingCore, BlackCore), or None to drive it without fuel. Add it with Shift+E on the one-seat car, or by using the item on it from the hotbar. Out of fuel, it only rolls and brakes. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true);
            Single.FuelCapacity = config.BindConfigInOrder("Single Seat Car", "Fuel Capacity", defaultValue: 10, "How many of its fuel item the one-seat car holds when full. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<int>(1, 200));
            Single.FuelDistance = config.BindConfigInOrder("Single Seat Car", "Distance Per Fuel", defaultValue: 500f, "How far the one-seat car goes on one of its fuel item, in metres, while you drive it (coasting and standing still use none). Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(10f, 10000f));
            Single.RefuelFromChest = config.BindConfigInOrder("Single Seat Car", "Refuel From Chest", defaultValue: true, "On: the one-seat car tops its tank up by itself from its fuel item kept in its own chest (never while someone has the chest open). Off: only what you add by hand goes in. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true);
            Single.CollectDrops = config.BindConfigInOrder("Single Seat Car", "Collect Smashed Drops", defaultValue: true, "On: what drops from the creatures the one-seat car runs over (with Run Over Creatures on) is picked up into its chest. What doesn't fit stays on the ground, and nothing goes in while someone has the chest open. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true);
            Single.ChestWidth = config.BindConfigInOrder("Single Seat Car", "Chest Width", defaultValue: 6, "How many slots wide the one-seat car's chest is. Items in slots it no longer has move to free ones (the chest grows taller to fit them if it must). Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<int>(1, 8));
            Single.ChestHeight = config.BindConfigInOrder("Single Seat Car", "Chest Height", defaultValue: 2, "How many rows of slots the one-seat car's chest has. Items in rows it no longer has move to free slots (the chest keeps extra rows while it needs them to hold everything). Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<int>(1, 10));

            cruiseSpeed = config.BindConfigInOrder("Two Seat Car", "Cruise Speed", defaultValue: 8f, "How fast the car goes holding W, in metres per second (a running player does about 7). Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(2f, 25f));
            runSpeed = config.BindConfigInOrder("Two Seat Car", "Full Speed", defaultValue: 13f, "How fast the car goes holding Shift+W, in metres per second. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(2f, 30f));
            reverseSpeed = config.BindConfigInOrder("Two Seat Car", "Reverse Speed", defaultValue: 4f, "How fast the car backs up holding S once stopped, in metres per second. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(1f, 10f));
            acceleration = config.BindConfigInOrder("Two Seat Car", "Acceleration", defaultValue: 5f, "How quickly the car picks up speed, in metres per second each second. Braking is twice as strong. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(1f, 20f));
            hillPower = config.BindConfigInOrder("Two Seat Car", "Hill Power", defaultValue: 1f, "Extra pull on hills. 0: the slope slows it as plain physics would (it struggles up steep hills). 1: it climbs (and brakes going down) much as it drives on the flat. Above 1: it even speeds up going uphill. Slopes steeper than 45 degrees get less of it, and none past 67. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(0f, 2f));
            coasting = config.BindConfigInOrder("Two Seat Car", "Coasting", defaultValue: 3f, "How quickly the car slows down with nothing held, in metres per second each second. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(0.5f, 10f));
            turnRate = config.BindConfigInOrder("Two Seat Car", "Turn Rate", defaultValue: 70f, "The fastest the car can turn while moving, in degrees per second. At speed it turns on a wider circle. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(10f, 180f));
            turnInPlace = config.BindConfigInOrder("Two Seat Car", "Turn On The Spot", defaultValue: 35f, "How fast the car can turn while standing still, in degrees per second (0: only while moving). Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(0f, 120f));
            grip = config.BindConfigInOrder("Two Seat Car", "Grip", defaultValue: 6f, "How much the car holds its line in a turn instead of sliding sideways (higher grips more). Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(0.5f, 10f));
            slideGrip = config.BindConfigInOrder("Two Seat Car", "Handbrake Grip", defaultValue: 1f, "How much the car still holds its line while it slides on the handbrake (Jump, Space by default) at speed. Lower slides further; as high as Grip and it hardly slides at all. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(0.1f, 10f));

            driveOnWater = config.BindConfigInOrder("Two Seat Car", "Drive On Water", defaultValue: true, "On: the car floats and can be driven on water (a little slower, and it drifts a little in turns). Off: in deep water it floats but stalls. (The one-seat car and the bike never drive on water.) Synced from the server.", synced: true, sectionOrder: true, settingOrder: true);
            smashEnabled = config.BindConfigInOrder("Two Seat Car", "Smash Trees And Stone", defaultValue: true, "On: the car smashes standing trees, logs, stumps, rocks and bushes in its path (they drop wood and stone as if chopped or mined). Synced from the server.", synced: true, sectionOrder: true, settingOrder: true);
            smashSpeed = config.BindConfigInOrder("Two Seat Car", "Smash Speed", defaultValue: 3f, "How fast the car must be going to smash through, in metres per second. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(0.5f, 20f));
            smashCreatures = config.BindConfigInOrder("Two Seat Car", "Run Over Creatures", defaultValue: false, "On: creatures smaller than the car (shorter and narrower than it) in its path are killed when it hits them at the smash speed or faster. Players, tamed animals, bosses and anything as big as the car are never hurt. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true);
            allowMoving = config.BindConfigInOrder("Two Seat Car", "Allow Moving", defaultValue: true, "On: players can pick the car up with the move key and put it down somewhere else nearby (not inside a ward they have no access to). Synced from the server.", synced: true, sectionOrder: true, settingOrder: true);
            buildCost = config.BindConfigInOrder("Two Seat Car", "Cost", defaultValue: DefaultCost, "What the car costs to build with the hammer, as Item:Amount pairs separated by commas (item prefab names, e.g. Wood, Stone, FineWood). Cars already built keep what they cost. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true);
            craftingStation = config.BindConfigInOrder("Two Seat Car", "Crafting Station", defaultValue: "Forge", "The crafting station the car must be built near: Workbench, Forge, Stonecutter, ArtisanTable, BlackForge, GaldrTable, Cauldron, MeadKetill or FoodPreparationTable, a modded station's prefab name, or None to build it anywhere. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true);
            // The car's driving and building settings, together
            Car = new VehicleSettings
            {
                What = "car", DefaultCost = DefaultCost,
                CruiseSpeed = cruiseSpeed, RunSpeed = runSpeed, ReverseSpeed = reverseSpeed, Acceleration = acceleration, HillPower = hillPower,
                Coasting = coasting, TurnRate = turnRate, TurnInPlace = turnInPlace, Grip = grip, SlideGrip = slideGrip,
                Smash = smashEnabled, SmashSpeed = smashSpeed, SmashCreatures = smashCreatures, AllowMoving = allowMoving, DriveOnWater = driveOnWater,
                Cost = buildCost, Station = craftingStation,
            };
            Car.HornSound = config.BindConfigInOrder("Two Seat Car", "Horn Sound", defaultValue: Vehicles.CarSound.BuiltInHorn, "The car's horn: Built-in (the horn it has always had), or Horn 1 to Horn 6 (the mod's recorded horns). Everyone hears the one the server has. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueList<string>(Vehicles.CarSound.HornChoices));
            Car.HeadlightRange = config.BindConfigInOrder("Two Seat Car", "Headlight Range", defaultValue: 30f, "How far the car's headlights reach, in metres. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(5f, 100f));
            Car.HeadlightAngle = config.BindConfigInOrder("Two Seat Car", "Headlight Spot Angle", defaultValue: 30f, "How wide the car's headlight beams are, in degrees. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(10f, 120f));
            Car.FuelItem = config.BindConfigInOrder("Two Seat Car", "Fuel Item", defaultValue: "BlackCore", "What the car runs on: an item's prefab name (e.g. Resin, Coal, SurtlingCore, BlackCore), or None to drive it without fuel. Add it with Shift+E on the car, or by using the item on it from the hotbar. Out of fuel, it only rolls and brakes. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true);
            Car.FuelCapacity = config.BindConfigInOrder("Two Seat Car", "Fuel Capacity", defaultValue: 5, "How many of its fuel item the car holds when full. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<int>(1, 200));
            Car.FuelDistance = config.BindConfigInOrder("Two Seat Car", "Distance Per Fuel", defaultValue: 1500f, "How far the car goes on one of its fuel item, in metres, while you drive it (coasting and standing still use none). Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(10f, 10000f));
            Car.RefuelFromChest = config.BindConfigInOrder("Two Seat Car", "Refuel From Chest", defaultValue: true, "On: the car tops its tank up by itself from its fuel item kept in its own chest (never while someone has the chest open). Off: only what you add by hand goes in. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true);
            Car.CollectDrops = config.BindConfigInOrder("Two Seat Car", "Collect Smashed Drops", defaultValue: true, "On: what drops from the trees, logs, stumps and stone the car smashes, and the creatures it runs over, is picked up into its chest. What doesn't fit stays on the ground, and nothing goes in while someone has the chest open. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true);
            Car.ChestWidth = config.BindConfigInOrder("Two Seat Car", "Chest Width", defaultValue: 6, "How many slots wide the car's chest is. Items in slots it no longer has move to free ones (the chest grows taller to fit them if it must). Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<int>(1, 8));
            Car.ChestHeight = config.BindConfigInOrder("Two Seat Car", "Chest Height", defaultValue: 4, "How many rows of slots the car's chest has. Items in rows it no longer has move to free slots (the chest keeps extra rows while it needs them to hold everything). Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<int>(1, 10));


            // The 4x4's: its own section too (two seats and a chest like the car; it drives on water and smashes trees and stone)
            FourByFour = new VehicleSettings { What = "4x4", DefaultCost = DefaultFourByFourCost };
            FourByFour.CruiseSpeed = config.BindConfigInOrder("4x4", "Cruise Speed", defaultValue: 8f, "How fast the 4x4 goes holding W, in metres per second (a running player does about 7). Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(2f, 25f));
            FourByFour.RunSpeed = config.BindConfigInOrder("4x4", "Full Speed", defaultValue: 13f, "How fast the 4x4 goes holding Shift+W, in metres per second. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(2f, 30f));
            FourByFour.ReverseSpeed = config.BindConfigInOrder("4x4", "Reverse Speed", defaultValue: 4f, "How fast the 4x4 backs up holding S once stopped, in metres per second. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(1f, 10f));
            FourByFour.Acceleration = config.BindConfigInOrder("4x4", "Acceleration", defaultValue: 5f, "How quickly the 4x4 picks up speed, in metres per second each second. Braking is twice as strong. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(1f, 20f));
            FourByFour.HillPower = config.BindConfigInOrder("4x4", "Hill Power", defaultValue: 1.5f, "Extra pull on hills. 0: the slope slows it as plain physics would (it struggles up steep hills). 1: it climbs (and brakes going down) much as it drives on the flat. Above 1: it even speeds up going uphill. Slopes steeper than 45 degrees get less of it, and none past 67. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(0f, 2f));
            FourByFour.Coasting = config.BindConfigInOrder("4x4", "Coasting", defaultValue: 3f, "How quickly the 4x4 slows down with nothing held, in metres per second each second. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(0.5f, 10f));
            FourByFour.TurnRate = config.BindConfigInOrder("4x4", "Turn Rate", defaultValue: 70f, "The fastest the 4x4 can turn while moving, in degrees per second. At speed it turns on a wider circle. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(10f, 180f));
            FourByFour.TurnInPlace = config.BindConfigInOrder("4x4", "Turn On The Spot", defaultValue: 35f, "How fast the 4x4 can turn while standing still, in degrees per second (0: only while moving). Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(0f, 120f));
            FourByFour.Grip = config.BindConfigInOrder("4x4", "Grip", defaultValue: 8f, "How much the 4x4 holds its line in a turn instead of sliding sideways (higher grips more). Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(0.5f, 10f));
            FourByFour.SlideGrip = config.BindConfigInOrder("4x4", "Handbrake Grip", defaultValue: 1f, "How much the 4x4 still holds its line while it slides on the handbrake (Jump, Space by default) at speed. Lower slides further; as high as Grip and it hardly slides at all. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(0.1f, 10f));
            FourByFour.SmashCreatures = config.BindConfigInOrder("4x4", "Run Over Creatures", defaultValue: false, "On: creatures smaller than the 4x4 (shorter and narrower than it) in its path are killed when it hits them at 3 metres per second or faster. Players, tamed animals, bosses and anything as big as the car are never hurt. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true);
            FourByFour.AllowMoving = config.BindConfigInOrder("4x4", "Allow Moving", defaultValue: true, "On: players can pick the 4x4 up with the move key and put it down somewhere else nearby (not inside a ward they have no access to). Synced from the server.", synced: true, sectionOrder: true, settingOrder: true);
            FourByFour.Cost = config.BindConfigInOrder("4x4", "Cost", defaultValue: DefaultFourByFourCost, "What the 4x4 costs to build with the hammer, as Item:Amount pairs separated by commas (item prefab names, e.g. Wood, Stone, FineWood). Cars already built keep what they cost. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true);
            FourByFour.Station = config.BindConfigInOrder("4x4", "Crafting Station", defaultValue: "Forge", "The crafting station the 4x4 must be built near: Workbench, Forge, Stonecutter, ArtisanTable, BlackForge, GaldrTable, Cauldron, MeadKetill or FoodPreparationTable, a modded station's prefab name, or None to build it anywhere. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true);
            FourByFour.HornSound = config.BindConfigInOrder("4x4", "Horn Sound", defaultValue: Vehicles.CarSound.BuiltInHorn, "The 4x4's horn: Built-in (the horn it has always had), or Horn 1 to Horn 6 (the mod's recorded horns). Everyone hears the one the server has. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueList<string>(Vehicles.CarSound.HornChoices));
            FourByFour.HeadlightRange = config.BindConfigInOrder("4x4", "Headlight Range", defaultValue: 30f, "How far the 4x4's headlights reach, in metres. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(5f, 100f));
            FourByFour.HeadlightAngle = config.BindConfigInOrder("4x4", "Headlight Spot Angle", defaultValue: 30f, "How wide the 4x4's headlight beams are, in degrees. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(10f, 120f));
            FourByFour.FuelItem = config.BindConfigInOrder("4x4", "Fuel Item", defaultValue: "BlackCore", "What the 4x4 runs on: an item's prefab name (e.g. Resin, Coal, SurtlingCore, BlackCore), or None to drive it without fuel. Add it with Shift+E on the 4x4, or by using the item on it from the hotbar. Out of fuel, it only rolls and brakes. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true);
            FourByFour.FuelCapacity = config.BindConfigInOrder("4x4", "Fuel Capacity", defaultValue: 8, "How many of its fuel item the 4x4 holds when full. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<int>(1, 200));
            FourByFour.FuelDistance = config.BindConfigInOrder("4x4", "Distance Per Fuel", defaultValue: 1500f, "How far the 4x4 goes on one of its fuel item, in metres, while you drive it (coasting and standing still use none). Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(10f, 10000f));
            FourByFour.RefuelFromChest = config.BindConfigInOrder("4x4", "Refuel From Chest", defaultValue: true, "On: the 4x4 tops its tank up by itself from its fuel item kept in its own chest (never while someone has the chest open). Off: only what you add by hand goes in. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true);
            FourByFour.CollectDrops = config.BindConfigInOrder("4x4", "Collect Smashed Drops", defaultValue: true, "On: what drops from the trees, logs, stumps and stone the 4x4 smashes, and the creatures it runs over, is picked up into its chest. What doesn't fit stays on the ground, and nothing goes in while someone has the chest open. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true);
            FourByFour.ChestWidth = config.BindConfigInOrder("4x4", "Chest Width", defaultValue: 6, "How many slots wide the 4x4's chest is. Items in slots it no longer has move to free ones (the chest grows taller to fit them if it must). Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<int>(1, 8));
            FourByFour.ChestHeight = config.BindConfigInOrder("4x4", "Chest Height", defaultValue: 4, "How many rows of slots the 4x4's chest has. Items in rows it no longer has move to free slots (the chest keeps extra rows while it needs them to hold everything). Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<int>(1, 10));
            FourByFour.DriveOnWater = config.BindConfigInOrder("4x4", "Drive On Water", defaultValue: true, "On: the 4x4 floats and can be driven on water (a little slower, and it drifts a little in turns). Off: in deep water it floats but stalls. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true);
            FourByFour.Smash = config.BindConfigInOrder("4x4", "Smash Trees And Stone", defaultValue: true, "On: the 4x4 smashes standing trees, logs, stumps, rocks and bushes in its path (they drop wood and stone as if chopped or mined). Synced from the server.", synced: true, sectionOrder: true, settingOrder: true);
            FourByFour.SmashSpeed = config.BindConfigInOrder("4x4", "Smash Speed", defaultValue: 3f, "How fast the 4x4 must be going to smash through, in metres per second. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(0.5f, 20f));


            // The glider (worn on the back): what it takes to craft, read when the game loads
            GliderCost = config.BindConfigInOrder("Glider", "Cost", defaultValue: DefaultGliderCost, "What the glider costs to craft, as Item:Amount pairs separated by commas (item prefab names, e.g. Wood, LeatherScraps, Resin). Read when the game loads. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true);
            GliderStation = config.BindConfigInOrder("Glider", "Crafting Station", defaultValue: "Workbench", "The crafting station the glider is crafted at: Workbench, Forge, Stonecutter, ArtisanTable, BlackForge, GaldrTable, Cauldron, MeadKetill or FoodPreparationTable, a modded station's prefab name, or None to craft it anywhere. Read when the game loads. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true);

            GliderCruiseSpeed = config.BindConfigInOrder("Glider", "Cruise Speed", defaultValue: 12f, "How fast the glider goes with nothing held, in metres per second (it stalls at half of this, and drops its nose to pick the speed back up). Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(8f, 30f));
            GliderMaxSpeed = config.BindConfigInOrder("Glider", "Top Speed", defaultValue: 20f, "The fastest it can go, holding W or diving, in metres per second. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(10f, 50f));

            // The airship: its flying and its cost (the pilot's game flies it, with the server's settings)
            Airship = new VehicleSettings { What = "airship", DefaultCost = DefaultAirshipCost };
            Airship.CruiseSpeed = config.BindConfigInOrder("Airship", "Cruise Speed", defaultValue: 10f, "How fast the airship goes holding W, in metres per second. Let go and it keeps the speed it has; S slows it down to a hover. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(2f, 30f));
            Airship.RunSpeed = config.BindConfigInOrder("Airship", "Top Speed", defaultValue: 18f, "How fast the airship goes holding Shift+W, in metres per second. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(2f, 50f));
            Airship.Acceleration = config.BindConfigInOrder("Airship", "Acceleration", defaultValue: 3f, "How quickly the airship picks up speed, in metres per second each second. Slowing down (S) is a little stronger. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(0.5f, 10f));
            Airship.ClimbSpeed = config.BindConfigInOrder("Airship", "Climb Speed", defaultValue: 5f, "How fast the airship climbs holding Jump (Space), in metres per second. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(1f, 15f));
            Airship.DescendSpeed = config.BindConfigInOrder("Airship", "Descend Speed", defaultValue: 4f, "How fast the airship comes down holding Crouch (left Ctrl), in metres per second. It slows near the ground to land gently. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(1f, 15f));
            Airship.TurnRate = config.BindConfigInOrder("Airship", "Turn Rate", defaultValue: 35f, "How fast the airship turns holding A or D, in degrees per second (the same moving or hovering). Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(5f, 120f));
            Airship.Cost = config.BindConfigInOrder("Airship", "Cost", defaultValue: DefaultAirshipCost, "What the airship costs to build with the hammer, as Item:Amount pairs separated by commas (item prefab names, e.g. Wood, LeatherScraps, Iron). Airships already built keep what they cost. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true);
            Airship.Station = config.BindConfigInOrder("Airship", "Crafting Station", defaultValue: "Workbench", "The crafting station the airship must be built near: Workbench, Forge, Stonecutter, ArtisanTable, BlackForge, GaldrTable, Cauldron, MeadKetill or FoodPreparationTable, a modded station's prefab name, or None to build it anywhere. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true);
            Airship.FuelItem = config.BindConfigInOrder("Airship", "Fuel Item", defaultValue: "BlackCore", "What the airship runs on: an item's prefab name (e.g. Resin, Coal, SurtlingCore, BlackCore), or None to fly it without fuel. Add it with Shift+E on the captain's seat, or by using the item on the seat from the hotbar. Out of fuel, it can't take off, and in the air it sinks gently down and lands. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true);
            Airship.FuelCapacity = config.BindConfigInOrder("Airship", "Fuel Capacity", defaultValue: 5, "How many of its fuel item the airship holds when full. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<int>(1, 200));
            Airship.FuelDistance = config.BindConfigInOrder("Airship", "Distance Per Fuel", defaultValue: 1500f, "How far the airship goes on one of its fuel item, in metres, while you fly it (hovering still uses none). Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<float>(10f, 10000f));
            Airship.RefuelFromChest = config.BindConfigInOrder("Airship", "Refuel From Chest", defaultValue: true, "On: the airship tops its tank up by itself from its fuel item kept in its own chest (never while someone has the chest open). Off: only what you add by hand goes in. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true);
            Airship.ChestWidth = config.BindConfigInOrder("Airship", "Chest Width", defaultValue: 6, "How many slots wide the airship's chest is. Items in slots it no longer has move to free ones (the chest grows taller to fit them if it must). Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<int>(1, 8));
            Airship.ChestHeight = config.BindConfigInOrder("Airship", "Chest Height", defaultValue: 2, "How many rows of slots the airship's chest has. Items in rows it no longer has move to free slots (the chest keeps extra rows while it needs them to hold everything). Synced from the server.", synced: true, sectionOrder: true, settingOrder: true, acceptableValues: new AcceptableValueRange<int>(1, 10));

            // Map pins: where the vehicles are, on this player's map (each player chooses which, if the server allows them at all)
            allowPins = config.BindConfigInOrder("Map Pins", "Allow Map Pins", defaultValue: true, "On: players may show pins on their map where the vehicles are (each chooses which below). Off: no one gets them, whatever their own settings say. Synced from the server.", synced: true, sectionOrder: true, settingOrder: true);
            pinCar = config.BindConfigInOrder("Map Pins", "Two Seat Cars", defaultValue: true, "Show a pin on the map where each two-seat car is. Ones you have been near show where you last saw them (the host or a single-player game knows where all of them are). It is not saved with your map. Only if the server allows map pins.", synced: false, sectionOrder: true, settingOrder: true);
            pinSingle = config.BindConfigInOrder("Map Pins", "Single Seat Cars", defaultValue: true, "Show a pin on the map where each one-seat car is, as for the two-seat cars.", synced: false, sectionOrder: true, settingOrder: true);
            pinFourByFour = config.BindConfigInOrder("Map Pins", "4x4s", defaultValue: true, "Show a pin on the map where each 4x4 is, as for the two-seat cars.", synced: false, sectionOrder: true, settingOrder: true);
            pinBike = config.BindConfigInOrder("Map Pins", "Bikes", defaultValue: true, "Show a pin on the map where each bike is, as for the two-seat cars.", synced: false, sectionOrder: true, settingOrder: true);
            pinAirship = config.BindConfigInOrder("Map Pins", "Airships", defaultValue: true, "Show a pin on the map where each airship is, as for the two-seat cars.", synced: false, sectionOrder: true, settingOrder: true);
            pinsOnlyMine = config.BindConfigInOrder("Map Pins", "Only Ones I Built", defaultValue: false, "On: pins only for the vehicles you built yourself. Off: for everyone's.", synced: false, sectionOrder: true, settingOrder: true);

            CarryOverOldSections(config);

            // Decimal settings rounded (and kept in range) whichever editor sets them
            MagicMike.ModSettings.ConfigRounding.RoundAll(config);
        }

        /// <summary>The sections settings were kept in before, under their new names: the car's were in Driving and Building before 1.0.3.</summary>
        private static readonly Dictionary<string, string[]> OldSections = new Dictionary<string, string[]>
        {
            { "Two Seat Car", new[] { "Driving", "Building" } },
        };

        /// <summary>
        /// Settings left in the file under a section that is no longer used are carried over to where they are now: the car's from
        /// Driving and Building into Two Seat Car, and any section of the same name under another number (the numbers in front of the
        /// section names change whenever a section is added or moved). A setting already changed from its default where it is now keeps
        /// its value. The old entries are then dropped from the file, so it happens once.
        /// </summary>
        private static void CarryOverOldSections(ConfigFile config)
        {
            Dictionary<ConfigDefinition, string> orphans;
            try
            {
                PropertyInfo property = typeof(ConfigFile).GetProperty("OrphanedEntries", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                orphans = property?.GetValue(config) as Dictionary<ConfigDefinition, string>;
            }
            catch (System.Exception e)
            {
                Jotunn.Logger.LogWarning("[YabbaDabbaDoo] Could not look for settings under old section names: " + e.Message);
                return;
            }
            if (orphans == null || orphans.Count == 0)
            {
                return;
            }

            int carried = 0, dropped = 0;
            HashSet<ConfigEntryBase> handled = new HashSet<ConfigEntryBase>();
            bool saveOnSet = config.SaveOnConfigSet;
            config.SaveOnConfigSet = false;
            try
            {
                // An earlier renumbering can leave the same setting under several old numbers; the highest is the latest
                foreach (ConfigDefinition old in orphans.Keys.OrderByDescending(d => SectionNumber(d.Section)).ToList())
                {
                    string oldName = SectionName(old.Section);
                    ConfigEntryBase entry = ((IDictionary<ConfigDefinition, ConfigEntryBase>)config).Values.FirstOrDefault(e => e.Definition.Key == old.Key && e.Definition.Section != old.Section
                        && (SectionName(e.Definition.Section) == oldName || OldSections.TryGetValue(SectionName(e.Definition.Section), out string[] before) && before.Contains(oldName)));
                    if (entry == null)
                    {
                        continue;   // (not one of ours any more: left as it is)
                    }
                    if (handled.Add(entry) && Equals(entry.BoxedValue, entry.DefaultValue))
                    {
                        try
                        {
                            entry.SetSerializedValue(orphans[old]);
                            carried++;
                        }
                        catch (System.Exception e)
                        {
                            Jotunn.Logger.LogWarning("[YabbaDabbaDoo] Could not carry over " + old.Section + " / " + old.Key + ": " + e.Message);
                        }
                    }
                    orphans.Remove(old);
                    dropped++;
                }
            }
            finally
            {
                config.SaveOnConfigSet = saveOnSet;
            }
            if (dropped > 0)
            {
                config.Save();
                Jotunn.Logger.LogInfo("[YabbaDabbaDoo] Carried " + carried + " setting(s) over from old section names in the config file.");
            }
        }

        // A section's name without the number in front ("3 - Driving": Driving)
        private static string SectionName(string section) => Regex.Replace(section ?? "", @"^\d+\s*-\s*", "");

        private static int SectionNumber(string section)
        {
            Match match = Regex.Match(section ?? "", @"^(\d+)\s*-");
            return match.Success ? int.Parse(match.Groups[1].Value) : -1;
        }

        /// <summary>
        /// The shortcut's key is held (and its modifiers, if it has any). BepInEx's own IsPressed/IsDown also refuse whenever any other key
        /// is held, and driving always holds some (W, A, D, Shift): the horn would never sound on the move.
        /// </summary>
        internal static bool Held(KeyboardShortcut shortcut) => shortcut.MainKey != KeyCode.None && UnityInput.Current.GetKey(shortcut.MainKey) && ModifiersHeld(shortcut);

        /// <summary>The shortcut's key went down this frame (with its modifiers held), whatever else is held.</summary>
        internal static bool Pressed(KeyboardShortcut shortcut) => shortcut.MainKey != KeyCode.None && UnityInput.Current.GetKeyDown(shortcut.MainKey) && ModifiersHeld(shortcut);

        private static bool ModifiersHeld(KeyboardShortcut shortcut)
        {
            foreach (KeyCode modifier in shortcut.Modifiers)
            {
                if (!UnityInput.Current.GetKey(modifier))
                {
                    return false;
                }
            }
            return true;
        }

        internal static RequirementConfig[] ParseCost(string text, string fallback)
        {
            List<RequirementConfig> result = new List<RequirementConfig>();
            foreach (string entry in (text ?? "").Split(','))
            {
                string[] parts = entry.Split(':');
                if (parts.Length == 2 && parts[0].Trim().Length > 0 && int.TryParse(parts[1].Trim(), out int amount) && amount > 0)
                {
                    result.Add(new RequirementConfig { Item = parts[0].Trim(), Amount = amount, Recover = true });
                }
                else if (entry.Trim().Length > 0)
                {
                    Jotunn.Logger.LogWarning("[YabbaDabbaDoo] Could not read the cost entry \"" + entry.Trim() + "\" (it should look like Wood:20).");
                }
            }
            return result.Count > 0 || text == fallback ? result.ToArray() : ParseCost(fallback, fallback);
        }
    }
}
