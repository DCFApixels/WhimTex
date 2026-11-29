using Newtonsoft.Json.Linq;

namespace DCFApixels.WhimTex
{
    internal static partial class WhimTexDocumentStorage
    {
        // Diagnostic JSON uses the same resource references as production storage.
        // Records read from the wire have not yet materialized their Unity textures.
        static JObject RasterOwnerJson(LayerBehaviourRecord record)
        {
            var result = WhimTexDocumentJson.StorageOwnerFields(record.Value, record is DrawingLayerBehaviour.StorageRecord);
            if (record is DrawingLayerBehaviour.StorageRecord drawing)
            {
                result.Remove("contentOmitted");
                result["pixels"] = (JToken)drawing.Pixels?.Reference() ?? JValue.CreateNull();
                result["brushDynamics"] = BrushJson(drawing.Dynamics);
                JArray tiles = null;
                if (drawing.Tiles != null)
                {
                    tiles = new JArray();
                    foreach (var tile in drawing.Tiles)
                        tiles.Add(tile == null ? JValue.CreateNull() : new JObject {
                            ["key"] = new JArray(tile.Key.x, tile.Key.y),
                            ["texture"] = (JToken)tile.Texture?.Reference() ?? JValue.CreateNull() });
                }
                result["tiledPixels"] = (JToken)tiles ?? JValue.CreateNull();
                var state = drawing.TileState;
                result["tiledSourceEnabled"] = state.Enabled;
                result["tiledBaseEmpty"] = state.Empty;
                result["tiledSourceWidth"] = state.Width;
                result["tiledSourceHeight"] = state.Height;
            }
            else if (record is FileLayerBehaviour.StorageRecord file)
                result["sourceTexture"] = (JToken)file.Texture?.Reference() ?? JValue.CreateNull();
            return result;
        }
        static JToken BrushJson(BrushDynamics.StorageRecord record)
        {
            if (record == null) return JValue.CreateNull();
            var result = WhimTexDocumentJson.StorageOwnerFields(record.Data);
            result["tip"] = (JToken)record.Tip?.Reference() ?? JValue.CreateNull();
            JArray parameters = null;
            if (record.Parameters != null)
            {
                parameters = new JArray();
                foreach (var parameter in record.Parameters)
                {
                    if (parameter == null) { parameters.Add(JValue.CreateNull()); continue; }
                    var value = WhimTexDocumentJson.StorageOwnerFields(parameter.Value);
                    WriteParameterTextureReferences(value, parameter);
                    parameters.Add(value);
                }
            }
            result["hlslParameters"] = (JToken)parameters ?? JValue.CreateNull();
            return result;
        }
    }
}
