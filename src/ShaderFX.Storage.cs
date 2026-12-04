using StorageApi = DCFApixels.WhimTex.Storage.Storage;
using System;
using DCFApixels.WhimTex.Storage;

namespace DCFApixels.WhimTex
{
    public sealed partial class ShaderFX
    {
        // FX are layer-owned. This header follows layerVersion, never a separate fxVersion.
        internal sealed class StorageRecord : ITransferable, IStorageExtensible
        {
            public ExtensionData Extensions { get; set; }
            internal string Id, Name="Shader FX";
            internal bool Active=true;
            internal string[] FormerIds=Array.Empty<string>();
            internal ShaderProgram.StorageRecord Program;
            internal StorageRecord() { }
            internal StorageRecord(ShaderFX fx, ShaderProgram.StorageRecord program)
            { Id=fx.Id; Name=fx.name; Active=fx.active; FormerIds=fx.formerIds?.ToArray() ?? Array.Empty<string>(); Program=program; }
            public void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.fx", "layerVersion");
                rw.DefineVersion(4, 4);
                while(rw.Next()) switch(rw.FieldID)
                {
                    case 0: rw.Field(ref Id, "id"); break;
                    case 1: rw.Field(ref Name, "name"); break;
                    case 2: rw.Field(ref Active, "active"); break;
                    case 3: rw.Field(ref Program, "program",ShaderProgram.StorageRecord.Schema); break;
                    case 4: rw.Field(ref FormerIds, "formerIds"); break;
                    default: rw.EndWrite(); break;
                }
                if (rw.IsPreparing) return;
                if(Program==null) throw new WhimTexDocumentException("FX requires a typed Shader program.");
            }
            internal static readonly RecordSchema<StorageRecord> Schema =
                StorageApi.CreateSchema<StorageRecord>(_ => new StorageRecord());
        }
    }
}
