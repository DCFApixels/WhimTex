using System;
using System.Collections.Generic;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    internal sealed partial class ShaderGraphPreviewVM
    {
        ShaderParameter[] imageParameters = Array.Empty<ShaderParameter>();
        ShaderParameterBindings emptyInput;
        int inputSlot = -1;
        bool HasImages => HasBoundaries || surfaceInputs?.Length > 0 || imageParameters.Length != 0;
        internal bool NeedsInput
        {
            get { if (inputSlot >= 0 || HasBoundaries) return true;
                foreach (var p in imageParameters) if (p?.textureSource == ShaderTextureSource.Self) return true;
                return false; }
        }
        static readonly int[] ImageIds = new int[8], ImageSizes = new int[8], ImageMaps = new int[8], ImageLogicalSizes = new int[8];
        static ShaderGraphPreviewVM()
        {
            for(int i=0;i<8;i++) {
                string name="_VMImage"+i;
                ImageIds[i]=Shader.PropertyToID(name);ImageSizes[i]=Shader.PropertyToID("_VMImageSize"+i);
                ImageMaps[i]=Shader.PropertyToID(ShaderTextureViews.Prefix(name)+"_UvMap");
                ImageLogicalSizes[i]=Shader.PropertyToID(ShaderTextureViews.Prefix(name)+"_Size");
            }
        }
        void SetImage(int slot,Texture texture)
        {
            material.SetTexture(ImageIds[slot],texture);
            material.SetVector(ImageSizes[slot],new Vector4(texture.width,texture.height,0,0));
            ShaderTextureView.BindFull(material,ImageMaps[slot],ImageLogicalSizes[slot]);
        }
        bool RenderImages(RenderTexture target,in LayerRenderContext context,in ShaderLayerInput input,Material inputBindings=null)
        {
            using var bindings=context.activeDocument.BindShaderTextureLayers(imageParameters,hybridLayer,context,
                hybridEffect?input.Texture as RenderTexture:null);
            try {
                for(int i=0;i<imageParameters.Length;i++) {
                    int slot=7-i;var p=imageParameters[i];
                    if(p!=null) SetImage(slot,p.textureValue!=null?p.textureValue:Texture2D.whiteTexture);
                    else {
                        var view=input.GetView(input.Texture!=null?null:(emptyInput??=new ShaderParameterBindings()).Transparent);
                        SetImage(slot,view.texture);view.BindMetadata(material,ImageMaps[slot],ImageLogicalSizes[slot]);
                        if(inputBindings!=null) {material.SetVector(ImageMaps[slot],inputBindings.GetVector(ShaderTextureView.MainMapId));material.SetVector(ImageLogicalSizes[slot],inputBindings.GetVector(ShaderTextureView.MainSizeId));}
                    }
                }
                bindings?.Apply(material);
                return Render(target,context.shaderContext.Time);
            }
            finally { for(int i=0;i<imageParameters.Length;i++) material.SetTexture(ImageIds[7-i],null); }
        }
        internal bool RenderEffectPreview(RenderTexture target,in LayerRenderContext context,RenderTexture input)
        {
            if (!Ready || HasBoundaries) return false;
            PrepareImageContext(context);
            ShaderParameterBindings.BindContext(material,context,effectContext:true);
            if (usesCanvasPosition)
            {
                material.SetInt("_GraphTransformUsesFxFrame", hybridLayer != null ? 1 : 0);
                hybridLayer?.BindShaderFXCoordinates(material, context);
            }
            material.SetVector("_VMViewport",material.GetVector("_WhimTex_Viewport"));
            using var borrowed=new ShaderLayerInput(input,context,owned:false);
            return RenderImages(target,context,borrowed);
        }
        sealed partial class Builder
        {
            internal readonly List<ShaderParameter> images=new();
            readonly List<ShaderParameter> imageSources=new();
            internal int inputSlot=-1;
            Value Image(ShaderParameter parameter,bool input=false)
            {
                if(input && inputSlot>=0) return new Value(inputSlot,ShaderGraphValueType.Texture);
                if(!input) {
                    parameter??=ShaderGraphInput.DefaultResource(ShaderGraphValueType.Texture);
                    int index=imageSources.IndexOf(parameter);
                    if(index>=0) return new Value(7-index,ShaderGraphValueType.Texture);
                }
                if(resources.Count+images.Count>=8) Unsupported("Preview image input limit");
                int slot=7-images.Count;
                imageSources.Add(parameter);
                images.Add(input?null:new ShaderParameter {type=ShaderParameterType.Texture2D,name="_VMImage"+slot,
                    textureSource=parameter.textureSource,textureValue=parameter.textureValue,textureLayerId=parameter.textureLayerId});
                if(input) inputSlot=slot;
                return new Value(slot,ShaderGraphValueType.Texture);
            }
            Value EmitFlowMap(ShaderGraphNode node, string port)
            {
                var op = new Instruction { op = 40, o = (int)ShaderGraphNodeKind.FlowMap };
                if (port == "Blend")
                {
                    op.m = 2; op.a = Input(node, "Phase").register;
                    return Add(op, ShaderGraphValueType.Float);
                }
                op.m = port == "UVA" ? 0 : 1;
                op.a = Input(node, "UV").register;
                op.b = Input(node, "Flow").register;
                op.c = Input(node, "Strength").register;
                op.d = Input(node, "Phase").register;
                return Add(op, ShaderGraphValueType.Float2);
            }

            Value GatherImage(ShaderGraphNode node, string port)
            {
                if (port != "Out") return Component(Emit(node.id, "Out"), ShaderGraphNodes.GatherOutputLane(port));
                return Add(new Instruction { op = 54, a = Input(node, "Texture").register,
                    b = Input(node, "UV").register, c = Input(node, "Offset").register,
                    d = ShaderGraphNodes.GatherChannelLane(node), i = (int)node.wrap }, ShaderGraphValueType.Float4);
            }

            Value SampleImage(ShaderGraphNode node,string port)
            {
                if (port != "Out") return Component(Emit(node.id,"Out"),"RGBA".IndexOf(port,StringComparison.Ordinal));
                int slot=node.kind==ShaderGraphNodeKind.SampleInput?Image(null,true).register:Input(node,"Texture").register;
                Value Sample(int coordinates) => Add(new Instruction
                    { op = 41, a = slot, b = coordinates, c = (int)node.wrap, d = (int)node.filter }, ShaderGraphValueType.Color);
                Value BlendSamples(Value first, Value second, Value weight) => Add(new Instruction
                {
                    op = 12, a = first.register, b = second.register, c = Cast(weight, ShaderGraphValueType.Float4).register,
                    d = (int)ShaderGraphNodeKind.Lerp
                }, ShaderGraphValueType.Float4);
                if (node.kind == ShaderGraphNodeKind.SampleFlowMap)
                    return BlendSamples(Sample(EmitFlowMap(node, "UVA").register), Sample(EmitFlowMap(node, "UVB").register),
                        EmitFlowMap(node, "Blend"));

                int uv = Input(node, "UV").register;
                if (node.kind != ShaderGraphNodeKind.SampleFlipbookBlending) return Sample(uv);

                int columns = Input(node, "Columns").register, rows = Input(node, "Rows").register;
                int frame = Input(node, "Frame").register;
                int Unary(ShaderGraphNodeKind kind) => Add(new Instruction
                    { op = 11, a = frame, c = (int)kind, d = 1 }, ShaderGraphValueType.Float).register;
                int nextFrame = Add(new Instruction
                    { op = 10, a = Unary(ShaderGraphNodeKind.Floor), b = Number(1).register, c = (int)ShaderGraphNodeKind.Add, d = 1 },
                    ShaderGraphValueType.Float).register;
                Value SampleFrame(int index)
                {
                    int coordinates = Add(new Instruction { op = 40, o = (int)ShaderGraphNodeKind.Flipbook, i = node.option,
                        a = uv, b = columns, c = rows, d = index }, ShaderGraphValueType.Float2).register;
                    return Sample(coordinates);
                }
                var first = SampleFrame(frame);
                var second = SampleFrame(nextFrame);
                var fraction = new Value(Unary(ShaderGraphNodeKind.Fraction), ShaderGraphValueType.Float);
                return BlendSamples(first, second, fraction);
            }
        }
    }
}
