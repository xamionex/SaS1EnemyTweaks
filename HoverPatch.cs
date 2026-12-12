using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Configuration;
using HarmonyLib;
using ProjectTower.character;
using ProjectTower.character.update;

namespace SaS1EnemyTweaks;

/// <summary>
///     Scales hover max speed and acceleration. SaS1 keeps both as locals in
///     CharUpdateState.UpdateHoverCharacter, so the transpiler multiplies the values where the
///     hoverSpeed logic reads them. The multipliers are read on every call, so config reloads
///     apply immediately.
/// </summary>
[HarmonyPatch]
internal static class HoverPatch
{
    private static readonly AccessTools.FieldRef<CharUpdateState, Character> StateChar =
        AccessTools.FieldRefAccess<CharUpdateState, Character>("c");

    [HarmonyPatch(typeof(CharUpdateState), "UpdateHoverCharacter")]
    [HarmonyTranspiler]
    private static IEnumerable<CodeInstruction> UpdateHoverCharacter_Transpiler(
        IEnumerable<CodeInstruction> instructions)
    {
        var list = new List<CodeInstruction>(instructions);
        var hoverSpeed = AccessTools.Field(typeof(Character), "hoverSpeed");
        var speedMultiplier = AccessTools.Method(typeof(HoverPatch), nameof(SpeedMultiplier));
        var accelMultiplier = AccessTools.Method(typeof(HoverPatch), nameof(AccelerationMultiplier));
        if (hoverSpeed == null || speedMultiplier == null || accelMultiplier == null)
            return list;

        // num2 is the max hover speed: the local clamped into Character.hoverSpeed.
        // num3 is the hover acceleration: the local multiplied by frameTime before it is added.
        int speedLocal = FindMaxSpeedLocal(list, hoverSpeed);
        int accelLocal = FindAccelerationLocal(list, hoverSpeed);
        if (speedLocal < 0 || accelLocal < 0)
        {
            SaS1EnemyTweaks.Instance?.Log.LogWarning(
                "[HoverPatch] Hover max speed or acceleration local not found; hover multipliers are off.");
            return list;
        }

        var result = new List<CodeInstruction>(list.Count + 8);
        var speedUses = 0;
        var accelUses = 0;
        for (var i = 0; i < list.Count; i++)
        {
            result.Add(list[i]);
            if (i + 1 >= list.Count || !IsLocalLoad(list[i]))
                continue;

            bool speedUse = GetLocalIndex(list[i]) == speedLocal &&
                            (list[i + 1].opcode.FlowControl == FlowControl.Cond_Branch ||
                             list[i + 1].opcode == OpCodes.Stfld &&
                             Equals(list[i + 1].operand, hoverSpeed));
            bool accelUse = GetLocalIndex(list[i]) == accelLocal &&
                            list[i + 1].opcode == OpCodes.Mul;

            if (!speedUse && !accelUse)
                continue;

            // Stack before the injected code still holds the comparison or arithmetic operands,
            // so the local is scaled in place: ldarg.0; call multiplier; mul.
            result.Add(new CodeInstruction(OpCodes.Ldarg_0));
            result.Add(new CodeInstruction(OpCodes.Call, speedUse ? speedMultiplier : accelMultiplier));
            result.Add(new CodeInstruction(OpCodes.Mul));
            if (speedUse)
                speedUses++;
            else
                accelUses++;
        }

        if (speedUses < 2 || accelUses < 1)
        {
            SaS1EnemyTweaks.Instance?.Log.LogWarning(
                "[HoverPatch] Hover speed or acceleration use sites not found; hover multipliers are off.");
            return list;
        }

        return result;
    }

    private static int FindMaxSpeedLocal(List<CodeInstruction> list, FieldInfo hoverSpeed)
    {
        for (var i = 1; i < list.Count; i++)
        {
            if (list[i].opcode != OpCodes.Stfld || !Equals(list[i].operand, hoverSpeed))
                continue;
            if (!IsLocalLoad(list[i - 1]))
                continue;
            return GetLocalIndex(list[i - 1]);
        }

        return -1;
    }

    private static int FindAccelerationLocal(List<CodeInstruction> list, FieldInfo hoverSpeed)
    {
        for (var i = 0; i + 3 < list.Count; i++)
        {
            if (!IsLocalLoad(list[i]) || list[i + 1].opcode != OpCodes.Mul ||
                list[i + 2].opcode != OpCodes.Add)
                continue;
            if (list[i + 3].opcode == OpCodes.Stfld && Equals(list[i + 3].operand, hoverSpeed))
                return GetLocalIndex(list[i]);
        }

        return -1;
    }

    private static bool IsLocalLoad(CodeInstruction instruction)
    {
        return instruction.opcode == OpCodes.Ldloc || instruction.opcode == OpCodes.Ldloc_S ||
               instruction.opcode == OpCodes.Ldloc_0 || instruction.opcode == OpCodes.Ldloc_1 ||
               instruction.opcode == OpCodes.Ldloc_2 || instruction.opcode == OpCodes.Ldloc_3;
    }

    private static int GetLocalIndex(CodeInstruction instruction)
    {
        if (instruction.opcode == OpCodes.Ldloc_0 || instruction.opcode == OpCodes.Stloc_0) return 0;
        if (instruction.opcode == OpCodes.Ldloc_1 || instruction.opcode == OpCodes.Stloc_1) return 1;
        if (instruction.opcode == OpCodes.Ldloc_2 || instruction.opcode == OpCodes.Stloc_2) return 2;
        if (instruction.opcode == OpCodes.Ldloc_3 || instruction.opcode == OpCodes.Stloc_3) return 3;
        if (instruction.operand is LocalBuilder local)
            return local.LocalIndex;
        if (instruction.operand is int index)
            return index;
        return -1;
    }

    private static float SpeedMultiplier(CharUpdateState state)
    {
        return Multiplier(SaS1EnemyTweaks.EnemyHoverSpeedMultiplier, state);
    }

    private static float AccelerationMultiplier(CharUpdateState state)
    {
        return Multiplier(SaS1EnemyTweaks.EnemyHoverAccelerationMultiplier, state);
    }

    private static float Multiplier(ConfigEntry<float> entry, CharUpdateState state)
    {
        if (entry == null)
            return 1f;

        Character c = StateChar(state);
        if (c == null || !EnemyTweaksPatches.IsRegularEnemy(c))
            return 1f;

        float multiplier = entry.Value;
        return multiplier > 0f ? multiplier : 1f;
    }
}
