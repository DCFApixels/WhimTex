using System;
using System.Collections.Generic;
using System.IO;
using Unity.Collections;
using DCFApixels.WhimTex.Storage;
using WhimTex.Tests;
using Registration = DCFApixels.WhimTex.Storage.Storage;

public static class StorageEnumMappingTests
{
    public enum OldMode { [StorageEnumValue(0,"fast")] Fast=1, [StorageEnumValue(1,"quality")] Quality=2 }
    public enum NewMode { [StorageEnumValue(0,"fast")] Quick=100, [StorageEnumValue(1,"quality")] Best=900 }
    public enum External : long { Quick=-1, Best=long.MaxValue }
    public enum Plain : short { One=-7, Two=300 }
    [Flags] public enum Bits : byte { [StorageEnumValue(0,"none")] None=0, [StorageEnumValue(1,"read")] Read=16, [StorageEnumValue(2,"write")] Write=64 }
    public enum Invalid { [StorageEnumValue(0,"same")] One, [StorageEnumValue(1,"same")] Two }
    [StorageRecord("test.enum")]
    public sealed class Owner<T> : AttributedStorageObject { [StorageField(0,"value")] public T Value; }
    public sealed class Manual<T> : StorageObject
    {
        public T Value;
        public override void Transfer(ReadWriter rw) { rw.Record("test.enum");while(rw.Next())switch(rw.FieldID){case 0:rw.Field(ref Value,"value");break;default:rw.EndWrite();break;} }
    }
    static byte[] Binary<T>(StorageSerializer s,T value,RecordSchema<T> schema) where T:ITransferable
    {using var m=new MemoryStream();s.WriteBinary(m,ref value,schema);return m.ToArray();}
    static string Json<T>(StorageSerializer s,T value,RecordSchema<T> schema) where T:ITransferable
    {using var w=new StringWriter();s.WriteJson(w,ref value,schema);return w.ToString();}
    static void Fails(TestContext t,Action action,string fragment)
    {
        Exception caught=null;
        try { action(); } catch(Exception error) { caught=error; }
        t.True(caught!=null,"Expected error: "+fragment);
        t.True(caught.ToString().Contains(fragment)||Convert.ToString(caught.Data["StoragePath"]).Contains(fragment),"Diagnostic: "+fragment+" / "+caught.Message);
    }

