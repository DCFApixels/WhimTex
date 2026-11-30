using System;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    [Serializable]
    public sealed partial class OutlineLayerBehaviour : DistanceFieldLayerBehaviour
    {
        public DistanceMetric metric = DistanceMetric.EuclideanAntialiased;
        public SharpDistanceMode sharpMode = SharpDistanceMode.Unrestricted;
        public float miterLimit = 4f;
        public SourceChannel sourceChannel = SourceChannel.Alpha;
        public Color outlineColor = Color.white;
        public float outlineWidth = 4f;
        public float outlineSoftness = 1f;
        public float outlineOffset;
        public bool fillCenter;
        public Color fillColor = Color.white;
        public OutlinePosition outlinePosition = OutlinePosition.Outside;
        internal override bool RequiresColorInput => sourceChannel != SourceChannel.Alpha;
        internal override string TimingName => "render.outline";
        internal override DistanceFieldSpec Describe(float unit) => new DistanceFieldSpec(metric, (int)sourceChannel,
            128, Vector2.zero, SDFLayerBehaviour.SourceEdges.Transparent, sharpMode, miterLimit, 0, false);

        internal override void ConfigurePresentation(Material shader, int width, int height, float unit)
        {
            float thickness = Mathf.Max(0, outlineWidth * unit);
            float lower = outlinePosition == OutlinePosition.Outside ? 0 :
                outlinePosition == OutlinePosition.Inside ? -thickness : -thickness * .5f;
            lower += outlineOffset * unit;
            shader.SetVector("_OutlineRange", new Vector4(lower, lower + thickness, Mathf.Max(0, outlineSoftness * unit), fillCenter ? 1 : 0));
            shader.SetVector("_OutlineColor", HdrUtility.Decode(outlineColor));
            shader.SetVector("_FillColor", HdrUtility.Decode(fillColor));
        }

        public override string ToString() => $"Outline: {outlineWidth:0.##} px";

        public enum OutlinePosition
        {
            Outside,
            Inside,
            Center
        }

        public enum SourceChannel
        {
            Alpha,
            Red,
            Green,
            Blue,
            Luminance
        }
    }

}
