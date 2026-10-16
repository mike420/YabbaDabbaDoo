using System;
using System.Reflection;
using BepInEx.Bootstrap;
using HarmonyLib;
using YabbaDabbaDoo.Vehicles;

namespace YabbaDabbaDoo.Patches
{
    /// <summary>
    /// Easy Relocate (ModdedWolf.EasyRelocate) moves any built piece with U, the car's own move key too. With it installed:
    /// <list type="bullet">
    /// <item>it leaves the car alone (no hint on it, no grabbing it): the car is moved by its own move tool, which knows to keep its
    /// physics and the people in it right;</item>
    /// <item>the key press that starts, puts down or cancels one of the two doesn't also start the other.</item>
    /// </list>
    /// Patched by hand, only when it is there (the car's plugin loads after it).
    /// </summary>
    internal static class EasyRelocateCompat
    {
        internal const string Guid = "ModdedWolf.EasyRelocate";

        private static Func<bool> s_busy;

        /// <summary>Easy Relocate is moving something, or has only just put it down or cancelled it.</summary>
        internal static bool Busy
        {
            get
            {
                try
                {
                    return s_busy != null && s_busy();
                }
                catch
                {
                    s_busy = null;
                    return false;
                }
            }
        }

        internal static void Apply(Harmony harmony)
        {
            if (!Chainloader.PluginInfos.TryGetValue(Guid, out BepInEx.PluginInfo info) || info.Instance == null)
            {
                return;
            }
            try
            {
                Assembly assembly = info.Instance.GetType().Assembly;
                Type utils = assembly.GetType("EasyRelocate.RelocateUtils");
                Type controller = assembly.GetType("EasyRelocate.RelocateController");
                const BindingFlags any = BindingFlags.Public | BindingFlags.NonPublic;

                MethodInfo relocatable = utils?.GetMethod("IsRelocatablePiece", any | BindingFlags.Static);
                MethodInfo begin = controller?.GetMethod("TryBeginRelocate", any | BindingFlags.Instance);
                MethodInfo busy = controller?.GetProperty("ShouldSuppressCombatInput", any | BindingFlags.Static)?.GetGetMethod(true);

                if (relocatable != null)
                {
                    harmony.Patch(relocatable, postfix: new HarmonyMethod(typeof(EasyRelocateCompat), nameof(NotTheCar)));
                }
                if (begin != null)
                {
                    harmony.Patch(begin, prefix: new HarmonyMethod(typeof(EasyRelocateCompat), nameof(NotWhileMovingCar)));
                }
                if (busy != null && busy.ReturnType == typeof(bool))
                {
                    s_busy = (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), busy);
                }
                if (relocatable == null || begin == null || s_busy == null)
                {
                    Jotunn.Logger.LogWarning("[YabbaDabbaDoo] Easy Relocate " + info.Metadata.Version + " has changed: it may also pick up the car.");
                }
                else
                {
                    Jotunn.Logger.LogInfo("[YabbaDabbaDoo] Easy Relocate found: it leaves the car to its own move key.");
                }
            }
            catch (Exception ex)
            {
                Jotunn.Logger.LogWarning("[YabbaDabbaDoo] Could not make Easy Relocate leave the car alone: " + ex.Message);
            }
        }

        private static void NotTheCar(Piece piece, ref bool __result)
        {
            if (__result && piece != null && piece.GetComponent<FlintstoneCar>() != null)
            {
                __result = false;
            }
        }

        private static bool NotWhileMovingCar() => !CarMover.QuietCombat;
    }
}
