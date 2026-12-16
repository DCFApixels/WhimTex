using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace DCFApixels.WhimTex
{
    public sealed partial class WhimTexWindow
    {
        private string selectedBrushPreset { get => paintSettings.Preset; set => paintSettings.Preset = value; }
        private string selectedBrushPresetSnapshot { get => paintSettings.PresetSnapshot; set => paintSettings.PresetSnapshot = value; }
        [NonSerialized] private Button brushPresetButton;

        private static string GetDraggedBrushPresetPath()
        {
            if (DragAndDrop.GetGenericData(DraggedDocumentIdKey) != null) return null;
            var objects = DragAndDrop.objectReferences;
            if (objects.Length != 1 || !(objects[0] is BrushPresetAsset)) return null;
            string path = AssetDatabase.GetAssetPath(objects[0]);
            return string.IsNullOrEmpty(path) ? null : path;
        }

        private void OnBrushPresetDragUpdated(DragUpdatedEvent evt)
        {
            if (GetDraggedBrushPresetPath() == null) return;
            ClearToolkitDropIndicator();
            ClearFooterDropIndicator();
            DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
            evt.StopImmediatePropagation();
        }

        private void OnBrushPresetDragPerform(DragPerformEvent evt)
        {
            string path = GetDraggedBrushPresetPath();
            if (path == null) return;
            DragAndDrop.AcceptDrag();
            evt.StopImmediatePropagation();
            ClearToolkitDropIndicator();
            ClearFooterDropIndicator();
            FinishPaintingStroke();
            LoadBrushPreset(PresetLibraryPaths.PhysicalPath(path));
        }

        private void BuildBrushPresetControls(VisualElement parent)
        {
            var row = new VisualElement();
            row.AddToClassList("whimtex-brush-preset-row");
            brushPresetButton = new Button(() => ShowBrushLibrary(true)) { name = "openBrushLibrary" };
            brushPresetButton.AddToClassList("whimtex-brush-preset-picker");
            row.Add(brushPresetButton);
            var save = new Button(SaveBrushPresetAs) { text = "Save As…", tooltip = "Save the brush and its tip as a portable preset. Palette colors are not included." };
            save.AddToClassList("whimtex-brush-preset-save");
            row.Add(save);
            parent.Add(row);
            RefreshBrushPresetButton();
        }

        private string BrushPresetSnapshot() => JsonUtility.ToJson(BrushPresetLibrary.Capture(paintSettings)) + "\n" +
            paintSettings.brushTipGuid + ":" + paintSettings.brushTipLocalId + "\n" + paintSettings.brushTipPresetPath;

        private void RefreshBrushPresetButton()
        {
            if (brushPresetButton == null || paintSettings == null) return;
            string name = string.IsNullOrEmpty(selectedBrushPreset) ? "Custom Brush" : brushHistory.Name(selectedBrushPreset);
            if (!string.IsNullOrEmpty(selectedBrushPreset) && selectedBrushPresetSnapshot != BrushPresetSnapshot()) name += " *";
            brushPresetButton.text = name + "  ›";
            brushLibrary?.RefreshSelection();
            brushPresetButton.tooltip = "Choose a brush preset. * means the current brush differs from the saved preset. Changes are not saved automatically.";
        }

        private void ShowBrushLibraryMenu()
        {
            try
            {
                var menu = new GenericMenu();
                menu.AddItem(new GUIContent("Refresh"), false, () => brushLibrary.Reload());
                menu.AddSeparator("");
                menu.AddItem(new GUIContent("Save As…"), false, SaveBrushPresetAs);
                menu.AddItem(new GUIContent("Save to Project…"), false, () => SaveBrushPresetAs(true));
                bool canOverwrite = Path.IsPathRooted(selectedBrushPreset) && File.Exists(selectedBrushPreset);
                if (canOverwrite)
                {
                    try { BrushPresetLibrary.ValidateDestination(selectedBrushPreset); }
                    catch { canOverwrite = false; }
                }
                if (canOverwrite) menu.AddItem(new GUIContent("Overwrite Selected…"), false, () => SaveBrushPreset(selectedBrushPreset));
                else menu.AddDisabledItem(new GUIContent("Overwrite Selected…"));
                menu.AddItem(new GUIContent("Open Brushes Folder"), false, () =>
                {
                    try { Directory.CreateDirectory(BrushPresetLibrary.Folder); EditorUtility.RevealInFinder(BrushPresetLibrary.Folder); }
                    catch (Exception exception) { ShowBrushPresetError(exception); }
                });
                menu.AddItem(new GUIContent("Library Settings…"), false, WhimTexUserSettingsWindow.Open);
                menu.ShowAsContext();
            }
            catch (Exception exception) { ShowBrushPresetError(exception); }
        }

        private bool LoadBrushPreset(string path, Func<BrushPresetLibrary.Preset> create = null, bool? right = null)
        {
            Texture2D tip = null;
            BrushPresetLibrary.Preset preset = null;
            try
            {
                preset = create != null ? create() : BrushPresetLibrary.Load(path, out tip);
                // Prepare fallible resources before changing the active button.
                if (preset.dynamics.source == BrushTipSource.HLSL && BrushTipProgram.ReadDynamic(preset.dynamics.hlslCode))
                    preset.dynamics.EnsureHlsl();
                if (right.HasValue && !SelectBrushSlot(right.Value)) return false;
                ApplyPaintToolChange(() => paintSettings.ApplyPreset(preset, tip, path));
                RememberBrushPreset(path, preset);
                return true;
            }
            catch (Exception exception)
            {
                ShowBrushPresetError(exception);
                return false;
            }
            finally
            {
                if (preset != null && paintSettings.dynamics != preset.dynamics)
                {
                    preset.dynamics.ReleaseHlsl();
                    if (tip != null) DestroyImmediate(tip);
                }
            }
        }

        private void RememberBrushPreset(string path, BrushPresetLibrary.Preset preset)
        {
            paintSettings.PresetRevision = preset.revision;
            brushHistory.Track(path, preset.presetId);
            selectedBrushPreset = path;
            selectedBrushPresetSnapshot = BrushPresetSnapshot();
            var recent = brushHistory.recent;
            recent.Remove(path);
            recent.Insert(0, path);
            if (recent.Count > 12) recent.RemoveRange(12, recent.Count - 12);
            PruneBrushLinks();
            brushLibrary?.RefreshRecent();
            SaveToolPreferences();
            RefreshBrushPresetButton();
        }

        private void SaveBrushPresetAs()
        {
            SaveBrushPresetAs(false);
        }

        private void SaveBrushPresetAs(bool project)
        {
            try
            {
                string folder = brushLibrary?.SaveDirectory(project) ?? (project ? Application.dataPath : BrushPresetLibrary.Folder);
                Directory.CreateDirectory(folder);
                string name = string.IsNullOrEmpty(selectedBrushPreset) ? "Brush" : brushHistory.Name(selectedBrushPreset);
                string path = EditorUtility.SaveFilePanel("Save Brush Preset", folder, name, BrushPresetLibrary.Extension);
                if (!string.IsNullOrEmpty(path)) SaveBrushPreset(path);
            }
            catch (Exception exception) { ShowBrushPresetError(exception); }
        }

        private void SaveBrushPreset(string path)
        {
            try
            {
                path = BrushPresetLibrary.ValidateDestination(path);
                string current = File.Exists(path) ? BrushPresetLibrary.Revision(path) : null;
                string name = Path.GetFileNameWithoutExtension(path);
                if (paintSettings.HasPresetConflict(path, current))
                {
                    int choice = EditorUtility.DisplayDialogComplex("Brush Changed on Disk",
                        $"'{name}' changed since you selected it. Save a separate copy to keep both versions.",
                        "Save As…", "Cancel", "Overwrite");
                    if (choice == 0) SaveBrushPresetAs(PresetLibraryPaths.AssetPath(path) != null);
                    if (choice != 2) return;
                }
                else if (current != null && !EditorUtility.DisplayDialog("Overwrite Brush Preset",
                    $"Replace '{name}' with the current brush? A .bak copy will be kept.", "Overwrite", "Cancel")) return;
                var preset = BrushPresetLibrary.SaveChecked(path, paintSettings, current);
                if (!string.IsNullOrEmpty(paintSettings.brushTipPresetPath))
                {
                    paintSettings.brushTipPresetPath = path;
                    SavePaintToolSettings();
                }
                RememberBrushPreset(path, preset);
                brushLibrary?.PublishEdit(path);
                ShowNotification(new GUIContent("Brush preset saved."));
            }
            catch (Exception exception) { ShowBrushPresetError(exception); }
        }

        private static void ShowBrushPresetError(Exception exception) =>
            EditorUtility.DisplayDialog("Brush Presets", exception.Message, "OK");
    }
}
