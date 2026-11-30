using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace DCFApixels.WhimTex
{
    public sealed partial class ShaderGraphWindow
    {
        [Serializable]
        private sealed class NodePreviewViewState : HeightPreviewSettings
        {
            public string scope, node;
        }
        [SerializeField] private List<NodePreviewViewState> nodePreviewViews = new();
        private NodePreviewViewState NodePreviewState(string id)
        {
            string scope = editingSubGraphId ?? string.Empty;
            foreach (var state in nodePreviewViews) if (state.node == id && state.scope == scope) return state;
            var added = new NodePreviewViewState { node = id, scope = scope };
            nodePreviewViews.Add(added); return added;
        }

        private sealed partial class NodePreview
        {
            private NodePreviewViewState viewState;
            private HeightPreviewRenderer heightRenderer;
            private RenderTexture channelTexture;
            private HeightPreviewUI.SettingsPopup heightSettings;
            private ToolbarToggle imageModeButton, heightModeButton;
            private ToolbarButton heightSettingsButton;
            private VisualElement viewControls;
            private bool presentationDirty, heightGeometryDirty = true;

            private void BuildViewControls()
            {
                viewState = window.NodePreviewState(nodeId);
                viewControls = new VisualElement { name = "node-preview-controls" };
                viewControls.AddToClassList("whimtex-node-preview-controls");
                viewControls.RegisterCallback<FocusInEvent>(_ => viewControls.AddToClassList("whimtex-node-preview-controls--focused"));
                viewControls.RegisterCallback<FocusOutEvent>(e =>
                {
                    if (e.relatedTarget is not VisualElement next || !viewControls.Contains(next))
                        viewControls.RemoveFromClassList("whimtex-node-preview-controls--focused");
                });
                imageModeButton = HeightPreviewUI.ModeButton(false, "node-preview-image", () => SetPreviewMode(false));
                heightModeButton = HeightPreviewUI.ModeButton(true, "node-preview-height", () => SetPreviewMode(true));
                viewControls.Add(imageModeButton); viewControls.Add(heightModeButton);
                heightSettingsButton = new ToolbarButton(() =>
                {
                    heightSettings = new HeightPreviewUI.SettingsPopup(viewState, InvalidatePresentation, () =>
                    {
                        heightSettings = null; viewControls.RemoveFromClassList("whimtex-node-preview-controls--open");
                    });
                    viewControls.AddToClassList("whimtex-node-preview-controls--open");
                    UnityEditor.PopupWindow.Show(heightSettingsButton.worldBound, heightSettings);
                }) { name = "node-preview-height-settings", text = "⋮", tooltip = "Height settings" };
                viewControls.Add(heightSettingsButton); viewControls.Add(output); surface.Add(viewControls);
                var badge = HeightPreviewUI.Icon(true);
                badge.AddToClassList("whimtex-node-preview-height-badge"); surface.Add(badge);
                SyncPreviewMode();
                RegisterCallback<DetachFromPanelEvent>(_ => ReleasePresentation());
            }

            private void SetPreviewMode(bool height)
            {
                var node = window.Graph?.FindNode(nodeId);
                if (node == null) return;
                if (node.previewHeight != height)
                    window.Edit("Change Node Preview Mode", graph => graph.FindNode(nodeId).previewHeight = height,
                        structural: false, rebuild: false, layoutOnly: true);
                SyncPreviewMode();
            }

            private void SyncPreviewMode()
            {
                bool height = window.Graph?.FindNode(nodeId)?.previewHeight == true && HeightPreviewRenderer.Supported;
                if (viewState.heightMode != height)
                {
                    viewState.heightMode = height;
                    heightSettings?.editorWindow?.Close();
                    if (!height) ReleaseHeight();
                    InvalidatePresentation(true);
                }
                UpdateViewControls();
            }

            private void UpdateViewControls()
            {
                imageModeButton.SetValueWithoutNotify(!viewState.heightMode);
                heightModeButton.SetValueWithoutNotify(viewState.heightMode);
                heightSettingsButton.EnableInClassList("whimtex-hidden", !viewState.heightMode);
                surface.EnableInClassList("whimtex-node-preview--height", viewState.heightMode);
            }

            private void InvalidatePresentation(bool geometry)
            {
                heightGeometryDirty |= geometry;
                presentationDirty = true;
                canvas.PrioritizePreview(nodeId);
            }

            private void PreviewSourceChanged()
            {
                heightGeometryDirty = presentationDirty = true;
            }

            private void PresentPreview()
            {
                var texture = source.Texture;
                int mask = channelPreview ? output.value switch { "R" => 1, "G" => 2, "B" => 4, "A" => 8, _ => 15 } : 15;
                if (viewState.heightMode && texture != null)
                {
                    ReleaseChannelTexture();
                    heightRenderer ??= new HeightPreviewRenderer();
                    if (heightGeometryDirty || heightRenderer.Geometry == null)
                        heightRenderer.Render(texture, new Vector2Int(window.document.width, window.document.height),
                            texture.width, viewState.heightChannel, viewState.heightScale);
                    // Keep the raw node-preview convention rather than encoding its values twice.
                    image.image = heightRenderer.Display(texture, mask, viewState.heightTexture, encodeGamma: false,
                        highlightOutOfRange: viewState.highlightOutOfRange);
                }
                else if (mask != 15 && texture != null) image.image = DisplayChannel(texture, mask);
                else { ReleaseChannelTexture(); image.image = texture; }
                heightGeometryDirty = presentationDirty = false;
                image.MarkDirtyRepaint();
            }

            private RenderTexture DisplayChannel(RenderTexture texture, int mask)
            {
                var material = WhimTexMaterials.DisplayChannels;
                if (material == null || !material.shader.isSupported)
                    throw new NotSupportedException("Channel preview display shader is unavailable.");
                if (channelTexture == null || channelTexture.width != texture.width || channelTexture.height != texture.height)
                {
                    ReleaseChannelTexture();
                    channelTexture = ProfiledRenderTexture.GetTemporary(texture.descriptor);
                    channelTexture.filterMode = texture.filterMode;
                    channelTexture.wrapMode = TextureWrapMode.Clamp;
                }
                var previous = RenderTexture.active; bool srgb = GL.sRGBWrite;
                try
                {
                    GL.sRGBWrite = false;
                    material.SetVector("_Channels", new Vector4(mask == 1 ? 1 : 0, mask == 2 ? 1 : 0, mask == 4 ? 1 : 0, mask == 8 ? 1 : 0));
                    material.SetFloat("_Exposure", 1);
                    material.SetFloat("_Debug", 0);
                    Graphics.Blit(texture, channelTexture, material);
                    return channelTexture;
                }
                finally { RenderTexture.active = previous; GL.sRGBWrite = srgb; }
            }

            private void ReleaseChannelTexture()
            {
                if (channelTexture == null) return;
                if (ReferenceEquals(image.image, channelTexture)) image.image = null;
                ProfiledRenderTexture.ReleaseTemporary(channelTexture);
                channelTexture = null;
                presentationDirty = true;
            }

            private void ReleasePresentation()
            {
                ReleaseHeight();
                ReleaseChannelTexture();
            }

            private void ReleaseHeight()
            {
                heightSettings?.editorWindow?.Close(); heightSettings = null;
                if (heightRenderer?.Output != null && ReferenceEquals(image.image, heightRenderer.Output)) image.image = null;
                heightRenderer?.Dispose();
                heightGeometryDirty = presentationDirty = true;
            }
        }
    }
}
