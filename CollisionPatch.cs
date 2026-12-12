using System.Collections.Generic;
using System.Reflection.Emit;
using BepInEx.Configuration;
using HarmonyLib;
using ProjectTower.character;

namespace SaS1EnemyTweaks;

/// <summary>
///     Enemy pass-through: two regular enemies overlap instead of pushing each other apart.
///
///     CharCols.CheckCharCols resolves the character-vs-character push for every pair it finds.
///     The transpiler inserts a PassThrough(c, character) test right after the pair's character
///     local is loaded and branches to the same loop-continue label the vanilla pair guards use.
///     Only that pair's push body is skipped, so map collision, damage, targeting and player or
///     NPC collision are untouched.
/// </summary>
[HarmonyPatch]
internal static class CollisionPatch
{
    internal static bool PassThrough(Character a, Character b)
    {
        ConfigEntry<bool> enabled = SaS1EnemyTweaks.EnemiesPassThroughEachOther;
        if (enabled == null || !enabled.Value)
            return false;

        if (ReferenceEquals(a, b))
            return false;

        return IsSolidRegularEnemy(a) && IsSolidRegularEnemy(b);
    }

    private static bool IsSolidRegularEnemy(Character c)
    {
        // Strict classification: both sides must be real enemies and neither may be a boss or
        // boss add, so bosses keep pushing. AffectBosses never changes collision.
        return EnemyTweaksPatches.IsEnemy(c) && !c.boss && c.bossParentIdx <= -1;
    }

    [HarmonyPatch(typeof(CharCols), "CheckCharCols")]
    [HarmonyTranspiler]
    private static IEnumerable<CodeInstruction> CheckCharCols_Transpiler(
        IEnumerable<CodeInstruction> instructions)
    {
        var list = new List<CodeInstruction>(instructions);
        var characterArray = AccessTools.Field(typeof(CharMgr), "character");
        var existsField = AccessTools.Field(typeof(Character), "exists");
        var passThrough = AccessTools.Method(typeof(CollisionPatch), nameof(PassThrough));
        if (characterArray == null || existsField == null || passThrough == null)
            return list;

        for (var i = 0; i + 3 < list.Count; i++)
        {
            // Character character = CharMgr.character[i];
            if (list[i].opcode != OpCodes.Ldsfld || !Equals(list[i].operand, characterArray))
                continue;
            if (!IsLocalLoad(list[i + 1]) || list[i + 2].opcode != OpCodes.Ldelem_Ref)
                continue;

            var storeIndex = i + 3;
            CodeInstruction store = list[storeIndex];
            if (!IsLocalStore(store))
                continue;

            // A label on the next instruction would let a branch skip the injected pair test.
            if (storeIndex + 1 >= list.Count || list[storeIndex + 1].labels.Count > 0)
                continue;

            // The vanilla "character.exists" branch jumps to the loop-continue point. That is
            // exactly where a skipped pair must resume, so reuse its target.
            var existsBranch = -1;
            for (var j = storeIndex + 1; j + 1 < list.Count; j++)
            {
                if (list[j].opcode != OpCodes.Ldfld || !Equals(list[j].operand, existsField))
                    continue;

                if (list[j + 1].opcode.FlowControl == FlowControl.Cond_Branch &&
                    list[j + 1].operand != null)
                    existsBranch = j + 1;
                break;
            }

            if (existsBranch < 0)
                continue;

            object skipTarget = list[existsBranch].operand;
            if (FindLabelIndex(list, skipTarget) <= existsBranch)
                continue;

            CodeInstruction load = LocalLoadFor(store);
            if (load == null)
                continue;

            // Pair-level skip: if both characters are regular enemies, jump past this pair's
            // push body. Players, NPCs and bosses fail PassThrough and keep colliding normally.
            var injected = new List<CodeInstruction>
            {
                new(OpCodes.Ldarg_0),
                load,
                new(OpCodes.Call, passThrough),
                new(OpCodes.Brtrue, skipTarget),
            };

            list.InsertRange(storeIndex + 1, injected);
            return list;
        }

        SaS1EnemyTweaks.Instance?.Log.LogWarning(
            "[CollisionPatch] CheckCharCols pair loop not found; enemy pass-through is disabled.");
        return list;
    }

    private static int FindLabelIndex(List<CodeInstruction> list, object label)
    {
        for (var i = 0; i < list.Count; i++)
        {
            foreach (Label candidate in list[i].labels)
            {
                if (Equals(candidate, label))
                    return i;
            }
        }

        return -1;
    }

    private static bool IsLocalLoad(CodeInstruction instruction)
    {
        return instruction.opcode == OpCodes.Ldloc || instruction.opcode == OpCodes.Ldloc_S ||
               instruction.opcode == OpCodes.Ldloc_0 || instruction.opcode == OpCodes.Ldloc_1 ||
               instruction.opcode == OpCodes.Ldloc_2 || instruction.opcode == OpCodes.Ldloc_3;
    }

    private static bool IsLocalStore(CodeInstruction instruction)
    {
        return instruction.opcode == OpCodes.Stloc || instruction.opcode == OpCodes.Stloc_S ||
               instruction.opcode == OpCodes.Stloc_0 || instruction.opcode == OpCodes.Stloc_1 ||
               instruction.opcode == OpCodes.Stloc_2 || instruction.opcode == OpCodes.Stloc_3;
    }

    private static CodeInstruction LocalLoadFor(CodeInstruction store)
    {
        if (store.opcode == OpCodes.Stloc_0) return new CodeInstruction(OpCodes.Ldloc_0);
        if (store.opcode == OpCodes.Stloc_1) return new CodeInstruction(OpCodes.Ldloc_1);
        if (store.opcode == OpCodes.Stloc_2) return new CodeInstruction(OpCodes.Ldloc_2);
        if (store.opcode == OpCodes.Stloc_3) return new CodeInstruction(OpCodes.Ldloc_3);
        if (store.opcode == OpCodes.Stloc_S) return new CodeInstruction(OpCodes.Ldloc_S, store.operand);
        if (store.opcode == OpCodes.Stloc) return new CodeInstruction(OpCodes.Ldloc, store.operand);
        return null;
    }
}
