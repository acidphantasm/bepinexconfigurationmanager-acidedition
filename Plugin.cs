namespace ABCM;

using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using Patches;
using UnityEngine;

[BepInPlugin("com.acidphantasm.bepinexconfigurationmanager", "acidphantasm-bepinexconfigurationmanager", "1.0.1")]
[BepInDependency("com.bepis.bepinex.configurationmanager")]
public class Plugin : BaseUnityPlugin 
{
    public static ConfigEntry<float> UiScale;
    public static ConfigEntry<bool> ResetWindowSize;
    public static ConfigEntry<float> WindowWidth;
    public static ConfigEntry<float> WindowHeight;
    
    public static float DefaultWidth = Mathf.Min(Screen.width, 650);
    public static float DefaultHeight = Screen.height < 560 ? Screen.height : Screen.height - 100;

    public static bool IsScaled;
    
    public static ManualLogSource Log;
    
    private void Awake()
    {
        Log = Logger;
        
        UiScale = Config.Bind("UI", "Scale", 1.0f, new ConfigDescription("Scale applied to the Configuration Manager window", new AcceptableValueRange<float>(0.75f, 3f)));
        ResetWindowSize = Config.Bind("UI", "Reset Window Size", false, new ConfigDescription("Reset the window size to default - this is always false, it's a fake button"));
        WindowWidth = Config.Bind("UI", "Window Width", -1f, new ConfigDescription("Not visible, if you see this you're breaking my heart", null, new ConfigurationManagerAttributes { Browsable = false } ));
        WindowHeight = Config.Bind("UI", "Window Height", -1f, new ConfigDescription("Not visible, if you see this you're breaking my heart", null, new ConfigurationManagerAttributes { Browsable = false } ));
        
        ResetWindowSize.SettingChanged += (_, _) => {
            if (!ResetWindowSize.Value)
                return;

            OnGuiPatch.ResetWindowSize();

            ResetWindowSize.Value = false;
        };
        
        new OnGuiPatch().Enable();
        new SettingsWindowExceptionPatch().Enable();
        new ComboBoxScreenPointFixPatch().Enable();
    }
}