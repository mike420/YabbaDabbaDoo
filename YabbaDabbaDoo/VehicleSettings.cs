using BepInEx.Configuration;

namespace YabbaDabbaDoo
{
    /// <summary>
    /// The driving and building settings of one kind of vehicle, each in a section of its own: the car's (Two Seat Car), the one-seat
    /// car's (Single Seat Car), the 4x4's (4x4), the bike's (Bike) or the airship's (Airship). Each vehicle reads its own; the keys, volumes, speedometer
    /// and controls message are shared (see MainConfig).
    /// </summary>
    internal sealed class VehicleSettings
    {
        internal string What;          // "car", "one-seat car" or "bike", for the log
        internal string DefaultCost;   // what it costs if the Cost setting can't be read at all
        // (SlideGrip: the handbrake's grip. The bike has none: its jump key pulls a wheelie. Smash and SmashSpeed: the bike has none
        // either, it smashes nothing; it can still run creatures over, from 3 m/s. DriveOnWater: the bike has none, it never does.
        // The one-seat car has the handbrake, but like the bike no DriveOnWater, Smash or SmashSpeed.)

        internal ConfigEntry<float> CruiseSpeed, RunSpeed, ReverseSpeed, Acceleration, HillPower, Coasting, TurnRate, TurnInPlace, Grip, SlideGrip;
        internal ConfigEntry<bool> Smash, DriveOnWater;
        internal ConfigEntry<float> SmashSpeed;
        internal ConfigEntry<bool> SmashCreatures, AllowMoving;
        internal ConfigEntry<string> Cost, Station, HornSound;
        // What it runs on (an item prefab name, or None), how many it holds, and how far it goes on each
        internal ConfigEntry<string> FuelItem;
        internal ConfigEntry<int> FuelCapacity;
        internal ConfigEntry<float> FuelDistance;
        internal ConfigEntry<bool> RefuelFromChest;   // the cars and the airship: it tops its tank up from its own chest (the bike has no chest)
        internal ConfigEntry<bool> CollectDrops;   // the cars: what they smash or run over is picked up into their chest (see SmashCollector)
        internal ConfigEntry<int> ChestWidth, ChestHeight;   // the cars and the airship: their chest's size in slots (see ChestSize)
        internal ConfigEntry<float> HeadlightRange, HeadlightAngle;   // the headlights' spot lights: how far they reach, how wide their beam
        internal ConfigEntry<float> ClimbSpeed, DescendSpeed;   // the airship: how fast it goes up and down (it also uses CruiseSpeed, RunSpeed, Acceleration, TurnRate, Cost, Station, the fuel and the chest's)
    }
}
