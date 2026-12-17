using UnityEngine;

namespace DCFApixels.WhimTex
{
    internal enum PencilShape { Circle, Square, Diamond }

    internal readonly struct PaintStrokeParameters
    {
        internal readonly Color Color;
        internal readonly float Size;
        internal readonly float Hardness;
        internal readonly float SpacingPixels;
        private readonly float spacingFraction;
        internal readonly bool Erase;
        internal readonly bool WrapCanvas;
        internal readonly bool PixelPerfect;
        internal readonly PencilShape Shape;
        internal readonly Texture SelectionMask;
        internal readonly BrushDynamics Dynamics;
        internal readonly bool StandardColorInputs;
        internal readonly float Pressure;
        internal readonly int WriteChannels;
        internal readonly BrushMix Mix;
        internal readonly BrushMix Modulation;
        internal bool VaryStamps => Modulation != null || Dynamics?.PerStamp == true;
        internal bool RoundRetouch => PaintToolSettings.RoundRetouch(Dynamics, spacingFraction);
        internal readonly float PaintAlpha;
        internal readonly RenderTexture Sample;
        internal readonly bool SampleInCanvasSpace;

        internal PaintStrokeParameters WithSample(RenderTexture texture, bool canvas)
            => new PaintStrokeParameters(this, texture, canvas);

        private PaintStrokeParameters(PaintStrokeParameters source, RenderTexture texture, bool canvas)
        {
            this = source;
            Sample = texture;
            SampleInCanvasSpace = canvas;
        }
        internal BrushRecipe PreviewRecipe => Mix != null
            ? PaintToolSettings.ResolveRecipe(Mix, Dynamics, spacingFraction)
            : Erase ? BrushRecipe.Erase : BrushRecipe.Paint;

        internal bool StampBlend => Mix != null || Dynamics?.BlendsEachStamp(Erase) == true;
        internal bool PressureOpacity => Mix == null && Dynamics?.PressureOpacity == true;

        internal PaintStrokeParameters WithMix(BrushMix mix, BrushRecipe recipe)
            => new PaintStrokeParameters(this, mix, recipe);

        private PaintStrokeParameters(PaintStrokeParameters source, BrushMix mix, BrushRecipe recipe)
        {
            this = source;
            Mix = recipe == BrushRecipe.Mix ? mix : null;
            bool pressure = Dynamics?.pressure == true && (Erase ? mix.pressureErase : mix.pressurePaint).enabled;
            Modulation = Mix != null || pressure || (!Erase && (mix.reservoir || mix.PicksUp)) ? mix : null;
            var color = source.Color;
            PaintAlpha = Mathf.Clamp01(color.a);
            // Only the paint component uses the palette's alpha, also in single-action mode.
            color.a = Mix != null ? 1f : recipe == BrushRecipe.Erase ? mix.erase : PaintAlpha * mix.paint;
            Color = color;
        }


        internal static Vector2 SnapPencilCenter(Vector2 uv, int width, int height, float size)
        {
            float offset = ((Mathf.RoundToInt(size) & 1) == 0) ? 0f : 0.5f;
            return new Vector2((Mathf.Floor(uv.x * width + 0.5f - offset) + offset) / width,
                (Mathf.Floor(uv.y * height + 0.5f - offset) + offset) / height);
        }

        internal PaintStrokeParameters WithCanvasWrap() => new PaintStrokeParameters(this, true, SelectionMask);
        internal PaintStrokeParameters WithSelectionMask(Texture mask) => new PaintStrokeParameters(this, WrapCanvas, mask);
        internal PaintStrokeParameters WithDynamics(BrushDynamics dynamics) => new PaintStrokeParameters(this, dynamics);

        private PaintStrokeParameters(PaintStrokeParameters source, BrushDynamics dynamics)
        {
            this = source;
            Dynamics = PixelPerfect ? null : dynamics;
        }

        internal bool OverlapsCanvas(Vector2 center, int width, int height)
        {
            if (WrapCanvas) return true;
            float radiusX = Size * .5f / Mathf.Max(1, width);
            float radiusY = Size * .5f / Mathf.Max(1, height);
            return center.x + radiusX > 0f && center.x - radiusX < 1f &&
                   center.y + radiusY > 0f && center.y - radiusY < 1f;
        }

        private PaintStrokeParameters(PaintStrokeParameters source, bool wrap, Texture mask)
        {
            this = source;
            WrapCanvas = wrap;
            SelectionMask = mask;
        }

        private PaintStrokeParameters(PaintStrokeParameters source, float pressure)
        {
            this = source;
            Pressure = float.IsFinite(pressure) ? Mathf.Clamp01(pressure) : 1f;
        }

        internal PaintStrokeParameters WithPressure(float pressure) => new PaintStrokeParameters(this, pressure);

        private PaintStrokeParameters(PaintStrokeParameters source, int channels)
        {
            this = source;
            WriteChannels = channels & 15;
        }

        internal PaintStrokeParameters WithWriteProtection(int channels)
            => new PaintStrokeParameters(this, channels);

        internal float SpacingAtPressure(float pressure) => PixelPerfect ? SpacingPixels
            : Mathf.Max(.5f, Size * spacingFraction * (Dynamics?.SizePressure(pressure) ?? 1f));

        // Blur and Healing already supply a scaled diameter, including subpixel sizes.
        internal PaintStrokeParameters(float size, float hardness, bool wrapCanvas, Texture selection = null)
            : this(Color.white, 1f, hardness, 0f, false, pixelScale: size)
        {
            WrapCanvas = wrapCanvas;
            SelectionMask = selection;
        }

        internal PaintStrokeParameters(Color color, float size, float hardness, float spacing, bool erase,
            bool pixelPerfect = false, PencilShape shape = PencilShape.Circle, BrushDynamics dynamics = null, bool standardColorInputs = false,
            float pixelScale = 1f)
        {
            Modulation = Mix = null;
            PaintAlpha = 1;
            Sample = null;
            SampleInCanvasSpace = false;
            Color = color;
            float scaledSize = Mathf.Max(1f, size) * pixelScale;
            Size = pixelPerfect ? Mathf.Max(1f, Mathf.Round(scaledSize)) : Mathf.Max(.0001f, scaledSize);
            Hardness = pixelPerfect ? 1f : Mathf.Clamp01(hardness);
            spacingFraction = Mathf.Clamp(spacing, DrawingLayerBehaviour.MinimumBrushSpacing, DrawingLayerBehaviour.MaximumBrushSpacing);
            SpacingPixels = pixelPerfect ? Mathf.Max(1f, Mathf.Floor(Size * 0.16f)) : Mathf.Max(.5f, Size * spacingFraction);
            Erase = erase;
            WrapCanvas = false;
            SelectionMask = null;
            PixelPerfect = pixelPerfect;
            Shape = shape;
            Dynamics = pixelPerfect ? null : dynamics;
            StandardColorInputs = standardColorInputs;
            Pressure = 1f;
            WriteChannels = dynamics?.writeChannels ?? 15;
        }
    }
}
