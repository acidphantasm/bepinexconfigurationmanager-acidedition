namespace ABCM.Patches;

using System.Reflection;
using HarmonyLib;
using JetBrains.Annotations;
using UnityEngine;
using SPT.Reflection.Patching;

internal class OnGuiPatch : ModulePatch 
{
    private const float HandleSize = 18f;
    private const float MinWidth = 300f;
    private const float MinHeight = 200f;

    private static bool _wasDisplaying;
    private static bool _isDragging;
    private static Vector2 _dragStartPosition;
    private static Vector2 _dragStartSize;
    
    private static Matrix4x4 _originalMatrix;
    [CanBeNull] private static GUIStyle _resizeGripStyle;
    [CanBeNull] private static Texture2D _resizeGripTexture;
    [CanBeNull] internal static ConfigurationManager.ConfigurationManager Instance;
    
    internal static Rect OriginalScreenRect;
    
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(typeof(ConfigurationManager.ConfigurationManager), "OnGUI");
    }

    [PatchPrefix]
    static void Prefix(ConfigurationManager.ConfigurationManager __instance)
    {
        Instance = __instance;
        
        _originalMatrix = GUI.matrix;

        if (!__instance.DisplayingWindow)
        {
            Instance = null;
            _isDragging = false;
            _wasDisplaying = false;
            return;
        }

        if (!_wasDisplaying)
        {
            ApplySize(__instance);
            _wasDisplaying = true;
        }
        
        OriginalScreenRect = Traverse.Create(__instance)
            .Field("_screenRect")
            .GetValue<Rect>();

        var scale = Plugin.UiScale.Value;

        if (!Mathf.Approximately(scale, 1f))
        {
            ClampToScreen(__instance, scale);
            FixOverlay(__instance, scale);

            var pivot = new Vector2(
            Screen.width / 2f,
            Screen.height / 2f);

            GUIUtility.ScaleAroundPivot(new Vector2(scale, scale), pivot);

            Plugin.IsScaled = true;
        }
        else 
        {
            Plugin.IsScaled = false;
        }

        HandleResizeInput(__instance, scale);
    }

    [PatchPostfix]
    static void Postfix(ConfigurationManager.ConfigurationManager __instance)
    {
        if (__instance.DisplayingWindow)
            DrawResizeGrip(__instance);

        GUI.matrix = _originalMatrix;
    }

    private static void ApplySize(ConfigurationManager.ConfigurationManager __instance)
    {
        var savedWidth = Plugin.WindowWidth.Value;
        var savedHeight = Plugin.WindowHeight.Value;
        if (savedWidth <= 0f || savedHeight <= 0f)
            return;
        
        var traverse = Traverse.Create(__instance);
        var rectProp = traverse.Property("SettingWindowRect");

        var newWidth = Mathf.Clamp(savedWidth, MinWidth, Screen.width);
        var newHeight = Mathf.Clamp(savedHeight, MinHeight, Screen.height);
        
        var newX = (Screen.width - newWidth) / 2f;
        var newY = (Screen.height - newHeight) / 2f;
        
        rectProp.SetValue(new Rect(newX, newY, newWidth, newHeight));
        FixColumnWidths(traverse, newWidth);
    }

    private static void ClampToScreen(ConfigurationManager.ConfigurationManager configurationManager, float scale)
    {
        var traverse = Traverse.Create(configurationManager);
        var rectProp = traverse.Property("SettingWindowRect");
        var rect = rectProp.GetValue<Rect>();
        
        var pivot = new Vector2(Screen.width / 2f, Screen.height / 2f);
        
        var screenW = rect.width * scale;
        var screenH = rect.height * scale;
        var screenX = pivot.x + scale * (rect.x - pivot.x);
        var screenY = pivot.y + scale * (rect.y - pivot.y);
        
        screenW = Mathf.Min(screenW, Screen.width);
        screenH = Mathf.Min(screenH, Screen.height);
        screenX = Mathf.Clamp(screenX, 0, Mathf.Max(0, Screen.width - screenW));
        screenY = Mathf.Clamp(screenY, 0, Mathf.Max(0, Screen.height - screenH));
        
        var newWidth = screenW / scale;
        var newHeight = screenH / scale;
        var newX = pivot.x + (screenX - pivot.x) / scale;
        var newY = pivot.y + (screenY - pivot.y) / scale;

        if (Mathf.Approximately(newWidth, rect.width) && Mathf.Approximately(newHeight, rect.height) && Mathf.Approximately(newX, rect.x) && Mathf.Approximately(newY, rect.y))
            return;
        
        rectProp.SetValue(new Rect(newX, newY, newWidth, newHeight));
        FixColumnWidths(traverse, newWidth);
    }

    private static void FixOverlay(ConfigurationManager.ConfigurationManager configurationManager, float scale)
    {
        var pivot = new Vector2(Screen.width / 2f, Screen.height / 2f);

        var width = Screen.width / scale;
        var height = Screen.height / scale;
        var x = pivot.x * (1f - 1f / scale);
        var y = pivot.y * (1f - 1f / scale);
        
        Traverse.Create(configurationManager).Field("_screenRect").SetValue(new Rect(x, y, width, height));
    }

    private static Rect GetHandleRect(Rect rect)
    {
        return new Rect(rect.xMax, rect.yMax - HandleSize, HandleSize, HandleSize);
    }

    private static void HandleResizeInput(ConfigurationManager.ConfigurationManager __instance, float scale)
    {
        var traverse = Traverse.Create(__instance);
        var rectProp = traverse.Property("SettingWindowRect");
        var rect = rectProp.GetValue<Rect>();
        
        var evt = Event.current;
        var mousePosition = evt.mousePosition;
        var handleRect = GetHandleRect(rect);
        
        switch (evt.type)
        {
            case EventType.MouseDown when handleRect.Contains(mousePosition):
                _isDragging = true;
                _dragStartPosition = mousePosition;
                _dragStartSize = new Vector2(rect.width, rect.height);
                
                evt.Use();
                break;
            
            case EventType.MouseDrag when _isDragging:
                var maxWidth = Screen.width / scale;
                var maxHeight = Screen.height / scale;
                
                var offset = mousePosition - _dragStartPosition;
                var newWidth = Mathf.Clamp(_dragStartSize.x + offset.x, MinWidth, maxWidth);
                var newHeight = Mathf.Clamp(_dragStartSize.y + offset.y, MinHeight, maxHeight);
                
                rectProp.SetValue(new Rect(rect.x, rect.y, newWidth, newHeight));
                
                FixColumnWidths(traverse, newWidth);
                evt.Use();
                break;
            
            case EventType.MouseUp when _isDragging:
                _isDragging = false;
                
                var finalRect = rectProp.GetValue<Rect>();
                Plugin.WindowWidth.Value = finalRect.width;
                Plugin.WindowHeight.Value = finalRect.height;
                
                evt.Use();
                break;
        }
    }

    private static void FixColumnWidths(Traverse traverse, float width)
    {
        traverse.Property("LeftColumnWidth").SetValue(Mathf.RoundToInt(width / 2.5f));
        traverse.Property("RightColumnWidth").SetValue((int)width - Mathf.RoundToInt(width / 2.5f) - 115);
    }

    private static GUIStyle ResizeGripStyle
    {
        get
        {
            if (_resizeGripStyle != null)
                return _resizeGripStyle;

            _resizeGripTexture = new Texture2D(1, 1);
            _resizeGripTexture.SetPixel(0, 0, new Color(0.15f, 0.15f, 0.15f, 0.8f));
            _resizeGripTexture.Apply();

            _resizeGripStyle = new GUIStyle(GUI.skin.box)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 16
            };
            
            _resizeGripStyle.normal.background = _resizeGripTexture;
            _resizeGripStyle.normal.textColor = Color.white;
            
            return _resizeGripStyle;
        }
    }
    
    private static void DrawResizeGrip(ConfigurationManager.ConfigurationManager configurationManager)
    {
        var traverse = Traverse.Create(configurationManager);
        var rectProp = traverse.Property("SettingWindowRect").GetValue<Rect>();
        
        GUI.Box(GetHandleRect(rectProp), "\u25E2", ResizeGripStyle);
    }

    public static void ResetWindowSize()
    {
        _isDragging = false;
        
        Plugin.WindowWidth.Value = Plugin.DefaultWidth;
        Plugin.WindowHeight.Value = Plugin.DefaultHeight;
        
        if (Instance == null)
            return;
        
        var traverse = Traverse.Create(Instance);
        var rectProp = traverse.Property("SettingWindowRect");
        
        var x = (Screen.width - Plugin.DefaultWidth) / 2f;
        var y = (Screen.height - Plugin.DefaultHeight) / 2f;
        
        rectProp.SetValue(new Rect(x, y, Plugin.DefaultWidth, Plugin.DefaultHeight));
        
        FixColumnWidths(traverse, Plugin.DefaultWidth);
    }
}