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
            internal static readonly RecordSchema<StorageRecord> Schema = new RecordSchema<StorageRecord>(
                "whimtex.makeseamless", _ => new StorageRecord(CreateV1()), new[] { new RecordLayout(1,1,
                    new FieldKey(0,"quiltingEdges"),
                    new FieldKey(1,"quiltingWidth"),
                    new FieldKey(2,"quiltingAlongSearch"),
                    new FieldKey(3,"quiltingFeather"),
                    new FieldKey(4,"quiltingContrastCompensation"),
                    new FieldKey(5,"quiltingContrast"),
                    new FieldKey(6,"quiltingQuality"),
                    new FieldKey(7,"quiltingSeed"),
                    new FieldKey(8,"quiltingChannels"),
                    new FieldKey(9,"quiltingSeamCorrection"),
                    new FieldKey(10,"quiltingPoissonEdges"),
                    new FieldKey(11,"quiltingCorrectionRadius"),
                    new FieldKey(12,"poissonEdges"),
                    new FieldKey(13,"mirrorPoissonEdges"),
                    new FieldKey(14,"offsetPoissonEdges"),
                    new FieldKey(15,"mode"),
                    new FieldKey(16,"horizontal"),
                    new FieldKey(17,"vertical"),
                    new FieldKey(18,"blendWidth"),
                    new FieldKey(19,"mirrorTransitionStart"),
                    new FieldKey(20,"falloff"),
                    new FieldKey(21,"mirrorContrastCompensation"),
                    new FieldKey(22,"mirrorContrast"),
                    new FieldKey(23,"mirrorSeamCorrection"),
                    new FieldKey(24,"mirrorAutoRadius"),
                    new FieldKey(25,"mirrorCorrectionRadius"),
                    new FieldKey(26,"leftEdge"),
                    new FieldKey(27,"rightEdge"),
                    new FieldKey(28,"bottomEdge"),
                    new FieldKey(29,"topEdge"),
                    new FieldKey(30,"screeningRadius"),
                    new FieldKey(31,"edgeWidth"),
                    new FieldKey(32,"offsetTransitionStart"),
                    new FieldKey(33,"histogramContrast"),
                    new FieldKey(34,"offsetContrastCompensation"),
                    new FieldKey(35,"offsetSeamCorrection"),
                    new FieldKey(36,"offsetAutoRadius"),
                    new FieldKey(37,"offsetCorrectionRadius"),
                    new FieldKey(38,"processRed"),
                    new FieldKey(39,"processGreen"),
                    new FieldKey(40,"processBlue"),
                    new FieldKey(41,"processAlpha"),
                    new FieldKey(42,"inputMode"),
                    new FieldKey(43,"targetLayerId"),
                    new FieldKey(44,"recoveryId")) }, versionKey: "behaviourVersion");
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: OwnerStorage.Enum(rw, ref Data.quiltingEdges); break;
                    case 1: OwnerStorage.Field(rw, ref Data.quiltingWidth); break;
                    case 2: OwnerStorage.Field(rw, ref Data.quiltingAlongSearch); break;
                    case 3: OwnerStorage.Field(rw, ref Data.quiltingFeather); break;
                    case 4: rw.Field(ref Data.quiltingContrastCompensation, "quiltingContrastCompensation"); break;
                    case 5: OwnerStorage.Field(rw, ref Data.quiltingContrast); break;
                    case 6: OwnerStorage.Enum(rw, ref Data.quiltingQuality); break;
                    case 7: rw.Field(ref Data.quiltingSeed, "quiltingSeed"); break;
                    case 8: OwnerStorage.Enum(rw, ref Data.quiltingChannels); break;
                    case 9: rw.Field(ref Data.quiltingSeamCorrection, "quiltingSeamCorrection"); break;
                    case 10: OwnerStorage.Enum(rw, ref Data.quiltingPoissonEdges); break;
                    case 11: OwnerStorage.Field(rw, ref Data.quiltingCorrectionRadius); break;
                    case 12: OwnerStorage.Enum(rw, ref Data.poissonEdges); break;
                    case 13: OwnerStorage.Enum(rw, ref Data.mirrorPoissonEdges); break;
                    case 14: OwnerStorage.Enum(rw, ref Data.offsetPoissonEdges); break;
                    case 15: OwnerStorage.Enum(rw, ref Data.mode); break;
                    case 16: OwnerStorage.Enum(rw, ref Data.horizontal); break;
                    case 17: OwnerStorage.Enum(rw, ref Data.vertical); break;
                    case 18: OwnerStorage.Field(rw, ref Data.blendWidth); break;
                    case 19: OwnerStorage.Field(rw, ref Data.mirrorTransitionStart); break;
                    case 20: OwnerStorage.Field(rw, ref Data.falloff); break;
                    case 21: rw.Field(ref Data.mirrorContrastCompensation, "mirrorContrastCompensation"); break;
                    case 22: OwnerStorage.Field(rw, ref Data.mirrorContrast); break;
                    case 23: rw.Field(ref Data.mirrorSeamCorrection, "mirrorSeamCorrection"); break;
                    case 24: rw.Field(ref Data.mirrorAutoRadius, "mirrorAutoRadius"); break;
                    case 25: OwnerStorage.Field(rw, ref Data.mirrorCorrectionRadius); break;
                    case 26: rw.Field(ref Data.leftEdge, "leftEdge"); break;
                    case 27: rw.Field(ref Data.rightEdge, "rightEdge"); break;
                    case 28: rw.Field(ref Data.bottomEdge, "bottomEdge"); break;
                    case 29: rw.Field(ref Data.topEdge, "topEdge"); break;
                    case 30: OwnerStorage.Field(rw, ref Data.screeningRadius); break;
                    case 31: OwnerStorage.Field(rw, ref Data.edgeWidth); break;
                    case 32: OwnerStorage.Field(rw, ref Data.offsetTransitionStart); break;
                    case 33: OwnerStorage.Field(rw, ref Data.histogramContrast); break;
                    case 34: rw.Field(ref Data.offsetContrastCompensation, "offsetContrastCompensation"); break;
                    case 35: rw.Field(ref Data.offsetSeamCorrection, "offsetSeamCorrection"); break;
                    case 36: rw.Field(ref Data.offsetAutoRadius, "offsetAutoRadius"); break;
                    case 37: OwnerStorage.Field(rw, ref Data.offsetCorrectionRadius); break;
                    case 38: rw.Field(ref Data.processRed, "processRed"); break;
                    case 39: rw.Field(ref Data.processGreen, "processGreen"); break;
                    case 40: rw.Field(ref Data.processBlue, "processBlue"); break;
                    case 41: rw.Field(ref Data.processAlpha, "processAlpha"); break;
                    case 42: OwnerStorage.Enum(rw, ref Data.inputMode); break;
                    case 43: LayerDataStorage.Target(rw, Data); break;
                    case 44: Data.TransferRecoveryId(rw); break;
                    default: rw.EndWrite(); break;
                }
            }
        }
    }
}
