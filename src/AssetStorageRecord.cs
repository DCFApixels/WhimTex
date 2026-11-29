using System;
using DCFApixels.WhimTex.Storage;
using Newtonsoft.Json.Linq;

namespace DCFApixels.WhimTex
{
    // Durable asset identity; resolution and missing-reference ownership stay in the document reader.
    internal sealed class AssetStorageRecord : StorageObject
    {
        internal string Guid = "", Path = "", LocalId = "0", Type = "";
        internal static readonly RecordSchema<AssetStorageRecord> Schema = new RecordSchema<AssetStorageRecord>(
            "whimtex.asset", _ => new AssetStorageRecord(), new[] { new RecordLayout(1,1,
                new FieldKey(0,"guid"), new FieldKey(1,"path"), new FieldKey(2,"localId"), new FieldKey(3,"type")) });
        internal static AssetStorageRecord Capture(JToken token)
        {
            if (token == null || token.Type == JTokenType.Null) return null;
            var asset = token["$asset"] as JObject ?? throw new WhimTexDocumentException("Invalid stored asset identity.");
            return new AssetStorageRecord { Guid=(string)asset["guid"], Path=(string)asset["path"], LocalId=(string)asset["localId"], Type=(string)asset["type"] };
        }
        internal static AssetStorageRecord Capture(UnityEngine.Object asset)
        {
            if(asset==null)return null;
            if(!UnityEditor.AssetDatabase.TryGetGUIDAndLocalFileIdentifier(asset,out string guid,out long id))
                throw new WhimTexDocumentException("Unstored asset cannot be represented: "+asset.name);
            return new AssetStorageRecord { Guid=guid, Path=UnityEditor.AssetDatabase.GetAssetPath(asset),
                LocalId=id.ToString(System.Globalization.CultureInfo.InvariantCulture), Type=asset.GetType().FullName };
        }
        internal JObject Json() => new JObject { ["$asset"] = new JObject {
            ["guid"]=Guid, ["path"]=Path, ["localId"]=LocalId, ["type"]=Type } };
        public override void Transfer(ReadWriter rw)
        {
            while(rw.Next()) switch(rw.FieldID)
            {
                case 0: rw.Field(ref Guid); break;
                case 1: rw.Field(ref Path); break;
                case 2: rw.Field(ref LocalId); break;
                case 3: rw.Field(ref Type); break;
                default: rw.EndWrite(); break;
            }
            if(Guid==null || Path==null || Type==null || !long.TryParse(LocalId,out _))
                throw new WhimTexDocumentException("Invalid stored asset identity.");
        }
    }
}
