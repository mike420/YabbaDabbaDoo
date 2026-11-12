using UnityEngine;

namespace YabbaDabbaDoo.Vehicles
{
    /// <summary>
    /// Where the worn glider sits on the spine bone the game hangs it from: its position, turn and size in that bone's own space.
    /// Set by hand, in game, and built in here.
    /// </summary>
    internal static class GliderFit
    {
        private static readonly Vector3 Position = new Vector3(-0.0492f, -1.2652f, 0.5064f);   // metres
        private static readonly Vector3 Euler = new Vector3(340f, 3.2f, 356.6f);               // degrees
        private const float Scale = 0.8835f;

        /// <summary>Puts a worn glider's mount where it goes.</summary>
        internal static void Apply(Transform mount)
        {
            mount.localPosition = Position;
            mount.localRotation = Quaternion.Euler(Euler);
            mount.localScale = Vector3.one * Scale;
        }
    }
}
