using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    public static partial class WhimTexDocumentJson
    {
        internal static Texture2D ResolveStoredTextureAsset(JObject node)=>(Texture2D)ResolveAsset((JObject)node["$asset"],typeof(Texture2D));
        private sealed partial class Writer
        {
            TextureStorageRecord CaptureTexture(object owner,string field,Texture2D texture)
                => IsNull(texture) && TryGetMissingAsset(owner,field,out var missing)
                    ? TextureStorageRecord.FromAsset((JObject)missing) : options.Storage.CaptureTexture(texture);
            internal DrawingLayerBehaviour.StorageRecord CaptureDrawing(DrawingLayerBehaviour value)
                => DrawingLayerBehaviour.StorageRecord.Capture(value,CaptureTexture,CaptureParameter);
            internal FileLayerBehaviour.StorageRecord CaptureFile(FileLayerBehaviour value)
            {
                options.Storage.TryWrite(value,out _);
                return FileLayerBehaviour.StorageRecord.Capture(value,CaptureTexture);
            }
        }
        private sealed partial class Reader
        {
            Texture2D RestoreTexture(TextureStorageRecord record,object owner,string field)
            {
                if(record==null)return null;
                if(record.Kind==TextureStorageRecord.SourceKind.Asset)
                    return (Texture2D)Value(record.AssetReference(),typeof(Texture2D),owner,field);
                if(storage==null)throw new WhimTexDocumentException("Stored texture requires a document container.");
                return storage.LoadTexture(record,owner,field);
            }
        }
    }
}
