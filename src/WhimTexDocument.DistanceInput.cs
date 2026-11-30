using System;

namespace DCFApixels.WhimTex
{
    public sealed partial class WhimTexDocument
    {
        [NonSerialized] private EffectRenderCache distanceInputVersions;

        internal ulong DistanceInputStamp(TargetedLayerBehaviour effect)
        {
            distanceInputVersions ??= new EffectRenderCache();
            return distanceInputVersions.DistanceInputStamp(this, effect);
        }
    }
}
