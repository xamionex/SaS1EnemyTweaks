using System;
using HarmonyLib;
using Microsoft.Xna.Framework;
using MonsterEdit.monsters;
using ProjectTower.character;
using ProjectTower.character.update;
using ProjectTower.gamestate;
using ProjectTower.hit;
using ProjectTower.particles;
using ProjectTower.player;

namespace SaS1EnemyTweaks;

[HarmonyPatch]
internal static class EnemyTweaksPatches
{
    private static readonly AccessTools.FieldRef<CharStats, Character> StatsChar =
        AccessTools.FieldRefAccess<CharStats, Character>("c");

    private static readonly AccessTools.FieldRef<CharUpdate, Character> UpdateChar =
        AccessTools.FieldRefAccess<CharUpdate, Character>("c");

    private static readonly AccessTools.FieldRef<CharStatsAttackVals, Character> AttackValsChar =
        AccessTools.FieldRefAccess<CharStatsAttackVals, Character>("c");

    private static float[] _hValBackup = [];
    private static bool _hValScaled;

    private static bool IsEnemy(Character c)
    {
        return c is { exists: true } && c.playerIdx <= -1 && c.npcIdx <= -1;
    }

    private static bool IsRegularEnemy(Character c)
    {
        return IsEnemy(c) && (SaS1EnemyTweaks.AffectBosses.Value || !c.boss);
    }

    private static bool IsScaled(float multiplier)
    {
        return Math.Abs(multiplier - 1f) > 0.001f;
    }

    private static int GetPlayerCount()
    {
        if (GameStateManager.coopPlayerIdx > -1)
            return 2;

        Player[] players = PlayerMgr.player;
        if (players == null)
            return 1;

        int count = 0;
        for (int i = 0; i < players.Length; i++)
        {
            if (players[i] != null && players[i].active)
                count++;
        }

        return count > 0 ? count : 1;
    }

    [HarmonyPatch(typeof(CharStats), "GetMaxHP")]
    [HarmonyPostfix]
    // ReSharper disable InconsistentNaming
    private static void CharStats_GetMaxHP_Postfix(CharStats __instance, ref float __result)
        // ReSharper restore InconsistentNaming
    {
        Character c = StatsChar(__instance);
        if (!IsEnemy(c))
            return;

        if (IsRegularEnemy(c))
        {
            float multiplier = SaS1EnemyTweaks.HpMultiplier.Value;
            if (multiplier > 0f && IsScaled(multiplier))
                __result *= multiplier;
        }

        if (SaS1EnemyTweaks.EnableCoopHpScaling == null || !SaS1EnemyTweaks.EnableCoopHpScaling.Value)
            return;

        int players = GetPlayerCount();
        if (players <= 1)
            return;

        float perPlayer = c.boss
            ? SaS1EnemyTweaks.BossHpPerPlayer.Value
            : SaS1EnemyTweaks.EnemyHpPerPlayer.Value;
        float total = 1f + (players - 1) * perPlayer;

        // The per-player value is the total multiplier, so remove the vanilla 1.5x co-op factor first.
        // Saltbat returns the main player's level directly, so it never received that factor.
        bool saltbat = MonsterCatalog.catalog[c.monsterIdx].name == "saltbat";
        if (GameStateManager.coopPlayerIdx > -1 && !saltbat)
            __result /= 1.5f;

        __result *= total;
    }

    [HarmonyPatch(typeof(CharStats), "GetDropSuccess")]
    [HarmonyPrefix]
    // ReSharper disable once InconsistentNaming
    private static void CharStats_GetDropSuccess_Prefix(ref float chance)
    {
        float multiplier = SaS1EnemyTweaks.EnemyLootMultiplier.Value;
        if (multiplier >= 0f && IsScaled(multiplier))
            chance *= multiplier;
    }

    [HarmonyPatch(typeof(CharUpdate), "GetRunSpeed")]
    [HarmonyPostfix]
    // ReSharper disable once InconsistentNaming
    private static void CharUpdate_GetRunSpeed_Postfix(CharUpdate __instance, ref float __result)
    {
        Character c = UpdateChar(__instance);
        if (!IsRegularEnemy(c))
            return;

        float multiplier = SaS1EnemyTweaks.EnemyRunSpeedMultiplier.Value;
        if (multiplier > 0f && IsScaled(multiplier))
            __result *= multiplier;
    }

