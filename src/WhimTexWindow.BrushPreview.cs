using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace DCFApixels.WhimTex
{
    public sealed partial class WhimTexWindow
    {
        [SerializeField] private bool brushPreviewPressure = true;
        [SerializeField] private float brushStrokePreviewScale = 1f;
        [NonSerialized] private Image brushStrokePreview;
        [NonSerialized] private IVisualElementScheduledItem brushStrokePreviewSchedule;
        [NonSerialized] private DrawingLayerBehaviour brushStrokePreviewLayer;
        [NonSerialized] private RenderTexture brushStrokePreviewTexture;
        [NonSerialized] private Material brushStrokePreviewMaterial;
        [NonSerialized] private bool brushStrokePreviewDirty = true;
        [NonSerialized] private bool brushStrokePreviewActive;
        [NonSerialized] private bool brushStrokePreviewHdr;
        [NonSerialized] private float brushPreviewPixelScale;
        [NonSerialized] private AnimationCurve brushPreviewCurve;
        [NonSerialized] private Toggle previewPressureToggle;

        private void BuildBrushStrokePreview(VisualElement parent)
        {
            ReleaseBrushStrokePreview();
            brushStrokePreview = new Image
            {
                scaleMode = ScaleMode.StretchToFill,
                tooltip = "Test stroke on a separate Drawing layer. Large brushes zoom out. The document and its selection stay untouched."
            };
            brushStrokePreview.AddToClassList("whimtex-brush-stroke-preview");
            brushStrokePreview.RegisterCallback<GeometryChangedEvent>(_ => brushStrokePreviewDirty = true);
            brushStrokePreview.RegisterCallback<DetachFromPanelEvent>(_ => ReleaseBrushStrokePreview());
            parent.Add(brushStrokePreview);
            brushStrokePreviewScale = ClampBrushPreviewScale(brushStrokePreviewScale);
            var scale = new Slider("Preview Scale (%)", 5f, 100f)
            {
                value = brushStrokePreviewScale * 100f, showInputField = true,
                tooltip = "Zoom out on the test canvas to see more of the stroke."
            };
            scale.AddToClassList("whimtex-brush-preview-scale");
            scale.RegisterValueChangedCallback(evt =>
            {
                brushStrokePreviewScale = ClampBrushPreviewScale(evt.newValue * .01f);
                scale.SetValueWithoutNotify(brushStrokePreviewScale * 100f);
                brushStrokePreviewDirty = true;
            });
            TrackToolPreferenceChanges(scale);
            parent.Add(scale);
            previewPressureToggle = WhimTexUI.ConfigureField(new Toggle("Simulate Pressure")
                { name = "brushPreviewPressure", value = brushPreviewPressure });
            previewPressureToggle.RegisterValueChangedCallback(evt =>
            {
                brushPreviewPressure = evt.newValue;
                brushStrokePreviewDirty = true;
            });
            TrackToolPreferenceChanges(previewPressureToggle);
            parent.Add(previewPressureToggle);
            brushStrokePreviewSchedule = brushStrokePreview.schedule.Execute(UpdateBrushStrokePreview).Every(75);
            brushStrokePreviewSchedule.Pause();
        }

        private void SetBrushStrokePreviewActive(bool active)
        {
            if (active == brushStrokePreviewActive) return;
            brushStrokePreviewActive = active;
            if (active)
            {
                brushStrokePreviewDirty = true;
                brushStrokePreviewSchedule?.Resume();
            }
            else
            {
                brushStrokePreviewSchedule?.Pause();
                ReleasePreviewDrawing();
            }
        }

        private static Material CreateBrushPreviewMaterial()
        {
            var source = WhimTexMaterials.DisplayChannels;
            if (source == null || !source.shader.isSupported) return null;
            var display = new Material(source) { hideFlags = HideFlags.HideAndDontSave };
            display.SetVector("_Channels", Vector4.one);
            display.SetFloat("_Exposure", 1f);
            display.SetFloat("_Debug", 0f);
            return display;
        }

        private void UpdateBrushStrokePreview()
        {
            if (!brushStrokePreviewActive || brushStrokePreview?.panel == null ||
                EditorApplication.isCompiling || EditorApplication.isUpdating || paintSettings == null) return;
            var curve = WhimTexUserSettings.TabletPressureCurve;
            if (brushStrokePreviewHdr != WhimTexColorInputs.Hdr || brushPreviewPixelScale != CurrentPaintingPixelScale ||
                !ReferenceEquals(curve, brushPreviewCurve))
            {
                brushPreviewCurve = curve;
                brushPreviewPixelScale = CurrentPaintingPixelScale;
                brushStrokePreviewHdr = WhimTexColorInputs.Hdr;
                brushStrokePreviewDirty = true;
            }
            if (!brushStrokePreviewDirty) return;
            float availableWidth = brushStrokePreview.contentRect.width;
            float availableHeight = brushStrokePreview.contentRect.height;
            if (!(availableWidth > 0f && availableHeight > 0f)) return;
            previewPressureToggle.SetValueWithoutNotify(brushPreviewPressure);
            previewPressureToggle.SetEnabled(paintSettings.dynamics.pressure);
            // One canvas pixel per UI point at 100%. Fit large tips by zooming out
            // the whole canvas. Cap the raster budget, keeping diameter / path length.
            float diameter = EffectivePaintSize(paintSettings.brushSize);
            float zoom = Mathf.Min(1f, availableHeight * .5f / diameter) * brushStrokePreviewScale;
            float raster = Mathf.Min(1f / zoom, Mathf.Min(768f / availableWidth, 256f / availableHeight));
            int width = Mathf.Max(1, Mathf.RoundToInt(availableWidth * raster));
            int height = Mathf.Max(1, Mathf.RoundToInt(availableHeight * raster));
            brushStrokePreviewDirty = false;
            var previous = RenderTexture.active;
            bool srgb = GL.sRGBWrite;
            try
            {
                GL.sRGBWrite = false;
                if (brushStrokePreviewMaterial == null)
                {
                    brushStrokePreviewMaterial = CreateBrushPreviewMaterial();
                    if (brushStrokePreviewMaterial == null) return;
                }
                if (brushStrokePreviewTexture == null || brushStrokePreviewTexture.width != width || brushStrokePreviewTexture.height != height)
                {
                    ReleaseBrushStrokePreviewTexture();
                    brushStrokePreviewTexture = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default)
                    {
                        name = "Brush Stroke Preview", hideFlags = HideFlags.HideAndDontSave,
                        filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
                    };
                    brushStrokePreviewTexture.Create();
                }
                var mix = paintSettings.mix;
                var recipe = paintSettings.StrokeRecipe;
                var backdrop = DrawingLayerBehaviour.PreviewBackground(mix);
                if (brushStrokePreviewLayer == null || !brushStrokePreviewLayer.MatchesPanel(width, height, backdrop))
                {
                    ReleasePreviewDrawing();
                    brushStrokePreviewLayer = new DrawingLayerBehaviour();
                    brushStrokePreviewLayer.InitializePanel(width, height, backdrop);
                }
                var parameters = paintSettings.GetScaledStrokeParameters(recipe == BrushRecipe.Erase,
                    WhimTexColorInputs.DisplayColor(paintSettings.brushColor), brushPreviewPixelScale * zoom * raster)
                    .WithMix(mix, recipe);
                using var stroke = brushStrokePreviewLayer.RenderPanelStroke(brushStrokePreviewTexture, brushStrokePreviewMaterial,
                    recipe, mix, parameters, brushPreviewPressure, curve);
                while (stroke.MoveNext()) { }
                brushStrokePreview.image = brushStrokePreviewTexture;
                brushStrokePreview.MarkDirtyRepaint();
            }
            catch (Exception exception)
            {
                // Leave the controls usable. Retry only after a change.
                ReleaseBrushStrokePreviewTexture();
                ReleasePreviewDrawing();
                Debug.LogException(exception);
            }
            finally
            {
                RenderTexture.active = previous;
                GL.sRGBWrite = srgb;
            }
        }

        private void ReleasePreviewDrawing()
        {
            brushStrokePreviewLayer?.ReleaseTransientResources();
            brushStrokePreviewLayer = null;
        }

        private void ReleaseBrushStrokePreviewTexture()
        {
            if (brushStrokePreview != null) brushStrokePreview.image = null;
            if (brushStrokePreviewTexture == null) return;
            brushStrokePreviewTexture.Release();
            DestroyImmediate(brushStrokePreviewTexture);
            brushStrokePreviewTexture = null;
        }

        private static float ClampBrushPreviewScale(float value) =>
            float.IsNaN(value) || float.IsInfinity(value) ? 1f : Mathf.Clamp(value, .05f, 1f);

        private void ReleaseBrushStrokePreview()
        {
            brushStrokePreviewSchedule?.Pause();
            brushStrokePreviewActive = false;
            previewPressureToggle = null;
            brushPreviewCurve = null;
            brushStrokePreviewDirty = true;
            ReleaseBrushStrokePreviewTexture();
            ReleasePreviewDrawing();
            if (brushStrokePreviewMaterial != null) DestroyImmediate(brushStrokePreviewMaterial);
            brushStrokePreviewMaterial = null;
        }
    }
}
