using System;
using UnityEngine.UIElements;

namespace DCFApixels.WhimTex
{
    public sealed partial class WhimTexWindow
    {
        [NonSerialized] private Button liveOutputButton;
        [NonSerialized] private bool outputDependencyDirty;

        private void OnOutputTextureChanged(WhimTexDocumentOutputChange change)
        {
            if (healingLayer != null && change.ShouldRefresh(activeDocument)) CancelHealing();
            if (activeDocument == null || !change.ShouldRefresh(activeDocument)) return;
            ResetQuickSelection();
            outputDependencyDirty = true;
            RequestCanvasRender();
        }

        private bool HasDocumentFile => activeDocument != null && TryGetDocumentFile(activeDocument, out string path) && !WhimTexDocumentJson.IsJsonPath(path);

        private Button BuildLiveOutputButton()
        {
            liveOutputButton = new Button(() => ToggleLiveUpdate(activeDocument));
            liveOutputButton.AddToClassList("whimtex-channel-button");
            liveOutputButton.AddToClassList("whimtex-live-output-button");
            var indicator = new VisualElement { pickingMode = PickingMode.Ignore };
            indicator.AddToClassList("whimtex-live-output-indicator");
            var disc = new VisualElement { pickingMode = PickingMode.Ignore };
            disc.AddToClassList("whimtex-live-output-disc");
            indicator.Add(disc);
            liveOutputButton.Add(indicator);
            RefreshLiveOutputButton();
            return liveOutputButton;
        }

        private void RefreshLiveOutputButton() => SetLiveOutputButton(WhimTexDocumentService.PathOf(activeDocument));

        private void SetLiveOutputButton(string path)
        {
            if (liveOutputButton == null) return;
            bool json = WhimTexDocumentJson.IsJsonPath(path);
            bool live = WhimTexDocumentSession.IsLiveFor(activeDocument);
            liveOutputButton.SetEnabled(!json && !string.IsNullOrEmpty(path));
            liveOutputButton.EnableInClassList("whimtex-channel-button--enabled", live);
            liveOutputButton.tooltip = json
                ? "JSON has no imported image. Save as TIFF to use Live Update."
                : string.IsNullOrEmpty(path)
                ? "Save as TIFF first: Live Update edits the imported image of that file."
                : live
                ? "Live Update edits the imported image of this document. Click to stop and restore the imported texture."
                : "Live Update: edit the imported document image in place, so materials show edits without re-encoding the file.";
        }

        private void PublishLiveOutput()
        {
            var full = activeDocument.RenderCanvasWithCache(CanvasMaxSize, canvasEffectCache, false, paintingLayer);
            try { WhimTexDocumentSession.Publish(activeDocument, full); }
            finally { ProfiledRenderTexture.ReleaseTemporary(full); }
        }

        private void StopLiveOutput()
        {
            WhimTexDocumentSession.StopFor(activeDocument, "window closed or document changed");
            RefreshLiveOutputButton();
        }

        private void OnLiveOutputProjectChanged()
        {
            if (!HasDocumentFile) StopLiveOutput();
            else RefreshLiveOutputButton();
        }
    }
}
