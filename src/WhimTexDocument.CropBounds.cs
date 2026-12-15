using UnityEngine;

namespace DCFApixels.WhimTex
{
    public sealed partial class WhimTexDocument
    {
        // Crop measures recoverable pixels in canvas space, including the layer transform.
        internal RenderTexture RenderCropLayerContent(Layer layer, EffectRenderCache cache)
            => RenderOwnContent(layer, width, height, cache, applyTransform: true);
    }
}
