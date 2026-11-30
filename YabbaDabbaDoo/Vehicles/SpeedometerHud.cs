using System;
using UnityEngine;

namespace YabbaDabbaDoo.Vehicles
{
    /// <summary>
    /// A round speedometer at the bottom of the screen while you sit in the car: a dark stone dial in a brass ring, a needle sweeping
    /// 220 degrees, the speed in big figures under the hub, and an amber band over the speeds only Shift reaches. The dial face is
    /// painted once into a texture (again only when the units or the speed settings change); the needle and figures are drawn each frame.
    /// Beside it, while the vehicle runs on fuel, a smaller fuel gauge in the same stone and brass: E to F, red near empty, with the fuel
    /// item's icon and how many are left.
    /// </summary>
    internal static class SpeedometerHud
    {
        private const int FaceSize = 256;
        private const float Sweep = 220f;
        private const float Start = -Sweep * 0.5f;   // degrees from straight up, clockwise: the needle at 0
        private const int MinorsPerMajor = 4;

        private static readonly Color StoneDeep = Hex(0x0A0B0D);
        private static readonly Color Stone = Hex(0x14161A);
        private static readonly Color StoneHi = Hex(0x1F2329);
        private static readonly Color Brass = Hex(0xC9A45C);
        private static readonly Color BrassHi = Hex(0xF2D9A0);
        private static readonly Color BrassDim = Hex(0x6B5630);
        private static readonly Color TextHi = Hex(0xF7F4EE);
        private static readonly Color Muted = Hex(0x9FA0A2);
        private static readonly Color NeedleRed = Hex(0xDD6A57);
        private static readonly Color Amber = Hex(0xE8B25C);
        private static readonly Color LowRed = Hex(0xC4412F);

        private const int FuelFaceSize = 160;
        private const float FuelSweep = 100f;
        private const float FuelStart = -FuelSweep * 0.5f;
        private const float FuelLow = 0.2f;   // of a full tank: the red band, and the figures turn red

        private static IGauges s_car;   // (the car, bike or airship being driven)
        private static float s_shown;
        private static float s_fuelShown = -1f;
        private static Texture2D s_fuelFace;
        private static GUIStyle s_fuelTick, s_fuelCount, s_fuelCountLow;
        private static Texture2D s_face;
        private static string s_faceKey;
        private static bool s_broken;
        private static GUIStyle s_big, s_unit, s_tick;
        private static float s_styledFor = -1f;

        private static bool Kmh => MainConfig.speedometerKmh.Value;

        private static float ToUnits(float metresPerSecond) => metresPerSecond * (Kmh ? 3.6f : 2.23694f);

        /// <summary>Every frame: the car you sit in, and the needle easing toward its speed.</summary>
        internal static void Tick()
        {
            s_car = null;
            if (s_broken || MainConfig.modEnabled == null || !MainConfig.modEnabled.Value)
            {
                return;
            }
            IGauges car = (IGauges)FlintstoneCar.SatIn(Player.m_localPlayer) ?? FlintstoneAirship.Piloted(Player.m_localPlayer);
            if (car == null || !MainConfig.speedometer.Value && car.FuelItem == null)
            {
                s_fuelShown = -1f;
                return;   // (the fuel gauge shows even with the speedometer off)
            }
            s_car = car;
            float target = Mathf.Abs(ToUnits(car.Speed));
            s_shown = Mathf.Lerp(s_shown, target, Mathf.Clamp01(Time.deltaTime * 8f));
            float fuel = car.FuelCapacity > 0 ? Mathf.Clamp01(car.Fuel / car.FuelCapacity) : 0f;
            s_fuelShown = s_fuelShown < 0f ? fuel : Mathf.Lerp(s_fuelShown, fuel, Mathf.Clamp01(Time.deltaTime * 4f));
        }

        /// <summary>Something over the game: the inventory (or a chest, crafting), the main menu, the big map, the console, a text box, the store.</summary>
        private static bool MenuOpen()
        {
            return InventoryGui.IsVisible() || Menu.IsVisible() || Minimap.IsOpen() || Console.IsVisible() || TextInput.IsVisible()
                || StoreGui.IsVisible() || (Hud.instance != null && Hud.InRadial());
        }

