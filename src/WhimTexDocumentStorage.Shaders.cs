using System;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace DCFApixels.WhimTex
{
    internal static partial class WhimTexDocumentStorage
    {
        internal static JToken StoredJson(string json)
        {
            if(json==null || json.Length>MaximumBytes) throw new WhimTexDocumentException("Missing or oversized stored JSON value.");
            using var reader=new JsonTextReader(new StringReader(json)) { MaxDepth=128, DateParseHandling=DateParseHandling.None };
            var value=JToken.ReadFrom(reader,new JsonLoadSettings { DuplicatePropertyNameHandling=DuplicatePropertyNameHandling.Error });
            if(reader.Read()) throw new WhimTexDocumentException("Unexpected data after stored JSON value.");
            return value;
        }
        internal static JToken CodeReference(string block) => block==null ? JValue.CreateNull() : new JObject { ["$code"]=block };
        private static void WriteParameterTextureReferences(JToken target, ShaderParameter.StorageRecord parameter)
        {
            target["textureValue"] = parameter.TypedTextures ? (JToken)parameter.Texture?.Reference() ?? JValue.CreateNull() : StoredJson(parameter.TextureJson);
            target["textureArrayValue"] = parameter.TypedTextures ? (JToken)parameter.TextureArray?.Json() ?? JValue.CreateNull() : StoredJson(parameter.TextureArrayJson);
            if (parameter.Texture3D != null || parameter.Texture3DJson != "null" || parameter.Value.type == ShaderParameterType.Texture3D)
                target["texture3DValue"] = parameter.TypedTextures ? (JToken)parameter.Texture3D?.Json() ?? JValue.CreateNull() : StoredJson(parameter.Texture3DJson);
        }
        internal static JObject ProgramJson(ShaderProgram.StorageRecord record)
        {
            JToken Parameters(ShaderParameter.StorageRecord[] parameters)
            {
                if(parameters==null) return JValue.CreateNull();
                var result=new JArray();
                foreach(var parameter in parameters)
                {
                    if(parameter==null) { result.Add(JValue.CreateNull()); continue; }
                    var value=WhimTexDocumentJson.StorageOwnerFields(parameter.Value);
                    WriteParameterTextureReferences(value, parameter);
                    result.Add(value);
                }
                return result;
            }
            if(record==null) throw new WhimTexDocumentException("Missing typed program.");
            return new JObject { ["mode"]=record.Mode.ToString(), ["draftGraph"]=record.Version == 1 ? StoredJson(record.DraftGraph) : GraphJson(record.DraftGraphRecord),
                ["workingGraph"]=record.Version == 1 ? StoredJson(record.WorkingGraph) : GraphJson(record.WorkingGraphRecord), ["draftCode"]=CodeReference(record.DraftCodeBlock),
                ["workingCode"]=CodeReference(record.WorkingCodeBlock), ["draftCodeParameters"]=Parameters(record.DraftParameters),
                ["workingCodeParameters"]=Parameters(record.WorkingParameters), ["presetId"]=record.PresetId, ["presetVersion"]=record.PresetVersion };
        }
        internal static JObject EffectJson(ShaderFX.StorageRecord record, bool full)
        {
            var result=new JObject { ["id"]=record.Id, ["name"]=record.Name, ["active"]=record.Active,
                ["program"]=full ? ProgramJson(record.Program) : new JObject() };
            if(record.FormerIds==null) throw new WhimTexDocumentException("FX aliases must be an array.");
            if(record.FormerIds.Length>0) result["formerIds"]=new JArray(record.FormerIds);
            return result;
        }
        internal static JObject ShaderLayerJson(ShaderLayerBehaviour.StorageRecord record) => new JObject
        {
            ["program"]=ProgramJson(record.Program), ["inputMode"]=record.Data.inputMode.ToString(),
            ["inputTexture"]=record.TypedTexture ? (JToken)record.Texture?.Reference() ?? JValue.CreateNull() : StoredJson(record.InputTexture), ["inputLayerId"]=record.Data.inputLayerId,
            ["recoveryId"]=record.Data.StoredRecoveryId
        };
    }
}
