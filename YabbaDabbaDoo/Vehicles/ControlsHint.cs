using TMPro;
using UnityEngine;

namespace YabbaDabbaDoo.Vehicles
{
    /// <summary>
    /// The driving controls, in the game's top-left message, held there for as long as the settings say (the game's own messages start
    /// fading as soon as they show, gone in 4 seconds). Let go early if another message takes its place or the driver gets out.
    /// </summary>
    internal static class ControlsHint
    {
        private const float FadeOut = 2f;   // seconds it takes to fade once its time is up
        private const float WaitForTurn = 5f;   // seconds it may wait behind other messages before it shows at all

        private static string s_text;
        private static float s_until = -1f;
        private static float s_queuedAt;
        private static bool s_showing;

        /// <param name="text">The vehicle's own controls (the car's, or the bike's).</param>
        internal static void Show(Player player, string text)
        {
            if (!MainConfig.showControls.Value || player == null)
            {
                return;
            }
            s_text = Localization.instance.Localize(text);
            s_queuedAt = Time.time;
            s_until = -1f;
            s_showing = false;
            player.Message(MessageHud.MessageType.TopLeft, s_text);
        }

        /// <summary>Every frame, from the plugin.</summary>
        internal static void Tick()
        {
            if (s_text == null || MessageHud.instance == null)
            {
                return;
            }
            TMP_Text shown = MessageHud.instance.m_messageText;
            bool ours = shown != null && shown.text == s_text;
            if (!s_showing)
            {
                if (ours)
                {
                    s_showing = true;   // its turn came (messages show one at a time): its time starts now
                    s_until = Time.time + MainConfig.controlsTime.Value;
                }
                else if (Time.time - s_queuedAt > WaitForTurn)
                {
                    s_text = null;
                }
                return;
            }

            Player me = Player.m_localPlayer;
            bool driving = me != null && (me.GetDoodadController() is FlintstoneCar || me.GetDoodadController() is FlintstoneAirship);
            if (!ours)
            {
                s_text = null;   // another message took its place
            }
            else if (!driving || Time.time > s_until - FadeOut)
            {
                shown.CrossFadeAlpha(0f, FadeOut, ignoreTimeScale: true);
                s_text = null;
            }
            else
            {
                shown.CrossFadeAlpha(1f, 0f, ignoreTimeScale: true);   // (cuts short the game's fade, every frame)
            }
        }
    }
}
