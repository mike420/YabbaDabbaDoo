using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;
using static YabbaDabbaDoo.PieceAssets;

namespace YabbaDabbaDoo.Vehicles
{
    /// <summary>
    /// The bundle's mm_flintstone_airship, put in the hammer menu as it is: a static piece (its seat, ladders and chest work as the
    /// game's own do), for seeing how it looks in the world. It does not fly yet. Costs 1 wood, built anywhere.
    /// </summary>
    internal static class AirshipPrefab
    {
        internal const string PrefabName = "mm_flintstone_airship";

        internal static void Register()
        {
            GameObject source = YabbaDabbaDooMod.ydd.LoadAsset<GameObject>(PrefabName);
            if (source == null)
            {
                Jotunn.Logger.LogWarning("[YabbaDabbaDoo] " + PrefabName + " is not in the asset bundle: no airship.");
                return;
            }
            if (PieceManager.Instance.GetPiece(PrefabName) != null)
            {
                return;   // (already added)
            }

            // (cloned by hand, as the car is: the bundle's model has the same name)
            GameObject airship = AssetManager.Instance.ClonePrefab(source, PrefabName, CarPrefab.Holder());
            if (airship == null)
            {
                return;
            }

            CustomPiece piece = new CustomPiece(airship, fixReference: false, new PieceConfig
            {
                Name = "$piece_mm_flintstone_airship",
                Description = "$piece_mm_flintstone_airship_desc",
                PieceTable = "_HammerPieceTable",
                Requirements = new[] { new RequirementConfig("Wood", 1, 0, true) }
            });

            PieceAssets.Init();
            Piece placed = airship.GetComponent<Piece>();
            if (placed != null && buildWood != null)
            {
                placed.m_placeEffect = buildWood;
            }
            WearNTear wear = airship.GetComponent<WearNTear>();
            if (wear != null)
            {
                wear.m_noSupportWear = false;   // (true means it needs support: it must not fall apart where it is put)
                wear.m_noRoofWear = false;
                if (hitWood != null)
                {
                    wear.m_hitEffect = hitWood;
                }
                if (breakWood != null)
                {
                    wear.m_destroyedEffect = breakWood;
                }
            }
            Container chest = airship.GetComponentInChildren<Container>(true);
            if (chest != null)
            {
                chest.m_openEffects = chestOpen;
                chest.m_closeEffects = chestClose;
            }
            PieceManager.Instance.AddPiece(piece);
        }
    }
}
