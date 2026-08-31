namespace ABCM.Patches;

using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using SPT.Reflection.Patching;
using UnityEngine;

internal class ComboBoxScreenPointFixPatch : ModulePatch
{
    private static readonly MethodInfo GuiToScreenPoint = AccessTools.Method(
            typeof(GUIUtility),
            nameof(GUIUtility.GUIToScreenPoint),
            new[] { typeof(Vector2) });

    private static readonly MethodInfo GuiToScreenPointScaled = AccessTools.Method(
            typeof(ComboBoxScreenPointFixPatch),
            nameof(ReplacementGuiToScreenPointScaled),
            new[] { typeof(Vector2) });

    protected override MethodBase GetTargetMethod()
    {
        var comboBoxType = AccessTools.TypeByName("ConfigurationManager.Utilities.ComboBox");

        return AccessTools.Method(comboBoxType, "Show");
    }

    [PatchTranspiler]
    static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        if (GuiToScreenPoint == null)
        {
            Plugin.Log.LogError("[ABCM] Failed to resolve GUIUtility.GUIToScreenPoint.");
        }

        if (GuiToScreenPointScaled == null)
        {
            Plugin.Log.LogError("[ABCM] Failed to resolve ReplacementGuiToScreenPointScaled.");
        }

        foreach (var instruction in instructions)
        {
            if (GuiToScreenPoint != null &&
                GuiToScreenPointScaled != null &&
                instruction.operand is MethodInfo method &&
                method == GuiToScreenPoint)
            {
                yield return new CodeInstruction(OpCodes.Call, GuiToScreenPointScaled);

                continue;
            }

            yield return instruction;
        }
    }

    private static Vector2 ReplacementGuiToScreenPointScaled(Vector2 point)
    {
        var scale = Plugin.UiScale.Value;

        if (!Plugin.IsScaled || Mathf.Approximately(scale, 1f))
            return GUIUtility.GUIToScreenPoint(point);

        var matrix = GUI.matrix;
        var instance = OnGuiPatch.Instance;

        if (instance == null)
            return GUIUtility.GUIToScreenPoint(point);

        var traverse = Traverse.Create(instance);
        var screenRectField = traverse.Field("_screenRect");
        var currentScreenRect = screenRectField.GetValue<Rect>();

        try
        {
            GUI.matrix = Matrix4x4.identity;
            screenRectField.SetValue(OnGuiPatch.OriginalScreenRect);

            var unscaled = GUIUtility.GUIToScreenPoint(point);

            var pivot = new Vector2(Screen.width / 2f, Screen.height / 2f);

            return pivot + (unscaled - pivot) * scale;
        }
        finally
        {
            screenRectField.SetValue(currentScreenRect);
            GUI.matrix = matrix;
        }
    }
}