    [HarmonyPatch(typeof(CharStats), "GetMaxPoise")]
    [HarmonyPostfix]
    // ReSharper disable once InconsistentNaming
    private static void CharStats_GetMaxPoise_Postfix(CharStats __instance, ref float __result)
    {
        Character c = StatsChar(__instance);
        if (!IsRegularEnemy(c))
            return;

        float multiplier = SaS1EnemyTweaks.EnemyPoiseMultiplier.Value;
        if (multiplier >= 0f && IsScaled(multiplier))
            __result *= multiplier;
    }

    [HarmonyPatch(typeof(Character), "Init", typeof(string), typeof(int), typeof(Vector2), typeof(int),
        typeof(int), typeof(int))]
    [HarmonyPostfix]
    // ReSharper disable once InconsistentNaming
    private static void Character_Init_Postfix(Character __instance)
    {
        if (!IsRegularEnemy(__instance))
            return;

        float multiplier = SaS1EnemyTweaks.EnemyPoiseMultiplier.Value;
        if (multiplier >= 0f && IsScaled(multiplier))
            __instance.poise *= multiplier;
    }

    [HarmonyPatch(typeof(CharStatsAttackVals), "GetAttackPoiseDamage")]
    [HarmonyPostfix]
    // ReSharper disable once InconsistentNaming
    private static void CharStatsAttackVals_GetAttackPoiseDamage_Postfix(CharStatsAttackVals __instance,
        ref float __result)
    {
        Character c = AttackValsChar(__instance);
        if (!IsRegularEnemy(c))
            return;

        float multiplier = SaS1EnemyTweaks.EnemyPoiseDamageMultiplier.Value;
        if (multiplier >= 0f && IsScaled(multiplier))
            __result *= multiplier;
    }

    [HarmonyPatch(typeof(HitDamage), "Damage")]
    [HarmonyPrefix]
    private static void HitDamage_Damage_Prefix(Particle p)
    {
        _hValScaled = false;

        if (p == null || p.owner < 0 || p.owner >= CharMgr.character.Length)
            return;

        var owner = CharMgr.character[p.owner];
        if (!IsRegularEnemy(owner))
            return;

        var multiplier = SaS1EnemyTweaks.DamageMultiplier.Value;
        if (Math.Abs(multiplier - 1f) < 0.001f)
            return;

        if (_hValBackup.Length != HitManager.hVal.Length)
            _hValBackup = new float[HitManager.hVal.Length];

        Array.Copy(HitManager.hVal, _hValBackup, HitManager.hVal.Length);
        for (var i = 0; i < HitManager.hVal.Length; i++)
            if (HitManager.hVal[i] > 0f)
                HitManager.hVal[i] *= multiplier;

        _hValScaled = true;
    }

    [HarmonyPatch(typeof(HitDamage), "Damage")]
    [HarmonyPostfix]
    private static void HitDamage_Damage_Postfix()
    {
        if (!_hValScaled)
            return;

        Array.Copy(_hValBackup, HitManager.hVal, HitManager.hVal.Length);
        _hValScaled = false;
    }

    [HarmonyPatch(typeof(HitTeam), "GetSameTeam", typeof(Character), typeof(Character), typeof(bool))]
    [HarmonyPostfix]
    // ReSharper disable once InconsistentNaming
    private static void HitTeam_GetSameTeam_Postfix(Character c, Character owner, ref bool __result)
    {
        if (!__result || SaS1EnemyTweaks.EnemyHostility == null ||
            !SaS1EnemyTweaks.EnemyHostility.Value)
            return;

        if (c == null || owner == null || !c.exists || !owner.exists)
            return;

        if (c.playerIdx > -1 || owner.playerIdx > -1 || c.npcIdx > -1 || owner.npcIdx > -1)
            return;

        if (!SaS1EnemyTweaks.AffectBosses.Value && (c.boss || owner.boss))
            return;

        __result = false;
    }
}
