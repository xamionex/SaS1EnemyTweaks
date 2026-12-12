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

    private static readonly AccessTools.FieldRef<CharUpdateDeath, Character> DeathChar =
        AccessTools.FieldRefAccess<CharUpdateDeath, Character>("c");

    private static float[] _hValBackup = [];
    private static bool _hValScaled;

    private static MonsterDef _lootDef;
    private static int _lootSalt;
    private static float[] _lootRates;

    internal static bool IsEnemy(Character c)
    {
        if (c is not { exists: true } || c.playerIdx > -1 || c.npcIdx > -1)
            return false;

        if (c.monsterIdx < 0 || MonsterCatalog.catalog == null ||
            c.monsterIdx >= MonsterCatalog.catalog.Length)
            return false;

        MonsterDef def = MonsterCatalog.catalog[c.monsterIdx];
        return def != null && def.type == 1;
    }

    internal static bool IsRegularEnemy(Character c)
    {
        return IsEnemy(c) &&
               (SaS1EnemyTweaks.AffectBosses != null && SaS1EnemyTweaks.AffectBosses.Value ||
                !c.boss && c.bossParentIdx <= -1);
    }

    private static bool ShouldScaleLoot(Character c)
    {
        if (!IsRegularEnemy(c))
            return false;

        float multiplier = SaS1EnemyTweaks.EnemyLootMultiplier.Value;
        return multiplier >= 0f && IsScaled(multiplier);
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

        bool bossLike = c.boss || c.bossParentIdx > -1;
        float perPlayer = bossLike
            ? SaS1EnemyTweaks.BossHpPerPlayer.Value
            : SaS1EnemyTweaks.EnemyHpPerPlayer.Value;
        float total = 1f + (players - 1) * perPlayer;

        // The vanilla co-op factor stays in place. The per-player value is extra HP on top of it.
        __result *= total;
    }

    [HarmonyPatch(typeof(CharUpdate), "Update", typeof(float))]
    [HarmonyPostfix]
    // ReSharper disable once InconsistentNaming
    private static void CharUpdate_Update_BossCorrection(CharUpdate __instance)
    {
        if (SaS1EnemyTweaks.AffectBosses != null && SaS1EnemyTweaks.AffectBosses.Value)
            return;

        Character c = UpdateChar(__instance);
        if (c == null || !c.exists || (!c.boss && c.bossParentIdx <= -1))
            return;

        // Spawn HP and poise are set before the map applies the boss flag. Correct the over-scaled
        // values once the character becomes a boss or a boss add.
        float maxHp = c.stats.GetMaxHP();
        if (c.hp > maxHp + 0.01f)
        {
            c.hp = maxHp;
            c.update.gHP = c.hp;
        }

        float maxPoise = c.stats.GetMaxPoise();
        if (c.poise > maxPoise + 0.01f)
            c.poise = maxPoise;
    }

    [HarmonyPatch(typeof(CharUpdateDeath), "TryDropOnDeath")]
    [HarmonyPrefix]
    // ReSharper disable once InconsistentNaming
    private static void TryDropOnDeath_Prefix(CharUpdateDeath __instance)
    {
        _lootDef = null;

        Character c = DeathChar(__instance);
        if (!ShouldScaleLoot(c))
            return;

        MonsterDef def = MonsterCatalog.catalog[c.monsterIdx];
        if (def == null || def.monsterDrop == null)
            return;

        float multiplier = SaS1EnemyTweaks.EnemyLootMultiplier.Value;
        _lootDef = def;
        _lootSalt = def.salt;
        _lootRates = new float[def.monsterDrop.Length];

        for (int i = 0; i < def.monsterDrop.Length; i++)
        {
            _lootRates[i] = def.monsterDrop[i].dropRate;
            def.monsterDrop[i].dropRate *= multiplier;
        }

        def.salt = (int)Math.Round(def.salt * multiplier);
    }

    [HarmonyPatch(typeof(CharUpdateDeath), "TryDropOnDeath")]
    [HarmonyFinalizer]
    // ReSharper disable once InconsistentNaming
    private static void TryDropOnDeath_Finalizer()
    {
        if (_lootDef == null)
            return;

        _lootDef.salt = _lootSalt;
        if (_lootRates != null)
        {
            for (int i = 0; i < _lootRates.Length && i < _lootDef.monsterDrop.Length; i++)
                _lootDef.monsterDrop[i].dropRate = _lootRates[i];
        }

        _lootDef = null;
        _lootRates = null;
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
}
