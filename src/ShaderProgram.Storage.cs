using System;
using System.Collections.Generic;
using DCFApixels.WhimTex.Storage;

namespace DCFApixels.WhimTex
{
    public sealed partial class ShaderProgram
    {
        internal sealed class StorageRecord : StorageObject
        {
            internal int Version = 2;
            internal ShaderProgramMode Mode;
            internal ShaderGraphStorage.GraphRecord DraftGraphRecord, WorkingGraphRecord;
            internal string DraftGraph, WorkingGraph = "null", DraftCodeBlock, WorkingCodeBlock, PresetId;
            internal int PresetVersion;
            internal ShaderParameter.StorageRecord[] DraftParameters, WorkingParameters;
            internal static readonly RecordSchema<StorageRecord> Schema = new RecordSchema<StorageRecord>(
                "whimtex.shader-program", version => new StorageRecord { Version = version }, new[] { new RecordLayout(1,1,
                    new FieldKey(0,"mode"), new FieldKey(1,"draftGraphV1"), new FieldKey(2,"workingGraphV1"),
                    new FieldKey(3,"draftCodeBlock"), new FieldKey(4,"workingCodeBlock"),
                    new FieldKey(5,"draftCodeParameters"), new FieldKey(6,"workingCodeParameters"),
                    new FieldKey(7,"presetId"), new FieldKey(8,"presetVersion")),
                new RecordLayout(2,2, new FieldKey(0,"mode"), new FieldKey(3,"draftCodeBlock"), new FieldKey(4,"workingCodeBlock"),
                    new FieldKey(5,"draftCodeParameters"), new FieldKey(6,"workingCodeParameters"),
                    new FieldKey(7,"presetId"), new FieldKey(8,"presetVersion"),
                    new FieldKey(9,"draftGraph"), new FieldKey(10,"workingGraph")) },
                canWrite: (in StorageRecord value, int version) => value.Version == version);
            static readonly TransferItem<ShaderParameter.StorageRecord> Item =
                (ReadWriter rw, ref ShaderParameter.StorageRecord value) => rw.Field(ref value, ShaderParameter.StorageRecord.Schema);
            internal static StorageRecord Capture(ShaderProgram value, Func<ShaderGraph,ShaderGraphStorage.GraphRecord> graph,
                Func<string,bool,string> code, Func<ShaderParameter,ShaderParameter.StorageRecord> parameter)
            {
                ShaderParameter.StorageRecord[] Parameters(List<ShaderParameter> values)
                {
                    if(values==null) return null;
                    var records=new ShaderParameter.StorageRecord[values.Count];
                    for(int i=0;i<records.Length;i++) records[i]=parameter(values[i]);
                    return records;
                }
                return new StorageRecord { Mode=value.mode, DraftGraphRecord=graph(value.draftGraph), WorkingGraphRecord=graph(value.workingGraph),
                    DraftCodeBlock=code(value.draftCode,true), WorkingCodeBlock=code(value.workingCode,false),
                    DraftParameters=Parameters(value.draftCodeParameters), WorkingParameters=Parameters(value.workingCodeParameters),
                    PresetId=value.presetId, PresetVersion=value.presetVersion };
            }
            internal ShaderProgram Restore(Func<string,ShaderGraph> graph, Func<ShaderGraphStorage.GraphRecord,ShaderGraph> typedGraph, Func<string,string> code,
                Action<ShaderParameter.StorageRecord> texture)
            {
                List<ShaderParameter> Parameters(ShaderParameter.StorageRecord[] records)
                {
                    if(records==null) return null;
                    var values=new List<ShaderParameter>(records.Length);
                    foreach(var record in records)
                    {
                        if(record==null) { values.Add(null); continue; }
                        texture(record); values.Add(record.Value);
                    }
                    return values;
                }
                var value=new ShaderProgram { mode=Mode, draftGraph=Version == 1 ? graph(DraftGraph) : typedGraph(DraftGraphRecord),
                    workingGraph=Version == 1 ? graph(WorkingGraph) : typedGraph(WorkingGraphRecord),
                    draftCode=code(DraftCodeBlock), workingCode=code(WorkingCodeBlock),
                    draftCodeParameters=Parameters(DraftParameters), workingCodeParameters=Parameters(WorkingParameters),
                    presetId=PresetId, presetVersion=PresetVersion };
                WhimTexDocumentJson.ValidateShaderProgramStorage(value);
                return value;
            }
            public override void Transfer(ReadWriter rw)
            {
                while(rw.Next()) switch(rw.FieldID)
                {
                    case 0: OwnerStorage.Enum(rw,ref Mode); break;
                    case 1: if (rw.Version == 1) rw.Field(ref DraftGraph); break;
                    case 2: if (rw.Version == 1) rw.Field(ref WorkingGraph); break;
                    case 3: rw.Field(ref DraftCodeBlock); break;
                    case 4: rw.Field(ref WorkingCodeBlock); break;
                    case 5: rw.Items(ref DraftParameters,Item); break;
                    case 6: rw.Items(ref WorkingParameters,Item); break;
                    case 7: rw.Field(ref PresetId); break;
                    case 8: rw.Field(ref PresetVersion); break;
                    case 9: if (rw.Version >= 2) rw.Field(ref DraftGraphRecord, ShaderGraphStorage.GraphRecord.Schema); else rw.EndWrite(); break;
                    case 10: if (rw.Version >= 2) rw.Field(ref WorkingGraphRecord, ShaderGraphStorage.GraphRecord.Schema); else rw.EndWrite(); break;
                    default: rw.EndWrite(); break;
                }
                if((Version == 1 ? DraftGraph==null : DraftGraphRecord==null) || DraftCodeBlock==null || DraftParameters==null || WorkingParameters==null)
                    throw new WhimTexDocumentException("Incomplete typed Shader program.");
            }
        }
    }
}