    static T Round<T>(TestContext t,T value,bool json)
    {
        var schema=AttributedStorage.Schema<Owner<T>>();var s=new StorageSerializer(new StorageRegistry().Seal());
        var owner=new Owner<T>{Value=value};
        var read=json?s.ReadJson(new StringReader(Json(s,owner,schema)),schema):s.ReadBinary(new MemoryStream(Binary(s,owner,schema)),schema);
        t.True(read!=null,"collection roundtrip "+typeof(T));return read.Value;
    }
    public static string Run()=>TestContext.Run("Stable enum IDs, keys, Flags and collection dispatch",t=>
    {
        var s=new StorageSerializer(new StorageRegistry().Seal());
        var old=AttributedStorage.Schema<Owner<OldMode>>();var modern=AttributedStorage.Schema<Owner<NewMode>>();
        var manual=TransferStorage.Schema<Manual<NewMode>>();
        foreach(var pair in new[]{new[]{OldMode.Fast,OldMode.Quality}})
        foreach(var original in pair)
        {
            NewMode expected=original==OldMode.Fast?NewMode.Quick:NewMode.Best;
            var owner=new Owner<OldMode>{Value=original};byte[] bytes=Binary(s,owner,old);string json=Json(s,owner,old);
            t.Equal(expected,s.ReadBinary(new MemoryStream(bytes),modern).Value,"CLR number/name changed binary");
            t.Equal(expected,s.ReadJson(new StringReader(json),modern).Value,"CLR number/name changed JSON");
            t.True(json.Contains(original==OldMode.Fast?"fast":"quality"),"stable text key");
            t.Equal(Convert.ToBase64String(bytes),Convert.ToBase64String(Binary(s,new Manual<NewMode>{Value=expected},manual)),"manual same bytes");
        }
        // Prepare a numeric handler first, then register a mapping. Cached collection/attribute delegates must observe it.
        var ext=AttributedStorage.Schema<Owner<External[]>>();var before=new Owner<External[]>{Value=new[]{External.Best}};
        _=Binary(s,before,ext);
        Registration.RegisterEnum(StorageEnumJson.Key,false,true,new EnumValue<External>(External.Quick,0,"fast"),new EnumValue<External>(External.Best,1,"quality"));
        t.True(Json(s,before,ext).Contains("quality"),"late registration reaches cached collection");
        foreach(bool json in new[]{false,true})
        {
            t.Equal(External.Best,Round(t,External.Best,json),"explicit external mapping");
            t.Equal(NewMode.Best,Round(t,new[]{NewMode.Best},json)[0],"array");
            t.Equal(NewMode.Quick,Round(t,new List<NewMode>{NewMode.Quick},json)[0],"list");
            t.True(Round(t,new HashSet<NewMode>{NewMode.Best},json).Contains(NewMode.Best),"set");
            t.Equal(NewMode.Quick,Round(t,new Queue<NewMode>(new[]{NewMode.Quick}),json).Peek(),"queue");
            t.Equal(NewMode.Best,Round(t,new Stack<NewMode>(new[]{NewMode.Best}),json).Peek(),"stack");
            t.Equal(NewMode.Best,Round(t,new Dictionary<NewMode,NewMode>{{NewMode.Quick,NewMode.Best}},json)[NewMode.Quick],"dictionary key/value");
            t.Equal(NewMode.Best,Round(t,new NewMode[,]{{NewMode.Best}},json)[0,0],"matrix");
            t.Equal((NewMode?)NewMode.Quick,Round(t,(NewMode?)NewMode.Quick,json),"nullable value");
            t.True(Round<NewMode?>(t,null,json)==null,"nullable null");
            t.Equal(Plain.One,Round(t,Plain.One,json),"unmapped enum keeps numeric behavior");
            foreach(Bits bits in new[]{Bits.None,Bits.Read,Bits.Write,Bits.Read|Bits.Write})t.Equal(bits,Round(t,bits,json),"flag combination");
            var array=new NativeArray<NewMode>(1,Allocator.Persistent);
            try {array[0]=NewMode.Best;var copy=Round(t,array,json);try{t.Equal(NewMode.Best,copy[0],"native enum array");}finally{if(copy.IsCreated)copy.Dispose();}}
            finally {array.Dispose();}
            using(var list=new NativeList<NewMode>(Allocator.Persistent))
            {list.Add(NewMode.Quick);var copy=Round(t,list,json);try{t.Equal(NewMode.Quick,copy[0],"native enum list");}finally{if(copy.IsCreated)copy.Dispose();}}
        }
        var bitSchema=AttributedStorage.Schema<Owner<Bits>>();
        Fails(t,()=>s.ReadJson(new StringReader(Json(s,new Owner<Bits>{Value=Bits.Read},bitSchema).Replace("\"read\"","\"missing\"")),bitSchema),"Unknown");
        Fails(t,()=>Binary(s,new Owner<Bits>{Value=(Bits)1},bitSchema),"Unmapped");
        Fails(t,()=>AttributedStorage.Schema<Owner<Invalid>>(),"Duplicate");
        Fails(t,()=>Registration.RegisterEnum(new EnumValue<External>(External.Quick,0,"x"),new EnumValue<External>(External.Best,0,"y")),"Duplicate");
        Registration.RegisterEnum(StorageEnumJson.Id,false,true,new EnumValue<External>(External.Quick,0,"fast"),new EnumValue<External>(External.Best,1,"quality"));
        t.True(!Json(s,before,ext).Contains("quality"),"replacement reaches cached handlers and numeric JSON");
        var extScalar=AttributedStorage.Schema<Owner<External>>();
        Fails(t,()=>s.ReadJson(new StringReader(Json(s,new Owner<External>{Value=External.Best},extScalar).Replace("\"value\":1","\"value\":99")),extScalar),"Unknown enum");
    });
}
