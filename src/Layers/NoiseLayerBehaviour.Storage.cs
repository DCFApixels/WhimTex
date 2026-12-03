using System;
using DCFApixels.WhimTex.Storage;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    public sealed partial class NoiseLayerBehaviour
    {
        internal sealed class StorageRecord : LayerBehaviourRecord
        {
            internal NoiseLayerBehaviour Data;
            internal override LayerBehaviour Value => Data;
            internal StorageRecord(NoiseLayerBehaviour value) { Data = value; }
            internal static readonly RecordSchema<StorageRecord> Schema = new RecordSchema<StorageRecord>(
                "whimtex.noise", _ => new StorageRecord(CreateV1()), new[] { new RecordLayout(1, 1,
                    new FieldKey(0, "noiseType"),
                    new FieldKey(1, "field"),
                    new FieldKey(2, "vectorOutput"),
                    new FieldKey(3, "normalize"),
                    new FieldKey(4, "strength"),
                    new FieldKey(5, "grainColor"),
                    new FieldKey(6, "grainSize"),
                    new FieldKey(7, "dimensions"),
                    new FieldKey(8, "direction"),
                    new FieldKey(9, "seed"),
                    new FieldKey(10, "scale"),
                    new FieldKey(11, "scaleY"),
                    new FieldKey(12, "scaleZ"),
                    new FieldKey(13, "linkScale"),
                    new FieldKey(14, "offset"),
                    new FieldKey(15, "periodic"),
                    new FieldKey(16, "periodic1D"),
                    new FieldKey(17, "fractal"),
                    new FieldKey(18, "octaves"),
                    new FieldKey(19, "lacunarity"),
                    new FieldKey(20, "gain"),
                    new FieldKey(21, "weightedStrength"),
                    new FieldKey(22, "pingPongStrength"),
                    new FieldKey(23, "cellularDistance"),
                    new FieldKey(24, "cellularReturn"),
                    new FieldKey(25, "cellularJitter"),
                    new FieldKey(26, "warp"),
                    new FieldKey(27, "warpSeed"),
                    new FieldKey(28, "warpStrength"),
                    new FieldKey(29, "warpScale"),
                    new FieldKey(30, "warpScaleY"),
                    new FieldKey(31, "warpScaleZ"),
                    new FieldKey(32, "linkWarpScale"),
                    new FieldKey(33, "encoding"),
                    new FieldKey(34, "inverted"),
                    new FieldKey(35, "gradient"),
                    new FieldKey(36, "recoveryId")) },
                versionKey: "behaviourVersion");
            // Frozen defaults for layout 1, independent of future UI defaults.
            static NoiseLayerBehaviour CreateV1() => new NoiseLayerBehaviour
            {
                noiseType = NoiseType.OpenSimplex2, field = Field.Value, vectorOutput = VectorOutput.PackedVector,
                normalize = false, strength = 1, grainColor = GrainColor.Monochrome, grainSize = 1,
                dimensions = NoiseDimensions.TwoD, direction = 0, seed = 1337, scale = 8, scaleY = 8, scaleZ = 1,
                linkScale = true, offset = Vector3.zero, periodic = PeriodicAxes.None, periodic1D = false,
                fractal = FractalType.FBm, octaves = 3, lacunarity = 2, gain = .5f, weightedStrength = 0, pingPongStrength = 2,
                cellularDistance = CellularDistance.EuclideanSquared, cellularReturn = CellularReturn.Distance, cellularJitter = 1,
                warp = WarpType.None, warpSeed = 1337, warpStrength = 1, warpScale = 1, warpScaleY = 1, warpScaleZ = 1,
                linkWarpScale = true, encoding = OutputEncoding.Linear, inverted = false,
                gradient = WhimTexGradient.StorageRecord.CreateV1()
            };
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next())
                    switch (rw.FieldID)
                    {
                        case 0: OwnerStorage.Enum(rw, ref Data.noiseType); break;
                        case 1: OwnerStorage.Enum(rw, ref Data.field); break;
                        case 2: OwnerStorage.Enum(rw, ref Data.vectorOutput); break;
                        case 3: rw.Field(ref Data.normalize, "normalize"); break;
                        case 4: OwnerStorage.Field(rw, ref Data.strength); break;
                        case 5: OwnerStorage.Enum(rw, ref Data.grainColor); break;
                        case 6: OwnerStorage.Field(rw, ref Data.grainSize); break;
                        case 7: OwnerStorage.Enum(rw, ref Data.dimensions); break;
                        case 8: OwnerStorage.Field(rw, ref Data.direction); break;
                        case 9: rw.Field(ref Data.seed, "seed"); break;
                        case 10: OwnerStorage.Field(rw, ref Data.scale); break;
                        case 11: OwnerStorage.Field(rw, ref Data.scaleY); break;
                        case 12: OwnerStorage.Field(rw, ref Data.scaleZ); break;
                        case 13: rw.Field(ref Data.linkScale, "linkScale"); break;
                        case 14: OwnerStorage.Field(rw, ref Data.offset); break;
                        case 15: OwnerStorage.Enum(rw, ref Data.periodic); break;
                        case 16: rw.Field(ref Data.periodic1D, "periodic1D"); break;
                        case 17: OwnerStorage.Enum(rw, ref Data.fractal); break;
                        case 18: rw.Field(ref Data.octaves, "octaves"); break;
                        case 19: OwnerStorage.Field(rw, ref Data.lacunarity); break;
                        case 20: OwnerStorage.Field(rw, ref Data.gain); break;
                        case 21: OwnerStorage.Field(rw, ref Data.weightedStrength); break;
                        case 22: OwnerStorage.Field(rw, ref Data.pingPongStrength); break;
                        case 23: OwnerStorage.Enum(rw, ref Data.cellularDistance); break;
                        case 24: OwnerStorage.Enum(rw, ref Data.cellularReturn); break;
                        case 25: OwnerStorage.Field(rw, ref Data.cellularJitter); break;
                        case 26: OwnerStorage.Enum(rw, ref Data.warp); break;
                        case 27: rw.Field(ref Data.warpSeed, "warpSeed"); break;
                        case 28: OwnerStorage.Field(rw, ref Data.warpStrength); break;
                        case 29: OwnerStorage.Field(rw, ref Data.warpScale); break;
                        case 30: OwnerStorage.Field(rw, ref Data.warpScaleY); break;
                        case 31: OwnerStorage.Field(rw, ref Data.warpScaleZ); break;
                        case 32: rw.Field(ref Data.linkWarpScale, "linkWarpScale"); break;
                        case 33: OwnerStorage.Enum(rw, ref Data.encoding); break;
                        case 34: rw.Field(ref Data.inverted, "inverted"); break;
                        case 35: WhimTexGradient.StorageRecord.TransferValue(rw, ref Data.gradient); break;
                        case 36: Data.TransferRecoveryId(rw); break;
                        default: rw.EndWrite(); break;
                    }
            }
        }
    }
}
