using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace DCFApixels.WhimTex
{
    public sealed partial class WhimTexWindow
    {
        [NonSerialized] private CanvasTool lastBaseCanvasTool;
        [NonSerialized] private CanvasTool temporaryReturnTool;
        [NonSerialized] private bool gradientHandlesSelectedManually;
        [NonSerialized] private WhimTexDocument toolContextDocument, temporaryDocument;
        [NonSerialized] private string toolContextLayerId, temporaryLayerId;
        [NonSerialized] private ShaderParameterCanvasTarget temporaryShaderTarget;
        private VisualElement contextToolSeparator;
        private Button gradientToolButton, uvIslandToolButton, temporaryToolButton;

        private static bool IsBaseCanvasTool(CanvasTool tool) => tool <= CanvasTool.Shape || tool == CanvasTool.HealingBrush || tool == CanvasTool.SmudgeBrush || tool == CanvasTool.Text || tool == CanvasTool.Gradient || tool == CanvasTool.Crop || tool == CanvasTool.Comment || tool == CanvasTool.QuickSelection || tool == CanvasTool.Measure || IsVectorTool(tool);
        private static bool IsTemporaryCanvasTool(CanvasTool tool) =>
            tool == CanvasTool.FXTransform || tool == CanvasTool.FXPoint || tool == CanvasTool.FXNormal;
        private bool IsUvToolAvailable => activeDocument != null && uvEnabled;
        private bool IsContextToolAvailable(CanvasTool tool) =>
            tool == CanvasTool.Lights ? activeDocument != null && lightsExpanded :
            tool == CanvasTool.GradientHandles ? IsGradientCanvasAvailable :
            tool == CanvasTool.UvIslandSelect && IsUvToolAvailable;

        internal static VisualElement CreateTransformToolIcon() => new CanvasToolIcon(CanvasTool.Transform);

        private void BuildContextToolButtons(VisualElement toolbar)
        {
            contextToolSeparator = new VisualElement { pickingMode = PickingMode.Ignore };
            contextToolSeparator.AddToClassList("whimtex-context-tool-separator");
            toolbar.Add(contextToolSeparator);
            gradientToolButton = CreateCanvasToolButton("gradientHandlesTool", CanvasTool.GradientHandles,
                "Gradient Handles. Edit the active layer's gradient on the canvas. Click again or press Escape to return to the basic tool.");
            uvIslandToolButton = CreateCanvasToolButton("uvIslandSelectTool", CanvasTool.UvIslandSelect,
                "UV Island Select. Select islands from the UV reference mesh. Shift adds; Alt subtracts. Escape returns to the basic tool.");
            temporaryToolButton = new Button(ExitContextTool) { name = "temporaryCanvasTool" };
            temporaryToolButton.AddToClassList("whimtex-tool-button");
            temporaryToolButton.Add(new CanvasToolIcon(CanvasTool.FXTransform));
            toolbar.Add(gradientToolButton);
            toolbar.Add(uvIslandToolButton);
            toolbar.Add(temporaryToolButton);
            RefreshContextToolButtons();
        }

        private string TemporaryToolDescription
        {
            get
            {
                var parameter = canvasTool == CanvasTool.FXTransform ? CanvasFXParameter :
                    canvasTool == CanvasTool.FXPoint ? PointParameter : NormalParameter;
                string kind = (temporaryShaderTarget?.IsEffect == true ? "FX " : "Shader ") +
                    (canvasTool == CanvasTool.FXTransform ? "Transform" : canvasTool == CanvasTool.FXPoint ? "Point" : "Normal");
                return kind + (parameter != null ? " · " + parameter.name : string.Empty);
            }
        }

        private void RefreshContextToolButtons()
        {
            bool gradient = IsGradientCanvasAvailable, uv = IsUvToolAvailable, temporary = IsTemporaryCanvasTool(canvasTool);
            contextToolSeparator?.EnableInClassList("whimtex-context-tool--hidden", !gradient && !uv && !temporary);
            RefreshContextButton(gradientToolButton, gradient, canvasTool == CanvasTool.GradientHandles);
            RefreshContextButton(uvIslandToolButton, uv, IsUvSelectionTool);
            RefreshContextButton(temporaryToolButton, temporary, temporary);
            if (temporaryToolButton != null && temporary)
                temporaryToolButton.tooltip = TemporaryToolDescription + ". Edit on canvas; click again or press Escape to return to the previous tool.";
        }

        private static void RefreshContextButton(Button button, bool visible, bool selected)
        {
            button?.EnableInClassList("whimtex-context-tool--hidden", !visible);
            button?.EnableInClassList("whimtex-tool-button--selected", selected);
        }

        private bool ReconcileCanvasToolContext()
        {
            if (Undo.isProcessing || WhimTexDocument.IsRefreshingUndo)
            {
                pointManipulator?.Finish();
                normalManipulator?.Finish();
            }
            Layer layer = GetSelectedLayer();
            string layerId = layer?.Id;
            if (toolContextDocument != activeDocument) gradientHandlesSelectedManually = false;
            bool changedContext = toolContextDocument != activeDocument || toolContextLayerId != layerId;
            toolContextDocument = activeDocument;
            toolContextLayerId = layerId;
            CanvasTool before = canvasTool;
            if (IsTemporaryCanvasTool(canvasTool) && !IsTemporaryTargetValid())
                ChangeCanvasTool(ResolveTemporaryReturnTool());
            if (!IsBaseCanvasTool(canvasTool) && !IsTemporaryCanvasTool(canvasTool) && !IsContextToolAvailable(canvasTool))
                ChangeCanvasTool(lastBaseCanvasTool);
            if (changedContext)
            {
                // A changed active layer ends gestures even when the tool kind stays the same.
                FinishCanvasTransform();
                gradientCreationManipulator?.Cancel();
                bool gradientLayer = layer?.Behaviour is GradientLayerBehaviour;
                if (!gradientLayer && canvasTool == CanvasTool.GradientHandles && !gradientHandlesSelectedManually)
                    ChangeCanvasTool(lastBaseCanvasTool);
                else if (gradientLayer && IsGradientCanvasAvailable && !IsTemporaryCanvasTool(canvasTool) &&
                    canvasTool != CanvasTool.Gradient && canvasTool != CanvasTool.Crop && canvasTool != CanvasTool.Comment &&
                    canvasTool != CanvasTool.Lights && canvasTool != CanvasTool.Measure)
                    ChangeCanvasTool(CanvasTool.GradientHandles);
            }
            return changedContext || before != canvasTool;
        }

        private bool IsTemporaryTargetValid()
        {
            if (temporaryDocument != activeDocument || temporaryLayerId != GetSelectedLayer()?.Id) return false;
            return canvasTool == CanvasTool.FXTransform ? CanvasFXParameter != null :
                canvasTool == CanvasTool.FXPoint ? PointParameter != null :
                canvasTool == CanvasTool.FXNormal && NormalParameter != null;
        }

        private CanvasTool ResolveTemporaryReturnTool()
        {
            if (IsBaseCanvasTool(temporaryReturnTool)) return temporaryReturnTool;
            bool sameContext = temporaryDocument == activeDocument &&
                (temporaryReturnTool == CanvasTool.UvIslandSelect || temporaryLayerId == GetSelectedLayer()?.Id);
            return sameContext && IsContextToolAvailable(temporaryReturnTool) ? temporaryReturnTool : lastBaseCanvasTool;
        }

        private void ExitContextTool()
        {
            if (IsBaseCanvasTool(canvasTool)) return;
            ChangeCanvasTool(IsTemporaryCanvasTool(canvasTool) ? ResolveTemporaryReturnTool() : lastBaseCanvasTool);
            RefreshToolkitInterface();
            toolkitCanvas?.Focus();
        }

        private bool HandleContextToolEscape(KeyDownEvent evt)
        {
            if (evt.keyCode != KeyCode.Escape || evt.ctrlKey || evt.commandKey || evt.altKey || IsBaseCanvasTool(canvasTool)) return false;
            if (canvasTransformManipulator?.IsDragging == true || pointManipulator?.IsDragging == true || normalManipulator?.IsDragging == true)
                FinishCanvasTransform(true);
            else ExitContextTool();
            WhimTexUI.ConsumeEvent(evt);
            return true;
        }

        private void ActivateTemporaryTool(CanvasTool tool, ShaderFX effect, string id)
        {
            if (activeDocument == null || GetSelectedLayer() is not Layer layer || effect == null) return;
            var type = tool == CanvasTool.FXPoint ? ShaderParameterType.Point :
                tool == CanvasTool.FXNormal ? ShaderParameterType.Normal : ShaderParameterType.Transform2D;
            ActivateShaderParameterTool(tool, new ShaderParameterCanvasTarget(
                new ShaderGraphEditorTarget(activeDocument, layer.Id, effect, effectTarget: true), id, type));
        }

        private ShaderParameter CanvasShaderParameter(CanvasTool tool, ShaderParameterType type) =>
            canvasTool == tool && temporaryShaderTarget?.Type == type &&
            temporaryShaderTarget.MatchesSelection(activeDocument, GetSelectedLayer()) ? temporaryShaderTarget.Parameter : null;

        internal static void EditShaderParameter(ShaderGraphEditorTarget owner, ShaderParameterType type, string id)
        {
            if (owner == null || type != ShaderParameterType.Point && type != ShaderParameterType.Normal &&
                type != ShaderParameterType.Transform2D) return;
            var target = new ShaderParameterCanvasTarget(owner, id, type);
            if (!target.IsReady) return;
            WhimTexWindow best = null;
            foreach (var window in Resources.FindObjectsOfTypeAll<WhimTexWindow>())
                if (target.MatchesSelection(window.activeDocument, window.GetSelectedLayer()) &&
                    (best == null || window == focusedWindow || best != focusedWindow && window.AgentFocusOrder > best.AgentFocusOrder)) best = window;
            if (best == null) return;
            best.ActivateShaderParameterTool(type == ShaderParameterType.Point ? CanvasTool.FXPoint :
                type == ShaderParameterType.Normal ? CanvasTool.FXNormal : CanvasTool.FXTransform, target);
        }

        private static void EditFXParameter(ShaderFX effect, string id, ShaderParameterType type)
        {
            if (effect == null || WhimTexApi.IsShaderFXContentLocked(effect)) return;
            WhimTexWindow best = null;
            foreach (var window in Resources.FindObjectsOfTypeAll<WhimTexWindow>())
                if (window.activeDocument != null && window.GetSelectedLayer() is Layer layer && layer.fx.Contains(effect) &&
                    !WhimTexApi.IsLayerContentLocked(window.activeDocument, layer) &&
                    (best == null || window == focusedWindow || best != focusedWindow && window.AgentFocusOrder > best.AgentFocusOrder)) best = window;
            if (best == null)
            {
                if (type == ShaderParameterType.Transform2D)
                    EditorUtility.DisplayDialog("FX Transform", "Select a layer using this FX in a WhimTex window first.", "OK");
                return;
            }
            EditShaderParameter(new ShaderGraphEditorTarget(best.activeDocument, best.GetSelectedLayer().Id, effect, effectTarget: true), type, id);
        }

        private void ActivateShaderParameterTool(CanvasTool tool, ShaderParameterCanvasTarget target)
        {
            if (!IsTemporaryCanvasTool(tool) || !target.MatchesSelection(activeDocument, GetSelectedLayer())) return;
            ReconcileCanvasToolContext();
            bool same = canvasTool == tool && target.Matches(temporaryShaderTarget);
            if (same) { ExitContextTool(); return; }
            CanvasTool returnTool = IsTemporaryCanvasTool(canvasTool) ? temporaryReturnTool : canvasTool;
            ChangeCanvasTool(tool);
            temporaryReturnTool = returnTool;
            temporaryDocument = activeDocument;
            temporaryLayerId = GetSelectedLayer()?.Id;
            temporaryShaderTarget = target;
            RefreshToolkitInterface();
            Focus();
            toolkitCanvas?.Focus();
        }

        private void ChangeCanvasTool(CanvasTool tool)
        {
            lastPickedLayer = null;
            if (tool != CanvasTool.GradientHandles && !IsTemporaryCanvasTool(tool))
                gradientHandlesSelectedManually = false;
            CanvasTool previous = IsTemporaryCanvasTool(canvasTool) ? ResolveTemporaryReturnTool() : canvasTool;
            if (previous != tool && !IsTemporaryCanvasTool(tool) &&
                (IsBaseCanvasTool(previous) || IsContextToolAvailable(previous)))
                previousCanvasTool = previous;
            StopKeyboardNudge();
            lightManipulator?.End(false);
            commentManipulator?.Cancel();
            areaSelectionManipulator?.Cancel();
            if (canvasTool != tool) CancelQuickSelection();
            shapeManipulator?.Cancel();
            vectorManipulator?.Cancel();
            if (canvasTool != tool) cropManipulator?.Reset();
            else cropManipulator?.CancelGesture();
            textManipulator?.Cancel();
            gradientCreationManipulator?.Cancel();
            EndTextEditing(false);
            CancelCanvasEyedropper();
            CancelCanvasZoomGesture();
            FinishCanvasTransform();
            FinishPaintingStroke();
            if (tool != CanvasTool.Brush && editingRightBrush) SwitchBrushEditor();
            temporaryShaderTarget = null;
            temporaryDocument = null;
            temporaryLayerId = null;
            bool changePixelCanvas = (canvasTool == CanvasTool.Pencil) != (tool == CanvasTool.Pencil);
            if (IsBaseCanvasTool(tool))
            {
                if (tool == CanvasTool.Transform && lastBaseCanvasTool != CanvasTool.Transform)
                {
                    canvasTransformReturnTool = lastBaseCanvasTool;
                }
                lastBaseCanvasTool = tool;
            }
            canvasTool = tool;
            RefreshCanvasMeasureTool();
            SaveToolPreferences();
            selectedCanvasGuide = -1;
            lineAnchorLayer = null;
            toolkitCanvas?.Overlays.Refresh();
            RevealActiveCanvasTool();
            if (changePixelCanvas) ScheduleCanvas("canvas.tool");
        }

        private bool HandlePreviousCanvasToolKey(KeyDownEvent evt)
        {
            if (evt.keyCode != CanvasToolToggleKey || evt.ctrlKey || evt.commandKey || evt.altKey || evt.shiftKey)
                return false;
            WhimTexUI.ConsumeEvent(evt);
            if (canvasToolToggleKeyHeld) return true;
            canvasToolToggleKeyHeld = true;
            if (paintingLayer != null || healingPointer >= 0 || activeLayerDrag != null ||
                canvasTransformManipulator?.IsDragging == true || canvasZoomManipulator?.IsDragging == true ||
                canvasGuideManipulator?.IsDragging == true || gradientCanvasManipulator?.IsDragging == true ||
                pointManipulator?.IsDragging == true || normalManipulator?.IsDragging == true ||
                vectorManipulator?.IsDragging == true || shapeManipulator?.IsDragging == true || cropManipulator?.IsDragging == true || textManipulator?.IsDragging == true ||
                gradientCreationManipulator?.IsDragging == true || areaSelectionManipulator?.HasGesture == true ||
                measureManipulator?.IsDragging == true)
                return true;
            ReconcileCanvasToolContext();
            if (IsTemporaryCanvasTool(canvasTool))
                ExitContextTool();
            else if (previousCanvasTool is CanvasTool previous &&
                (IsBaseCanvasTool(previous) || IsContextToolAvailable(previous)))
                SetCanvasTool(previous);
            return true;
        }
    }
}
