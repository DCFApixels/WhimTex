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
            internal static readonly RecordSchema<StorageRecord> Schema = new RecordSchema<StorageRecord>(
                "whimtex.drawing", _ => new StorageRecord {Data=CreateV1()},new[]{new RecordLayout(1,1,
                    new FieldKey(0,"pixels"),
                    new FieldKey(1,"hasBakedPixelFrame"),
                    new FieldKey(2,"bakedCanvasToLayer"),
                    new FieldKey(3,"hasBakedFxFrame"),
                    new FieldKey(4,"bakedLayerToFx"),
                    new FieldKey(5,"processorSnapshot"),
                    new FieldKey(6,"processorNormalBlend"),
                    new FieldKey(7,"tool"),
                    new FieldKey(8,"brushColor"),
                    new FieldKey(9,"secondaryBrushColor"),
                    new FieldKey(10,"brushSize"),
                    new FieldKey(11,"brushHardness"),
                    new FieldKey(12,"brushSpacing"),
                    new FieldKey(13,"brushDynamics"),
                    new FieldKey(14,"fillSampleMode"),
                    new FieldKey(15,"fillContiguous"),
                    new FieldKey(16,"fillTolerance"),
                    new FieldKey(17,"fillAntialias"),
                    new FieldKey(18,"fillExpand"),
                    new FieldKey(19,"mirrorAcrossVerticalAxis"),
                    new FieldKey(20,"mirrorAcrossHorizontalAxis"),
                    new FieldKey(21,"mirrorAngle"),
                    new FieldKey(22,"patternCenter"),
                    new FieldKey(23,"repeatMode"),
                    new FieldKey(24,"repeatElementMode"),
                    new FieldKey(25,"repeatBoundaryMode"),
                    new FieldKey(26,"repeatCount"),
                    new FieldKey(27,"repeatSecondaryCount"),
                    new FieldKey(28,"radialStartAngle"),
                    new FieldKey(29,"tiledPixels"),
                    new FieldKey(30,"tiledSourceEnabled"),
                    new FieldKey(31,"tiledBaseEmpty"),
                    new FieldKey(32,"tiledSourceWidth"),
                    new FieldKey(33,"tiledSourceHeight"),
                    new FieldKey(34,"recoveryId"))},versionKey:"behaviourVersion");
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
                while(rw.Next())switch(rw.FieldID)
                {
                    case 0: rw.Field(ref Pixels, "pixels",TextureStorageRecord.Schema);break;
                    case 1: rw.Field(ref Data.hasBakedPixelFrame, "hasBakedPixelFrame");break;
                    case 2: ProjectiveStorageRecord.TransferValue(rw,ref Data.bakedCanvasToLayer);break;
                    case 3: rw.Field(ref Data.hasBakedFxFrame, "hasBakedFxFrame");break;
                    case 4: ProjectiveStorageRecord.TransferValue(rw,ref Data.bakedLayerToFx);break;
                    case 5: rw.Field(ref Data.processorSnapshot, "processorSnapshot");break;
                    case 6: rw.Field(ref Data.processorNormalBlend, "processorNormalBlend");break;
                    case 7: OwnerStorage.Enum(rw,ref Data.tool);break;
                    case 8: OwnerStorage.Field(rw,ref Data.brushColor);break;
                    case 9: OwnerStorage.Field(rw,ref Data.secondaryBrushColor);break;
                    case 10: OwnerStorage.Field(rw,ref Data.brushSize);break;
                    case 11: OwnerStorage.Field(rw,ref Data.brushHardness);break;
                    case 12: OwnerStorage.Field(rw,ref Data.brushSpacing);break;
                    case 13: rw.Field(ref Dynamics, "brushDynamics",BrushDynamics.StorageRecord.Schema);break;
                    case 14: OwnerStorage.Enum(rw,ref Data.fillSampleMode);break;
                    case 15: rw.Field(ref Data.fillContiguous, "fillContiguous");break;
                    case 16: rw.Field(ref Data.fillTolerance, "fillTolerance");break;
                    case 17: rw.Field(ref Data.fillAntialias, "fillAntialias");break;
                    case 18: rw.Field(ref Data.fillExpand, "fillExpand");break;
                    case 19: rw.Field(ref Data.mirrorAcrossVerticalAxis, "mirrorAcrossVerticalAxis");break;
                    case 20: rw.Field(ref Data.mirrorAcrossHorizontalAxis, "mirrorAcrossHorizontalAxis");break;
                    case 21: OwnerStorage.Field(rw,ref Data.mirrorAngle);break;
                    case 22: OwnerStorage.Field(rw,ref Data.patternCenter);break;
                    case 23: OwnerStorage.Enum(rw,ref Data.repeatMode);break;
                    case 24: OwnerStorage.Enum(rw,ref Data.repeatElementMode);break;
                    case 25: OwnerStorage.Enum(rw,ref Data.repeatBoundaryMode);break;
                    case 26: rw.Field(ref Data.repeatCount, "repeatCount");break;
                    case 27: rw.Field(ref Data.repeatSecondaryCount, "repeatSecondaryCount");break;
                    case 28: OwnerStorage.Field(rw,ref Data.radialStartAngle);break;
                    case 29: rw.Items(ref Tiles,Item);break;
                    case 30: rw.Field(ref Data.tiledSourceEnabled, "tiledSourceEnabled");break;
                    case 31: rw.Field(ref Data.tiledBaseEmpty, "tiledBaseEmpty");break;
                    case 32: rw.Field(ref Data.tiledSourceWidth, "tiledSourceWidth");break;
                    case 33: rw.Field(ref Data.tiledSourceHeight, "tiledSourceHeight");break;
                    case 34: Data.TransferRecoveryId(rw);break;
                    default: rw.EndWrite();break;
                }
            }
        }
        internal sealed class TileRecord : StorageObject
        {
            internal Vector2Int Key;
            internal TextureStorageRecord Texture;
            internal static readonly RecordSchema<TileRecord> Schema=new RecordSchema<TileRecord>("whimtex.drawing-tile",_=>new TileRecord(),
                new[]{new RecordLayout(1,1,new FieldKey(0,"key"),new FieldKey(1,"texture"))});
            public override void Transfer(ReadWriter rw)
            {
                while(rw.Next())switch(rw.FieldID)
                {
                    case 0: rw.Field(ref Key, "key");break;
                    case 1: rw.Field(ref Texture, "texture",TextureStorageRecord.Schema);break;
                    default: rw.EndWrite();break;
                }
            }
        }
    }
    internal sealed class ProjectiveStorageRecord : StorageObject
    {
        internal ProjectiveMatrix Data;
        static readonly RecordSchema<ProjectiveStorageRecord> Schema=new RecordSchema<ProjectiveStorageRecord>("whimtex.projective-matrix",_=>new ProjectiveStorageRecord(),
            new[]{new RecordLayout(1,1,
new FieldKey(0,"m00"),new FieldKey(1,"m01"),new FieldKey(2,"m02"),new FieldKey(3,"m10"),new FieldKey(4,"m11"),new FieldKey(5,"m12"),new FieldKey(6,"m20"),new FieldKey(7,"m21"),new FieldKey(8,"m22"))});
        internal static void TransferValue(ReadWriter rw,ref ProjectiveMatrix value)
        {
            var record=rw.IsReading ? null : new ProjectiveStorageRecord {Data=value};rw.Value(ref record,Schema);
            if(record==null)throw new WhimTexDocumentException("A stored projective matrix cannot be null.");
            if(rw.IsReading)value=record.Data;
        }
        public override void Transfer(ReadWriter rw)
        {
            while(rw.Next())switch(rw.FieldID)
            {
                case 0: OwnerStorage.Field(rw,ref Data.m00);break;
                case 1: OwnerStorage.Field(rw,ref Data.m01);break;
                case 2: OwnerStorage.Field(rw,ref Data.m02);break;
                case 3: OwnerStorage.Field(rw,ref Data.m10);break;
                case 4: OwnerStorage.Field(rw,ref Data.m11);break;
                case 5: OwnerStorage.Field(rw,ref Data.m12);break;
                case 6: OwnerStorage.Field(rw,ref Data.m20);break;
                case 7: OwnerStorage.Field(rw,ref Data.m21);break;
                case 8: OwnerStorage.Field(rw,ref Data.m22);break;
                default: rw.EndWrite();break;
            }
        }
    }
}
