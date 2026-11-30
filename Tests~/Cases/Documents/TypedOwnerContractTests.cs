using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DCFApixels.WhimTex;
using DCFApixels.WhimTex.Storage;
using UnityEditor;
using UnityEngine;
using WhimTex.Tests;

public static partial class DocumentVersioningTests
{
    public static string RunTypedOwners() => TestContext.Run("Typed owners: exact fields, frozen migration, malformed input and old-reader refusal", t =>
    {
        using var owned = new Owned();
        using var container = new WhimTexDocumentContainer();
        var codec = typeof(WhimTexDocument).Assembly.GetType("DCFApixels.WhimTex.WhimTexDocumentSerializer", true);
        byte[] Write(WhimTexDocument doc) => (byte[])Invoke(codec.GetMethod("Serialize", BindingFlags.Static | BindingFlags.Public), null, doc, container);
        WhimTexDocument Read(byte[] bytes)
        {
            var result = Invoke(codec.GetMethod("Deserialize", BindingFlags.Static | BindingFlags.Public), null,
                bytes, container, typeof(WhimTexDocument), null, false);
            return owned.Track((WhimTexDocument)result.GetType().GetProperty("Model", Instance).GetValue(result));
        }
        const string fixtures = "Packages/com.dcfapixels.whimtex/Tests~/Fixtures/StorageOwnersV2/";
        var originalBytes = File.ReadAllBytes(fixtures + "before-measured.bin");
        var originalJson = File.ReadAllBytes(fixtures + "before-measured-model.json");
        using (var sha = SHA256.Create())
        {
            string Digest(byte[] bytes) => BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
            t.Equal("92c560e9ec37787dbf7f7767e0215f29ce280bf234aca39383c2c49fedc73593", Digest(originalBytes), "Frozen pre-change binary authenticated");
            t.Equal("d4960e1589a73ec9988e04fb99c136ff1d05848abce7b83efb3003aad6c94d29", Digest(originalJson), "Independent full snapshot authenticated");
        }
        var migrated = Read(originalBytes);
        var originalModel = Json.Parse(Encoding.UTF8.GetString(originalJson));
        SameJson(t, originalModel, Full(migrated), "Pre-change bytes restore every inactive field and permanent ID");
        SameJson(t, originalModel, Full(Read(Write(migrated))), "Old -> typed -> reopen preserves all values");

        var doc = owned.Track(ScriptableObject.CreateInstance<WhimTexDocument>());
        doc.hideFlags = HideFlags.HideAndDontSave; doc.width = 24; doc.height = 16;
        var noise = new NoiseLayerBehaviour
        {
            noiseType = NoiseLayerBehaviour.NoiseType.Cellular, field = NoiseLayerBehaviour.Field.CellDirection,
            vectorOutput = NoiseLayerBehaviour.VectorOutput.SignedVector, normalize = true, strength = 2.75f,
            grainColor = NoiseLayerBehaviour.GrainColor.Color, grainSize = 7.25f,
            dimensions = NoiseLayerBehaviour.NoiseDimensions.ThreeD, direction = 27.375f, seed = int.MinValue,
            scale = 3.125f, scaleY = 4.375f, scaleZ = 6.75f, linkScale = false, offset = new Vector3(-.25f, .75f, 2.5f),
            periodic = NoiseLayerBehaviour.PeriodicAxes.XY, periodic1D = true, fractal = NoiseLayerBehaviour.FractalType.PingPong,
            octaves = 4, lacunarity = 2.75f, gain = .375f, weightedStrength = .25f, pingPongStrength = 3.5f,
            cellularDistance = NoiseLayerBehaviour.CellularDistance.Manhattan, cellularReturn = NoiseLayerBehaviour.CellularReturn.Distance2Div,
            cellularJitter = .625f, warp = NoiseLayerBehaviour.WarpType.BasicGrid, warpSeed = -1234, warpStrength = 5.125f,
            warpScale = 2.25f, warpScaleY = 1.75f, warpScaleZ = .875f, linkWarpScale = false,
            encoding = NoiseLayerBehaviour.OutputEncoding.Gradient, inverted = true
        };
        var keys = new WhimTexGradientCurveKey[8];
        for (int channel = 0; channel < 4; channel++) for (int side = 0; side < 2; side++)
        {
            int i = channel * 2 + side;
            keys[i] = new WhimTexGradientCurveKey { id = i + 1, channel = channel, time = side,
                value = channel == 3 ? .25f + side * .5f : channel + side * .75f,
                inTangent = .125f, outTangent = .125f, inWeight = .25f, outWeight = .625f, weightedMode = WeightedMode.Both };
        }
        noise.gradient.SetCustomData(keys, WhimTexGradientColorMode.Linear);
        noise.gradient.Interpolation = WhimTexGradientInterpolation.Custom;
        var nl = Add(doc.layers, noise, "All inactive noise settings");
        nl.enabled = false; nl.clippingMask = true; nl.opacity = .375f; nl.colorRange = LayerColorRange.HDR; nl.blendRange = LayerBlendRange.HDR;
        nl.transform.pivot = new Double2(.12345678901234566, -.9876543210987654);
        nl.transform.position = new Double2(500.1234567890123, -14.98765432109876);
        nl.transform.scale = new Double2(1.0000000000000002, .9876543210987654);
        nl.transform.rotation = 21.12345678901234;
        nl.transform.matrix = new ProjectiveMatrix { m00=1.125, m01=.125, m02=.25, m10=-.375, m11=.875, m12=.5, m20=.00125, m21=.0025, m22=1 };
        object mapping = nl.channelMapping; typeof(LayerChannelMapping).GetField("packed", Instance).SetValue(mapping, unchecked((int)0xABCD1234));
        nl.channelMapping = (LayerChannelMapping)mapping;
        typeof(Layer).GetField("sourceCanvasSize", Instance).SetValue(nl, new Vector2Int(48, 32));
        typeof(Layer).GetField("sourcePixelScale", Instance).SetValue(nl, 1.25f);
        typeof(Layer).GetField("sourceCanvasScale", Instance).SetValue(nl, new Vector2(.5f, 1.25f));
        var color = new ColorFillLayerBehaviour { mode = ColorFillLayerBehaviour.FillMode.Pattern, color = new Color(-.25f, 3.5f, .125f, .625f) };
        color.pattern = new FillPatternSettings
        {
            cellColor = FillPatternSettings.CellColor.Random, colorBlend = FillPatternSettings.ColorBlend.ReplaceRGB,
            seed = -17, variation = .625f, shape = FillPatternSettings.Shape.Circles, circleLayout = FillPatternSettings.CircleLayout.Square,
            size = 43.25f, sizeY = 29.125f, linkSize = false, rotation = 27.5f, offset = new Vector2(-.125f, .75f),
            seamless = true, gap = .375f, roundness = .125f, bulge = -.25f, distanceRange = 2.5f, inverted = true,
            palette = noise.gradient.Clone(), gradient = noise.gradient.Clone(),
            profile = new AnimationCurve(new Keyframe(0, .125f, float.PositiveInfinity, .25f, .375f, .625f) { weightedMode = WeightedMode.Both },
                new Keyframe(1, .75f, -.125f, float.NegativeInfinity, .25f, .5f) { weightedMode = WeightedMode.Out })
                { preWrapMode = WrapMode.Loop, postWrapMode = WrapMode.PingPong }
        };
        Add(doc.layers, color, "HDR pattern and weighted curve");
        Add(doc.layers, new ColorFillLayerBehaviour { pattern = null }, "Null inactive pattern");
        Add(doc.layers, new NoiseLayerBehaviour { gradient = null }, "Null inactive gradient");
        var nullNested = new ColorFillLayerBehaviour(); nullNested.pattern.palette = null; nullNested.pattern.profile = null; nullNested.pattern.gradient = null;
        Add(doc.layers, nullNested, "Null nested values");
        Call(doc, "NormalizeModel");
        var expected = Full(doc); var bytes = Write(doc); var loaded = Read(bytes);
        SameJson(t, expected, Full(loaded), "Typed paths retain every authored field including private data");
        string diagnostic = (string)Storage("EncodeRecordsJson", Storage("ReadRecords", bytes));
        var diagnosticModel = new Json(Storage("DecodeJson", diagnostic));
        using (var diagnosticRead = WhimTexDocumentJson.Read(diagnosticModel.ToString(), false))
            SameJson(t, expected, Full(diagnosticRead.Document), "The same typed Transfer works through stream JSON");
        var typedJson = Json.Parse(diagnostic);
        t.Equal(3, (int)typedJson["$root"]["$fields"]["layers"]["$items"][0]["$minimumReaderVersion"], "Typed layers require reader 3");
        SameJson(t, expected, Full(doc), "Capture never mutates authored data");
        t.True(!Encoding.UTF8.GetString(bytes).Contains("\"cellularJitter\""), "Noise fields are binary, not a JSON body");
        t.True(!Encoding.UTF8.GetString(bytes).Contains("\"storedColor\""), "Color fields are binary, not a JSON body");
        t.Equal(BitConverter.DoubleToInt64Bits(nl.transform.scale.x), BitConverter.DoubleToInt64Bits(loaded.layers[0].transform.scale.x), "Double precision survives typed transfer");
        t.True(!ReferenceEquals(noise.gradient, ((NoiseLayerBehaviour)loaded.layers[0].Behaviour).gradient), "Independent gradient owner");
        t.True(!ReferenceEquals(color.pattern, ((ColorFillLayerBehaviour)loaded.layers[1].Behaviour).pattern), "Independent pattern owner");
        using (var stream = new MemoryStream(bytes, false))
            Throws<StorageException>(t, () => new StorageSerializer(new StorageRegistry().Seal()).ReadBinary(stream, OldDocument.Schema),
                "Reader supporting only layer v1/v2 refuses typed v3 before dropping values");

        Undo.IncrementCurrentGroup(); Undo.RegisterCompleteObjectUndo(loaded, "Owned typed storage");
        ((NoiseLayerBehaviour)loaded.layers[0].Behaviour).seed = 37;
        ((ColorFillLayerBehaviour)loaded.layers[1].Behaviour).color = Color.magenta;
        Undo.FlushUndoRecordObjects(); Undo.PerformUndo();
        t.Equal(noise.seed, ((NoiseLayerBehaviour)loaded.layers[0].Behaviour).seed, "Native Undo restores typed Noise");
        t.Equal(color.color, ((ColorFillLayerBehaviour)loaded.layers[1].Behaviour).color, "Native Undo restores typed Color");
        Undo.PerformRedo();
        t.Equal(37, ((NoiseLayerBehaviour)loaded.layers[0].Behaviour).seed, "Native Redo restores edit");
        var redoExpected = Full(loaded);
        SameJson(t, redoExpected, Full(Read(Write(loaded))), "Native Redo -> binary save -> reopen");

        noise.strength = float.NaN;
        Throws<WhimTexDocumentException>(t, () => Write(doc), "Nonfinite owner number rejected"); noise.strength = 2.75f;
        noise.dimensions = (NoiseLayerBehaviour.NoiseDimensions)999;
        Throws<WhimTexDocumentException>(t, () => Write(doc), "Unknown owner enum rejected"); noise.dimensions = NoiseLayerBehaviour.NoiseDimensions.ThreeD;
        foreach (int variant in new[] { 0, 1, 2, 3, 4, 5, 6 })
        {
            var reference = TypedReference(variant);
            if (variant == 0)
            {
                var restored = Read(reference); var value = (NoiseLayerBehaviour)restored.layers[0].Behaviour;
                t.Equal(-517, value.seed, "Independent bytes freeze Noise FieldID 9");
                t.Equal(.375f, restored.layers[0].opacity, "Independent bytes freeze settings FieldID 0");
                t.Equal(8f, value.scale, "Omitted typed scale uses frozen default");
                t.Equal(2f, value.lacunarity, "Omitted inactive setting uses frozen default");
                t.Equal(1f, value.gradient.Evaluate(1).r, "Omitted nested ramp has frozen default");
            }
            else if (variant == 3 || variant == 4)
            {
                var restored = Read(reference);
                t.Equal(-517, ((NoiseLayerBehaviour)restored.layers[0].Behaviour).seed, "Compatible unknown data keeps known values");
                var saved = Write(restored);
                t.Equal(-517, ((NoiseLayerBehaviour)Read(saved).layers[0].Behaviour).seed, "Compatible unknown data survives migration/save");
                Throws<WhimTexDocumentException>(t, () => Storage("Decode", saved), "Strict diagnostic projection still detects retained future data");
            }
            else Throws<Exception>(t, () => Read(reference), "Malformed typed record rejected, variant " + variant);
        }
    });

