using HarmonyLib;
using YabbaDabbaDoo.Vehicles;

namespace YabbaDabbaDoo.Patches
{
    /// <summary>While the car is being moved the scroll wheel turns it, so the camera doesn't zoom with it.</summary>
    [HarmonyPatch(typeof(ZInput), nameof(ZInput.GetMouseScrollWheel))]
    internal static class ZInput_GetMouseScrollWheel_Patch
    {
        private static void Postfix(ref float __result)
        {
            if (CarMover.ScrollTaken)
            {
                __result = 0f;
            }
        }
    }

    /// <summary>
    /// While the car is being moved (and just after), attack puts it down and block leaves it: neither swings or raises anything.
    /// At the wheel, jump is the handbrake: it doesn't get the driver out. Flying the airship, jump and crouch climb and come down.
    /// </summary>
    [HarmonyPatch(typeof(Player), nameof(Player.SetControls))]
    internal static class Player_SetControls_Patch
    {
        private static void Prefix(Player __instance, ref bool attack, ref bool attackHold, ref bool secondaryAttack, ref bool secondaryAttackHold,
            ref bool block, ref bool blockHold, ref bool jump, ref bool crouch, ref bool autoRun)
        {
            if (__instance != Player.m_localPlayer)
            {
                return;
            }
            if (__instance.GetDoodadController() is FlintstoneCar)
            {
                jump = false;
            }
            if (__instance.GetDoodadController() is FlintstoneAirship)
            {
                jump = crouch = false;   // (Space climbs and ctrl comes down: neither gets the pilot up)
            }
            if (jump && !GliderFlight.Gliding)
            {
                GliderFlight.NoteJump(__instance);   // (a second jump soon after the first, running, in the glider: lift off)
            }
            if (GliderFlight.Gliding)
            {
                jump = crouch = autoRun = false;   // (space climbs and ctrl dives: not a jump or a crouch; auto-run is off too)
            }
            if (CarMover.QuietCombat)
            {
                attack = attackHold = secondaryAttack = secondaryAttackHold = block = blockHold = false;
            }
        }
    }
}
