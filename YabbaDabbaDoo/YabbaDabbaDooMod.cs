using BepInEx;
using HarmonyLib;
using Jotunn.Managers;
using Jotunn.Utils;
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using YabbaDabbaDoo.Vehicles;

namespace YabbaDabbaDoo
{
    [BepInPlugin(PluginGUID, PluginName, PluginVersion)]
    [BepInDependency("com.jotunn.jotunn", BepInDependency.DependencyFlags.HardDependency)]
    [BepInDependency(Patches.EasyRelocateCompat.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    [NetworkCompatibility(CompatibilityLevel.EveryoneMustHaveMod, VersionStrictness.Major)]
    internal class YabbaDabbaDooMod : BaseUnityPlugin
    {
        internal const string PluginName = "YabbaDabbaDoo";
        internal const string PluginVersion = "1.0.4";
        internal const string PluginAuthor = "MagicMike";
        internal const string PluginGUID = "MagicMike.YabbaDabbaDoo";
        internal const string PluginLink = "https://discord.gg/mnr36G6J4x";

        private static char pds = Path.DirectorySeparatorChar;
        public static readonly string _basePath = BepInEx.Paths.ConfigPath + pds + "YabbaDabbaDoo";
        public static readonly string TranslationFilePath = _basePath + pds + "Translations";

        public static YabbaDabbaDooMod plugininstance;

        public static AssetBundle ydd;
        public static string yddBundle = "flintstones";

        private Harmony harmony;

        internal static ConfigFileWatcher ConfigFileWatcher;

        private volatile bool translationsChanged;
        private float translationReloadAt = -1f;

        public void Awake()
        {
            plugininstance = this;

            ConfigFileWatcher = new ConfigFileWatcher(Config, 1000L);
            MainConfig.InitConfigs(Config);
            MagicMike.ModSettings.ModSettings.Init(this);

            if (!MainConfig.modEnabled.Value)
            {
                return;
            }

            CheckForFolders();
            // A broken translation file must not stop the car loading; the built-in English names cover it
            bool loaded = true;
            try
            {
                LoadLocalisationData(TranslationFilePath);
            }
            catch (Exception ex)
            {
                loaded = false;
                Jotunn.Logger.LogWarning("[YabbaDabbaDoo] Could not load the translation files: " + ex.Message);
            }
            // An English file from an older version (or none: a manual install) is brought up to date, so it lists every text to translate
            List<string> missing = LocalisedText.MissingEnglish();
            if (missing.Count > 0)
            {
                if (loaded && LocalisedText.WriteMissingEnglish(TranslationFilePath, missing))
                {
                    Jotunn.Logger.LogInfo("[YabbaDabbaDoo] Added " + missing.Count + " new English text(s) to " + Path.Combine(Path.Combine(TranslationFilePath, "English"), "YabbaDabbaDoo.json") + ".");
                }
                else
                {
                    Jotunn.Logger.LogWarning("[YabbaDabbaDoo] " + missing.Count + " English translation(s) missing from " + TranslationFilePath + ", using built-in names for them.");
                }
            }
            LocalisedText.AddMissingLocalisations();
            FileWatcher.WatchTranslationChanges(TranslationFilePath, delegate
            {
                translationsChanged = true;
            });

            if (!LoadAssetBundles())
            {
                Jotunn.Logger.LogError("YabbaDabbaDoo pieces will not be loaded because the asset bundle is missing.");
                return;
            }

            PrefabManager.OnVanillaPrefabsAvailable += AddPieces;

            harmony = Harmony.CreateAndPatchAll(Assembly.GetExecutingAssembly(), PluginGUID);
            Patches.EasyRelocateCompat.Apply(harmony);

            // Most settings are read as the car uses them; the cost is baked into the hammer's piece, so it is put back each time
            ConfigFileWatcher.OnConfigFileReloaded += UpdatePlugin;
            SynchronizationManager.OnConfigurationWindowClosed += delegate
            {
                UpdatePlugin();
            };
            SynchronizationManager.OnConfigurationSynchronized += delegate
            {
                UpdatePlugin();
            };

            Game.isModded = true;
        }

        private void Update()
        {
            SpeedometerHud.Tick();
            CarMover.Tick();
            ControlsHint.Tick();
            ReloadTranslationsIfChanged();
        }

        private void ReloadTranslationsIfChanged()
        {
            if (translationsChanged)
            {
                translationsChanged = false;
                translationReloadAt = Time.time + 0.5f;
            }
            if (translationReloadAt >= 0f && Time.time >= translationReloadAt)
            {
                translationReloadAt = -1f;
                try
                {
                    LocalisedText.Reload(() => LoadLocalisationData(TranslationFilePath));
                }
                catch (Exception ex)
                {
                    Jotunn.Logger.LogWarning("[YabbaDabbaDoo] Could not apply the reloaded translations: " + ex.Message);
                }
            }
        }

        public static void CheckForFolders()
        {
            if (!Directory.Exists(_basePath))
            {
                Jotunn.Logger.LogInfo("Creating YabbaDabbaDoo directory");
                Directory.CreateDirectory(_basePath);
            }
            if (!Directory.Exists(TranslationFilePath))
            {
                Jotunn.Logger.LogInfo("Creating Translations folder");
                Directory.CreateDirectory(TranslationFilePath);
            }
        }

        public void LoadLocalisationData(string directory)
        {
            string[] fileSystemEntries = Directory.GetFileSystemEntries(directory, "*.json", SearchOption.AllDirectories);
            string root = Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            foreach (string path in fileSystemEntries)
            {
                // The language comes from the folder name, so a file sitting directly in Translations has none
                string folder = Path.GetDirectoryName(Path.GetFullPath(path));
                if (string.Equals(folder, root, StringComparison.OrdinalIgnoreCase))
                {
                    Jotunn.Logger.LogWarning("[YabbaDabbaDoo] Skipping " + path + ": translation files must be in a language folder, e.g. Translations" + pds + "English.");
                    continue;
                }
                string language = new DirectoryInfo(folder).Name;
                LocalisedText.Localization.AddJsonFile(language, File.ReadAllText(path));
            }
        }

        private void OnGUI()
        {
            SpeedometerHud.Draw();
        }

        private void OnDestroy()
        {
            harmony?.UnpatchSelf();
            SpeedometerHud.Release();
        }

        private static void UpdatePlugin()
        {
            try
            {
                CarPrefab.ApplyCost();
            }
            catch (Exception ex)
            {
                Jotunn.Logger.LogWarning("[YabbaDabbaDoo] Could not apply the changed settings: " + ex.Message);
            }
        }

        private static void AddPieces()
        {
            try
            {
                CarPrefab.Register();
            }
            catch (Exception ex)
            {
                Jotunn.Logger.LogError("Exception caught while adding the car: " + ex);
            }
            try
            {
                CarPrefab.RegisterSingle();
            }
            catch (Exception ex)
            {
                Jotunn.Logger.LogError("Exception caught while adding the one-seat car: " + ex);
            }
            try
            {
                BikePrefab.Register();
            }
            catch (Exception ex)
            {
                Jotunn.Logger.LogError("Exception caught while adding the bike: " + ex);
            }
            PrefabManager.OnVanillaPrefabsAvailable -= AddPieces;
        }

        public static bool LoadAssetBundles()
        {
            ydd = AssetUtils.LoadAssetBundleFromResources(yddBundle, Assembly.GetExecutingAssembly());
            if (ydd == null)
            {
                Jotunn.Logger.LogError("Failed to load asset bundle with name: " + yddBundle);
                return false;
            }
            return true;
        }

        internal static void TryAddPiece(Action addPiece)
        {
            try
            {
                addPiece();
            }
            catch (Exception ex)
            {
                Jotunn.Logger.LogError("Exception caught while adding " + addPiece.Method.Name + ": " + ex);
            }
        }
    }
}
