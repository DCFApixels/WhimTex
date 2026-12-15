using UnityEngine;

namespace DCFApixels.WhimTex
{
    internal static class ProceduralUv
    {
        internal static LayerRenderContext Prepare(Material material, Layer layer, in LayerRenderContext context)
        {
            bool enabled = context.applyTransform && layer.EffectiveTiling == TransformTilingMode.Unbounded;
            material.SetInt("_UnboundedUv", enabled ? 1 : 0);
            if (!enabled) return context;
            layer.SetRenderInverse(material, "_UvRow", context);
            return context.WithoutTransform();
        }
    }
}
