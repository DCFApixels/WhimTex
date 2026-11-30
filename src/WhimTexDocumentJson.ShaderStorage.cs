using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    public static partial class WhimTexDocumentJson
    {
        private sealed partial class Writer
        {
            AssetStorageRecord CaptureTextureAsset(object owner, string field, Texture texture)
            {
                if(IsNull(texture) && TryGetMissingAsset(owner,field,out var missing)) return AssetStorageRecord.Capture(missing);
                options.Storage.TryWrite(texture,out _); // Preserve the external-input marker.
                return AssetStorageRecord.Capture(texture);
            }
            ShaderParameter.StorageRecord CaptureParameter(ShaderParameter parameter)
                => parameter == null ? null : new ShaderParameter.StorageRecord(parameter)
                {
                    Texture = CaptureTexture(parameter, nameof(ShaderParameter.textureValue), parameter.textureValue),
                    TextureArray = CaptureTextureAsset(parameter, nameof(ShaderParameter.textureArrayValue), parameter.textureArrayValue),
                    Texture3D = CaptureTextureAsset(parameter, nameof(ShaderParameter.texture3DValue), parameter.texture3DValue)
                };
            ShaderProgram.StorageRecord CaptureProgram(ShaderProgram value,string path)
                => ShaderProgram.StorageRecord.Capture(value,
                    new ShaderGraphStorage.CaptureContext(
                        CaptureParameter,
                        code => (string)(options.Storage.StoreCode(code) as JObject)?["$code"]).Graph,
                    (code,draft) => (string)(options.Storage.StoreCode(PortableShaderCode(code,path,draft)) as JObject)?["$code"],
                    CaptureParameter);
            internal ShaderLayerBehaviour.StorageRecord CaptureShaderLayer(ShaderLayerBehaviour shader)
                => new ShaderLayerBehaviour.StorageRecord { Data=shader,
                    Program=CaptureProgram(shader.program,shader.CodeSourcePath(document)),
                    Texture=CaptureTexture(shader,"inputTexture",shader.inputTexture) };
            internal ShaderFX.StorageRecord CaptureEffect(ShaderFX fx)
            {
                // Retain the existing external-input marker and ownership checks.
                options.Storage.TryWrite(fx,out _);
                RegisterEffect(fx);
                var record=new ShaderFX.StorageRecord(fx,CaptureProgram(fx.Program,fx.SourcePath));
                ValidateEffectFormerIds(record.Id, record.FormerIds);
                return record;
            }
        }
        private sealed partial class Reader
        {
            void RestoreParameterTexture(ShaderParameter.StorageRecord parameter)
            {
                parameter.Value.textureValue=RestoreTexture(parameter.Texture,parameter.Value,nameof(ShaderParameter.textureValue));
                parameter.Value.textureArrayValue=(Texture2DArray)Value((JToken)parameter.TextureArray?.Json() ?? JValue.CreateNull(),
                    typeof(Texture2DArray),parameter.Value,nameof(ShaderParameter.textureArrayValue));
                parameter.Value.texture3DValue=(Texture3D)Value((JToken)parameter.Texture3D?.Json() ?? JValue.CreateNull(),
                    typeof(Texture3D),parameter.Value,nameof(ShaderParameter.texture3DValue));
            }
            string RestoreSource(string block) => (string)Value(block == null ? JValue.CreateNull() : new JObject { ["$code"] = block },typeof(string));
            ShaderGraph RestoreTypedGraph(ShaderGraphStorage.GraphRecord record)
            {
                var graph = new ShaderGraphStorage.RestoreContext(RestoreParameterTexture, RestoreSource).Graph(record);
                if (graph != null)
                {
                    if (graph.parameterLayout == null) throw new WhimTexDocumentException("Shader graph parameterLayout must be an array.");
                    if (graph.parameters != null) ShaderGraphParameterLayout.Normalize(graph);
                    ValidateShaderGraphStorage(graph);
                }
                return graph;
            }
            ShaderProgram RestoreProgram(ShaderProgram.StorageRecord program) => program.Restore(
                RestoreTypedGraph, RestoreSource, RestoreParameterTexture);
            LayerBehaviour RestoreShaderLayer(ShaderLayerBehaviour.StorageRecord record)
            {
                record.Data.program=RestoreProgram(record.Program);
                record.Data.inputTexture=RestoreTexture(record.Texture,record.Data,"inputTexture");
                ValidateShaderGraphStorage(record.Data);
                return record.Data;
            }
        }
    }
}
