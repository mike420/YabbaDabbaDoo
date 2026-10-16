using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Jotunn.Entities;
using Jotunn.Managers;

namespace YabbaDabbaDoo
{
    internal class LocalisedText
    {
        public static CustomLocalization Localization = LocalizationManager.Instance.GetLocalization();

        private static readonly Dictionary<string, string> English = new Dictionary<string, string>
        {
            { "piece_mm_flintstone_car", "YabbaDoo Car II" },
            { "piece_mm_flintstone_car_single", "YabbaDoo Car I" },
            { "piece_mm_flintstone_car_single_desc", "A one-seat stone-age car with stone rollers. Feet not included." },
            { "piece_mm_flintstone_car_desc", "A stone-age car with stone rollers. Feet not included." },
            { "piece_mm_flintstone_bike", "YabbaDoo Bike" },
            { "piece_mm_flintstone_bike_desc", "A stone-age bike with stone wheels. It leans into the turns." },
            { "ydd_ride_bike", "Ride" },
            { "ydd_bike_controls", "W: go (Shift: faster)   S: brake / reverse   A/D: turn   Space: wheelie   H: horn   E: get off" },
            { "ydd_drive", "Drive" },
            { "ydd_ride", "Ride along" },
            { "ydd_set_upright", "Set it back on its rollers" },
            { "ydd_too_heavy", "You are carrying too much to drive" },
            { "ydd_driving_controls", "W: go (Shift: faster)   S: brake / reverse   A/D: turn   Space: handbrake   H: horn   E: get out" },
            { "ydd_chest", "Car Chest" },
            { "ydd_move", "Move" },
            { "ydd_move_help", "Aim where it should go and attack to put it down. Scroll to turn it. Block or {key} to leave it." },
            { "ydd_moved", "Vehicle moved" },
            { "ydd_move_cancelled", "Vehicle left where it was" }
        };

        /// <summary>The built-in English keys no translation file provided (an older file from before they were added, or none at all).</summary>
        public static List<string> MissingEnglish()
        {
            List<string> missing = new List<string>();
            foreach (string key in English.Keys)
            {
                if (!Localization.Contains("English", key))
                {
                    missing.Add(key);
                }
            }
            return missing;
        }

        /// <summary>
        /// Adds these built-in English texts to the mod's own English file (Translations/English/YabbaDabbaDoo.json), creating it if it
        /// isn't there: a manual install or an update keeps the old file, which then lacks whatever was added since. What is already in
        /// the file stays as it is (edits included). False if the file couldn't be written.
        /// </summary>
        public static bool WriteMissingEnglish(string translationsFolder, List<string> keys)
        {
            try
            {
                string folder = Path.Combine(translationsFolder, "English");
                string file = Path.Combine(folder, "YabbaDabbaDoo.json");
                Directory.CreateDirectory(folder);
                string text = File.Exists(file) ? File.ReadAllText(file) : "";
                string nl = text.Contains("\r\n") || text.Length == 0 ? "\r\n" : "\n";
                StringBuilder entries = new StringBuilder();
                foreach (string key in keys)
                {
                    if (entries.Length > 0)
                    {
                        entries.Append(",").Append(nl);
                    }
                    entries.Append("  ").Append(Quote(key)).Append(": ").Append(Quote(English[key]));
                }

                int close = text.LastIndexOf('}');
                if (text.Trim().Length == 0)
                {
                    text = "{" + nl + entries + nl + "}" + nl;
                }
                else if (close < 0)
                {
                    return false;   // not a JSON object: leave it to whoever wrote it
                }
                else
                {
                    string before = text.Substring(0, close).TrimEnd();
                    string join = before.EndsWith("{") ? nl : "," + nl;
                    text = before + join + entries + nl + text.Substring(close);
                }
                File.WriteAllText(file, text);
                return true;
            }
            catch (Exception ex)
            {
                Jotunn.Logger.LogWarning("[YabbaDabbaDoo] Could not update the English translation file: " + ex.Message);
                return false;
            }
        }

        private static string Quote(string value)
        {
            StringBuilder quoted = new StringBuilder("\"");
            foreach (char c in value)
            {
                switch (c)
                {
                    case '"': quoted.Append("\\\""); break;
                    case '\\': quoted.Append("\\\\"); break;
                    case '\n': quoted.Append("\\n"); break;
                    case '\r': quoted.Append("\\r"); break;
                    case '\t': quoted.Append("\\t"); break;
                    default:
                        if (c < ' ')
                        {
                            quoted.Append("\\u").Append(((int)c).ToString("x4"));
                        }
                        else
                        {
                            quoted.Append(c);
                        }
                        break;
                }
            }
            return quoted.Append('"').ToString();
        }

        // Fills in only the English keys the translation JSON files did not provide,
        // so an outdated or missing JSON never leaves raw tokens in game.
        public static int AddMissingLocalisations()
        {
            int added = 0;
            foreach (KeyValuePair<string, string> entry in English)
            {
                if (!Localization.Contains("English", entry.Key))
                {
                    Localization.AddTranslation("English", entry.Key, entry.Value);
                    added++;
                }
            }
            return added;
        }

        // Reloads the translation files and pushes the result into the game's live dictionary,
        // so edits show without a restart and keys removed from the files stop being used.
        public static void Reload(Action loadFiles)
        {
            HashSet<string> previousKeys = new HashSet<string>();
            foreach (string language in Localization.GetLanguages())
            {
                IReadOnlyDictionary<string, string> translations = Localization.GetTranslations(language);
                if (translations != null)
                {
                    previousKeys.UnionWith(translations.Keys);
                }
            }

            Localization.ClearAll();
            try
            {
                loadFiles();
            }
            catch (Exception ex)
            {
                Jotunn.Logger.LogWarning("[YabbaDabbaDoo] Could not reload the translation files: " + ex.Message);
            }
            AddMissingLocalisations();
            ApplyToGame(previousKeys);
        }

        // English goes in first so the selected language only overrides the keys it provides.
        private static void ApplyToGame(IEnumerable<string> previousKeys)
        {
            global::Localization game = global::Localization.instance;
            if (game == null)
            {
                return;
            }
            foreach (string key in previousKeys)
            {
                game.m_translations.Remove(key);
            }
            string selected = game.GetSelectedLanguage();
            foreach (string language in selected == "English" ? new[] { "English" } : new[] { "English", selected })
            {
                IReadOnlyDictionary<string, string> translations = Localization.GetTranslations(language);
                if (translations == null)
                {
                    continue;
                }
                foreach (KeyValuePair<string, string> entry in translations)
                {
                    game.AddWord(entry.Key, entry.Value);
                }
            }
        }
    }
}
