using System;
using System.Collections.Generic;
using DCFApixels.WhimTex.Storage;

namespace DCFApixels.WhimTex
{
    public sealed partial class ShaderProgram
    {
        internal sealed class StorageRecord : StorageObject
        {
            internal ShaderProgramMode Mode;
            internal ShaderGraphStorage.GraphRecord DraftGraphRecord, WorkingGraphRecord;
            internal string DraftCodeBlock, WorkingCodeBlock, PresetId;
            internal int PresetVersion;
            internal ShaderParameter.StorageRecord[] DraftParameters, WorkingParameters;
            internal static readonly RecordSchema<StorageRecord> Schema = new RecordSchema<StorageRecord>(
                "whimtex.shader-program", _ => new StorageRecord(), new[] {
                    new RecordLayout(2,2, new FieldKey(0,"mode"), new FieldKey(3,"draftCodeBlock"), new FieldKey(4,"workingCodeBlock"),
                        new FieldKey(5,"draftCodeParameters"), new FieldKey(6,"workingCodeParameters"),
                        new FieldKey(7,"presetId"), new FieldKey(8,"presetVersion"),
                        new FieldKey(9,"draftGraph"), new FieldKey(10,"workingGraph")) });
            static readonly TransferItem<ShaderParameter.StorageRecord> Item =
                (ReadWriter rw, ref ShaderParameter.StorageRecord value) => rw.Value(ref value, ShaderParameter.StorageRecord.Schema);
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
            internal ShaderProgram Restore(Func<ShaderGraphStorage.GraphRecord,ShaderGraph> typedGraph, Func<string,string> code,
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
                var value=new ShaderProgram { mode=Mode, draftGraph=typedGraph(DraftGraphRecord),
                    workingGraph=typedGraph(WorkingGraphRecord),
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
                    case 1: break;
                    case 2: break;
                    case 3: rw.Field(ref DraftCodeBlock, "draftCodeBlock"); break;
                    case 4: rw.Field(ref WorkingCodeBlock, "workingCodeBlock"); break;
                    case 5: rw.Items(ref DraftParameters,Item); break;
                    case 6: rw.Items(ref WorkingParameters,Item); break;
                    case 7: rw.Field(ref PresetId, "presetId"); break;
                    case 8: rw.Field(ref PresetVersion, "presetVersion"); break;
                    case 9: rw.Field(ref DraftGraphRecord, "draftGraph", ShaderGraphStorage.GraphRecord.Schema); break;
                    case 10: rw.Field(ref WorkingGraphRecord, "workingGraph", ShaderGraphStorage.GraphRecord.Schema); break;
                    default: rw.EndWrite(); break;
                }
                if(DraftGraphRecord==null || DraftCodeBlock==null || DraftParameters==null || WorkingParameters==null)
                    throw new WhimTexDocumentException("Incomplete typed Shader program.");
            }
        }
    }
}