        internal static void Draw()
        {
            IGauges car = s_car;
            if (car == null || Event.current.type != EventType.Repaint || Hud.IsUserHidden() || MenuOpen())
            {
                return;
            }
            try
            {
                float radius = Mathf.Max(40f, Screen.height * 0.075f * MainConfig.speedometerScale.Value);
                float cx = Screen.width * 0.5f;
                float cy = Screen.height - Screen.height * 0.035f - MainConfig.speedometerOffset.Value - radius;
                EnsureStyles(radius);
                if (car.FuelItem != null)
                {
                    // To the right of the speedometer, their bottoms level (where the speedometer would be, if it is off)
                    float small = radius * 0.6f;
                    FuelGauge(car, cx + radius + small * 1.15f, cy + radius - small, small);
                }
                if (!MainConfig.speedometer.Value)
                {
                    return;
                }

                float top = ToUnits(car.TopSpeed);
                float cruise = ToUnits(Mathf.Min(car.CruiseSpeed, car.TopSpeed));
                int step = top <= 60f ? 10 : 20;
                int dialMax = Mathf.Max(step * 4, (Mathf.CeilToInt(top / step) + 1) * step);
                if (!EnsureFace(dialMax, step, cruise / dialMax, top / dialMax))
                {
                    return;
                }

                Color before = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, 0.94f);
                GUI.DrawTexture(new Rect(cx - radius, cy - radius, radius * 2f, radius * 2f), s_face);
                GUI.color = before;

                // The figures at the big marks
                for (int value = 0; value <= dialMax; value += step)
                {
                    float a = Angle(value / (float)dialMax) * Mathf.Deg2Rad;
                    float x = cx + Mathf.Sin(a) * radius * 0.56f;
                    float y = cy - Mathf.Cos(a) * radius * 0.56f;
                    Ink(new Rect(x - radius * 0.2f, y - radius * 0.1f, radius * 0.4f, radius * 0.2f), value.ToString(), s_tick);
                }

                Needle(cx, cy, radius, Angle(s_shown / dialMax));

                bool reversing = car.Speed < -0.3f;
                Ink(new Rect(cx - radius * 0.5f, cy + radius * 0.2f, radius, radius * 0.34f), Mathf.RoundToInt(s_shown).ToString(), s_big);
                Ink(new Rect(cx - radius * 0.5f, cy + radius * 0.54f, radius, radius * 0.16f), (Kmh ? "KM/H" : "MPH") + (reversing ? "  R" : ""), s_unit);
            }
            catch (Exception ex)
            {
                Jotunn.Logger.LogWarning("[YabbaDabbaDoo] The speedometer stopped drawing: " + ex);
                s_broken = true;
            }
        }

        /// <summary>The fuel gauge: its face, E and F, the needle, and the fuel item's icon over how many are left (red when low).</summary>
        private static void FuelGauge(IGauges car, float cx, float cy, float radius)
        {
            if (!EnsureFuelFace())
            {
                return;
            }
            Color before = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, 0.94f);
            GUI.DrawTexture(new Rect(cx - radius, cy - radius, radius * 2f, radius * 2f), s_fuelFace);
            GUI.color = before;

            for (int end = 0; end < 2; end++)
            {
                float a = FuelAngle(end) * Mathf.Deg2Rad;
                float x = cx + Mathf.Sin(a) * radius * 0.52f;
                float y = cy - Mathf.Cos(a) * radius * 0.52f;
                Ink(new Rect(x - radius * 0.2f, y - radius * 0.12f, radius * 0.4f, radius * 0.24f), end == 0 ? "E" : "F", s_fuelTick);
            }

            Sprite icon = car.FuelItem.m_itemData.GetIcon();
            if (icon != null && icon.texture != null)
            {
                Rect area = icon.textureRect;
                Rect uv = new Rect(area.x / icon.texture.width, area.y / icon.texture.height, area.width / icon.texture.width, area.height / icon.texture.height);
                float size = radius * 0.46f;
                GUI.DrawTextureWithTexCoords(new Rect(cx - size * 0.5f, cy + radius * 0.14f, size, size), icon.texture, uv);
            }

            Needle(cx, cy, radius, FuelAngle(s_fuelShown));

