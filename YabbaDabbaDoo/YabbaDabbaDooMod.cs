using BepInEx;
using HarmonyLib;
using Jotunn.Managers;
using Jotunn.Utils;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
        internal const string PluginVersion = "1.1.4";
        internal const string PluginAuthor = "MagicMike";
        internal const string PluginGUID = "MagicMike.YabbaDabbaDoo";
        internal const string PluginLink = "https://discord.gg/mnr36G6J4x";

        public static YabbaDabbaDooMod plugininstance;

        public static AssetBundle ydd;
        public static string yddBundle = "flintstones";

        private Harmony harmony;

        internal static ConfigFileWatcher ConfigFileWatcher;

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

            Translations.Load(this);
            AirshipSound.Load(this);   // (the airship's propeller sound: read from the mod, a moment after it starts)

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
            VehiclePins.Tick();
            Translations.Tick();
        }

        private void OnGUI()
        {
            SpeedometerHud.Draw();
        }

        private void OnDestroy()
        {
            harmony?.UnpatchSelf();
            SpeedometerHud.Release();
            Translations.Unload();
        }

        private static void UpdatePlugin()
        {
            try
            {
                CarPrefab.ApplyCost();
                ChestSize.ApplyAll();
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
                CarPrefab.RegisterFourByFour();
            }
            catch (Exception ex)
            {
                Jotunn.Logger.LogError("Exception caught while adding the 4x4: " + ex);
            }
            try
            {
                BikePrefab.Register();
            }
            catch (Exception ex)
            {
                Jotunn.Logger.LogError("Exception caught while adding the bike: " + ex);
            }
            try
            {
                AirshipPrefab.Register();
            }
            catch (Exception ex)
            {
                Jotunn.Logger.LogError("Exception caught while adding the airship: " + ex);
            }
            try
            {
                GliderItem.Register();
            }
            catch (Exception ex)
            {
                Jotunn.Logger.LogError("Exception caught while adding the glider: " + ex);
            }
            PrefabManager.OnVanillaPrefabsAvailable -= AddPieces;
        }

        public static bool LoadAssetBundles()
        {
            // Read into memory and loaded from there: Jotunn's own loader closes the resource stream at once, and a chunk-compressed
            // bundle (what the bundle builder makes) reads from its stream as it is used, so every asset load would then fail
            Assembly assembly = Assembly.GetExecutingAssembly();
            string resource = assembly.GetManifestResourceNames().FirstOrDefault(n => n.EndsWith(yddBundle));
            if (resource != null)
            {
                using (Stream stream = assembly.GetManifestResourceStream(resource))
                using (MemoryStream copy = new MemoryStream())
                {
                    stream.CopyTo(copy);
                    ydd = AssetBundle.LoadFromMemory(copy.ToArray());
                }
            }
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
