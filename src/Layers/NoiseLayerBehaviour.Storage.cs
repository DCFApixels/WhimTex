using StorageApi = DCFApixels.WhimTex.Storage.Storage;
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
                rw.Record("whimtex.noise", "behaviourVersion");
                rw.DefineVersion(1, 1);
                while (rw.Next())
                    switch (rw.FieldID)
                    {
                        case 0: OwnerStorage.Enum(rw, ref Data.noiseType, "noiseType"); break;
                        case 1: OwnerStorage.Enum(rw, ref Data.field, "field"); break;
                        case 2: OwnerStorage.Enum(rw, ref Data.vectorOutput, "vectorOutput"); break;
                        case 3: rw.Field(ref Data.normalize, "normalize"); break;
                        case 4: OwnerStorage.Field(rw, ref Data.strength, "strength"); break;
                        case 5: OwnerStorage.Enum(rw, ref Data.grainColor, "grainColor"); break;
                        case 6: OwnerStorage.Field(rw, ref Data.grainSize, "grainSize"); break;
                        case 7: OwnerStorage.Enum(rw, ref Data.dimensions, "dimensions"); break;
                        case 8: OwnerStorage.Field(rw, ref Data.direction, "direction"); break;
                        case 9: rw.Field(ref Data.seed, "seed"); break;
                        case 10: OwnerStorage.Field(rw, ref Data.scale, "scale"); break;
                        case 11: OwnerStorage.Field(rw, ref Data.scaleY, "scaleY"); break;
                        case 12: OwnerStorage.Field(rw, ref Data.scaleZ, "scaleZ"); break;
                        case 13: rw.Field(ref Data.linkScale, "linkScale"); break;
                        case 14: OwnerStorage.Field(rw, ref Data.offset, "offset"); break;
                        case 15: OwnerStorage.Enum(rw, ref Data.periodic, "periodic"); break;
                        case 16: rw.Field(ref Data.periodic1D, "periodic1D"); break;
                        case 17: OwnerStorage.Enum(rw, ref Data.fractal, "fractal"); break;
                        case 18: rw.Field(ref Data.octaves, "octaves"); break;
                        case 19: OwnerStorage.Field(rw, ref Data.lacunarity, "lacunarity"); break;
                        case 20: OwnerStorage.Field(rw, ref Data.gain, "gain"); break;
                        case 21: OwnerStorage.Field(rw, ref Data.weightedStrength, "weightedStrength"); break;
                        case 22: OwnerStorage.Field(rw, ref Data.pingPongStrength, "pingPongStrength"); break;
                        case 23: OwnerStorage.Enum(rw, ref Data.cellularDistance, "cellularDistance"); break;
                        case 24: OwnerStorage.Enum(rw, ref Data.cellularReturn, "cellularReturn"); break;
                        case 25: OwnerStorage.Field(rw, ref Data.cellularJitter, "cellularJitter"); break;
                        case 26: OwnerStorage.Enum(rw, ref Data.warp, "warp"); break;
                        case 27: rw.Field(ref Data.warpSeed, "warpSeed"); break;
                        case 28: OwnerStorage.Field(rw, ref Data.warpStrength, "warpStrength"); break;
                        case 29: OwnerStorage.Field(rw, ref Data.warpScale, "warpScale"); break;
                        case 30: OwnerStorage.Field(rw, ref Data.warpScaleY, "warpScaleY"); break;
                        case 31: OwnerStorage.Field(rw, ref Data.warpScaleZ, "warpScaleZ"); break;
                        case 32: rw.Field(ref Data.linkWarpScale, "linkWarpScale"); break;
                        case 33: OwnerStorage.Enum(rw, ref Data.encoding, "encoding"); break;
                        case 34: rw.Field(ref Data.inverted, "inverted"); break;
                        case 35: WhimTexGradient.StorageRecord.TransferValue(rw, ref Data.gradient, "gradient"); break;
                        case 36: Data.TransferRecoveryId(rw, "recoveryId"); break;
                        default: rw.EndWrite(); break;
                    }
            }
            internal static readonly RecordSchema<StorageRecord> Schema =
                StorageApi.CreateSchema<StorageRecord>(_ => new StorageRecord(CreateV1()));
        }
    }
}
