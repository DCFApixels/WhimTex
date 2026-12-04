using StorageApi = DCFApixels.WhimTex.Storage.Storage;
using System;
using System.Collections.Generic;
using DCFApixels.WhimTex.Storage;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    public sealed partial class MakeSeamlessLayerBehaviour
    {
        internal sealed class StorageRecord : LayerBehaviourRecord
        {
            internal MakeSeamlessLayerBehaviour Data;
            internal StorageRecord(MakeSeamlessLayerBehaviour value) { Data = value; }
            internal override LayerBehaviour Value => Data;
            internal static MakeSeamlessLayerBehaviour CreateV1() => new MakeSeamlessLayerBehaviour
            {
                quiltingEdges = default,
                quiltingWidth = .2f,
                quiltingAlongSearch = default,
                quiltingFeather = 50f,
                quiltingContrastCompensation = default,
                quiltingContrast = 1f,
                quiltingQuality = QuiltingQuality.Normal,
                quiltingSeed = default,
                quiltingChannels = default,
                quiltingSeamCorrection = default,
                quiltingPoissonEdges = default,
                quiltingCorrectionRadius = .05f,
                poissonEdges = default,
                mirrorPoissonEdges = default,
                offsetPoissonEdges = default,
                mode = default,
                horizontal = HorizontalDirection.LeftToRight,
                vertical = VerticalDirection.BottomToTop,
                blendWidth = .2f,
                mirrorTransitionStart = default,
                falloff = 1f,
                mirrorContrastCompensation = default,
                mirrorContrast = 1f,
                mirrorSeamCorrection = default,
                mirrorAutoRadius = true,
                mirrorCorrectionRadius = .05f,
                leftEdge = true,
                rightEdge = true,
                bottomEdge = true,
                topEdge = true,
                screeningRadius = .05f,
                edgeWidth = .2f,
                offsetTransitionStart = .325f,
                histogramContrast = 1f,
                offsetContrastCompensation = true,
                offsetSeamCorrection = true,
                offsetAutoRadius = true,
                offsetCorrectionRadius = .05f,
                processRed = true,
                processGreen = true,
                processBlue = true,
                processAlpha = true,
                inputMode = EffectInputMode.Previous,
                TargetLayerId = null
            };
            public override void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.makeseamless", "behaviourVersion");
                rw.DefineVersion(1, 1);
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: OwnerStorage.Enum(rw, ref Data.quiltingEdges, "quiltingEdges"); break;
                    case 1: OwnerStorage.Field(rw, ref Data.quiltingWidth, "quiltingWidth"); break;
                    case 2: OwnerStorage.Field(rw, ref Data.quiltingAlongSearch, "quiltingAlongSearch"); break;
                    case 3: OwnerStorage.Field(rw, ref Data.quiltingFeather, "quiltingFeather"); break;
                    case 4: rw.Field(ref Data.quiltingContrastCompensation, "quiltingContrastCompensation"); break;
                    case 5: OwnerStorage.Field(rw, ref Data.quiltingContrast, "quiltingContrast"); break;
                    case 6: OwnerStorage.Enum(rw, ref Data.quiltingQuality, "quiltingQuality"); break;
                    case 7: rw.Field(ref Data.quiltingSeed, "quiltingSeed"); break;
                    case 8: OwnerStorage.Enum(rw, ref Data.quiltingChannels, "quiltingChannels"); break;
                    case 9: rw.Field(ref Data.quiltingSeamCorrection, "quiltingSeamCorrection"); break;
                    case 10: OwnerStorage.Enum(rw, ref Data.quiltingPoissonEdges, "quiltingPoissonEdges"); break;
                    case 11: OwnerStorage.Field(rw, ref Data.quiltingCorrectionRadius, "quiltingCorrectionRadius"); break;
                    case 12: OwnerStorage.Enum(rw, ref Data.poissonEdges, "poissonEdges"); break;
                    case 13: OwnerStorage.Enum(rw, ref Data.mirrorPoissonEdges, "mirrorPoissonEdges"); break;
                    case 14: OwnerStorage.Enum(rw, ref Data.offsetPoissonEdges, "offsetPoissonEdges"); break;
                    case 15: OwnerStorage.Enum(rw, ref Data.mode, "mode"); break;
                    case 16: OwnerStorage.Enum(rw, ref Data.horizontal, "horizontal"); break;
                    case 17: OwnerStorage.Enum(rw, ref Data.vertical, "vertical"); break;
                    case 18: OwnerStorage.Field(rw, ref Data.blendWidth, "blendWidth"); break;
                    case 19: OwnerStorage.Field(rw, ref Data.mirrorTransitionStart, "mirrorTransitionStart"); break;
                    case 20: OwnerStorage.Field(rw, ref Data.falloff, "falloff"); break;
                    case 21: rw.Field(ref Data.mirrorContrastCompensation, "mirrorContrastCompensation"); break;
                    case 22: OwnerStorage.Field(rw, ref Data.mirrorContrast, "mirrorContrast"); break;
                    case 23: rw.Field(ref Data.mirrorSeamCorrection, "mirrorSeamCorrection"); break;
                    case 24: rw.Field(ref Data.mirrorAutoRadius, "mirrorAutoRadius"); break;
                    case 25: OwnerStorage.Field(rw, ref Data.mirrorCorrectionRadius, "mirrorCorrectionRadius"); break;
                    case 26: rw.Field(ref Data.leftEdge, "leftEdge"); break;
                    case 27: rw.Field(ref Data.rightEdge, "rightEdge"); break;
                    case 28: rw.Field(ref Data.bottomEdge, "bottomEdge"); break;
                    case 29: rw.Field(ref Data.topEdge, "topEdge"); break;
                    case 30: OwnerStorage.Field(rw, ref Data.screeningRadius, "screeningRadius"); break;
                    case 31: OwnerStorage.Field(rw, ref Data.edgeWidth, "edgeWidth"); break;
                    case 32: OwnerStorage.Field(rw, ref Data.offsetTransitionStart, "offsetTransitionStart"); break;
                    case 33: OwnerStorage.Field(rw, ref Data.histogramContrast, "histogramContrast"); break;
                    case 34: rw.Field(ref Data.offsetContrastCompensation, "offsetContrastCompensation"); break;
                    case 35: rw.Field(ref Data.offsetSeamCorrection, "offsetSeamCorrection"); break;
                    case 36: rw.Field(ref Data.offsetAutoRadius, "offsetAutoRadius"); break;
                    case 37: OwnerStorage.Field(rw, ref Data.offsetCorrectionRadius, "offsetCorrectionRadius"); break;
                    case 38: rw.Field(ref Data.processRed, "processRed"); break;
                    case 39: rw.Field(ref Data.processGreen, "processGreen"); break;
                    case 40: rw.Field(ref Data.processBlue, "processBlue"); break;
                    case 41: rw.Field(ref Data.processAlpha, "processAlpha"); break;
                    case 42: OwnerStorage.Enum(rw, ref Data.inputMode, "inputMode"); break;
                    case 43: LayerDataStorage.Target(rw, Data, "targetLayerId"); break;
                    case 44: Data.TransferRecoveryId(rw, "recoveryId"); break;
                    default: rw.EndWrite(); break;
                }
            }
            internal static readonly RecordSchema<StorageRecord> Schema =
                StorageApi.CreateSchema<StorageRecord>(_ => new StorageRecord(CreateV1()));
        }
    }
}
