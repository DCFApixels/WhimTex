using System;
using System.Collections.Generic;
using DCFApixels.WhimTex.Storage;

namespace DCFApixels.WhimTex
{
    internal static partial class WhimTexDocumentStorage
    {
        internal static DocumentRecord CaptureTyped(WhimTexDocument document, WhimTexDocument.SettingsRecord typedSettings,
            Func<ShaderFX, ShaderFX.StorageRecord> effect,
            Func<ShaderLayerBehaviour, ShaderLayerBehaviour.StorageRecord> shaderOwner,
            Func<DrawingLayerBehaviour, DrawingLayerBehaviour.StorageRecord> drawingOwner,
            Func<FileLayerBehaviour, FileLayerBehaviour.StorageRecord> fileOwner,
            Func<TextLayerBehaviour, TextLayerBehaviour.StorageRecord> textOwner)
        {
            int count = 0;
            LayerRecord[] Layers(List<Layer> layers, int depth)
            {
                if (layers == null) return null;
                if (depth > 128) throw new WhimTexDocumentException("Layer nesting exceeds the storage limit.");
                var records = new LayerRecord[layers.Count];
                for (int i = 0; i < records.Length; i++)
                {
                    CountLayer(ref count);
                    var layer = layers[i] ?? throw new WhimTexDocumentException("A layer cannot be null.");
                    LayerBehaviourRecord generator;
                    if (layer.Behaviour is ColorFillLayerBehaviour color) generator = new ColorFillLayerBehaviour.StorageRecord(color);
                    else if (layer.Behaviour is ShaderLayerBehaviour shader) generator = shaderOwner(shader);
                    else if (layer.Behaviour is NoiseLayerBehaviour noise) generator = new NoiseLayerBehaviour.StorageRecord(noise);
                    else if (layer.Behaviour is GradientLayerBehaviour gradient) generator = new GradientLayerBehaviour.StorageRecord(gradient);
                    else if (layer.Behaviour is ShapeLayerBehaviour shape) generator = new ShapeLayerBehaviour.StorageRecord(shape);
                    else if (layer.Behaviour is GroupLayerBehaviour group) generator = new GroupLayerBehaviour.StorageRecord(group);
                    else if (layer.Behaviour is BooleanGroupLayerBehaviour booleangroup) generator = new BooleanGroupLayerBehaviour.StorageRecord(booleangroup);
                    else if (layer.Behaviour is MorphGroupLayerBehaviour morphgroup) generator = new MorphGroupLayerBehaviour.StorageRecord(morphgroup);
                    else if (layer.Behaviour is BlurLayerBehaviour blur) generator = new BlurLayerBehaviour.StorageRecord(blur);
                    else if (layer.Behaviour is SharpenLayerBehaviour sharpen) generator = new SharpenLayerBehaviour.StorageRecord(sharpen);
                    else if (layer.Behaviour is NormalMapLayerBehaviour normalmap) generator = new NormalMapLayerBehaviour.StorageRecord(normalmap);
                    else if (layer.Behaviour is MakeSeamlessLayerBehaviour makeseamless) generator = new MakeSeamlessLayerBehaviour.StorageRecord(makeseamless);
                    else if (layer.Behaviour is VectorLayerBehaviour vector) generator = new VectorLayerBehaviour.StorageRecord(vector);
                    else if (layer.Behaviour is SDFLayerBehaviour sdf) generator = new SDFLayerBehaviour.StorageRecord(sdf);
                    else if (layer.Behaviour is OutlineLayerBehaviour outline) generator = new OutlineLayerBehaviour.StorageRecord(outline);
                    else if (layer.Behaviour is PendingLayerBehaviour pending) generator = new PendingLayerBehaviour.StorageRecord(pending);
                    else if (layer.Behaviour is DrawingLayerBehaviour drawing) generator = drawingOwner(drawing);
                    else if (layer.Behaviour is FileLayerBehaviour file) generator = fileOwner(file);
                    else if (layer.Behaviour is TextLayerBehaviour text) generator = textOwner(text);
                    else throw new WhimTexDocumentException("No typed storage contract for layer behaviour: " +
                        (layer.Behaviour?.GetType().FullName ?? "null") + ".");
                    ShaderFX.StorageRecord[] effects = null;
                    if(layer.fx != null)
                    {
                        effects=new ShaderFX.StorageRecord[layer.fx.Count];
                        for(int f=0;f<effects.Length;f++) effects[f]=layer.fx[f]==null ? null : effect(layer.fx[f]);
                    }
                    records[i] = new LayerRecord
                    {
                        Id = layer.Id, Name = layer.layerName, Enabled = layer.enabled, ClippingMask = layer.clippingMask,
                        Common = new Layer.StorageRecord(layer), Generator = generator,
                        TypedEffects = effects,
                        Children = Layers(layer.children, depth + 1)
                    };
                }
                return records;
            }
            return new DocumentRecord { Width = document.width, Height = document.height, PixelScale = document.pixelScale,
                TypedSettings=typedSettings,
                WriteMode = document.jsonWriteMode.ToString(), Layers = Layers(document.layers, 0) };
        }

    }
}
