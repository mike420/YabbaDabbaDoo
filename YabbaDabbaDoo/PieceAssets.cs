using System.Collections.Generic;
using Jotunn.Managers;
using UnityEngine;

namespace YabbaDabbaDoo;

internal static class PieceAssets
{
    public static EffectList chestOpen;
    public static EffectList chestClose;
    public static EffectList buildWood;
    public static EffectList breakWood;
    public static EffectList hitWood;
    private static bool s_built;

    public static void Init()
    {
        if (s_built)
        {
            return;
        }

        chestOpen = Effects("sfx_chest_open");
        chestClose = Effects("sfx_chest_close");

        buildWood = Effects("sfx_build_hammer_wood");
        breakWood = Effects("sfx_wood_break");
        hitWood = Effects("sfx_wood_hit");

        s_built = true;
    }

    public static EffectList Effects(params string[] prefabNames)
    {
        List<EffectList.EffectData> effects = new List<EffectList.EffectData>();
        foreach (string name in prefabNames)
        {
            GameObject prefab = PrefabManager.Cache.GetPrefab<GameObject>(name);
            if (prefab == null)
            {
                Jotunn.Logger.LogWarning("[YabbaDabbaDoo] Effect " + name + " not found.");
                continue;   // (an empty entry would throw when the effect plays)
            }
            effects.Add(new EffectList.EffectData { m_prefab = prefab });
        }
        return new EffectList { m_effectPrefabs = effects.ToArray() };
    }
}