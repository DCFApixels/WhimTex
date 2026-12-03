using System;
using System.IO;
using DCFApixels.WhimTex.Storage;
using Newtonsoft.Json.Linq;
using Unity.Collections;
using UnityEditor;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    // Metadata only. Pixel and sampling blocks retain their existing container contract.
    internal sealed class TextureStorageRecord : StorageObject
    {
        internal enum SourceKind { Embedded, Asset }
        internal SourceKind Kind;
        internal string Block, Format, Guid, LocalId, AssetPath, AssetType;
        internal int Width, Height, MipCount = 1;
        internal bool Linear;
        internal static readonly RecordSchema<TextureStorageRecord> Schema = new RecordSchema<TextureStorageRecord>(
            "whimtex.texture", _ => new TextureStorageRecord(), new[] { new RecordLayout(1, 1,
                new FieldKey(0,"kind"), new FieldKey(1,"block"), new FieldKey(2,"width"), new FieldKey(3,"height"),
                new FieldKey(4,"format"), new FieldKey(5,"mipCount"), new FieldKey(6,"linear"), new FieldKey(7,"guid"),
                new FieldKey(8,"localId"), new FieldKey(9,"path"), new FieldKey(10,"assetType")) });
        static readonly StorageRegistry Registry = new StorageRegistry().Register(Schema).Seal();
        static readonly StorageLimits Limits = new StorageLimits(maxBytes: 4096, maxStringBytes: 2048);
        public override void Transfer(ReadWriter rw)
        {
            while(rw.Next()) switch(rw.FieldID)
            {
                case 0: OwnerStorage.Enum(rw,ref Kind); break;
                case 1: rw.Field(ref Block, "block"); break;
                case 2: rw.Field(ref Width, "width"); break;
                case 3: rw.Field(ref Height, "height"); break;
                case 4: rw.Field(ref Format, "format"); break;
                case 5: rw.Field(ref MipCount, "mipCount"); break;
                case 6: rw.Field(ref Linear, "linear"); break;
                case 7: rw.Field(ref Guid, "guid"); break;
                case 8: rw.Field(ref LocalId, "localId"); break;
                case 9: rw.Field(ref AssetPath, "path"); break;
                case 10: rw.Field(ref AssetType, "assetType"); break;
                default: rw.EndWrite(); break;
            }
            Validate();
        }
        internal void Validate()
        {
            if(Kind==SourceKind.Asset)
            {
                if(Guid==null || AssetPath==null || AssetType==null || !long.TryParse(LocalId,out _))
                    throw new WhimTexDocumentException("Invalid stored texture asset reference.");
                return;
            }
            if(Kind!=SourceKind.Embedded || string.IsNullOrEmpty(Block) || Block.Length>512 ||
                Width<1 || Height<1 || Width>16384 || Height>16384 || MipCount<1 ||
                MipCount>1+(int)Math.Floor(Math.Log(Math.Max(Width,Height),2)))
                throw new WhimTexDocumentException("Invalid embedded texture metadata.");
            PixelFormat();
        }
        TextureFormat PixelFormat()
        {
            if(!Enum.TryParse(Format,out TextureFormat format) || !Enum.IsDefined(typeof(TextureFormat),format))
                throw new WhimTexDocumentException("Invalid embedded texture format.");
            return format;
        }
        internal static TextureStorageRecord FromAsset(JObject node)
        {
            var a=node["$asset"] as JObject ?? throw new WhimTexDocumentException("Invalid stored asset reference.");
            var value=new TextureStorageRecord {Kind=SourceKind.Asset,Guid=(string)a["guid"],LocalId=(string)a["localId"],
                AssetPath=(string)a["path"],AssetType=(string)a["type"]};
            value.Validate();return value;
        }
        internal JObject AssetReference() => new JObject { ["$asset"]=new JObject {
            ["guid"]=Guid,["localId"]=LocalId,["path"]=AssetPath,["type"]=AssetType } };
        internal static TextureStorageRecord Capture(Texture2D texture,WhimTexDocumentContainer container,int index)
        {
            if(texture==null)return null;
            if(AssetDatabase.Contains(texture))
            {
                if(!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(texture,out string guid,out long id))
                    throw new WhimTexDocumentException("Cannot identify texture asset.");
                container.HasExternalInputs=true;
                return new TextureStorageRecord {Kind=SourceKind.Asset,Guid=guid,LocalId=id.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    AssetPath=AssetDatabase.GetAssetPath(texture),AssetType=texture.GetType().FullName};
            }
            if(!texture.isReadable)throw new WhimTexDocumentException("Texture '"+texture.name+"' cannot be stored because it is not readable.");
            var result=new TextureStorageRecord {Block="texture:"+index,Width=texture.width,Height=texture.height,
                Format=texture.format.ToString(),MipCount=texture.mipmapCount,Linear=!texture.isDataSRGB};
            result.Validate();StorePixels(texture,container,result.Block);return result;
        }
        internal static void StorePixels(Texture2D texture,WhimTexDocumentContainer container,string block)
        {
            using(var stream=new MemoryStream())
            {
                using(var writer=new BinaryWriter(stream,System.Text.Encoding.UTF8,true))
                {
                    writer.Write((int)texture.filterMode);writer.Write((int)texture.wrapModeU);
                    writer.Write((int)texture.wrapModeV);writer.Write((int)texture.wrapModeW);
                    writer.Write(texture.anisoLevel);writer.Write(texture.mipMapBias);
                }
                container.Set(block+":sampling",stream.ToArray());
            }
            var view=texture.GetRawTextureData<byte>();long total=0;
            WhimTexDocumentLimits.CheckTexture(view.Length,ref total,"Drawing texture '"+texture.name+"'");
            WhimTexDocumentOperation.Report("Preparing Drawing pixels",.1f);
            string key=container.ReusePixelCache ? view.Length+":hash128:"+Hash128.Compute(view) : null;
            if(key!=null && container.TryReusePixels(block,key,view))return;
            var pixels=new NativeArray<byte>(view.Length,Allocator.Persistent);
            try {NativeArray<byte>.Copy(view,pixels);container.SetNative(block,key,pixels,System.IO.Compression.CompressionLevel.Fastest);}
            catch {pixels.Dispose();throw;}
        }
        internal byte[] Encode()
        {
            using var stream=new MemoryStream();var record=this;
            new StorageSerializer(Registry,Limits).WriteBinary(stream,ref record,Schema);return stream.ToArray();
        }
        internal static TextureStorageRecord Decode(byte[] bytes)
        {
            using var stream=new MemoryStream(bytes,false);var serializer=new StorageSerializer(Registry,Limits);
            var value=serializer.ReadBinary(stream,Schema);
            if(serializer.LastReadReport is not StorageReadReport report || !report.IsFullyUnderstood)
                throw new WhimTexDocumentException("Unknown texture metadata cannot be preserved by this reader.");
            return value;
        }
        internal JObject Reference() => Kind==SourceKind.Asset ? AssetReference() : new JObject { ["$texture"]=Convert.ToBase64String(Encode()) };
        internal Texture2D Load(WhimTexDocumentContainer container,string path,DrawingLayerBehaviour deferred)
        {
            Validate();
            if(Kind==SourceKind.Asset)return WhimTexDocumentJson.ResolveStoredTextureAsset(AssetReference());
            var format=PixelFormat();long length=container.LengthOf(Block),total=0;
            WhimTexDocumentLimits.CheckTexture(length,ref total,"Drawing block '"+Block+"'");
            if(WhimTexDocumentLimits.ExpectedBytes(Width,Height,format,MipCount,Linear)!=length)
                throw new WhimTexDocumentException("Embedded texture byte count does not match its dimensions.");
            if(container.LengthOf(Block+":sampling")!=24)throw new WhimTexDocumentException("Invalid texture sampling settings.");
            if(deferred!=null)
            {
                var file=new FileInfo(path);
                if(!file.Exists)throw new WhimTexDocumentException("The TIFF disappeared while loading its Drawing metadata.");
                deferred.SetDeferredTexture(new TextureStorageRecord.DeferredTextureInfo(path,Block,Width,Height,format,MipCount,Linear,file.Length,file.LastWriteTimeUtc.Ticks));
                return null;
            }
            WhimTexDocumentOperation.Report("Reading and verifying Drawing pixels",.25f);
            byte[] raw=container.Get(Block);
            var texture=new Texture2D(Width,Height,format,MipCount,Linear) {hideFlags=HideFlags.HideAndDontSave};
            try
            {
                if(texture.GetRawTextureData<byte>().Length!=raw.Length)throw new WhimTexDocumentException("Embedded texture byte count does not match its dimensions.");
                texture.LoadRawTextureData(raw);texture.Apply(false,false);
                using var stream=new MemoryStream(container.Get(Block+":sampling"),false);using var settings=new BinaryReader(stream);
                texture.filterMode=(FilterMode)settings.ReadInt32();texture.wrapModeU=(TextureWrapMode)settings.ReadInt32();
                texture.wrapModeV=(TextureWrapMode)settings.ReadInt32();texture.wrapModeW=(TextureWrapMode)settings.ReadInt32();
                texture.anisoLevel=settings.ReadInt32();texture.mipMapBias=settings.ReadSingle();
                container.Remove(Block);return texture;
            }
            catch {UnityEngine.Object.DestroyImmediate(texture);throw;}
        }
        internal readonly struct DeferredTextureInfo
        {
            internal readonly string sourcePath, block;
            internal readonly long sourceLength, sourceWriteTicksUtc;
            internal readonly int width, height, mipCount;
            internal readonly TextureFormat format;
            internal readonly bool linear;

            internal DeferredTextureInfo(string sourcePath, string block, int width, int height,
                TextureFormat format, int mipCount, bool linear, long sourceLength, long sourceWriteTicksUtc)
            {
                this.sourcePath = sourcePath;
                this.block = block;
                this.sourceLength = sourceLength;
                this.sourceWriteTicksUtc = sourceWriteTicksUtc;
                this.width = width;
                this.height = height;
                this.format = format;
                this.mipCount = mipCount;
                this.linear = linear;
            }
        }

        internal static Texture2D MaterializeDeferredTexture(DeferredTextureInfo info)
        {
            var file = new FileInfo(info.sourcePath);
            if (!file.Exists || file.Length != info.sourceLength || file.LastWriteTimeUtc.Ticks != info.sourceWriteTicksUtc)
                throw new WhimTexDocumentException("The TIFF changed after opening; reopen the document before using its deferred Drawing pixels.");
            using var container = WhimTexTiffCarrier.OpenContainer(info.sourcePath);
            long length = container.LengthOf(info.block);
            long total = 0;
            WhimTexDocumentLimits.CheckTexture(length, ref total, "Deferred Drawing block '" + info.block + "'");
            if (WhimTexDocumentLimits.ExpectedBytes(info.width, info.height, info.format, info.mipCount, info.linear) != length)
                throw new WhimTexDocumentException("Embedded texture byte count does not match its dimensions.");
            byte[] raw = container.Get(info.block);
            var texture = new Texture2D(info.width, info.height, info.format, info.mipCount, info.linear)
            {
                hideFlags = HideFlags.HideAndDontSave
            };
            try
            {
                if (texture.GetRawTextureData<byte>().Length != raw.Length)
                    throw new WhimTexDocumentException("Embedded texture byte count does not match its dimensions.");
                texture.LoadRawTextureData(raw);
                texture.Apply(false, false);
                string sampling = info.block + ":sampling";
                if (container.LengthOf(sampling) == 24)
                {

                    using var stream = new MemoryStream(container.Get(sampling), false);
                    using var settings = new BinaryReader(stream);
                    texture.filterMode = (FilterMode)settings.ReadInt32();
                    texture.wrapModeU = (TextureWrapMode)settings.ReadInt32();
                    texture.wrapModeV = (TextureWrapMode)settings.ReadInt32();
                    texture.wrapModeW = (TextureWrapMode)settings.ReadInt32();
                    texture.anisoLevel = settings.ReadInt32();
                    texture.mipMapBias = settings.ReadSingle();
                }
                else throw new WhimTexDocumentException("Invalid texture sampling settings.");
                return texture;
            }
            catch
            {
                UnityEngine.Object.DestroyImmediate(texture);
                throw;
            }
        }

    }
}
