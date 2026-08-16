namespace ABCM.Patches;

using System;
using System.Reflection;
using HarmonyLib;
using SPT.Reflection.Patching;
using UnityEngine;

internal class SettingsWindowExceptionPatch : ModulePatch 
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(typeof(ConfigurationManager.ConfigurationManager), "SettingsWindow");
    }

    [PatchFinalizer]
    static Exception Finalizer(Exception __exception)
    {
        if (__exception is ArgumentException)
            return null;
        
        return __exception;
    }
}