using System;
using System.Collections.Generic;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    public enum ShaderGraphValueType { Float, Float2, Float3, Float4, Boolean, Texture, Gradient, Curve, Color, Transform2D, Matrix2x2, Matrix3x3, Matrix4x4, Texture2DArray, Texture3D }
    public enum ShaderGraphInputSource { Value, UVX, UVY }
    public enum ShaderGraphWrap { Clamp, Repeat, Mirror, Transparent }
    public enum ShaderGraphFilter { Point, Bilinear }
    public enum ShaderGraphBufferResolution { Canvas, Custom }
    public enum ShaderGraphConstant { PI, TAU, PHI, E, SQRT2 }
    public enum ShaderGraphNodeKind
    {
        Parameter = 0,
        Constant = 1,
        UV = 2,
        CanvasData = 3,
        TextureSize = 4,
        SampleTexture = 5,
        SampleGradient = 6,
        SampleCurve = 7,
        Split = 8,
        Combine = 9,
        Add = 10,
        Subtract = 11,
        Multiply = 12,
        Divide = 13,
        Minimum = 14,
        Maximum = 15,
        Clamp = 16,
        Absolute = 17,
        OneMinus = 18,
        Negate = 19,
        Power = 20,
        SquareRoot = 21,
        Floor = 22,
        Ceiling = 23,
        Round = 24,
        Fraction = 25,
        Sine = 26,
        Cosine = 27,
        Lerp = 28,
        Remap = 29,
        Step = 30,
        Smoothstep = 31,
        Length = 32,
        Distance = 33,
        DotProduct = 34,
        Normalize = 35,
        Compare = 36,
        Select = 37,
        TransformUV = 38,
        Shape = 40,
        Blend = 41,
        Output = 42,
        Reroute = 43,
        CustomFunction = 44,
        Swizzle = 45,
        InstanceIndex = 46,
        Time = 47,
        Random = 49,
        Checkerboard = 50,
        Stripes = 51,
        Grid = 52,
        Rings = 53,
        GradientFactor = 54,
        CombineDistance = 55,
        PolarCoordinates = 56,
        Repeat = 57,
        Mirror = 58,
        Kaleidoscope = 59,
        VectorDisplacement = 61,
        Twirl = 62,
        BulgePinch = 63,
        Wave = 64,
        Ripple = 65,
        Hue = 66,
        Saturation = 67,
        Exposure = 68,
        Lightness = 69,
        Levels = 70,
        ColorBalance = 71,
        Posterize = 72,
        ConvertColor = 73,
        Luminance = 74,
        GradientMap = 75,
        ColorCurves = 76,
        ColorMask = 77,
        HueRange = 78,
        MixColor = 79,
        SetAlpha = 80,
        HeightToNormal = 81,
        NormalBlend = 82,
        HeightToDistortion = 83,
        NormalToDistortion = 84,
        Sign = 85,
        Saturate = 86,
        Modulo = 87,
        Arctangent2 = 88,
        Arcsine = 89,
        Arccosine = 90,
        Exponential = 91,
        Log = 92,
        CrossProduct = 93,
        Reflection = 94,
        Refract = 95,
        And = 96,
        Or = 97,
        Not = 98,
        NormalEncode = 99,
        NormalDecode = 100,
        NormalStrength = 101,
        NormalLighting = 102,
        Premultiply = 103,
        Unpremultiply = 104,
        Flipbook = 105,
        Dither = 108,
        Blur = 109,
        Sharpen = 110,
        EdgeDetection = 111,
        Dilate = 112,
        Erode = 113,
        SubGraph = 114,
        SubGraphInput = 115,
        SubGraphOutput = 116,
        InverseLerp = 117,
        PixelateUV = 118,
        ChannelMixer = 119,
        WhiteBalance = 120,
        DirectionalBlur = 121,
        RadialBlur = 122,
        HeightBlend = 123,
        TileUV = 124,
        PerspectiveUV = 125,
        RotateAboutAxis = 127,
        Blackbody = 128,
        SlopeBlur = 129,
        BilateralBlur = 130,
        SampleInput = 131,
        CanvasPosition = 132,
        PerlinNoise = 133,
        ValueNoise = 134,
        ValueCubicNoise = 135,
        OpenSimplex2Noise = 136,
        OpenSimplex2SNoise = 137,
        FlowNoise = 138,
        CellularNoise = 139,
        GaborNoise = 142,
        SpotsNoise = 143,
        WhiteNoise = 144,
        BlueNoise = 145,
        OpenSimplex2WarpNoise = 146,
        OpenSimplex2ReducedWarpNoise = 147,
        BasicGridWarpNoise = 148,
        Buffer = 149,
        Fractal = 150,
        ShardNoise = 151,
        LightCount = 152,
        LightDirection = 153,
        LightColor = 154,
        LightAttenuation = 155,
        TriangleVoronoiNoise = 156,
        CausticsNoise = 158,
        Caustics = 159,
        RangeMask = 160,
        Expression = 161,
        ForBegin = 162,
        ForEnd = 163,
        ApplyTransform2D = 164,
        Scatter = 165,
        ScatterInstance = 166,
        RGBShift = 167,
        Tangent = 168,
        Arctangent = 169,
        HyperbolicSine = 170,
        HyperbolicCosine = 171,
        HyperbolicTangent = 172,
        RandomRange = 175,
        Truncate = 176,
        NoiseSineWave = 177,
        SawtoothWave = 178,
        SquareWave = 179,
        TriangleWave = 180,
        Reciprocal = 181,
        ReciprocalSquareRoot = 182,
        Value = 183,
        MatrixConstruction = 184,
        MatrixDeterminant = 185,
        MatrixSplit = 186,
        MatrixTranspose = 187,
        Projection = 188,
        Rejection = 189,
        FresnelEffect = 190,
        SphereMask = 191,
        Transform = 192,
        DDX = 193,
        DDY = 194,
        FWidth = 195,
        Append = 196,
        Switch = 197,
        FadeTransition = 198,
        ReplaceColor = 199,
        Contrast = 200,
        NormalReconstructZ = 201,
        NormalUnpack = 202,
        RadialShear = 203,
        All = 204,
        Any = 205,
        IsNaN = 206,
        IsInfinite = 207,
        ParallaxMapping = 208,
        ParallaxOcclusionMapping = 209,
        HeightCurvature = 210, HeightToAO = 211, HeightShadow = 212,
        PaletteQuantize = 213, Supersample = 214, MakeTileable = 215,
        FlowWarp = 216, Median = 217, Kuwahara = 218, NormalCurvature = 219, Truchet = 220,
        SoftSign = 221, InverseSoftSign = 222, ConvertAngle = 223, ErosionNoise = 224,
        EulerToQuaternion = 225, QuaternionToEuler = 226, RotateByQuaternion = 227,
        QuaternionMultiply = 228, QuaternionInverse = 229, QuaternionSlerp = 230,
        ChannelMask = 231, Flip = 232, InvertColors = 233, SampleFlipbookBlending = 234, Halftone = 235,
        FlowMap = 236, SampleFlowMap = 237, SampleTexture2DArray = 238, BranchOnInputConnection = 239,
        GatherTexture2D = 240,
        SampleTexture3D = 241,
        Spherize = 242,
        Preview = 243, Nand = 244, Dropdown = 245, FeedbackBuffer = 246,
    }

    [Serializable]
    public sealed class ShaderGraphInput
    {
        public string port;
        public ShaderGraphValueType type;
        public Vector4 value;
        public ShaderGraphInputSource source;
        // Inline serialization materializes null classes, including unused numeric inputs.
        [SerializeReference] public ShaderParameter resource;

        internal static bool IsResource(ShaderGraphValueType type) => type is
            ShaderGraphValueType.Texture or ShaderGraphValueType.Texture2DArray or ShaderGraphValueType.Texture3D or
                ShaderGraphValueType.Gradient or ShaderGraphValueType.Curve or ShaderGraphValueType.Transform2D;

        internal static ShaderParameter DefaultResource(ShaderGraphValueType type) => type switch
        {
            ShaderGraphValueType.Transform2D => new ShaderParameter { type = ShaderParameterType.Transform2D },
            ShaderGraphValueType.Texture => new ShaderParameter { type = ShaderParameterType.Texture2D },
            ShaderGraphValueType.Texture2DArray => new ShaderParameter { type = ShaderParameterType.Texture2DArray },
            ShaderGraphValueType.Texture3D => new ShaderParameter { type = ShaderParameterType.Texture3D },
            ShaderGraphValueType.Gradient => new ShaderParameter { type = ShaderParameterType.Gradient, gradientValue = new WhimTexGradient() },
            ShaderGraphValueType.Curve => new ShaderParameter { type = ShaderParameterType.Curve, curveValue = WhimTexCurveTexture.Default() },
            _ => throw new ArgumentException("A resource input type is required.", nameof(type))
        };
    }

    [Serializable]
    public sealed class ShaderGraphNode
    {
        public string id = Guid.NewGuid().ToString("N");
        public ShaderGraphNodeKind kind;
        public Vector2 position;
        public ShaderGraphValueType valueType;
        [SerializeReference] public ShaderParameter literal;
        public Vector4[] matrixRows;
        public ShaderGraphConstant constant;
        public string swizzle = "xxxx";
        public string expression = "A";
        public string loopPartnerId;
        public string parameterId;
        public int option;
        public ShaderGraphFilterQuality filterQuality;
        public bool floorPredicate = true;
        public bool adaptiveSharpen;
        public bool kuwaharaHighPrecision = false;
        public bool paletteKeys;
        public bool rangeLuminance;
        public List<ShaderGraphSwitchCase> switchCases;
        public ShaderGraphFractal fractal;
        public ShaderGraphNoiseDimensions noiseDimensions = ShaderGraphNoiseDimensions.TwoD;
        public ShaderGraphNoiseDistribution noiseDistribution;
        public ShaderGraphNoiseMetric noiseMetric;
        public ShaderGraphNoiseOutput noiseOutput = ShaderGraphNoiseOutput.F1;
        public bool noiseFiltering;
        public bool noisePeriodic;
        public bool scatterPeriodic;
        public bool halftoneFixedShape;
        public bool halftoneInverted;
        public bool noiseInverted;
        public bool causticsWhiteBalance = true;
        public ShaderGraphAngleUnit inputAngleUnit = ShaderGraphAngleUnit.Degrees;
        public ShaderGraphAngleUnit outputAngleUnit = ShaderGraphAngleUnit.Radians;
        public ShaderGraphRotationOrder rotationOrder = ShaderGraphRotationOrder.ZXY;
        public ShaderGraphColorSpace inputColorSpace;
        public ShaderGraphColorSpace outputColorSpace = ShaderGraphColorSpace.SRGB;
        public ShaderGraphChannel channel;
        public ShaderGraphDerivative derivative;
        public ShaderGraphHeightSource heightSource;
        public bool hdr = true;
        public ShaderGraphWrap wrap;
        public ShaderGraphFilter filter = ShaderGraphFilter.Bilinear;
        public ShaderGraphBufferResolution bufferResolution = ShaderGraphBufferResolution.Canvas;
        public Vector2Int bufferSize = new Vector2Int(512, 512);
        public List<ShaderGraphInput> inputs = new List<ShaderGraphInput>();
        public string functionId;
        public string subGraphId;
        public Vector2 codeSize;
        public bool codeExpanded = true;
        public bool previewExpanded = true;
        public bool portsCollapsed;
        public bool previewHeight;
        public string previewOutput;
        public string userColor;
        public string dropdownName, dropdownDefault;
        public List<ShaderGraphDropdownOption> dropdownOptions;
        public List<ShaderGraphDropdownSelection> dropdownSelections;
        [NonSerialized] internal ShaderGraphFunction function;
        [NonSerialized] internal ShaderGraphExpression expressionCache;
        [NonSerialized] internal ShaderGraphPort[] switchPortsCache;
        [NonSerialized] internal ShaderGraphSubGraph subGraph;
        [NonSerialized] internal ShaderGraphInterfacePort interfacePort;
        [NonSerialized] internal string uniformNodeId, uniformPort;
        [NonSerialized] internal bool expandedInterface;
        [NonSerialized] internal bool branchInputConnected;
        [NonSerialized] internal string resolvedDropdownOption;
        [NonSerialized] internal ShaderGraphPort[] dropdownPortsCache;
        internal ShaderGraphNode CopyForCompilation() => (ShaderGraphNode)MemberwiseClone();

        public ShaderGraphInput FindInput(string port)
        {
            foreach (var input in inputs) if (input.port == port) return input;
            return null;
        }
    }

    [Serializable]
    public sealed class ShaderGraphEdge
    {
        public string outputNode, outputPort = "Out", inputNode, inputPort;
    }

    [Serializable]
    public sealed class ShaderGraphNote
    {
        public string id = Guid.NewGuid().ToString("N");
        public string title = "Note", contents = "";
        public Vector2 position, size = new Vector2(200, 160);
        public int theme, fontSize = 1;
        public float hueShift;
    }

    [Serializable]
    public sealed class ShaderGraphGroup
    {
        public string id = Guid.NewGuid().ToString("N");
        public string title = "Group";
        public Vector2 position;
        public List<string> elements = new List<string>();
    }

    [Serializable]
    public sealed partial class ShaderGraph
    {
        public int version = 1;
        public List<ShaderParameter> parameters = new List<ShaderParameter>();
        [SerializeReference] public List<ShaderGraphParameterItem> parameterLayout = new List<ShaderGraphParameterItem>();
        public List<ShaderGraphNode> nodes = new List<ShaderGraphNode>();
        public List<ShaderGraphEdge> edges = new List<ShaderGraphEdge>();
        public List<ShaderGraphFunction> functions = new List<ShaderGraphFunction>();
        public List<ShaderGraphSource> sources = new List<ShaderGraphSource>();
        public List<ShaderGraphNote> notes = new List<ShaderGraphNote>();
        public List<ShaderGraphGroup> groups = new List<ShaderGraphGroup>();
        public List<ShaderGraphSubGraph> subGraphs = new List<ShaderGraphSubGraph>();
        [NonSerialized] internal ShaderGraphSubGraph activeSubGraph;

        internal void PruneGroups()
        {
            var ids = new HashSet<string>();
            foreach (var node in nodes) ids.Add(node.id);
            foreach (var note in notes) ids.Add(note.id);
            foreach (var group in groups) group.elements.RemoveAll(id => !ids.Contains(id));
        }

        public ShaderGraphFunction FindFunction(string id) => functions?.Find(f => f != null && f.id == id);
        internal void BindFunctions()
        {
            BindNodeDefinitions(nodes, activeSubGraph);
            if (subGraphs != null) foreach (var definition in subGraphs) if (definition != null) BindNodeDefinitions(definition.nodes, definition);
        }
        internal void PruneFunctions()
        {
            var used = new HashSet<string>();
            foreach (var node in AllNodes()) if (node.kind == ShaderGraphNodeKind.CustomFunction) used.Add(node.functionId);
            functions.RemoveAll(f => f != null && !used.Contains(f.id));
            used.Clear();
            var byId = new Dictionary<string, ShaderGraphSource>();
            foreach (var source in sources) if (source?.id != null) byId.TryAdd(source.id, source);
            var pending = new Stack<string>();
            foreach (var f in functions) if (!string.IsNullOrEmpty(f.sourceId)) pending.Push(f.sourceId);
            while (pending.Count != 0)
            {
                string id = pending.Pop();
                if (!used.Add(id) || !byId.TryGetValue(id, out var source) || source.includes == null) continue;
                foreach (var include in source.includes) if (include?.sourceId != null) pending.Push(include.sourceId);
            }
            sources.RemoveAll(s => s != null && !used.Contains(s.id));
        }

        public static ShaderGraph CreateDefault()
        {
            var graph = new ShaderGraph();
            var tint = new ShaderParameter { name = "_Tint", type = ShaderParameterType.Color, colorValue = Color.white };
            graph.parameters.Add(tint);
            var parameter = ShaderGraphNodes.Create(ShaderGraphNodeKind.Parameter, new Vector2(40, 80));
            parameter.parameterId = tint.id;
            var output = ShaderGraphNodes.Create(ShaderGraphNodeKind.Output, new Vector2(360, 80));
            graph.nodes.Add(parameter); graph.nodes.Add(output);
            graph.edges.Add(new ShaderGraphEdge { outputNode = parameter.id, inputNode = output.id, inputPort = "RGBA" });
            return graph;
        }

        public ShaderGraphNode FindNode(string id)
        {
            if (nodes != null) foreach (var node in nodes) if (node != null && node.id == id) return node;
            return null;
        }
        public ShaderParameter FindParameter(string id)
        {
            if (parameters != null) foreach (var parameter in parameters) if (parameter != null && parameter.id == id) return parameter;
            return null;
        }
        public void Validate() => ShaderGraphCompiler.ValidateStorage(this);
    }

    internal readonly struct ShaderGraphPort
    {
        internal readonly string name;
        internal readonly ShaderGraphValueType? type;
        internal readonly Vector4 value;
        internal readonly bool uvDefault, canvasSizeDefault;
        internal ShaderGraphPort(string name, ShaderGraphValueType? type = null, Vector4 value = default, bool uvDefault = false, bool canvasSizeDefault = false)
        { this.name = name; this.type = type; this.value = value; this.uvDefault = uvDefault; this.canvasSizeDefault = canvasSizeDefault; }
    }

    internal static partial class ShaderGraphNodes
    {
        static ShaderGraphPort P(string name, ShaderGraphValueType? type = null, float value = 0) => new ShaderGraphPort(name, type, Vector4.one * value);
        static ShaderGraphPort UV(string name = "UV", ShaderGraphValueType type = ShaderGraphValueType.Float2)
            => new ShaderGraphPort(name, type, default, true);
        internal static readonly ShaderGraphNodeKind[] Kinds = (ShaderGraphNodeKind[])Enum.GetValues(typeof(ShaderGraphNodeKind));
        internal static bool HasFeedback(ShaderGraph graph) => graph != null &&
            (graph.nodes.Exists(n => n?.kind == ShaderGraphNodeKind.FeedbackBuffer) ||
             graph.subGraphs.Exists(s => s?.nodes?.Exists(n => n?.kind == ShaderGraphNodeKind.FeedbackBuffer) == true));
        static readonly Dictionary<ShaderGraphNodeKind, ShaderGraphPort[]> ports = BuildPorts();
        static readonly ShaderGraphPort[] none = Array.Empty<ShaderGraphPort>();
        static Dictionary<ShaderGraphNodeKind, ShaderGraphPort[]> BuildPorts()
        {
            var map = new Dictionary<ShaderGraphNodeKind, ShaderGraphPort[]>();
            map[ShaderGraphNodeKind.InstanceIndex] = new[] { P("Start", ShaderGraphValueType.Float), P("Scale", ShaderGraphValueType.Float, 1) };
            map[ShaderGraphNodeKind.Time] = new[] { P("Start", ShaderGraphValueType.Float), P("Scale", ShaderGraphValueType.Float, 1) };
            foreach (var kind in new[] { ShaderGraphNodeKind.Add, ShaderGraphNodeKind.Subtract, ShaderGraphNodeKind.Minimum, ShaderGraphNodeKind.Maximum, ShaderGraphNodeKind.Distance, ShaderGraphNodeKind.DotProduct })
                map[kind] = new[] { P("A"), P("B") };
            foreach (var kind in new[] { ShaderGraphNodeKind.Multiply, ShaderGraphNodeKind.Divide, ShaderGraphNodeKind.Power })
                map[kind] = new[] { P("A", null, 1), P("B", null, 1) };
            foreach (var kind in new[] { ShaderGraphNodeKind.Absolute, ShaderGraphNodeKind.OneMinus, ShaderGraphNodeKind.Negate, ShaderGraphNodeKind.SquareRoot, ShaderGraphNodeKind.Floor, ShaderGraphNodeKind.Ceiling, ShaderGraphNodeKind.Round, ShaderGraphNodeKind.Truncate, ShaderGraphNodeKind.Fraction, ShaderGraphNodeKind.Length, ShaderGraphNodeKind.Normalize, ShaderGraphNodeKind.Split })
                map[kind] = new[] { P("In") };
            map[ShaderGraphNodeKind.DDX] = map[ShaderGraphNodeKind.DDY] = map[ShaderGraphNodeKind.FWidth] = new[] { P("In") };
            map[ShaderGraphNodeKind.Clamp] = new[] { P("In"), P("Min"), P("Max", null, 1) };
            map[ShaderGraphNodeKind.Lerp] = new[] { P("A"), P("B", null, 1), P("T", ShaderGraphValueType.Float, .5f) };
            map[ShaderGraphNodeKind.InverseLerp] = new[] { P("A"), P("B", null, 1), P("T") };
            map[ShaderGraphNodeKind.Remap] = new[] { P("In"), P("InMin", ShaderGraphValueType.Float), P("InMax", ShaderGraphValueType.Float, 1), P("OutMin", ShaderGraphValueType.Float), P("OutMax", ShaderGraphValueType.Float, 1) };
            map[ShaderGraphNodeKind.Step] = new[] { P("Edge", null, .5f), P("In") };
            map[ShaderGraphNodeKind.Smoothstep] = new[] { P("Min"), P("Max", null, 1), P("In") };
            map[ShaderGraphNodeKind.RangeMask] = new[] { P("In"), P("Center", ShaderGraphValueType.Float, .5f), P("Width", ShaderGraphValueType.Float, .2f), P("Feather", ShaderGraphValueType.Float) };
            map[ShaderGraphNodeKind.Compare] = new[] { P("A", ShaderGraphValueType.Float), P("B", ShaderGraphValueType.Float) };
            map[ShaderGraphNodeKind.Select] = new[] { P("Condition", ShaderGraphValueType.Boolean), P("True", null, 1), P("False") };
            map[ShaderGraphNodeKind.BranchOnInputConnection] = new[] { P("Connected", null, 1), P("NotConnected") };
            map[ShaderGraphNodeKind.ApplyTransform2D] = new[] { P("Transform", ShaderGraphValueType.Transform2D), UV() };
            map[ShaderGraphNodeKind.TextureSize] = new[] { P("Texture", ShaderGraphValueType.Texture) };
            map[ShaderGraphNodeKind.SampleTexture] = new[] { P("Texture", ShaderGraphValueType.Texture), UV() };
            map[ShaderGraphNodeKind.SampleInput] = new[] { UV() };
            map[ShaderGraphNodeKind.SampleGradient] = new[] { P("Gradient", ShaderGraphValueType.Gradient), UV("T", ShaderGraphValueType.Float) };
            map[ShaderGraphNodeKind.SampleCurve] = new[] { P("Curve", ShaderGraphValueType.Curve), UV("T", ShaderGraphValueType.Float) };
            map[ShaderGraphNodeKind.TransformUV] = new[] { UV(), P("Offset", ShaderGraphValueType.Float2), P("Scale", ShaderGraphValueType.Float2, 1), P("Rotation", ShaderGraphValueType.Float), P("Center", ShaderGraphValueType.Float2, .5f) };
            map[ShaderGraphNodeKind.Shape] = new[] { UV(), P("Center", ShaderGraphValueType.Float2, .5f), P("Size", ShaderGraphValueType.Float2, .5f), P("Radius", ShaderGraphValueType.Float, .1f), P("Feather", ShaderGraphValueType.Float) };
            map[ShaderGraphNodeKind.Blend] = new[] { P("Background", ShaderGraphValueType.Color), P("Foreground", ShaderGraphValueType.Color, 1), P("Opacity", ShaderGraphValueType.Float, 1) };
            map[ShaderGraphNodeKind.Output] = new[] { P("RGBA", ShaderGraphValueType.Color, 1), P("AlphaScale", ShaderGraphValueType.Float, 1) };
            map[ShaderGraphNodeKind.Reroute] = new[] { P("In") };
            map[ShaderGraphNodeKind.Preview] = new[] { P("In") };
            map[ShaderGraphNodeKind.Swizzle] = new[] { P("In") };
            map[ShaderGraphNodeKind.ForBegin] = new[] { P("Iterations", ShaderGraphValueType.Float, 4), P("Initial") };
            map[ShaderGraphNodeKind.ForEnd] = new[] { P("Value") };
            map[ShaderGraphNodeKind.Combine] = new[] { P("X", ShaderGraphValueType.Float), P("Y", ShaderGraphValueType.Float), P("Z", ShaderGraphValueType.Float), P("W", ShaderGraphValueType.Float, 1) };
            map[ShaderGraphNodeKind.MatrixConstruction] = new[] { P("M0", ShaderGraphValueType.Float4), P("M1", ShaderGraphValueType.Float4),
                P("M2", ShaderGraphValueType.Float4), P("M3", ShaderGraphValueType.Float4) };
            map[ShaderGraphNodeKind.MatrixDeterminant] = map[ShaderGraphNodeKind.MatrixSplit] = map[ShaderGraphNodeKind.MatrixTranspose] =
                new[] { P("In", ShaderGraphValueType.Matrix2x2) };
            BuildProceduralPorts(map);
            BuildColorPorts(map);
            BuildSamplingPorts(map);
            BuildExtendedPorts(map);
            BuildSurfacePorts(map);
            BuildImageFilterPorts(map);
            BuildCausticsPorts(map);
            BuildScatterPorts(map);
            BuildUtilityPorts(map);
            return map;
        }
        internal static IReadOnlyList<ShaderGraphPort> Inputs(ShaderGraphNode node) => node.kind == ShaderGraphNodeKind.CustomFunction
            ? node.function?.InputPorts() ?? none : node.kind == ShaderGraphNodeKind.Expression ? ShaderGraphExpression.Get(node).ports : SubGraphInputs(node) ?? NoiseInputs(node) ?? ParallaxInputs(node) ?? (node.kind == ShaderGraphNodeKind.Shape ? ShapeInputs(node) :
            UsesHeightTexture(node.kind) && node.heightSource == ShaderGraphHeightSource.Value ? heightValuePorts :
            UtilityInputs(node) ?? SurfaceInputs(node) ?? ExtendedInputs(node) ?? (ports.TryGetValue(node.kind, out var result) ? result : none));
        // Shared fixed layouts are read-only to callers; definition-owned outputs stay dynamic.
        static readonly string[] standardOutput = { "Out" },
            loopBeginOutputs = { "Index", "Value" }, loopEndOutputs = { "Result" },
            transformOutputs = { "Local", "Input" }, componentOutputs = { "X", "Y", "Z", "W" },
            matrixOutputs = { "4x4", "3x3", "2x2" }, matrixSplitOutputs = { "M0", "M1", "M2", "M3" },
            sampleColorOutputs = { "Out", "R", "G", "B", "A" },
            canvasPositionOutputs = { "Normalized", "AspectX", "AspectY" },
            canvasDataOutputs = { "Size", "Texel", "PixelScale" }, textureSizeOutputs = { "Size", "Texel" },
            repeatOutputs = { "Out", "Cell" }, shapeOutputs = { "Out", "Distance" },
            distanceOutputs = { "Out", "Mask" }, heightBlendOutputs = { "Height", "Mask" },
            tileOutputs = { "UV", "Cell", "Center", "Random", "Mask" }, uvMaskOutputs = { "UV", "Mask" },
            refractOutputs = { "Refracted", "Intensity" },
            halftoneOutputs = { "Mask", "Coverage", "CellUV", "CellCenterUV" },
            flowMapOutputs = { "UVA", "UVB", "Blend" }, feedbackOutputs = { "Out", "Previous" };
        internal static string[] Outputs(ShaderGraphNode node) => NoiseOutputs(node) ?? node.kind switch
        {
            ShaderGraphNodeKind.Output => Array.Empty<string>(),
            ShaderGraphNodeKind.Refract => refractOutputs,
            ShaderGraphNodeKind.Halftone => halftoneOutputs,
            ShaderGraphNodeKind.FlowMap => flowMapOutputs,
            ShaderGraphNodeKind.FeedbackBuffer => feedbackOutputs,
            ShaderGraphNodeKind.Spherize => uvMaskOutputs,
            ShaderGraphNodeKind.GatherTexture2D => gatherTextureOutputs,
            ShaderGraphNodeKind.ForBegin => loopBeginOutputs,
            ShaderGraphNodeKind.ForEnd => loopEndOutputs,
            ShaderGraphNodeKind.ScatterInstance => scatterInstanceOutputs,
            ShaderGraphNodeKind.ApplyTransform2D => transformOutputs,
            ShaderGraphNodeKind.CausticsNoise or ShaderGraphNodeKind.Caustics => noiseGrain,
            ShaderGraphNodeKind.CustomFunction => node.function?.OutputPorts() ?? Array.Empty<string>(),
            ShaderGraphNodeKind.SubGraph => node.subGraph?.OutputNames() ?? Array.Empty<string>(),
            ShaderGraphNodeKind.SubGraphOutput => Array.Empty<string>(),
            ShaderGraphNodeKind.Split => componentOutputs,
            ShaderGraphNodeKind.MatrixConstruction => matrixOutputs,
            ShaderGraphNodeKind.MatrixSplit => matrixSplitOutputs,
            _ when HasSampleColorOutputs(node.kind) => sampleColorOutputs,
            ShaderGraphNodeKind.CanvasPosition => canvasPositionOutputs,
            ShaderGraphNodeKind.CanvasData => canvasDataOutputs,
            ShaderGraphNodeKind.TextureSize => textureSizeOutputs,
            ShaderGraphNodeKind.Repeat => repeatOutputs,
            ShaderGraphNodeKind.Shape or ShaderGraphNodeKind.Truchet => shapeOutputs,
            ShaderGraphNodeKind.CombineDistance or ShaderGraphNodeKind.ReplaceColor => distanceOutputs,
            ShaderGraphNodeKind.HeightCurvature or ShaderGraphNodeKind.NormalCurvature => curvatureOutputs,
            ShaderGraphNodeKind.HeightBlend => heightBlendOutputs,
            ShaderGraphNodeKind.TileUV => tileOutputs,
            ShaderGraphNodeKind.PerspectiveUV => uvMaskOutputs,
            _ => standardOutput
        };
        internal static string Name(ShaderGraphNodeKind kind) => ShaderPreparationEnvironment.Current?.Name(kind) ?? (kind switch
        {
            ShaderGraphNodeKind.BulgePinch => "Bulge / Pinch",
            ShaderGraphNodeKind.RGBShift => "RGB Shift",
            ShaderGraphNodeKind.Arctangent2 => "Arctangent2",
            ShaderGraphNodeKind.FWidth => "FWidth",
            ShaderGraphNodeKind.IsNaN => "Is NaN",
            ShaderGraphNodeKind.EulerToQuaternion => "Euler to Quaternion",
            ShaderGraphNodeKind.QuaternionToEuler => "Quaternion to Euler",
            ShaderGraphNodeKind.RotateByQuaternion => "Rotate by Quaternion",
            ShaderGraphNodeKind.SampleTexture2DArray => "Sample Texture 2D Array",
            ShaderGraphNodeKind.SampleTexture3D => "Sample Texture 3D",
            ShaderGraphNodeKind.GatherTexture2D => "Gather Texture 2D",
            ShaderGraphNodeKind.BranchOnInputConnection => "Branch On Input Connection",
            _ => UnityEditor.ObjectNames.NicifyVariableName(kind.ToString())
        });
        internal static string Category(ShaderGraphNodeKind kind) => ImageFilterCategory(kind) ?? UtilityCategory(kind) ?? NoiseCategory(kind) ?? SurfaceCategory(kind) ?? ExtendedCategory(kind) ?? kind switch
        {
            ShaderGraphNodeKind.Parameter or ShaderGraphNodeKind.Value or ShaderGraphNodeKind.Constant or ShaderGraphNodeKind.UV or ShaderGraphNodeKind.CanvasData or
            ShaderGraphNodeKind.CanvasPosition or ShaderGraphNodeKind.InstanceIndex or ShaderGraphNodeKind.Time => "Input",
            ShaderGraphNodeKind.TextureSize or ShaderGraphNodeKind.SampleTexture or ShaderGraphNodeKind.SampleTexture2DArray or
                ShaderGraphNodeKind.SampleTexture3D or ShaderGraphNodeKind.GatherTexture2D or ShaderGraphNodeKind.SampleInput or ShaderGraphNodeKind.SampleGradient or
                ShaderGraphNodeKind.SampleCurve or ShaderGraphNodeKind.SampleFlipbookBlending or ShaderGraphNodeKind.SampleFlowMap or
                ShaderGraphNodeKind.Buffer or ShaderGraphNodeKind.FeedbackBuffer => "Sampling",
            ShaderGraphNodeKind.Split or ShaderGraphNodeKind.Combine or ShaderGraphNodeKind.Swizzle or
                ShaderGraphNodeKind.ChannelMask or ShaderGraphNodeKind.Flip => "Channel",
            ShaderGraphNodeKind.Distance or ShaderGraphNodeKind.DotProduct => "Math/Vector",
            ShaderGraphNodeKind.Absolute or ShaderGraphNodeKind.Length or ShaderGraphNodeKind.Negate or
            ShaderGraphNodeKind.Normalize or ShaderGraphNodeKind.Posterize => "Math/Advanced",
            ShaderGraphNodeKind.Add or ShaderGraphNodeKind.Divide or ShaderGraphNodeKind.Multiply or
            ShaderGraphNodeKind.Power or ShaderGraphNodeKind.SquareRoot or ShaderGraphNodeKind.Subtract => "Math/Basic",
            ShaderGraphNodeKind.DDX or ShaderGraphNodeKind.DDY or ShaderGraphNodeKind.FWidth => "Math/Derivative",
            ShaderGraphNodeKind.InverseLerp or ShaderGraphNodeKind.Lerp or ShaderGraphNodeKind.Smoothstep => "Math/Interpolation",
            ShaderGraphNodeKind.Random => "Math/Random",
            ShaderGraphNodeKind.MatrixConstruction or ShaderGraphNodeKind.MatrixDeterminant or
            ShaderGraphNodeKind.MatrixSplit or ShaderGraphNodeKind.MatrixTranspose => "Math/Matrix",
            ShaderGraphNodeKind.Clamp or ShaderGraphNodeKind.Fraction or ShaderGraphNodeKind.Maximum or
            ShaderGraphNodeKind.Minimum or ShaderGraphNodeKind.OneMinus or ShaderGraphNodeKind.RandomRange or
            ShaderGraphNodeKind.RangeMask or ShaderGraphNodeKind.Remap => "Math/Range",
            ShaderGraphNodeKind.Ceiling or ShaderGraphNodeKind.Floor or ShaderGraphNodeKind.Round or
            ShaderGraphNodeKind.Step or ShaderGraphNodeKind.Truncate => "Math/Round",
            ShaderGraphNodeKind.NoiseSineWave or ShaderGraphNodeKind.SawtoothWave or
            ShaderGraphNodeKind.SquareWave or ShaderGraphNodeKind.TriangleWave => "Math/Wave",
            ShaderGraphNodeKind.Checkerboard or ShaderGraphNodeKind.Stripes or ShaderGraphNodeKind.Grid or ShaderGraphNodeKind.Rings or
                ShaderGraphNodeKind.GradientFactor or ShaderGraphNodeKind.Halftone => "Procedural/Pattern",
            ShaderGraphNodeKind.Shape or ShaderGraphNodeKind.CombineDistance => "Procedural/Shape",
            ShaderGraphNodeKind.Fractal => "Procedural",
            ShaderGraphNodeKind.Scatter or ShaderGraphNodeKind.ScatterInstance => "Procedural/Scatter",
            ShaderGraphNodeKind.CausticsNoise => "Procedural/Noise",
            ShaderGraphNodeKind.Caustics or ShaderGraphNodeKind.RGBShift => "Filter",
            ShaderGraphNodeKind.ApplyTransform2D or ShaderGraphNodeKind.TransformUV or ShaderGraphNodeKind.PixelateUV or ShaderGraphNodeKind.PolarCoordinates or ShaderGraphNodeKind.Repeat or ShaderGraphNodeKind.Mirror or ShaderGraphNodeKind.Kaleidoscope => "UV",
            ShaderGraphNodeKind.VectorDisplacement or ShaderGraphNodeKind.Twirl or ShaderGraphNodeKind.BulgePinch or
            ShaderGraphNodeKind.Wave or ShaderGraphNodeKind.Ripple or ShaderGraphNodeKind.FlowMap or ShaderGraphNodeKind.Spherize => "UV/Distortion",
            ShaderGraphNodeKind.Hue or ShaderGraphNodeKind.Saturation or ShaderGraphNodeKind.Exposure or ShaderGraphNodeKind.Lightness or
            ShaderGraphNodeKind.Levels or ShaderGraphNodeKind.ColorBalance or ShaderGraphNodeKind.ChannelMixer or
                ShaderGraphNodeKind.WhiteBalance or ShaderGraphNodeKind.InvertColors => "Color/Adjustments",
            ShaderGraphNodeKind.ConvertColor or ShaderGraphNodeKind.Luminance => "Color/Conversion",
            ShaderGraphNodeKind.GradientMap or ShaderGraphNodeKind.ColorCurves => "Color/Mapping",
            ShaderGraphNodeKind.ColorMask or ShaderGraphNodeKind.HueRange => "Color/Selection",
            ShaderGraphNodeKind.MixColor or ShaderGraphNodeKind.Blend => "Color/Mixing",
            ShaderGraphNodeKind.SetAlpha => "Color/Alpha",
            ShaderGraphNodeKind.HeightToNormal or ShaderGraphNodeKind.NormalBlend => "Normal",
            ShaderGraphNodeKind.HeightToDistortion or ShaderGraphNodeKind.NormalToDistortion => "UV/Distortion",
            ShaderGraphNodeKind.Output => "Output",
            ShaderGraphNodeKind.Reroute or ShaderGraphNodeKind.Preview => "Utility",
            ShaderGraphNodeKind.ForBegin or ShaderGraphNodeKind.ForEnd => "Utility",
            ShaderGraphNodeKind.CustomFunction or ShaderGraphNodeKind.Expression => "Utility",
            ShaderGraphNodeKind.SubGraph or ShaderGraphNodeKind.SubGraphInput or ShaderGraphNodeKind.SubGraphOutput => "Sub Graph",
            ShaderGraphNodeKind.Blur or ShaderGraphNodeKind.Sharpen or ShaderGraphNodeKind.EdgeDetection or ShaderGraphNodeKind.Dilate or ShaderGraphNodeKind.Erode or ShaderGraphNodeKind.DirectionalBlur or ShaderGraphNodeKind.RadialBlur => "Filter",
            _ => "Math"
        };
        internal static ShaderGraphNode Create(ShaderGraphNodeKind kind, Vector2 position)
        {
            var node = new ShaderGraphNode { kind = kind, position = position };
            if (kind == ShaderGraphNodeKind.CustomFunction) { node.function = ShaderGraphFunction.CreateInline(); node.functionId = node.function.id; }
            if (kind == ShaderGraphNodeKind.Reroute) return node;
            if (kind == ShaderGraphNodeKind.Value) SetValueKind(node, ShaderParameterType.Float);
            if (kind == ShaderGraphNodeKind.Switch) EditableSwitchCases(node);
            if (kind == ShaderGraphNodeKind.Dropdown) EditableDropdownOptions(node);
            if (kind == ShaderGraphNodeKind.Combine) node.valueType = ShaderGraphValueType.Float4;
            ApplyKindDefaults(node);
            foreach (var p in Inputs(node))
                if (!p.uvDefault && !p.canvasSizeDefault && !(p.type.HasValue && (ShaderGraphInput.IsResource(p.type.Value) || MatrixSize(p.type.Value) != 0)))
                    node.inputs.Add(new ShaderGraphInput { port = p.name, type = p.type ?? ShaderGraphValueType.Float, value = p.value });
            return node;
        }
        // JSON applies only missing fields; factory creation applies all kind-specific defaults.
        internal static void ApplyKindDefaults(ShaderGraphNode node, bool fractal = true,
            bool noiseFiltering = true, bool bufferResolution = true, bool wrap = true, bool option = true)
        {
            if (option && node.kind is ShaderGraphNodeKind.CausticsNoise or ShaderGraphNodeKind.Refract or
                ShaderGraphNodeKind.ColorMask or ShaderGraphNodeKind.ReplaceColor or ShaderGraphNodeKind.PaletteQuantize or
                ShaderGraphNodeKind.EulerToQuaternion or ShaderGraphNodeKind.QuaternionToEuler) node.option = 1;
            if (option && node.kind == ShaderGraphNodeKind.ChannelMask) node.option = 15;
            if (option && node.kind == ShaderGraphNodeKind.InvertColors) node.option = 7;
            if (node.kind == ShaderGraphNodeKind.Fractal)
            {
                if (fractal) node.fractal = ShaderGraphFractal.FBm;
                if (noiseFiltering) node.noiseFiltering = true;
            }
            if (IsCaustics(node.kind))
            {
                if (bufferResolution) node.bufferResolution = ShaderGraphBufferResolution.Custom;
                if (wrap) node.wrap = ShaderGraphWrap.Repeat;
            }
            if (bufferResolution && node.kind == ShaderGraphNodeKind.FeedbackBuffer)
                node.bufferResolution = ShaderGraphBufferResolution.Custom;
        }
        internal static void SetFunction(ShaderGraphNode node, ShaderGraphFunction function)
        {
            node.function = function; node.functionId = function.id;
            node.inputs.RemoveAll(input => !function.ports.Exists(p => p.name == input.port && p.direction != ShaderGraphFunctionDirection.Output && p.type == input.type));
            foreach (var p in Inputs(node))
                if (node.FindInput(p.name) == null && !p.uvDefault && !p.canvasSizeDefault && p.type != ShaderGraphValueType.Texture && MatrixSize(p.type.Value) == 0)
                    node.inputs.Add(new ShaderGraphInput { port = p.name, type = p.type ?? ShaderGraphValueType.Float, value = p.value });
        }
        internal static ShaderGraphValueType ParameterType(ShaderParameter p) => p.type switch
        {
            ShaderParameterType.Transform2D => ShaderGraphValueType.Transform2D,
            ShaderParameterType.Texture2D => ShaderGraphValueType.Texture,
            ShaderParameterType.Texture2DArray => ShaderGraphValueType.Texture2DArray,
            ShaderParameterType.Texture3D => ShaderGraphValueType.Texture3D,
            ShaderParameterType.Gradient => ShaderGraphValueType.Gradient,
            ShaderParameterType.Curve => ShaderGraphValueType.Curve,
            ShaderParameterType.Toggle => ShaderGraphValueType.Boolean,
            ShaderParameterType.Color => ShaderGraphValueType.Color,
            _ => p.Components switch { 1 => ShaderGraphValueType.Float, 2 => ShaderGraphValueType.Float2, 3 => ShaderGraphValueType.Float3, 4 => ShaderGraphValueType.Float4, _ => throw new InvalidOperationException("Unsupported graph parameter: " + p.name) }
        };
        internal static bool IsNumeric(ShaderGraphValueType type) => type >= ShaderGraphValueType.Float && type <= ShaderGraphValueType.Float4 || type == ShaderGraphValueType.Color;
        internal static ShaderGraphValueType SwizzleType(string mask) => (ShaderGraphValueType)(Mathf.Clamp(mask?.Length ?? 1, 1, 4) - 1);
        internal static ShaderGraphValueType SwizzleInputType(string mask, ShaderGraphValueType input)
        {
            if (!IsNumeric(input)) return input;
            int width = Components(input);
            if (mask != null) foreach (char component in mask) width = Math.Max(width, SwizzleComponent(component) + 1);
            return (ShaderGraphValueType)(width - 1);
        }
        internal static int SwizzleComponent(char component) => char.ToLowerInvariant(component) switch
        {
            'x' or 'r' => 0, 'y' or 'g' => 1, 'z' or 'b' => 2, 'w' or 'a' => 3, '_' => -1, _ => -2
        };
        // Color describes input padding (scalar -> vvv1, float2 -> xy01, float3 -> xyz1).
        // Evaluated values and output ports are Float4. Never select an algorithm by Color.
        internal static ShaderGraphValueType NumericType(ShaderGraphValueType type) => type == ShaderGraphValueType.Color ? ShaderGraphValueType.Float4 : type;
        internal static int MatrixSize(ShaderGraphValueType type) => type switch
        {
            ShaderGraphValueType.Matrix2x2 => 2, ShaderGraphValueType.Matrix3x3 => 3, ShaderGraphValueType.Matrix4x4 => 4, _ => 0
        };
        internal static bool HasDynamicMatrixInput(ShaderGraphNodeKind kind) =>
            kind is ShaderGraphNodeKind.MatrixDeterminant or ShaderGraphNodeKind.MatrixSplit or ShaderGraphNodeKind.MatrixTranspose;
        internal static ShaderGraphValueType DefaultMatrixInput(ShaderGraphNode node) =>
            MatrixSize(node.valueType) != 0 ? node.valueType : ShaderGraphValueType.Matrix2x2;
        internal static ShaderGraphValueType MatrixConstructionType(string port) => port switch
        {
            "2x2" => ShaderGraphValueType.Matrix2x2, "3x3" => ShaderGraphValueType.Matrix3x3, _ => ShaderGraphValueType.Matrix4x4
        };
        internal static ShaderGraphValueType MatrixVectorType(ShaderGraphValueType type) => (ShaderGraphValueType)(MatrixSize(type) - 1);
        internal static ShaderGraphValueType MultiplyType(ShaderGraphValueType a, ShaderGraphValueType b)
        {
            bool matrixA = MatrixSize(a) != 0, matrixB = MatrixSize(b) != 0;
            if (matrixA && matrixB) return a < b ? a : b;
            if (matrixA || matrixB) return MatrixVectorType(matrixA ? a : b);
            a = NumericType(a);
            b = NumericType(b);
            return a >= b ? a : b;
        }
        internal static Vector4 MatrixRow(ShaderGraphNode node, int row)
        {
            if (node.matrixRows != null && row < node.matrixRows.Length) return node.matrixRows[row];
            var value = Vector4.zero;
            value[row] = 1;
            return value;
        }
        internal static ShaderGraphValueType ValueOutputType(ShaderGraphNode node) =>
            MatrixSize(node.valueType) != 0 ? node.valueType : node.literal == null ? ShaderGraphValueType.Float : ParameterType(node.literal);
        internal static ulong HashValue(ulong hash, ShaderGraphNode node)
        {
            if (node.literal != null) return ShaderFX.HashParameter(hash, node.literal);
            int size = MatrixSize(node.valueType);
            for (int row = 0; row < size; row++)
            {
                var value = MatrixRow(node, row);
                for (int column = 0; column < size; column++) hash = RenderFingerprint.Float(hash, value[column]);
            }
            return hash;
        }
        internal static void SetValueKind(ShaderGraphNode node, ShaderParameterType type)
        {
            node.valueType = ShaderGraphValueType.Float;
            node.matrixRows = null;
            node.literal = new ShaderParameter { name = "_Value", floatValue = 0 };
            ShaderGraphParameters.SetKind(node.literal, type);
        }
        internal static int Components(ShaderGraphValueType type) => type == ShaderGraphValueType.Color ? 4 : type <= ShaderGraphValueType.Float4 ? (int)type + 1 : type == ShaderGraphValueType.Boolean ? 1 : 0;
    }
}
