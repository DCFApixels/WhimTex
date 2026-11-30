using System;
using System.Collections.Generic;
using DCFApixels.WhimTex.Storage;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    internal sealed partial class BrushPressureBinding
    {
        internal sealed class StorageRecord : StorageObject
        {
            internal BrushPressureBinding Data;
            internal static readonly RecordSchema<StorageRecord> Schema = new RecordSchema<StorageRecord>(
                "whimtex.brush-pressure", _ => new StorageRecord { Data=new BrushPressureBinding {enabled=false,curve=AnimationCurve.Linear(0,0,1,1)} },
                new[] {new RecordLayout(1,1,new FieldKey(0,"enabled"),new FieldKey(1,"curve"))});
            internal static void TransferValue(ReadWriter rw,ref BrushPressureBinding data)
            {
                var record=rw.IsReading||data==null ? null : new StorageRecord {Data=data};
                rw.Field(ref record,Schema);if(rw.IsReading)data=record?.Data;
            }
            public override void Transfer(ReadWriter rw)
            {
                while(rw.Next())switch(rw.FieldID)
                {
                    case 0: rw.Field(ref Data.enabled);break;
                    case 1: CurveStorageRecord.TransferValue(rw,ref Data.curve);break;
                    default: rw.EndWrite();break;
                }
            }
        }
    }
    internal sealed partial class BrushDynamics
    {
        internal sealed class StorageRecord : StorageObject
        {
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
            internal static readonly RecordSchema<StorageRecord> Schema = new RecordSchema<StorageRecord>(
                "whimtex.brush-dynamics", _ => new StorageRecord {Data=CreateV1(),Parameters=Array.Empty<ShaderParameter.StorageRecord>()},
                StorageSequences.Layouts(new[] {
                    new FieldKey(0,"opacity"),
                    new FieldKey(1,"flow"),
                    new FieldKey(2,"pressure"),
                    new FieldKey(3,"pressureSize"),
                    new FieldKey(4,"pressureOpacity"),
                    new FieldKey(5,"pressureFlow"),
                    new FieldKey(6,"writeChannels"),
                    new FieldKey(7,"scatter"),
                    new FieldKey(8,"scatterBias"),
                    new FieldKey(9,"sizeJitter"),
                    new FieldKey(10,"angleJitter"),
                    new FieldKey(11,"angleOffset"),
                    new FieldKey(12,"flipX"),
                    new FieldKey(13,"flipY"),
                    new FieldKey(14,"rotationMode"),
                    new FieldKey(15,"randomAlgorithm"),
                    new FieldKey(16,"tintGradient"),
                    new FieldKey(17,"tip"),
                    new FieldKey(18,"source"),
                    new FieldKey(19,"hlslCode"),
                    new FieldKey(20,"hlslResolution"),
                    new FieldKey(21,"hlslParameters"),
                    new FieldKey(22,"tipChannel"),
                    new FieldKey(23,"tipSdf"),
                    new FieldKey(24,"proceduralMode"),
                    new FieldKey(25,"tipGradient"),
                    new FieldKey(26,"blend"),
                    new FieldKey(27,"blendApplication"),
                    new FieldKey(28,"seed") }, (21, 29, "parameterChunks")), canWrite: (in StorageRecord value, int version) => version >= 2 || StorageSequences.Fits(value.Parameters));
            static readonly TransferItem<ShaderParameter.StorageRecord> Item=(ReadWriter rw,ref ShaderParameter.StorageRecord item)=>rw.Field(ref item,ShaderParameter.StorageRecord.Schema);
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
            public override void Transfer(ReadWriter rw)
            {
                while(rw.Next())switch(rw.FieldID)
                {
                    case 0: OwnerStorage.Field(rw,ref Data.opacity);break;
                    case 1: OwnerStorage.Field(rw,ref Data.flow);break;
                    case 2: rw.Field(ref Data.pressure);break;
                    case 3: BrushPressureBinding.StorageRecord.TransferValue(rw,ref Data.pressureSize);break;
                    case 4: BrushPressureBinding.StorageRecord.TransferValue(rw,ref Data.pressureOpacity);break;
                    case 5: BrushPressureBinding.StorageRecord.TransferValue(rw,ref Data.pressureFlow);break;
                    case 6: rw.Field(ref Data.writeChannels);break;
                    case 7: OwnerStorage.Field(rw,ref Data.scatter);break;
                    case 8: OwnerStorage.Field(rw,ref Data.scatterBias);break;
                    case 9: OwnerStorage.Field(rw,ref Data.sizeJitter);break;
                    case 10: OwnerStorage.Field(rw,ref Data.angleJitter);break;
                    case 11: OwnerStorage.Field(rw,ref Data.angleOffset);break;
                    case 12: OwnerStorage.Field(rw,ref Data.flipX);break;
                    case 13: OwnerStorage.Field(rw,ref Data.flipY);break;
                    case 14: OwnerStorage.Enum(rw,ref Data.rotationMode);break;
                    case 15: OwnerStorage.Enum(rw,ref Data.randomAlgorithm);break;
                    case 16: WhimTexGradient.StorageRecord.TransferValue(rw,ref Data.tintGradient);break;
                    case 17: rw.Field(ref Tip,TextureStorageRecord.Schema);break;
                    case 18: OwnerStorage.Enum(rw,ref Data.source);break;
                    case 19: rw.Field(ref Data.hlslCode);break;
                    case 20: rw.Field(ref Data.hlslResolution);break;
                    case 21: if (rw.Version == 1) rw.Items(ref Parameters,Item);break;
                    case 22: OwnerStorage.Enum(rw,ref Data.tipChannel);break;
                    case 23: rw.Field(ref Data.tipSdf);break;
                    case 24: OwnerStorage.Enum(rw,ref Data.proceduralMode);break;
                    case 25: WhimTexGradient.StorageRecord.TransferValue(rw,ref Data.tipGradient);break;
                    case 26: OwnerStorage.Enum(rw,ref Data.blend);break;
                    case 27: OwnerStorage.Enum(rw,ref Data.blendApplication);break;
                    case 28: rw.Field(ref Data.seed);break;
                    case 29: if (rw.Version >= 2) StorageSequences.Items(rw, ref Parameters, Item); else rw.EndWrite(); break;
                    default: rw.EndWrite(); break;
                }
            }
        }
    }
}
