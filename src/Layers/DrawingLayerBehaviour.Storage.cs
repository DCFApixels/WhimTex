using StorageApi = DCFApixels.WhimTex.Storage.Storage;
using System;
using System.Collections.Generic;
using DCFApixels.WhimTex.Storage;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    public sealed partial class DrawingLayerBehaviour
    {
        internal sealed class StorageRecord : LayerBehaviourRecord
        {
            internal DrawingLayerBehaviour Data;
            internal override LayerBehaviour Value=>Data;
            internal TextureStorageRecord Pixels;
            internal BrushDynamics.StorageRecord Dynamics;
            internal TileRecord[] Tiles;
            internal (bool Enabled, bool Empty, int Width, int Height) TileState =>
                (Data.tiledSourceEnabled, Data.tiledBaseEmpty, Data.tiledSourceWidth, Data.tiledSourceHeight);
            static DrawingLayerBehaviour CreateV1()=>new DrawingLayerBehaviour
            {
                pixels = null,
                hasBakedPixelFrame = false,
                bakedCanvasToLayer = default,
                hasBakedFxFrame = false,
                bakedLayerToFx = default,
                processorSnapshot = false,
                processorNormalBlend = false,
                tool = PaintToolMode.Brush,
                brushColor = Color.white,
                secondaryBrushColor = Color.black,
                brushSize = 32f,
                brushHardness = .8f,
                brushSpacing = .16f,
                brushDynamics = null,
                fillSampleMode = FillSampleMode.CurrentLayer,
                fillContiguous = true,
                fillTolerance = 32,
                fillAntialias = true,
                fillExpand = 0,
                mirrorAcrossVerticalAxis = false,
                mirrorAcrossHorizontalAxis = false,
                mirrorAngle = 0,
                patternCenter = new Vector2(.5f,.5f),
                repeatMode = PaintRepeatMode.None,
                repeatElementMode = default,
                repeatBoundaryMode = default,
                repeatCount = 8,
                repeatSecondaryCount = 4,
                radialStartAngle = 0,
                tiledPixels = null,
                tiledSourceEnabled = false,
                tiledBaseEmpty = false,
                tiledSourceWidth = 0,
                tiledSourceHeight = 0
            };
            static readonly TransferItem<TileRecord> Item=(ReadWriter rw,ref TileRecord tile)=>rw.Value(ref tile,TileRecord.Schema);
            internal static StorageRecord Capture(DrawingLayerBehaviour value,Func<object,string,Texture2D,TextureStorageRecord> texture,Func<ShaderParameter,ShaderParameter.StorageRecord> parameter)
            {
                value.ValidateTiledPixels();
                var result=new StorageRecord {Data=value,Pixels=texture(value,"pixels",value.StoredTexture),Dynamics=BrushDynamics.StorageRecord.Capture(value.brushDynamics,texture,parameter)};
                if(value.tiledPixels!=null)
                {
                    result.Tiles=new TileRecord[value.tiledPixels.Count];
                    for(int i=0;i<result.Tiles.Length;i++)
                    {
                        var tile=value.tiledPixels[i];
                        result.Tiles[i]=new TileRecord {Key=tile.key,Texture=texture(tile,"texture",tile.texture)};
                    }
                }
                return result;
            }
            internal DrawingLayerBehaviour Restore(Func<TextureStorageRecord,object,string,Texture2D> texture,Action<ShaderParameter.StorageRecord> parameterTexture)
            {
                Data.pixels=texture(Pixels,Data,"pixels");Data.brushDynamics=Dynamics?.Restore(texture,parameterTexture);
                Data.tiledPixels=Tiles==null ? null : new List<TiledDrawingTile>(Tiles.Length);
                if(Tiles!=null)foreach(var record in Tiles)
                {
                    if(record==null)throw new WhimTexDocumentException("A stored Drawing tile cannot be null.");
                    var tile=new TiledDrawingTile {key=record.Key};tile.texture=texture(record.Texture,tile,"texture");Data.tiledPixels.Add(tile);
                }
                Data.ValidateTiledPixels();return Data;
            }
            public override void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.drawing", "behaviourVersion");
                rw.DefineVersion(1, 1);
                while(rw.Next())switch(rw.FieldID)
                {
                    case 0: rw.Field(ref Pixels, "pixels",TextureStorageRecord.Schema);break;
                    case 1: rw.Field(ref Data.hasBakedPixelFrame, "hasBakedPixelFrame");break;
                    case 2: ProjectiveStorageRecord.TransferValue(rw, ref Data.bakedCanvasToLayer, "bakedCanvasToLayer");break;
                    case 3: rw.Field(ref Data.hasBakedFxFrame, "hasBakedFxFrame");break;
                    case 4: ProjectiveStorageRecord.TransferValue(rw, ref Data.bakedLayerToFx, "bakedLayerToFx");break;
                    case 5: rw.Field(ref Data.processorSnapshot, "processorSnapshot");break;
                    case 6: rw.Field(ref Data.processorNormalBlend, "processorNormalBlend");break;
                    case 7: OwnerStorage.Enum(rw, ref Data.tool, "tool");break;
                    case 8: OwnerStorage.Field(rw, ref Data.brushColor, "brushColor");break;
                    case 9: OwnerStorage.Field(rw, ref Data.secondaryBrushColor, "secondaryBrushColor");break;
                    case 10: OwnerStorage.Field(rw, ref Data.brushSize, "brushSize");break;
                    case 11: OwnerStorage.Field(rw, ref Data.brushHardness, "brushHardness");break;
                    case 12: OwnerStorage.Field(rw, ref Data.brushSpacing, "brushSpacing");break;
                    case 13: rw.Field(ref Dynamics, "brushDynamics",BrushDynamics.StorageRecord.Schema);break;
                    case 14: OwnerStorage.Enum(rw, ref Data.fillSampleMode, "fillSampleMode");break;
                    case 15: rw.Field(ref Data.fillContiguous, "fillContiguous");break;
                    case 16: rw.Field(ref Data.fillTolerance, "fillTolerance");break;
                    case 17: rw.Field(ref Data.fillAntialias, "fillAntialias");break;
                    case 18: rw.Field(ref Data.fillExpand, "fillExpand");break;
                    case 19: rw.Field(ref Data.mirrorAcrossVerticalAxis, "mirrorAcrossVerticalAxis");break;
                    case 20: rw.Field(ref Data.mirrorAcrossHorizontalAxis, "mirrorAcrossHorizontalAxis");break;
                    case 21: OwnerStorage.Field(rw, ref Data.mirrorAngle, "mirrorAngle");break;
                    case 22: OwnerStorage.Field(rw, ref Data.patternCenter, "patternCenter");break;
                    case 23: OwnerStorage.Enum(rw, ref Data.repeatMode, "repeatMode");break;
                    case 24: OwnerStorage.Enum(rw, ref Data.repeatElementMode, "repeatElementMode");break;
                    case 25: OwnerStorage.Enum(rw, ref Data.repeatBoundaryMode, "repeatBoundaryMode");break;
                    case 26: rw.Field(ref Data.repeatCount, "repeatCount");break;
                    case 27: rw.Field(ref Data.repeatSecondaryCount, "repeatSecondaryCount");break;
                    case 28: OwnerStorage.Field(rw, ref Data.radialStartAngle, "radialStartAngle");break;
                    case 29: rw.Items(ref Tiles, "tiledPixels", Item);break;
                    case 30: rw.Field(ref Data.tiledSourceEnabled, "tiledSourceEnabled");break;
                    case 31: rw.Field(ref Data.tiledBaseEmpty, "tiledBaseEmpty");break;
                    case 32: rw.Field(ref Data.tiledSourceWidth, "tiledSourceWidth");break;
                    case 33: rw.Field(ref Data.tiledSourceHeight, "tiledSourceHeight");break;
                    case 34: Data.TransferRecoveryId(rw, "recoveryId");break;
                    default: rw.EndWrite();break;
                }
            }
            internal static readonly RecordSchema<StorageRecord> Schema =
                StorageApi.CreateSchema<StorageRecord>(_ => new StorageRecord {Data=CreateV1()});
        }
        internal sealed class TileRecord : ITransferable, IStorageExtensible
        {
            public ExtensionData Extensions { get; set; }
            internal Vector2Int Key;
            internal TextureStorageRecord Texture;
            public void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.drawing-tile", "recordVersion");
                rw.DefineVersion(1, 1);
                while(rw.Next())switch(rw.FieldID)
                {
                    case 0: rw.Field(ref Key, "key");break;
                    case 1: rw.Field(ref Texture, "texture",TextureStorageRecord.Schema);break;
                    default: rw.EndWrite();break;
                }
            }
            internal static readonly RecordSchema<TileRecord> Schema =
                StorageApi.CreateSchema<TileRecord>(_=>new TileRecord());
        }
    }
    internal sealed class ProjectiveStorageRecord : ITransferable, IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        internal ProjectiveMatrix Data;
        internal static void TransferValue(ReadWriter rw,ref ProjectiveMatrix value, string name = null)
        {
            if (name != null && rw.PrepareCustomField(name)) return;
            var record=rw.IsReading ? null : new ProjectiveStorageRecord {Data=value};rw.Value(ref record,Schema);
            if(record==null)throw new WhimTexDocumentException("A stored projective matrix cannot be null.");
            if(rw.IsReading)value=record.Data;
        }
        public void Transfer(ReadWriter rw)
        {
            rw.Record("whimtex.projective-matrix", "recordVersion");
            rw.DefineVersion(1, 1);
            while(rw.Next())switch(rw.FieldID)
            {
                case 0: OwnerStorage.Field(rw, ref Data.m00, "m00");break;
                case 1: OwnerStorage.Field(rw, ref Data.m01, "m01");break;
                case 2: OwnerStorage.Field(rw, ref Data.m02, "m02");break;
                case 3: OwnerStorage.Field(rw, ref Data.m10, "m10");break;
                case 4: OwnerStorage.Field(rw, ref Data.m11, "m11");break;
                case 5: OwnerStorage.Field(rw, ref Data.m12, "m12");break;
                case 6: OwnerStorage.Field(rw, ref Data.m20, "m20");break;
                case 7: OwnerStorage.Field(rw, ref Data.m21, "m21");break;
                case 8: OwnerStorage.Field(rw, ref Data.m22, "m22");break;
                default: rw.EndWrite();break;
            }
        }
        static readonly RecordSchema<ProjectiveStorageRecord> Schema =
            StorageApi.CreateSchema<ProjectiveStorageRecord>(_=>new ProjectiveStorageRecord());
    }
}
