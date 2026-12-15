using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using DCFApixels.WhimTex;
using Object = UnityEngine.Object;

// Independent port: complete original body, assertion inputs and finally cleanup retained.
public static class PaintToolSettingsTests
{
    public static string Run() => WhimTex.Tests.UnityC.FixtureContext.Run("PaintToolSettingsTests", Body);
    static void Body()
    {
        var windowType = typeof(DCFApixels.WhimTex.WhimTexWindow);
        var type = windowType.Assembly.GetType("DCFApixels.WhimTex.PaintToolSettings", true);
        var settings = System.Activator.CreateInstance(type, true);
        int checks = 0;
        void Check(bool value, string message)
        { WhimTex.Tests.UnityC.FixtureContext.Context.True(value, message); checks++; }
        T Read<T>(object source, string name) => (T)type.GetField(name).GetValue(source);
        var first = new DCFApixels.WhimTex.DrawingLayerBehaviour();
        var second = new DCFApixels.WhimTex.DrawingLayerBehaviour();
        first.brushSize = 9;
        second.brushSize = 91;
        first.repeatCount = 3;
        second.repeatCount = 8;
        string beforeFirst = UnityEngine.JsonUtility.ToJson(first);
        string beforeSecond = UnityEngine.JsonUtility.ToJson(second);
        Check(Read<float>(settings, "brushSize") == 32f, "Shared brush starts with its own default size");
        Check(Read<int>(settings, "pencilSize") == 1, "Pencil starts at one pixel");
        var right = type.GetMethod("RightBrush", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
        var rightMix = Read<object>(right, "mix");
        var leftMix = Read<object>(settings, "mix");
        Check((float)leftMix.GetType().GetField("paint").GetValue(leftMix) == 1 &&
            (float)rightMix.GetType().GetField("erase").GetValue(rightMix) == 1, "LMB paints and RMB erases by default");
        Check(!ReferenceEquals(Read<object>(right, "dynamics"), Read<object>(settings, "dynamics")), "Independent brush dynamics");
        Check(type.GetField("pencilShape").GetValue(settings).ToString() == "Circle", "Pencil starts with a circular tip");
        var sizeStep = type.GetMethod("GetSizeShortcutStep", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
        foreach (int size in new[] { 1, 5, 15, 19, 20, 50, 100, 500, 4096 })
        {
            float actual = (float)sizeStep.Invoke(null, new object[] { (float)size });
            Check(actual == System.Math.Max(1, size / 10), "Size shortcut step scales gradually: " + size);
        }
        type.GetField("pencilSize").SetValue(settings, 5);
        leftMix.GetType().GetField("smudge").SetValue(leftMix, .4f);
        Check(Read<bool>(settings, "fillContiguous"), "Shared fill defaults to contiguous");
        Check(Read<DCFApixels.WhimTex.FillSampleMode>(settings, "fillSampleMode") ==
            DCFApixels.WhimTex.FillSampleMode.CurrentLayer, "Shared fill defaults to current-layer sampling");
        type.GetField("brushSize").SetValue(settings, 47f);
        type.GetField("fillTolerance").SetValue(settings, 123);
        type.GetField("brushColor").SetValue(settings, UnityEngine.Color.red);
        type.GetMethod("SwapBrushColors", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .Invoke(settings, null);
        Check(Read<UnityEngine.Color>(settings, "secondaryBrushColor") == UnityEngine.Color.red, "Color swap uses shared settings");
        var restored = UnityEngine.JsonUtility.FromJson(UnityEngine.JsonUtility.ToJson(settings), type);
        Check(Read<float>(restored, "brushSize") == 47f && Read<int>(restored, "fillTolerance") == 123,
            "Shared brush/fill settings survive preference serialization");
        Check(Read<int>(restored, "pencilSize") == 5, "Independent pencil size survives preference serialization");
        Check((float)leftMix.GetType().GetField("smudge").GetValue(Read<object>(restored, "mix")) == .4f &&
            (float)rightMix.GetType().GetField("smudge").GetValue(rightMix) == 0, "Independent mixer settings survive serialization");
        Check(UnityEngine.JsonUtility.ToJson(first) == beforeFirst && UnityEngine.JsonUtility.ToJson(second) == beforeSecond,
            "Changing shared tools does not overwrite either layer's legacy or local settings");
        Check(type.GetField("repeatMode") == null && type.GetField("transform") == null,
            "Shared settings do not own layer repetition or transforms");
        var field = windowType.GetField("paintSettings", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        Check(field.FieldType == type && System.Attribute.IsDefined(field, typeof(System.NonSerializedAttribute)),
            "Shared settings are excluded from window Undo snapshots");
        var toolType = windowType.GetNestedType("CanvasTool", System.Reflection.BindingFlags.NonPublic);
        var parseTool = windowType.GetMethod("ParseCanvasTool", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
        foreach (string name in System.Enum.GetNames(toolType))
        {
            bool basic = (int)System.Enum.Parse(toolType, name) <= (int)System.Enum.Parse(toolType, "Shape") ||
                name == "HealingBrush" || name == "SmudgeBrush" || name == "Text" || name == "Gradient" ||
                name == "Crop" || name == "Comment" || name == "VectorPen" || name == "VectorNodes" || name == "VectorBrush" || name == "QuickSelection" || name == "Measure";
            Check(parseTool.Invoke(null, new object[] { name }).ToString() == (name == "SmudgeBrush" || name == "BlurBrush" ? "Brush" : basic ? name : "None"),
                "Only base tools survive preferences: " + name);
        }
        foreach (string invalid in new[] { null, "", "RemovedTool", "999", "-1" })
            Check(parseTool.Invoke(null, new object[] { invalid }).ToString() == "None",
                "Unknown tool preference falls back to None: " + invalid);
        foreach (string name in new[] { "canvasTool", "canvasTransformReturnTool", "lastBaseCanvasTool", "temporaryReturnTool" })
            Check(System.Attribute.IsDefined(windowType.GetField(name,
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic),
                typeof(System.NonSerializedAttribute)), "Tool selection is excluded from Undo: " + name);
        return;
        
    }
}
