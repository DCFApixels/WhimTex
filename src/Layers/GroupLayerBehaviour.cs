using System;
using System.Collections.Generic;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    [Serializable]
    public sealed partial class GroupLayerBehaviour : LayerBehaviour
    {
        public List<Layer> layers { get => Owner.layers; set => Owner.children = value; }
        public GroupCompositing compositing { get => Owner.compositing; set => Owner.compositing = value; }

        internal override bool IsGroup => true;
        internal bool IsPassThrough => Owner.IsPassThrough;
        internal BlendMode EffectiveBlendMode => compositing == GroupCompositing.PassThrough ? BlendMode.Normal : blendMode;

        internal override RenderTexture Render(in LayerRenderContext context)
        {
            // The activeDocument owns both pass-through and isolated group evaluation.
            return null;
        }
    }
    public enum GroupCompositing { PassThrough, Isolated }
}