            float fuel = car.Fuel;
            bool low = car.FuelCapacity > 0 && fuel < car.FuelCapacity * FuelLow;
            string count = (fuel > 0f && fuel < 1f ? fuel.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) : Mathf.CeilToInt(fuel).ToString()) + "/" + car.FuelCapacity;
            Ink(new Rect(cx - radius * 0.6f, cy + radius * 0.6f, radius * 1.2f, radius * 0.26f), count, low ? s_fuelCountLow : s_fuelCount);
        }

        // Degrees from straight up, clockwise, for a fraction of a full tank
        private static float FuelAngle(float fraction) => FuelStart + FuelSweep * Mathf.Clamp01(float.IsNaN(fraction) ? 0f : fraction);

        internal static void Release()
        {
            if (s_face != null)
            {
                UnityEngine.Object.Destroy(s_face);
            }
            if (s_fuelFace != null)
            {
                UnityEngine.Object.Destroy(s_fuelFace);
            }
            s_fuelFace = null;
            s_fuelShown = -1f;
            s_face = null;
            s_faceKey = null;
            s_car = null;
            s_shown = 0f;
        }

        // Degrees from straight up, clockwise, for a fraction of the dial
        private static float Angle(float fraction) => Start + Sweep * Mathf.Clamp01(float.IsNaN(fraction) ? 0f : fraction);

        private static void Needle(float cx, float cy, float radius, float angle)
        {
            Matrix4x4 matrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(angle, new Vector2(cx, cy));
            float width = Mathf.Max(2f, radius * 0.035f);
            float length = radius * 0.8f;
            float tail = radius * 0.13f;
            Fill(new Rect(cx - width * 0.5f + 1f, cy - length + 1f, width, length + tail), new Color(0f, 0f, 0f, 0.55f));   // its shadow
            Fill(new Rect(cx - width * 0.5f, cy - length, width, length + tail), NeedleRed);
            Fill(new Rect(cx - width * 0.28f, cy - length, width * 0.56f, length * 0.55f), new Color(1f, 1f, 1f, 0.35f));   // a glint
            GUI.matrix = matrix;

            float hub = radius * 0.1f;
            Fill(new Rect(cx - hub, cy - hub, hub * 2f, hub * 2f), StoneDeep);
            Fill(new Rect(cx - hub * 0.45f, cy - hub * 0.45f, hub * 0.9f, hub * 0.9f), BrassDim);
        }

        private static void Fill(Rect rect, Color colour)
        {
            Color before = GUI.color;
            GUI.color = colour;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = before;
        }

        // Text with a soft shadow under it, readable on any background
        private static void Ink(Rect rect, string text, GUIStyle style)
        {
            Color before = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.75f);
            GUI.Label(new Rect(rect.x + 1f, rect.y + 1f, rect.width, rect.height), text, style);
            GUI.color = before;
            GUI.Label(rect, text, style);
        }

        private static void EnsureStyles(float radius)
        {
            if (s_big != null && Mathf.Abs(radius - s_styledFor) < 1f)
            {
                return;
            }
            s_styledFor = radius;
            s_big = Style(Mathf.RoundToInt(radius * 0.36f), FontStyle.Bold, TextHi);
            s_unit = Style(Mathf.RoundToInt(radius * 0.13f), FontStyle.Bold, Brass);
            s_tick = Style(Mathf.RoundToInt(radius * 0.14f), FontStyle.Normal, TextHi);
            s_fuelTick = Style(Mathf.RoundToInt(radius * 0.12f), FontStyle.Bold, TextHi);
            s_fuelCount = Style(Mathf.RoundToInt(radius * 0.11f), FontStyle.Bold, Brass);
            s_fuelCountLow = Style(Mathf.RoundToInt(radius * 0.11f), FontStyle.Bold, LowRed);
        }

        private static GUIStyle Style(int size, FontStyle fontStyle, Color colour)
        {
            GUIStyle style = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Max(8, size),
                fontStyle = fontStyle,
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Overflow,
                wordWrap = false
            };
            style.normal.textColor = colour;
            return style;
        }

        // ---- the dial face --------------------------------------------------------------------------------------------------

        private static bool EnsureFace(int dialMax, int step, float bandFrom, float bandTo)
        {
            string key = dialMax + "/" + step + "/" + Mathf.Round(bandFrom * 100f) + "/" + Mathf.Round(bandTo * 100f);
            if (s_face != null && s_faceKey == key)
            {
                return true;
            }
            try
            {
                if (s_face == null)
                {
                    s_face = new Texture2D(FaceSize, FaceSize, TextureFormat.RGBA32, mipChain: true)
                    {
                        name = "ydd_speedometer",
                        filterMode = FilterMode.Bilinear,
                        wrapMode = TextureWrapMode.Clamp
                    };
                }
                Paint(s_face, dialMax / step * MinorsPerMajor + 1, bandFrom, bandTo);
                s_faceKey = key;
                return true;
            }
            catch (Exception ex)
            {
                Jotunn.Logger.LogWarning("[YabbaDabbaDoo] Could not paint the speedometer: " + ex);
                Release();
                s_broken = true;
                return false;
            }
        }

        /// <summary>
        /// The face, a pixel at a time: a stone disc darkening outward, a brass ring catching the light from the top left, a lighter band
        /// inside it, the amber band, and the marks (every fourth one long and bright). Edges are feathered so it scales smoothly.
        /// </summary>
        private static void Paint(Texture2D texture, int ticks, float bandFrom, float bandTo)
        {
            int size = FaceSize;
            float centre = (size - 1) * 0.5f;
            float feather = 1.6f / centre;   // about a pixel and a half, as a fraction of the radius
            float pixel = size / 320f;        // mark widths were chosen on a 320 pixel face
            float tickSpacing = Sweep / (ticks - 1);
            float bandStart = Angle(bandFrom);
            float bandEnd = Angle(bandTo);
            Color32[] pixels = new Color32[size * size];

            for (int row = 0; row < size; row++)
            {
                float dy = row - centre;   // up the texture
                for (int col = 0; col < size; col++)
                {
                    float dx = col - centre;
                    float distance = Mathf.Sqrt(dx * dx + dy * dy);
                    float r = distance / centre;
                    if (r > 1f + feather * 2f)
                    {
                        pixels[row * size + col] = new Color32(0, 0, 0, 0);
                        continue;
                    }
                    float angle = Mathf.Atan2(dx, dy) * Mathf.Rad2Deg;   // from straight up, clockwise
                    Color colour = Color.Lerp(Stone, StoneDeep, Mathf.Clamp01(r * 1.1f));

                    float ring = Inside(r, 0.93f, 1f, feather);
                    if (ring > 0f)
                    {
                        float light = distance > 0.01f ? Mathf.Clamp01(0.5f + 0.5f * ((-dx + dy) * 0.7071f / distance)) : 0.5f;
                        colour = Color.Lerp(colour, Color.Lerp(BrassDim, BrassHi, light), ring);
                    }
                    float inner = Inside(r, 0.78f, 0.92f, feather);
                    if (inner > 0f)
                    {
                        colour = Color.Lerp(colour, StoneHi, inner * 0.5f);
                    }
                    float band = Inside(r, 0.64f, 0.71f, feather);
                    if (band > 0f && bandEnd > bandStart + 0.5f)
                    {
                        float within = Mathf.Min(Ramp(angle - bandStart, 1.2f), Ramp(bandEnd - angle, 1.2f));
                        colour = Color.Lerp(colour, Amber, band * within * 0.85f);
                    }

                    int tick = Mathf.RoundToInt((angle - Start) / tickSpacing);
                    if (tick >= 0 && tick < ticks)
                    {
                        bool major = tick % MinorsPerMajor == 0;
                        float along = Inside(r, major ? 0.72f : 0.8f, 0.91f, feather);
                        if (along > 0f)
                        {
                            float a = (Start + tick * tickSpacing) * Mathf.Deg2Rad;
                            float across = Mathf.Abs(dx * Mathf.Cos(a) - dy * Mathf.Sin(a));   // pixels off the mark's centre line
                            float mark = Ramp((major ? 2.6f : 1.4f) * pixel * 0.5f - across, 1.3f);
                            colour = Color.Lerp(colour, major ? TextHi : Muted, along * mark);
                        }
                    }

                    Color32 result = colour;
                    result.a = (byte)Mathf.Clamp(Mathf.RoundToInt(Ramp(1f - r, feather) * 0.93f * 255f), 0, 255);
                    pixels[row * size + col] = result;
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(updateMipmaps: true);
        }

        private static bool EnsureFuelFace()
        {
            if (s_fuelFace != null)
            {
                return true;
            }
            try
            {
                s_fuelFace = new Texture2D(FuelFaceSize, FuelFaceSize, TextureFormat.RGBA32, mipChain: true)
                {
                    name = "ydd_fuel_gauge",
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
                PaintFuel(s_fuelFace);
                return true;
            }
            catch (Exception ex)
            {
                Jotunn.Logger.LogWarning("[YabbaDabbaDoo] Could not paint the fuel gauge: " + ex);
                Release();
                s_broken = true;
                return false;
            }
        }

        /// <summary>
        /// The fuel gauge's face, as the speedometer's: the stone disc and brass ring, a red band at the empty end, and five marks (E, a
        /// quarter, half, three quarters, F), the two ends long and bright.
        /// </summary>
        private static void PaintFuel(Texture2D texture)
        {
            int size = FuelFaceSize;
            float centre = (size - 1) * 0.5f;
            float feather = 1.6f / centre;
            float pixel = size / 200f;
            const int ticks = 5;
            float tickSpacing = FuelSweep / (ticks - 1);
            float bandEnd = FuelAngle(FuelLow);
            Color32[] pixels = new Color32[size * size];

            for (int row = 0; row < size; row++)
            {
                float dy = row - centre;
                for (int col = 0; col < size; col++)
                {
                    float dx = col - centre;
                    float distance = Mathf.Sqrt(dx * dx + dy * dy);
                    float r = distance / centre;
                    if (r > 1f + feather * 2f)
                    {
                        pixels[row * size + col] = new Color32(0, 0, 0, 0);
                        continue;
                    }
                    float angle = Mathf.Atan2(dx, dy) * Mathf.Rad2Deg;
                    Color colour = Color.Lerp(Stone, StoneDeep, Mathf.Clamp01(r * 1.1f));

                    float ring = Inside(r, 0.9f, 1f, feather);
                    if (ring > 0f)
                    {
                        float light = distance > 0.01f ? Mathf.Clamp01(0.5f + 0.5f * ((-dx + dy) * 0.7071f / distance)) : 0.5f;
                        colour = Color.Lerp(colour, Color.Lerp(BrassDim, BrassHi, light), ring);
                    }
                    float inner = Inside(r, 0.76f, 0.89f, feather);
                    if (inner > 0f)
                    {
                        colour = Color.Lerp(colour, StoneHi, inner * 0.5f);
                    }
                    float band = Inside(r, 0.66f, 0.75f, feather);
                    if (band > 0f)
                    {
                        float within = Mathf.Min(Ramp(angle - FuelStart, 1.2f), Ramp(bandEnd - angle, 1.2f));
                        colour = Color.Lerp(colour, LowRed, band * within * 0.9f);
                    }

                    int tick = Mathf.RoundToInt((angle - FuelStart) / tickSpacing);
                    if (tick >= 0 && tick < ticks)
                    {
                        bool major = tick == 0 || tick == ticks - 1;
                        float along = Inside(r, major ? 0.66f : 0.76f, 0.88f, feather);
                        if (along > 0f)
                        {
                            float a = (FuelStart + tick * tickSpacing) * Mathf.Deg2Rad;
                            float across = Mathf.Abs(dx * Mathf.Cos(a) - dy * Mathf.Sin(a));
                            float mark = Ramp((major ? 3f : 2f) * pixel * 0.5f - across, 1.3f);
                            colour = Color.Lerp(colour, major ? TextHi : Muted, along * mark);
                        }
                    }

                    Color32 result = colour;
                    result.a = (byte)Mathf.Clamp(Mathf.RoundToInt(Ramp(1f - r, feather) * 0.93f * 255f), 0, 255);
                    pixels[row * size + col] = result;
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(updateMipmaps: true);
        }

        // 1 well inside [from, to], 0 outside, feathered at the edges
        private static float Inside(float value, float from, float to, float feather) => Mathf.Min(Ramp(value - from, feather), Ramp(to - value, feather));

        private static float Ramp(float distance, float feather) => feather <= 0f ? (distance > 0f ? 1f : 0f) : Mathf.Clamp01(0.5f + distance / feather);

        private static Color Hex(int rgb) => new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f);
    }
}
