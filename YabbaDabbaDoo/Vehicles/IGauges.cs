namespace YabbaDabbaDoo.Vehicles
{
    /// <summary>What the speedometer and the fuel gauge read from the vehicle being driven: the cars, the bike and the airship.</summary>
    internal interface IGauges
    {
        /// <summary>How fast it is going along its nose, in metres per second (negative backing up).</summary>
        float Speed { get; }

        float CruiseSpeed { get; }

        float TopSpeed { get; }

        /// <summary>The item it runs on; null if it needs none.</summary>
        ItemDrop FuelItem { get; }

        /// <summary>How many of its fuel item it holds when full.</summary>
        int FuelCapacity { get; }

        /// <summary>How much fuel is in it, in items.</summary>
        float Fuel { get; }
    }
}
