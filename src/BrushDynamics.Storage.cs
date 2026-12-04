using StorageApi = DCFApixels.WhimTex.Storage.Storage;
using System;
using System.Collections.Generic;
using DCFApixels.WhimTex.Storage;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    internal sealed partial class BrushPressureBinding
    {
        internal sealed class StorageRecord : ITransferable, IStorageExtensible
        {
            public ExtensionData Extensions { get; set; }
            internal BrushPressureBinding Data;
            internal static void TransferValue(ReadWriter rw,ref BrushPressureBinding data, string name = null)
            {
                if (name != null && rw.PrepareCustomField(name)) return;
                var record=rw.IsReading||data==null ? null : new StorageRecord {Data=data};
                rw.Value(ref record,Schema);if(rw.IsReading)data=record?.Data;
            }
            public void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.brush-pressure", "recordVersion");
                rw.DefineVersion(1, 1);
                while(rw.Next())switch(rw.FieldID)
                {
                    case 0: rw.Field(ref Data.enabled, "enabled");break;
                    case 1: CurveStorageRecord.TransferValue(rw, ref Data.curve, "curve");break;
                    default: rw.EndWrite();break;
                }
            }
            internal static readonly RecordSchema<StorageRecord> Schema =
                StorageApi.CreateSchema<StorageRecord>(_ => new StorageRecord { Data=new BrushPressureBinding {enabled=false,curve=AnimationCurve.Linear(0,0,1,1)} });
        }
    }
    internal sealed partial class BrushDynamics
    {
        internal sealed class StorageRecord : ITransferable, IStorageExtensible
        {
            public ExtensionData Extensions { get; set; }
            internal BrushDynamics Data;
            internal TextureStorageRecord Tip;
            internal ShaderParameter.StorageRecord[] Parameters;
            const string CodeV1 = "// @whimtex-brush Shapes/Ring\n// @param float _Thickness = 0.15 [0.01 .. 0.5]\n\nfloat4 BrushTip(float2 uv)\n{\n    float d = abs(length(uv * 2.0 - 1.0) - 0.65);\n    float aa = max(fwidth(d), 0.001);\n    return float4(1, 1, 1, 1 - smoothstep(_Thickness, _Thickness + aa, d));\n}\n";
            static WhimTexGradient WhiteV1(bool tip)
            {
                var value=WhimTexGradient.StorageRecord.CreateV1();
                value.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                    tip ? new[]{new GradientAlphaKey(1,.4f),new GradientAlphaKey(0,.6f)} : new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(1,1)});
                return value;
            }
            static BrushDynamics CreateV1()=>new BrushDynamics
            {
                opacity = 1f,
                flow = 1f,
                pressure = true,
                pressureSize = new BrushPressureBinding { enabled=false, curve=AnimationCurve.Linear(0,0,1,1) },
                pressureOpacity = new BrushPressureBinding { enabled=false, curve=AnimationCurve.Linear(0,0,1,1) },
                pressureFlow = new BrushPressureBinding { enabled=true, curve=AnimationCurve.Linear(0,0,1,1) },
                writeChannels = 15,
                scatter = 0,
                scatterBias = 0,
                sizeJitter = 0,
                angleJitter = 0,
                angleOffset = 0,
                flipX = 0,
                flipY = 0,
                rotationMode = BrushRotationMode.Fixed,
                randomAlgorithm = BrushRandomAlgorithm.Random,
                tintGradient = WhiteV1(false),
                tip = null,
                source = BrushTipSource.Standard,
                hlslCode = CodeV1,
                hlslResolution = 512,
                hlslParameters = new List<ShaderParameter>(),
                tipChannel = BrushTipChannel.Alpha,
                tipSdf = false,
                proceduralMode = BrushProceduralMode.Hardness,
                tipGradient = WhiteV1(true),
                blend = BlendMode.Normal,
                blendApplication = BrushBlendApplication.Stroke,
                seed = 1
            };
            static readonly TransferItem<ShaderParameter.StorageRecord> Item=(ReadWriter rw,ref ShaderParameter.StorageRecord item)=>rw.Value(ref item,ShaderParameter.StorageRecord.Schema);
            internal static StorageRecord Capture(BrushDynamics value,Func<object,string,Texture2D,TextureStorageRecord> texture,Func<ShaderParameter,ShaderParameter.StorageRecord> parameter)
            {
                if(value==null)return null;
                var result=new StorageRecord {Data=value,Tip=texture(value,"tip",value.tip)};
                if(value.hlslParameters!=null)
                {
                    result.Parameters=new ShaderParameter.StorageRecord[value.hlslParameters.Count];
                    for(int i=0;i<result.Parameters.Length;i++)result.Parameters[i]=parameter(value.hlslParameters[i]);
                }
                return result;
            }
            internal BrushDynamics Restore(Func<TextureStorageRecord,object,string,Texture2D> texture,Action<ShaderParameter.StorageRecord> parameterTexture)
            {
                Data.tip=texture(Tip,Data,"tip");
                Data.hlslParameters=Parameters==null ? null : new List<ShaderParameter>(Parameters.Length);
                if(Parameters!=null)foreach(var record in Parameters)
                {
                    if(record!=null)parameterTexture(record);
                    Data.hlslParameters.Add(record?.Value);
                }
                return Data;
            }
            public void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.brush-dynamics", "recordVersion");
                rw.DefineVersion(2, 2);
                while(rw.Next())switch(rw.FieldID)
                {
                    case 0: OwnerStorage.Field(rw, ref Data.opacity, "opacity");break;
                    case 1: OwnerStorage.Field(rw, ref Data.flow, "flow");break;
                    case 2: rw.Field(ref Data.pressure, "pressure");break;
                    case 3: BrushPressureBinding.StorageRecord.TransferValue(rw, ref Data.pressureSize, "pressureSize");break;
                    case 4: BrushPressureBinding.StorageRecord.TransferValue(rw, ref Data.pressureOpacity, "pressureOpacity");break;
                    case 5: BrushPressureBinding.StorageRecord.TransferValue(rw, ref Data.pressureFlow, "pressureFlow");break;
                    case 6: rw.Field(ref Data.writeChannels, "writeChannels");break;
                    case 7: OwnerStorage.Field(rw, ref Data.scatter, "scatter");break;
                    case 8: OwnerStorage.Field(rw, ref Data.scatterBias, "scatterBias");break;
                    case 9: OwnerStorage.Field(rw, ref Data.sizeJitter, "sizeJitter");break;
                    case 10: OwnerStorage.Field(rw, ref Data.angleJitter, "angleJitter");break;
                    case 11: OwnerStorage.Field(rw, ref Data.angleOffset, "angleOffset");break;
                    case 12: OwnerStorage.Field(rw, ref Data.flipX, "flipX");break;
                    case 13: OwnerStorage.Field(rw, ref Data.flipY, "flipY");break;
                    case 14: OwnerStorage.Enum(rw, ref Data.rotationMode, "rotationMode");break;
                    case 15: OwnerStorage.Enum(rw, ref Data.randomAlgorithm, "randomAlgorithm");break;
                    case 16: WhimTexGradient.StorageRecord.TransferValue(rw, ref Data.tintGradient, "tintGradient");break;
                    case 17: rw.Field(ref Tip, "tip",TextureStorageRecord.Schema);break;
                    case 18: OwnerStorage.Enum(rw, ref Data.source, "source");break;
                    case 19: rw.Field(ref Data.hlslCode, "hlslCode");break;
                    case 20: rw.Field(ref Data.hlslResolution, "hlslResolution");break;
                    case 21: break;
                    case 22: OwnerStorage.Enum(rw, ref Data.tipChannel, "tipChannel");break;
                    case 23: rw.Field(ref Data.tipSdf, "tipSdf");break;
                    case 24: OwnerStorage.Enum(rw, ref Data.proceduralMode, "proceduralMode");break;
                    case 25: WhimTexGradient.StorageRecord.TransferValue(rw, ref Data.tipGradient, "tipGradient");break;
                    case 26: OwnerStorage.Enum(rw, ref Data.blend, "blend");break;
                    case 27: OwnerStorage.Enum(rw, ref Data.blendApplication, "blendApplication");break;
                    case 28: rw.Field(ref Data.seed, "seed");break;
                    case 29: StorageSequences.Items(rw, ref Parameters, Item, "parameterChunks"); break;
                    default: rw.EndWrite(); break;
                }
            }
            internal static readonly RecordSchema<StorageRecord> Schema =
                StorageApi.CreateSchema<StorageRecord>(_ => new StorageRecord {Data=CreateV1(),Parameters=Array.Empty<ShaderParameter.StorageRecord>()});
        }
    }
}
