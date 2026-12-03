using System;
using DCFApixels.WhimTex.Storage;

namespace DCFApixels.WhimTex
{
    public sealed partial class ShaderFX
    {
        // FX are layer-owned. This header follows layerVersion, never a separate fxVersion.
        internal sealed class StorageRecord : StorageObject
        {
            internal string Id, Name="Shader FX";
            internal bool Active=true;
            internal string[] FormerIds=Array.Empty<string>();
            internal ShaderProgram.StorageRecord Program;
            internal static readonly RecordSchema<StorageRecord> Schema = new RecordSchema<StorageRecord>(
                "whimtex.fx", _ => new StorageRecord(), new[] { new RecordLayout(4,4,
                    new FieldKey(0,"id"), new FieldKey(1,"name"), new FieldKey(2,"active"),
                    new FieldKey(3,"program"), new FieldKey(4,"formerIds")) }, versionKey:"layerVersion");
            internal StorageRecord() { }
            internal StorageRecord(ShaderFX fx, ShaderProgram.StorageRecord program)
            { Id=fx.Id; Name=fx.name; Active=fx.active; FormerIds=fx.formerIds?.ToArray() ?? Array.Empty<string>(); Program=program; }
            public override void Transfer(ReadWriter rw)
            {
                while(rw.Next()) switch(rw.FieldID)
                {
                    case 0: rw.Field(ref Id, "id"); break;
                    case 1: rw.Field(ref Name, "name"); break;
                    case 2: rw.Field(ref Active, "active"); break;
                    case 3: rw.Field(ref Program, "program",ShaderProgram.StorageRecord.Schema); break;
                    case 4: rw.Field(ref FormerIds, "formerIds"); break;
                    default: rw.EndWrite(); break;
                }
                if(Program==null) throw new WhimTexDocumentException("FX requires a typed Shader program.");
            }
        }
    }
}