    // Independent encoder freezes the owner's wire field IDs, not the schema implementation.
    static byte[] TypedReference(int variant)
    {
        using var stream = new MemoryStream(); using var w = new BinaryWriter(stream, Encoding.UTF8, true);
        void Var(uint x) { while (x >= 128) { w.Write((byte)(x | 128)); x >>= 7; } w.Write((byte)x); }
        void Tag(int id, uint kind) => Var(((uint)id + 1) << 5 | kind);
        void Text(string value) { var data = Encoding.UTF8.GetBytes(value); Var((uint)data.Length); w.Write(data); }
        void Header(string type, uint version, uint minimum) { Text(type); Var(version); Var(minimum); }
        w.Write(new byte[] { 87,84,82,87,1 }); Header("whimtex.document", 1, 1);
        Tag(0,3); w.Write(16); Tag(1,3); w.Write(12); Tag(3,9); Text("{}");
        Tag(4,19); Var(1); w.Write((byte)18); Header("", variant == 3 ? 5u : 3u, 3);
        Tag(0,9); Text("frozen-typed-layer"); Tag(7,18); Header("",1,1);
        Tag(0,7); w.Write(variant == 1 ? float.NaN : .375f);
        if (variant == 2) { Tag(1,3); w.Write(999); }
        if (variant == 4) { Tag(60,3); w.Write(12); }
        Var(0); Tag(8,18); Header(variant == 5 ? "vendor.unknown" : "whimtex.noise",1,1);
        Tag(9,3); w.Write(-517);
        if (variant == 6) { Tag(9,3); w.Write(73); }
        Var(0); Var(0); Var(0); w.Flush(); return stream.ToArray();
    }
    sealed class OldDocument : StorageObject
    {
        OldLayer[] layers;
        internal static readonly RecordSchema<OldDocument> Schema = new RecordSchema<OldDocument>("whimtex.document", _ => new OldDocument(),
            new[] { new RecordLayout(1,1,new FieldKey(4,"layers")) });
        public override void Transfer(ReadWriter rw)
        {
            while(rw.Next()) if(rw.FieldID == 4) rw.Items(ref layers, (ReadWriter cursor, ref OldLayer layer) => cursor.Field(ref layer, OldLayer.Schema)); else rw.EndWrite();
        }
    }
    sealed class OldLayer : StorageObject
    {
        internal static readonly RecordSchema<OldLayer> Schema = new RecordSchema<OldLayer>("whimtex.layer", _ => new OldLayer(),
            new[] { new RecordLayout(1,1), new RecordLayout(2,2) });
        public override void Transfer(ReadWriter rw) { while(rw.Next()) rw.EndWrite(); }
    }
}
