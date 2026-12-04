using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Diagnostics;
using DCFApixels.WhimTex.Storage;
using UnityEngine;
using Unity.Profiling;
using WhimTex.Tests;
using static WhimTex.Tests.StorageContractTestAccess;

public static class StreamingStorageTests
{
    static T Read<T>(StorageSerializer s, byte[] bytes, RecordSchema<T> schema)
    { using (var stream = new ChunkStream(bytes)) return s.ReadBinary(stream, schema); }
    static void Fails(TestContext c, Action action, string message)
    { bool failed = false; try { action(); } catch (Exception e) when (e is IOException || e is ArgumentException || e is OverflowException || e is FormatException || e.GetType().Name.Contains("Json")) { failed = true; } c.True(failed, message); }
    static readonly RecordSchema<Numbers> NumbersSchema = StorageContractTestAccess.Schema<Numbers>("test.numbers", v => default,
        new[] { Layout(1, 1, Key(0,"number"), Key(1,"signed"), Key(2,"wide"), Key(3,"color"), Key(4,"integer"), Key(5,"matrix")) }, versionKey:"layerVersion");
    public struct Numbers : ITransferable, IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        public float Number; public int Signed; public ulong Wide; public Color Color; public Vector3Int Integer; public Matrix4x4 Matrix;
        public void Transfer(ReadWriter rw)
        {
            while (rw.Next()) switch (rw.FieldID)
            {
                case 0: rw.Field(ref Number, "number"); break;
                case 1: rw.Field(ref Signed, "signed"); break;
                case 2: rw.Field(ref Wide, "wide"); break;
                case 3: rw.Field(ref Color, "color"); break;
                case 4: rw.Field(ref Integer, "integer"); break;
                case 5: rw.Field(ref Matrix, "matrix"); break;
                default: rw.EndWrite(); break;
            }
        }
    }
    public abstract class Effect : ITransferable, IStorageExtensible {
        public ExtensionData Extensions { get; set; }
        public abstract void Transfer(ReadWriter rw); }
    public sealed class Blur : Effect
    {
        public float Radius = 3;
        public override void Transfer(ReadWriter rw)
        { while (rw.Next()) switch (rw.FieldID) { case 0: rw.Field(ref Radius, "radius"); break; default: rw.EndWrite(); break; } }
    }
    public sealed class FutureEffect : Effect
    {
        public string Data = "future / строка / 顏色";
        public override void Transfer(ReadWriter rw)
        { while (rw.Next()) switch (rw.FieldID) { case 0: rw.Field(ref Data, "data"); break; default: rw.EndWrite(); break; } }
    }
    static readonly RecordSchema<Blur> BlurSchema = StorageContractTestAccess.Schema<Blur>("test.blur", v => new Blur(), new[] { Layout(1,1,Key(0,"radius")) }, versionKey:"behaviourVersion");
    static readonly RecordSchema<FutureEffect> FutureSchema = StorageContractTestAccess.Schema<FutureEffect>("test.future", v => new FutureEffect(), new[] { Layout(1,1,Key(0,"data")) }, versionKey:"behaviourVersion");
    public sealed class Document : ITransferable, IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        public string Title = "default";
        public Numbers Nested;
        public Effect Effect;
        public float[] Samples;
        public byte[] Blob;
        public string[] Names;
        public bool Enabled;
        public decimal Money;
        public Guid Id;
        public double Double;
        public void Transfer(ReadWriter rw)
        {
            while (rw.Next()) switch (rw.FieldID)
            {
                case 0: rw.Field(ref Title, "title"); break;
                case 1: rw.Field(ref Nested, "nested"); break;
                case 2: rw.Field(ref Effect, "effect", StorageFieldEncoding.Polymorphic); break;
                case 3: rw.Field(ref Samples, "samples"); break;
                case 4: rw.Field(ref Blob, "blob"); break;
                case 5: rw.Field(ref Names, "names"); break;
                case 6: rw.Field(ref Enabled, "enabled", false); break;
                case 7: rw.Field(ref Money, "money"); break;
                case 8: rw.Field(ref Id, "id"); break;
                case 9: rw.Field(ref Double, "double"); break;
                default: rw.EndWrite(); break;
            }
        }
    }
    static readonly RecordSchema<Document> DocumentSchema = StorageContractTestAccess.Schema<Document>("test.document", v => new Document(),
        new[] { Layout(1,1,Key(0,"title"),Key(1,"nested"),Key(2,"effect"),Key(3,"samples"),Key(4,"blob"),Key(5,"names"),Key(6,"enabled"),Key(7,"money"),Key(8,"id"),Key(9,"double")) }, versionKey:"documentVersion");
    static StorageRegistry Registry(bool future = true)
    {
        var registry = new StorageRegistry().Register(NumbersSchema, "old.numbers").Register(DocumentSchema).Register(BlurSchema, "old.blur");
        if (future) registry.Register(FutureSchema);
        return registry;
    }
    static Numbers SampleNumbers() => new Numbers { Number = -123.625f, Signed = int.MinValue, Wide = ulong.MaxValue,
        Color = new Color(-2,3,0.25f,0.33333334f), Integer = new Vector3Int(int.MaxValue, int.MinValue, 17),
        Matrix = Matrix4x4.TRS(new Vector3(3,4,5), Quaternion.Euler(23,76,-123), new Vector3(1,2,3)) };
    static Document Sample() => new Document { Title = "hello\n世界 \0 🌊", Nested = SampleNumbers(), Effect = new Blur { Radius = 7 },
        Samples = new[] { 1f, -0f, float.Epsilon, float.MaxValue, float.PositiveInfinity, BitConverter.Int32BitsToSingle(unchecked((int)0xffc01234)) },
        Blob = new byte[] { 0,1,127,128,255 }, Names = new[] { "", null, "Привет" }, Enabled = true,
        Money = 123.45678901234567890123456m, Id = new Guid("d321b6d4-6a7d-47d9-a364-daa284d212ab"), Double = double.Epsilon };
    static void Same(TestContext c, Document a, Document b)
    {
        c.Equal(a.Title,b.Title,"text"); c.Equal(a.Enabled,b.Enabled,"bool"); c.Equal(a.Money,b.Money,"decimal"); c.Equal(a.Id,b.Id,"guid");
        c.Equal(BitConverter.DoubleToInt64Bits(a.Double),BitConverter.DoubleToInt64Bits(b.Double),"double bits");
        c.Equal(a.Nested.Number,b.Nested.Number,"float"); c.Equal(a.Nested.Signed,b.Nested.Signed,"int"); c.Equal(a.Nested.Wide,b.Nested.Wide,"ulong");
        c.Equal(a.Nested.Color,b.Nested.Color,"HDR color"); c.Equal(a.Nested.Integer,b.Nested.Integer,"vector int"); c.Equal(a.Nested.Matrix,b.Nested.Matrix,"matrix");
        c.Equal(((Blur)a.Effect).Radius,((Blur)b.Effect).Radius,"polymorphism");
        for(int i=0;i<a.Samples.Length;i++) c.Equal(BitConverter.SingleToInt32Bits(a.Samples[i]),BitConverter.SingleToInt32Bits(b.Samples[i]),"sample bits");
        c.Equal(Convert.ToBase64String(a.Blob),Convert.ToBase64String(b.Blob),"blob");
        for(int i=0;i<a.Names.Length;i++) c.Equal(a.Names[i],b.Names[i],"nullable array item");
    }
    public static string RunRoundTrip() => TestContext.Run("Streaming storage roundtrip and streaming IO", c =>
    {
        var serializer = new StorageSerializer(Registry()); var sample = Sample();
        var bytes = Binary(serializer,sample,DocumentSchema);
        Same(c,sample,Read(serializer,bytes,DocumentSchema));
        c.True(serializer.LastReadReport.Value.IsFullyUnderstood,"complete read report");
        string json = Json(serializer,sample,DocumentSchema);
        Same(c,sample,ReadJson(serializer,json,DocumentSchema));
        Same(c,sample,ReadJson(serializer,Json(serializer,Read(serializer,bytes,DocumentSchema),DocumentSchema),DocumentSchema));
        Same(c,sample,Read(serializer,Binary(serializer,ReadJson(serializer,json,DocumentSchema),DocumentSchema),DocumentSchema));
        c.True(json.Contains("documentVersion") && json.Contains("layerVersion") && json.Contains("behaviourVersion"),"independent version keys");
        c.True(!json.Contains("Assembly") && !json.Contains("StreamingStorageTests"),"no CLR names");
        sample.Effect = null; sample.Samples = null; sample.Title = null; sample.Names = new string[0]; sample.Blob = new byte[0];
        foreach (bool binary in new[] {true,false})
        {
            var restored = binary ? Read(serializer,Binary(serializer,sample,DocumentSchema),DocumentSchema) : ReadJson(serializer,Json(serializer,sample,DocumentSchema),DocumentSchema);
            c.True(restored.Effect == null && restored.Samples == null && restored.Title == null,"explicit null");
            c.True(restored.Names.Length==0 && restored.Blob.Length==0,"empty distinct from null");
        }
        string missing = "{\"$storage\":1,\"$root\":{\"$type\":\"test.document\",\"documentVersion\":1,\"$minimumReaderVersion\":1,\"$fields\":{}}}";
        c.Equal("default",ReadJson(serializer,missing,DocumentSchema).Title,"absent uses factory default");
        var source = SampleNumbers(); var random = new System.Random(123);
        for (int i=0;i<300;i++)
        {
            source.Number=BitConverter.Int32BitsToSingle(random.Next() ^ (i%2==0 ? int.MinValue : 0));
            c.Equal(BitConverter.SingleToInt32Bits(source.Number),BitConverter.SingleToInt32Bits(Read(serializer,Binary(serializer,source,NumbersSchema),NumbersSchema).Number),"arbitrary float bits");
        }
        // Independent runtime objects, even when the caller writes the same source twice.
        var one=Read(serializer,bytes,DocumentSchema); var two=Read(serializer,bytes,DocumentSchema);
        ((Blur)one.Effect).Radius=99; c.Equal(7f,((Blur)two.Effect).Radius,"no shared mutable FX");
    });

    public sealed class Old : ITransferable, IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        public int Before=11, After=22;
        public void Transfer(ReadWriter rw)
        {
            if(rw.Version!=1) throw new IOException("Old reader received an unknown interpretation version.");
            while(rw.Next()) switch(rw.FieldID) { case 0: rw.Field(ref Before, "before"); break; case 1: break; case 2: rw.Field(ref After, "after"); break; default: rw.EndWrite(); break; }
        }
    }
    public sealed class New : ITransferable, IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        public int Before=11, After=22; public Document Extra=Sample();
        public void Transfer(ReadWriter rw)
        { while(rw.Next()) switch(rw.FieldID) { case 0: rw.Field(ref Before, "before"); break; case 1: rw.Field(ref Extra, "extra"); break; case 2: rw.Field(ref After, "after"); break; default: rw.EndWrite(); break; } }
    }
    static readonly RecordSchema<Old> OldSchema = StorageContractTestAccess.Schema<Old>("test.compatible",v=>new Old(),new[]{Layout(1,1,Key(0,"before"),Key(2,"after"))});
    static readonly RecordSchema<New> NewSchema = StorageContractTestAccess.Schema<New>("test.compatible",v=>new New(),new[]{Layout(2,1,Key(0,"before"),Key(1,"extra"),Key(2,"after"))});
    public static string RunCompatibility() => TestContext.Run("Forward compatibility, unknown fields and subtypes",c=>
    {
        var serializer = new StorageSerializer(Registry());
        foreach(bool binary in new[]{true,false})
        {
            var newer=new New();
            Old old=binary?Read(serializer,Binary(serializer,newer,NewSchema),OldSchema):ReadJson(serializer,Json(serializer,newer,NewSchema),OldSchema);
            c.Equal(22,old.After,"unknown field does not terminate reading"); c.Equal(1,old.Extensions.UnknownFieldCount,"retained unknown record");
            old.Before=57; old.After=91;
            New result=binary?Read(serializer,Binary(serializer,old,OldSchema),NewSchema):ReadJson(serializer,Json(serializer,old,OldSchema),NewSchema);
            c.Equal(57,result.Before,"edit preserved"); c.Equal(91,result.After,"later edit preserved"); Same(c,newer.Extra,result.Extra);
            if(binary) Fails(c,()=>Json(serializer,old,OldSchema),"unknown binary cannot silently convert");
            else Fails(c,()=>Binary(serializer,old,OldSchema),"unknown JSON cannot silently convert");
        }
        var oldSerializer=new StorageSerializer(Registry(false)); var doc=Sample(); doc.Effect=new FutureEffect();
        foreach(bool binary in new[]{true,false})
        {
            Document old=binary?Read(oldSerializer,Binary(serializer,doc,DocumentSchema),DocumentSchema):ReadJson(oldSerializer,Json(serializer,doc,DocumentSchema),DocumentSchema);
            c.True(old.Effect==null && old.Extensions.HasOpaqueTypes,"unknown subtype is opaque, not instantiated"); old.Title="edited";
            c.Equal(1,oldSerializer.LastReadReport.Value.OpaqueTypes,"global opaque type report");
            var recovered=binary?Read(serializer,Binary(oldSerializer,old,DocumentSchema),DocumentSchema):ReadJson(serializer,Json(oldSerializer,old,DocumentSchema),DocumentSchema);
            c.Equal("edited",recovered.Title,"known parent edit"); c.Equal(((FutureEffect)doc.Effect).Data,((FutureEffect)recovered.Effect).Data,"opaque subtype recovered");
            old.Effect=new Blur { Radius=4 };
            var replaced=binary?Read(serializer,Binary(oldSerializer,old,DocumentSchema),DocumentSchema):ReadJson(serializer,Json(oldSerializer,old,DocumentSchema),DocumentSchema);
            c.Equal(4f,((Blur)replaced.Effect).Radius,"explicit replacement supersedes opaque field");
            old.Effect=null; old.Extensions.DiscardField(2);
            var cleared=binary?Read(serializer,Binary(oldSerializer,old,DocumentSchema),DocumentSchema):ReadJson(serializer,Json(oldSerializer,old,DocumentSchema),DocumentSchema);
            c.True(cleared.Effect==null,"explicit deletion of opaque field");
        }
        string alias=Json(serializer,Sample(),DocumentSchema).Replace("test.blur","old.blur");
        c.Equal(7f,((Blur)ReadJson(serializer,alias,DocumentSchema).Effect).Radius,"type alias read");
        c.True(Json(serializer,ReadJson(serializer,alias,DocumentSchema),DocumentSchema).Contains("test.blur"),"write canonical type");
        string order="{\"$storage\":1,\"$root\":{\"$type\":\"test.compatible\",\"recordVersion\":1,\"$minimumReaderVersion\":1,\"$fields\":{\"after\":9,\"future\":[1,{\"anything\":true}],\"before\":8}}}";
        var shuffled=ReadJson(serializer,order,OldSchema); c.Equal(8,shuffled.Before,"field order independent"); c.Equal(9,shuffled.After,"field order reversed");
        c.True(Json(serializer,shuffled,OldSchema).Contains("anything"),"unknown JSON survives");
    });

    public sealed class Evolving : ITransferable, IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        public float X=3,Y=3;
        public void Transfer(ReadWriter rw)
        {
            float radius=X;
            while(rw.Next()) switch(rw.FieldID)
            {
                case 0: if(rw.Version==1) rw.Field(ref radius, "radius"); else rw.Field(ref X, "radiusX"); break;
                case 1: if(rw.Version>1) rw.Field(ref Y, "radiusY"); else rw.EndWrite(); break;
                default: rw.EndWrite(); break;
            }
            if(rw.IsReading && rw.Version==1) X=Y=radius;
        }
    }
    static readonly RecordSchema<Evolving> EvolvingSchema = StorageContractTestAccess.Schema<Evolving>("test.evolving",v=>new Evolving(),
        new[]{Layout(1,1,Key(0,"radius")),Layout(2,2,Key(0,"radiusX"),Key(1,"radiusY"))},
        (in Evolving value,int version)=>version==2||value.X==value.Y);
    public sealed class TreeNode : ITransferable, IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        public int Id; public TreeNode[] Children;
        static readonly TransferItem<TreeNode> Item=(ReadWriter rw,ref TreeNode node)=>rw.Item(ref node);
        public void Transfer(ReadWriter rw)
        { while(rw.Next()) switch(rw.FieldID) {case 0:rw.Field(ref Id, "id");break;case 1:rw.Items(ref Children,Item);break;default:rw.EndWrite();break;} }
    }
    static readonly RecordSchema<TreeNode> TreeSchema=StorageContractTestAccess.Schema<TreeNode>("test.tree-node",v=>new TreeNode(),new[]{Layout(1,1,Key(0,"id"),Key(1,"children"))});
    public sealed class Hierarchy : ITransferable, IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        public int[] Ids, Parents;
        static readonly TransferItem<TreeNode> TreeItem=(ReadWriter rw,ref TreeNode node)=>rw.Item(ref node);
        public void Transfer(ReadWriter rw)
        {
            TreeNode[] legacy=null;
            if(!rw.IsReading && rw.Version==1)
            {
                legacy=new TreeNode[Ids.Length];
                for(int i=0;i<Ids.Length;i++) legacy[i]=new TreeNode{Id=Ids[i]};
            }
            while(rw.Next()) switch(rw.FieldID)
            {
                case 0:if(rw.Version==1)rw.Items(ref legacy,TreeItem);else rw.Field(ref Ids, "ids");break;
                case 1:if(rw.Version==1)rw.EndWrite();else rw.Field(ref Parents, "parents");break;
                default:rw.EndWrite();break;
            }
            if(rw.IsReading && rw.Version==1)
            {
                var ids=new System.Collections.Generic.List<int>();var parents=new System.Collections.Generic.List<int>();
                if(legacy!=null) foreach(var node in legacy) Flatten(node,0,ids,parents);
                Ids=ids.ToArray();Parents=parents.ToArray();
            }
        }
        static void Flatten(TreeNode node,int parent,System.Collections.Generic.List<int> ids,System.Collections.Generic.List<int> parents)
        { ids.Add(node.Id);parents.Add(parent);if(node.Children!=null)foreach(var child in node.Children)Flatten(child,node.Id,ids,parents); }
    }
    static bool CanWriteHierarchy(in Hierarchy value,int version)
    { if(version==2)return true;foreach(int parent in value.Parents)if(parent!=0)return false;return true; }
    static readonly RecordSchema<Hierarchy> HierarchySchema=StorageContractTestAccess.Schema<Hierarchy>("test.hierarchy",v=>new Hierarchy(),
        new[]{Layout(1,1,Key(0,"roots")),Layout(2,2,Key(0,"ids"),Key(1,"parents"))},CanWriteHierarchy,versionKey:"documentVersion");
    public static string RunMigrations() => TestContext.Run("Versioned defaults, structural migration and lossless minimum",c=>
    {
        var serializer=new StorageSerializer(Registry());
        foreach(bool binary in new[]{true,false})
        {
            foreach(var item in new[]{new Evolving{X=7,Y=7},new Evolving{X=7,Y=9}})
            {
                var restored=binary?Read(serializer,Binary(serializer,item,EvolvingSchema),EvolvingSchema):ReadJson(serializer,Json(serializer,item,EvolvingSchema),EvolvingSchema);
                c.Equal(item.X,restored.X,"migrated X"); c.Equal(item.Y,restored.Y,"migrated Y");
                string json=Json(serializer,item,EvolvingSchema);
                c.True(json.Contains(item.X==item.Y?"\"recordVersion\":1":"\"recordVersion\":2"),"minimum lossless version");
            }
        }
        var oldOnly=StorageContractTestAccess.Schema<Evolving>("test.evolving",v=>new Evolving(),new[]{Layout(1,1,Key(0,"radius"))});
        Fails(c,()=>Read(serializer,Binary(serializer,new Evolving{X=1,Y=2},EvolvingSchema),oldOnly),"required v2 refuses old binary reader");
        Fails(c,()=>ReadJson(serializer,Json(serializer,new Evolving{X=1,Y=2},EvolvingSchema),oldOnly),"required v2 refuses old JSON reader");
        string defaults="{\"$storage\":1,\"$root\":{\"$type\":\"test.evolving\",\"recordVersion\":1,\"$minimumReaderVersion\":1,\"$fields\":{}}}";
        c.Equal(3f,ReadJson(serializer,defaults,EvolvingSchema).Y,"frozen v1 default feeds migration");
        Fails(c,()=>new StorageRegistry().Register(BlurSchema).Register(FutureSchema,"test.blur"),"duplicate alias");
        Fails(c,()=>Layout(1,1,Key(0,"a"),Key(0,"b")),"duplicate ID");
        Fails(c,()=>Layout(1,1,Key(0,"a"),Key(1,"a")),"duplicate JSON key");
        var treeSerializer=new StorageSerializer(new StorageRegistry().Register(TreeSchema));
        string tree="{\"$storage\":1,\"$root\":{\"$type\":\"test.hierarchy\",\"documentVersion\":1,\"$minimumReaderVersion\":1,\"$fields\":{\"roots\":{\"$count\":1,\"$items\":[{\"recordVersion\":1,\"$minimumReaderVersion\":1,\"$fields\":{\"id\":101,\"children\":{\"$count\":1,\"$items\":[{\"recordVersion\":1,\"$minimumReaderVersion\":1,\"$fields\":{\"id\":202,\"children\":null}}]}}}]}}}}";
        var hierarchy=ReadJson(treeSerializer,tree,HierarchySchema);
        c.Equal(101,hierarchy.Ids[0],"tree migration preserves root identity"); c.Equal(101,hierarchy.Parents[1],"tree migration restores parent link");
        var flat=Read(treeSerializer,Binary(treeSerializer,hierarchy,HierarchySchema),HierarchySchema);
        c.Equal(202,flat.Ids[1],"flat v2 binary roundtrip"); c.Equal(101,flat.Parents[1],"flat parent roundtrip");
        c.True(Json(treeSerializer,hierarchy,HierarchySchema).Contains("\"documentVersion\":2"),"structural write selects v2");
    });

    public static string RunMalformed() => TestContext.Run("Corruption, limits and recovery",c=>
    {
        var serializer=new StorageSerializer(Registry()); var bytes=Binary(serializer,Sample(),DocumentSchema);
        void SameFailure(Action action, Exception expected)
        {
            Exception actual=null;
            try { action(); } catch(Exception error) { actual=error; }
            c.True(actual!=null,"invalid operation still throws");
            c.Equal(expected.GetType(),actual.GetType(),"exception type preserved");
            string suffix=actual is StorageException && actual.Data["StoragePath"] is string location
                ? "\nStorage path: "+location : "";
            if(actual is StorageException && actual.Data["StoragePosition"] is string position)
                suffix="\nStorage position: "+position+suffix;
            c.Equal(expected.Message+suffix,actual.Message,"original exception message preserved with diagnostic suffix");
            if(expected is ArgumentException argument)
                c.Equal(argument.ParamName,((ArgumentException)actual).ParamName,"argument name preserved");
        }
        SameFailure(()=>new StorageSerializer(null),new ArgumentNullException("registry"));
        _ = new StorageSerializer(new StorageRegistry()); // Empty registries also close automatically.
        SameFailure(()=>Key(-1,"invalid"),new ArgumentOutOfRangeException("id"));
        SameFailure(()=>Key(0,"$reserved"),new ArgumentException("Invalid field key."));
        SameFailure(()=>serializer.ReadBinary(null,NumbersSchema),new ArgumentNullException("target"));
        SameFailure(()=>Read(serializer,Array.Empty<byte>(),NumbersSchema),new EndOfStreamException("Truncated storage stream."));
        SameFailure(()=>Read(serializer,new byte[]{0},NumbersSchema),new StorageException("Unknown storage encoding."));
        SameFailure(()=>ReadJson(serializer,"[]",DocumentSchema),new StorageException("Expected JSON StartObject, got StartArray"));
        SameFailure(()=>Registry().Get<ColorRecord>(),new StorageException("Unregistered type: "+typeof(ColorRecord)));
        for(int length=0;length<bytes.Length;length++)
        {
            var truncated=new byte[length]; Array.Copy(bytes,truncated,length);
            Fails(c,()=>Read(serializer,truncated,DocumentSchema),"reject truncation at "+length);
        }
        var trailing=new byte[bytes.Length+1]; Array.Copy(bytes,trailing,bytes.Length);
        Fails(c,()=>Read(serializer,trailing,DocumentSchema),"trailing bytes");
        var damaged=(byte[])bytes.Clone(); damaged[4]=3; Fails(c,()=>Read(serializer,damaged,DocumentSchema),"unknown encoding");
        string json=Json(serializer,Sample(),DocumentSchema);
        Fails(c,()=>ReadJson(serializer,json.Replace("\"title\":","\"title\":\"duplicate\",\"title\":"),DocumentSchema),"duplicate property");
        Fails(c,()=>ReadJson(serializer,json.Replace("\"signed\":-2147483648","\"signed\":1.25"),DocumentSchema),"no fractional integer coercion");
        Fails(c,()=>ReadJson(serializer,json.Replace("\"documentVersion\":1","\"documentVersion\":0"),DocumentSchema),"invalid version");
        Fails(c,()=>ReadJson(serializer,json+" {}",DocumentSchema),"trailing JSON");
        Fails(c,()=>ReadJson(serializer,json.Replace("\"$count\":6","\"$count\":-1"),DocumentSchema),"negative array count");
        Fails(c,()=>Read(new StorageSerializer(Registry(),new StorageLimits(maxItems:2)),bytes,DocumentSchema),"binary array limit");
        Fails(c,()=>ReadJson(new StorageSerializer(Registry(),new StorageLimits(maxItems:2)),json,DocumentSchema),"JSON array limit");
        Fails(c,()=>Read(new StorageSerializer(Registry(),new StorageLimits(maxDepth:1)),bytes,DocumentSchema),"nested depth limit");
        Fails(c,()=>Read(new StorageSerializer(Registry(),new StorageLimits(maxBytes:16)),bytes,DocumentSchema),"binary size limit");
        Fails(c,()=>ReadJson(new StorageSerializer(Registry(),new StorageLimits(maxBytes:16)),json,DocumentSchema),"JSON size limit");
        Same(c,Sample(),Read(serializer,bytes,DocumentSchema)); // failed operations leave the reusable session clean
    });

    public struct ColorRecord : ITransferable, IStorageExtensible
    {
        public ExtensionData Extensions{get;set;} public Color Value;
        public void Transfer(ReadWriter rw){while(rw.Next())switch(rw.FieldID){case 0:rw.Field(ref Value, "value");break;default:rw.EndWrite();break;}}
    }
    public struct VectorRecord : ITransferable, IStorageExtensible
    {
        public ExtensionData Extensions{get;set;} public System.Numerics.Vector4 Value;
        public void Transfer(ReadWriter rw){while(rw.Next())switch(rw.FieldID){case 0:rw.Field(ref Value, "value");break;default:rw.EndWrite();break;}}
    }
    public struct LayoutProbe : ITransferable, IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        public int Last, A, B, C, D, E;
        public void Transfer(ReadWriter rw)
        {
            while(rw.Next())
            {
                if(rw.FieldID > Last) { rw.EndWrite(); continue; }
                switch(rw.FieldID)
                {
                    case 0: rw.Field(ref A, "a"); break;
                    case 63: rw.Field(ref B, "b"); break;
                    case 64: rw.Field(ref C, "c"); break;
                    case 4095: rw.Field(ref D, "d"); break;
                    case 4096: rw.Field(ref E, "e"); break;
                }
            }
        }
    }
    public static string RunLayouts() => TestContext.Run("Canonical vector layouts and binary golden",c=>
    {
        var serializer=new StorageSerializer(Registry());
        var colorSchema=StorageContractTestAccess.Schema<ColorRecord>("test.four",v=>default,new[]{Layout(1,1,Key(0,"value"))});
        var vectorSchema=StorageContractTestAccess.Schema<VectorRecord>("test.four",v=>default,new[]{Layout(1,1,Key(0,"value"))});
        var source=new ColorRecord{Value=new Color(-1,2,3,0.25f)};
        foreach(bool binary in new[]{true,false})
        {
            var result=binary?Read(serializer,Binary(serializer,source,colorSchema),vectorSchema):ReadJson(serializer,Json(serializer,source,colorSchema),vectorSchema);
            c.Equal(-1f,result.Value.X,"Color to Vector4 X");c.Equal(2f,result.Value.Y,"Color to Vector4 Y");c.Equal(0.25f,result.Value.W,"alpha preserved");
        }
        // Independently specified wire bytes: WTRW2; UTF8 type; v1/min1; field0 Float4; XYZW LE; End.
        var expected=new byte[]{87,84,82,87,2,9,116,101,115,116,46,102,111,117,114,1,1,45,
            0,0,128,191,0,0,0,64,0,0,64,64,0,0,128,62,0};
        c.Equal(Convert.ToBase64String(expected),Convert.ToBase64String(Binary(serializer,source,colorSchema)),"frozen little-endian wire");
        var duplicate=new byte[expected.Length+17]; Array.Copy(expected,duplicate,expected.Length-1);
        Array.Copy(expected,17,duplicate,expected.Length-1,17); duplicate[duplicate.Length-1]=0;
        Fails(c,()=>Read(serializer,duplicate,colorSchema),"duplicate binary field");
        var badTag=(byte[])expected.Clone();badTag[17]=63;
        Fails(c,()=>Read(serializer,badTag,colorSchema),"unknown wire type rejected");
        var huge=(byte[])expected.Clone();huge[5]=255;huge[6]=255;huge[7]=255;huge[8]=255;huge[9]=127;
        Fails(c,()=>Read(serializer,huge,colorSchema),"overflowing varint rejected");
        byte[] original=Binary(serializer,SampleNumbers(),NumbersSchema);
        byte[] aliasName=Encoding.UTF8.GetBytes("old.numbers");
        using(var aliasStream=new MemoryStream())
        {
            aliasStream.Write(original,0,5);aliasStream.WriteByte((byte)aliasName.Length);aliasStream.Write(aliasName,0,aliasName.Length);
            int rest=6+original[5];aliasStream.Write(original,rest,original.Length-rest);
            var restored=Read(serializer,aliasStream.ToArray(),NumbersSchema);
            c.Equal(Convert.ToBase64String(original),Convert.ToBase64String(Binary(serializer,restored,NumbersSchema)),"binary root alias decodes and saves canonical ID");
            using var chunks=new ChunkStream(aliasStream.ToArray());
            c.Equal(SampleNumbers().Wide,serializer.ReadBinary(chunks,NumbersSchema).Wide,"fragmented alias header");
        }
        var wrongType=(byte[])original.Clone();wrongType[6]=(byte)'b';
        Fails(c,()=>Read(serializer,wrongType,NumbersSchema),"same-length wrong type cannot pass cached UTF8 comparison");
        var invalidUtf8=(byte[])original.Clone();invalidUtf8[6]=255;
        Fails(c,()=>Read(serializer,invalidUtf8,NumbersSchema),"contiguous header validates UTF8");
        using(var chunks=new ChunkStream(invalidUtf8))
            Fails(c,()=>serializer.ReadBinary(chunks,NumbersSchema),"fragmented header validates UTF8");
        foreach(int size in new[]{1023,1024,1025,16380,16385})
        {
            var longSchema=StorageContractTestAccess.Schema<ColorRecord>("type."+new string('x',size),v=>default,new[]{Layout(1,1,Key(0,"value"))});
            var data=Binary(serializer,source,longSchema);
            c.Equal(source.Value,Read(serializer,data,longSchema).Value,"long contiguous type ID "+size);
            using var chunks=new ChunkStream(data);
            c.Equal(source.Value,serializer.ReadBinary(chunks,longSchema).Value,"long fragmented type ID "+size);
        }
        var headerLimited=new StorageSerializer(Registry(),new StorageLimits(maxBytes:10));
        Fails(c,()=>Read(headerLimited,original,NumbersSchema),"direct header retains byte budget");
        using(var chunks=new ChunkStream(original))
            Fails(c,()=>headerLimited.ReadBinary(chunks,NumbersSchema),"fragmented header retains byte budget");
        foreach(int last in new[]{4095,4096})
        {
            // Out-of-order declarations, gaps, bitmap/hash-set boundary, dense/sparse lookup boundary.
            var keys=new List<object>{Key(64,"c"),Key(0,"a"),Key(4095,"d"),Key(63,"b")};
            if(last==4096)keys.Add(Key(4096,"e"));
            var fields=keys.ToArray();
            var layout=Layout(1,1,fields);
            fields[0]=Key(1,"changed"); // construction must own frozen mappings
            var schema=StorageContractTestAccess.Schema<LayoutProbe>("test.layout",v=>new LayoutProbe{Last=last},new[]{layout});
            var probe=new LayoutProbe{Last=last,A=11,B=22,C=33,D=44,E=last==4096?55:0};
            foreach(bool binary in new[]{true,false})
            {
                var restored=binary?Read(serializer,Binary(serializer,probe,schema),schema):ReadJson(serializer,Json(serializer,probe,schema),schema);
                c.Equal(probe.A,restored.A,"layout field0");c.Equal(probe.B,restored.B,"layout field63");
                c.Equal(probe.C,restored.C,"layout field64");c.Equal(probe.D,restored.D,"layout field4095");
                c.Equal(probe.E,restored.E,"layout field4096");c.True(restored.Extensions==null,"all fields understood");
            }
            Fails(c,()=>Layout(1,1,Key(last,"a"),Key(last,"b")),"duplicate dense/sparse ID");
            Fails(c,()=>Layout(1,1,Key(0,"a"),Key(last,"a")),"duplicate dense/sparse JSON name");
        }
        var versions=new[]{Layout(3,1,Key(0,"value")),Layout(1,1,Key(0,"value")),Layout(2,1,Key(0,"value"))};
        var latest=StorageContractTestAccess.Schema<ColorRecord>("test.version",v=>default,versions);
        versions[0]=Layout(99,99,Key(0,"changed"));
        c.Equal(3,latest.CurrentVersion,"schema owns sorted version array");
        c.True(Json(serializer,source,latest).Contains("\"recordVersion\":3"),"absent predicate chooses latest version");
        var minimum=StorageContractTestAccess.Schema<ColorRecord>("test.version",v=>default,
            new[]{Layout(3,1,Key(0,"value")),Layout(1,1,Key(0,"value")),Layout(2,1,Key(0,"value"))},
            (in ColorRecord value,int version)=>version>=2);
        c.True(Json(serializer,source,minimum).Contains("\"recordVersion\":2"),"predicate chooses minimum even if declared out of order");
        var rejecting=StorageContractTestAccess.Schema<ColorRecord>("test.version",v=>default,new[]{Layout(1,1,Key(0,"value"))},
            (in ColorRecord value,int version)=>false);
        Fails(c,()=>Binary(serializer,source,rejecting),"single-version predicate cannot be skipped");
        Fails(c,()=>StorageContractTestAccess.Schema<ColorRecord>("test.version",v=>default,new[]{Layout(1,1),Layout(1,1)}),"duplicate version validation");
        Fails(c,()=>Layout(1,1,Activator.CreateInstance(StorageContractTestAccess.ContractType("FieldKey"))),"default key is invalid");
        var registry=new StorageRegistry();
        Fails(c,()=>registry.Register(colorSchema,"old","old"),"duplicate aliases within registration");
        Fails(c,()=>registry.Register(colorSchema,colorSchema.TypeId),"alias cannot equal canonical ID");
        Fails(c,()=>registry.Register(colorSchema," "),"blank alias");
        registry.Register(colorSchema,"old");
        c.True(ReferenceEquals(colorSchema,registry.Get<ColorRecord>()),"failed alias registrations leave registry unchanged");
        _ = new StorageSerializer(registry);
        bool sealedRejected=false;
        try { registry.Register(NumbersSchema); }
        catch(InvalidOperationException error) { sealedRejected=error.Message=="Registry is sealed."; }
        c.True(sealedRejected,"sealed registry still rejects registrations");
    });

    public struct PackedSamples : ITransferable, IStorageExtensible
    {
        public ExtensionData Extensions{get;set;} public float[] Values;
        public void Transfer(ReadWriter rw){while(rw.Next())switch(rw.FieldID){case 0:rw.Field(ref Values, "values");break;default:rw.EndWrite();break;}}
    }
    public struct GenericSamples : ITransferable, IStorageExtensible
    {
        public ExtensionData Extensions{get;set;} public float[] Values;
        static readonly TransferItem<float> Item=(ReadWriter rw,ref float value)=>rw.Item(ref value);
        public void Transfer(ReadWriter rw){while(rw.Next())switch(rw.FieldID){case 0:rw.Items(ref Values,Item);break;default:rw.EndWrite();break;}}
    }

    public struct IntSamples : ITransferable, IStorageExtensible
    {
        public ExtensionData Extensions{get;set;} public int[] Values;
        public void Transfer(ReadWriter rw){while(rw.Next())switch(rw.FieldID){case 0:rw.Field(ref Values, "values");break;default:rw.EndWrite();break;}}
    }
    public struct TextSample : ITransferable, IStorageExtensible
    {
        public ExtensionData Extensions{get;set;} public string Value;
        public void Transfer(ReadWriter rw){while(rw.Next())switch(rw.FieldID){case 0:rw.Field(ref Value, "value");break;default:rw.EndWrite();break;}}
    }

    public struct UnknownSample : ITransferable, IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        public void Transfer(ReadWriter rw) { while (rw.Next()) rw.EndWrite(); }
    }

    // Read one to three bytes at a time; no Length, Position or Seek is available.
    sealed class ChunkStream : Stream
    {
        readonly byte[] bytes; int position;
        internal ChunkStream(byte[] bytes) { this.bytes=bytes; }
        public override bool CanRead=>true; public override bool CanSeek=>false; public override bool CanWrite=>false;
        public override long Length=>throw new NotSupportedException();
        public override long Position { get=>throw new NotSupportedException(); set=>throw new NotSupportedException(); }
        public override int Read(byte[] buffer,int offset,int count)
        { int n=Math.Min(Math.Min(count,3),bytes.Length-position); Array.Copy(bytes,position,buffer,offset,n);position+=n;return n; }
        public override int ReadByte()=>position<bytes.Length?bytes[position++]:-1;
        public override void Flush() { }
        public override long Seek(long offset,SeekOrigin origin)=>throw new NotSupportedException();
        public override void SetLength(long value)=>throw new NotSupportedException();
        public override void Write(byte[] buffer,int offset,int count)=>throw new NotSupportedException();
    }

    public static string RunBenchmark() => TestContext.Run("Binary hot path allocations and timings",c=>
    {
        var value=SampleNumbers(); var registry=Registry();
        var stopwatch=new Stopwatch(); var output=new MemoryStream(32768);
        using var allocations=new AllocationMeter();
        allocations.Start();
        var calibrationA=new byte[4096]; var calibrationB=new byte[8192];
        GC.KeepAlive(calibrationA);GC.KeepAlive(calibrationB);
        var calibration=allocations.Stop();
        c.Equal(2,calibration.Events,"allocation event counter calibration");
        c.True(calibration.Bytes>=12352,"allocation byte counter calibration");
        allocations.Start(); stopwatch.Start();
        var serializer=new StorageSerializer(registry); serializer.WriteBinary(output,ref value,NumbersSchema);
        stopwatch.Stop(); double coldMs=stopwatch.Elapsed.TotalMilliseconds; var coldAllocation=allocations.Stop();
        byte[] bytes=output.ToArray(); var input=new MemoryStream(bytes,false);
        allocations.Start(); stopwatch.Restart();
        var firstReadSession=new StorageSerializer(registry); var firstRead=firstReadSession.ReadBinary(input,NumbersSchema);
        stopwatch.Stop(); double coldReadMs=stopwatch.Elapsed.TotalMilliseconds; var coldReadAllocation=allocations.Stop();
        c.Equal(value.Number,firstRead.Number,"first read matches"); input.Position=0;
        Directory.CreateDirectory("Temp/WhimTex/StreamingStorage");
        // Retain the first-use measurements even if an allocation assertion fails later.
        string coldReport="coldWriteMs="+coldMs+" coldWriteAllocatedBytes="+coldAllocation.Bytes+" coldWriteAllocationEvents="+coldAllocation.Events+
            "\ncoldReadMs="+coldReadMs+" coldReadAllocatedBytes="+coldReadAllocation.Bytes+" coldReadAllocationEvents="+coldReadAllocation.Events+" payloadBytes="+bytes.Length+
            "\ncalibrationBytes="+calibration.Bytes+" calibrationEvents="+calibration.Events;
        File.WriteAllText("Temp/WhimTex/StreamingStorage/first-call.txt",coldReport);
        for(int i=0;i<20;i++) { output.Position=0; serializer.WriteBinary(output,ref value,NumbersSchema); input.Position=0; serializer.ReadBinary(input,NumbersSchema); }
        const int count=20000;
        allocations.Start(); stopwatch.Restart();
        for(int i=0;i<count;i++) { output.Position=0; serializer.WriteBinary(output,ref value,NumbersSchema); }
        stopwatch.Stop(); double writeMs=stopwatch.Elapsed.TotalMilliseconds; var writeAllocation=allocations.Stop();
        allocations.Start(); stopwatch.Restart(); float checksum=0;
        for(int i=0;i<count;i++) { input.Position=0; checksum+=serializer.ReadBinary(input,NumbersSchema).Number; }
        stopwatch.Stop(); double readMs=stopwatch.Elapsed.TotalMilliseconds; var readAllocation=allocations.Stop();
        c.Equal(0,writeAllocation.Events,"known binary struct writes allocate zero after setup");
        c.Equal(0,readAllocation.Events,"known binary struct reads allocate zero after setup"); c.True(checksum<0,"reads evaluated");
        var packedSchema=StorageContractTestAccess.Schema<PackedSamples>("test.samples",v=>default,new[]{Layout(1,1,Key(0,"values"))});
        var genericSchema=StorageContractTestAccess.Schema<GenericSamples>("test.samples",v=>default,new[]{Layout(1,1,Key(0,"values"))});
        var data=new float[32768];for(int i=0;i<data.Length;i++)data[i]=(float)Math.Sin(i*0.013);
        var packed=new PackedSamples{Values=data};var generic=new GenericSamples{Values=data};
        byte[] packedBytes=Binary(serializer,packed,packedSchema),genericBytes=Binary(serializer,generic,genericSchema);
        c.Equal(data.Length,genericBytes.Length-packedBytes.Length,"packed arrays remove one tag per element");
        var packedResult=Read(serializer,packedBytes,packedSchema);
        var genericResult=Read(serializer,genericBytes,genericSchema);
        for(int i=0;i<data.Length;i++)
        { c.Equal(data[i],packedResult.Values[i],"packed sample unchanged");c.Equal(packedResult.Values[i],genericResult.Values[i],"packed and generic samples match"); }
        double[] packedTimes=new double[5],genericTimes=new double[5],packedReadTimes=new double[5],genericReadTimes=new double[5];
        using(var bulk=new MemoryStream(genericBytes.Length+64))
        {
            for(int round=0;round<5;round++)
            {
                // Alternate order to reduce one-sided JIT/thermal bias.
                for(int phase=0;phase<2;phase++)
                {
                    bool usePacked=(round+phase)%2==0;stopwatch.Restart();
                    for(int i=0;i<100;i++)
                    {bulk.Position=0;if(usePacked)serializer.WriteBinary(bulk,ref packed,packedSchema);else serializer.WriteBinary(bulk,ref generic,genericSchema);}
                    stopwatch.Stop();if(usePacked)packedTimes[round]=stopwatch.Elapsed.TotalMilliseconds;else genericTimes[round]=stopwatch.Elapsed.TotalMilliseconds;
                }
            }
        }
        using(var packedInput=new MemoryStream(packedBytes,false))
        using(var genericInput=new MemoryStream(genericBytes,false))
        {
            for(int round=0;round<5;round++)for(int phase=0;phase<2;phase++)
            {
                bool usePacked=(round+phase)%2==0;stopwatch.Restart();
                for(int i=0;i<100;i++)
                {
                    if(usePacked){packedInput.Position=0;checksum+=serializer.ReadBinary(packedInput,packedSchema).Values[11];}
                    else{genericInput.Position=0;checksum+=serializer.ReadBinary(genericInput,genericSchema).Values[11];}
                }
                stopwatch.Stop();if(usePacked)packedReadTimes[round]=stopwatch.Elapsed.TotalMilliseconds;else genericReadTimes[round]=stopwatch.Elapsed.TotalMilliseconds;
            }
        }
        Array.Sort(packedTimes);Array.Sort(genericTimes);
        Array.Sort(packedReadTimes);Array.Sort(genericReadTimes);
        Allocation packedWriteAllocation,packedReadAllocation;
        using(var packedOutput=new MemoryStream(packedBytes.Length+32))
        using(var packedInput=new MemoryStream(packedBytes,false))
        {
            allocations.Start();
            for(int i=0;i<100;i++){packedOutput.Position=0;serializer.WriteBinary(packedOutput,ref packed,packedSchema);}
            packedWriteAllocation=allocations.Stop();
            allocations.Start();
            for(int i=0;i<100;i++){packedInput.Position=0;checksum+=serializer.ReadBinary(packedInput,packedSchema).Values[11];}
            packedReadAllocation=allocations.Stop();
        }
        c.Equal(0,packedWriteAllocation.Events,"packed array writes allocate zero with caller capacity");
        c.Equal(100,packedReadAllocation.Events,"packed array reads allocate only the destination array");
        var json=Json(serializer,value,NumbersSchema); stopwatch.Restart();
        for(int i=0;i<1000;i++) ReadJson(serializer,json,NumbersSchema);
        stopwatch.Stop(); double jsonReadMs=stopwatch.Elapsed.TotalMilliseconds;
        string report=coldReport+
            "\nwriteCount="+count+" writeMs="+writeMs+" writeAllocated="+writeAllocation.Bytes+" writeAllocationEvents="+writeAllocation.Events+
            "\nreadCount="+count+" readMs="+readMs+" readAllocated="+readAllocation.Bytes+" readAllocationEvents="+readAllocation.Events+"\njsonRead1000Ms="+jsonReadMs+
            "\npacked32768x100MedianMs="+packedTimes[2]+" generic32768x100MedianMs="+genericTimes[2]+
            " packedPayloadBytes="+packedBytes.Length+" genericPayloadBytes="+genericBytes.Length+
            "\npackedRead32768x100MedianMs="+packedReadTimes[2]+" genericRead32768x100MedianMs="+genericReadTimes[2]+
            "\npackedWriteAllocated="+packedWriteAllocation.Bytes+" packedWriteAllocationEvents="+packedWriteAllocation.Events+
            " packedReadAllocated="+packedReadAllocation.Bytes+" packedReadAllocationEvents="+packedReadAllocation.Events+
            "\nunityVersion="+Application.unityVersion+" processor="+SystemInfo.processorType+
            "\nAllocation bytes are editor-wide deltas; event counts are main-thread only. Timings exclude CLI, compilation, disk IO and prebuilt schema construction.";
        var intSchema=StorageContractTestAccess.Schema<IntSamples>("test.ints",v=>default,new[]{Layout(1,1,Key(0,"values"))});
        var ints=new IntSamples{Values=new int[32768]};for(int i=0;i<ints.Values.Length;i++)ints.Values[i]=unchecked(i*1234567);
        report+=MeasurePayload("intArray",ref ints,intSchema,registry,100,c);
        var textSchema=StorageContractTestAccess.Schema<TextSample>("test.text",v=>default,new[]{Layout(1,1,Key(0,"value"))});
        var shortText=new TextSample{Value=new string('a',128)};
        var longText=new TextSample{Value=string.Concat(System.Linq.Enumerable.Repeat("текст🌊",512))};
        report+=MeasurePayload("text128",ref shortText,textSchema,registry,2000,c);
        report+=MeasurePayload("text7168",ref longText,textSchema,registry,1000,c);
        var tinyAscii=new TextSample{Value="a short title"};
        var tinyUnicode=new TextSample{Value="текст 🌊 例"};
        report+=MeasurePayload("shortAscii",ref tinyAscii,textSchema,registry,20000,c);
        report+=MeasurePayload("shortUnicode",ref tinyUnicode,textSchema,registry,20000,c);
        report+=MeasureUnknown("unknown32",UnknownBytes(32,8),1000,c);
        report+=MeasureUnknown("unknown128KiB",UnknownBytes(1,131072),100,c);
        Directory.CreateDirectory("Temp/WhimTex/StreamingStorage"); File.WriteAllText("Temp/WhimTex/StreamingStorage/benchmark.txt",report);
        output.Dispose(); input.Dispose();
    });

    static string MeasurePayload<T>(string name,ref T source,RecordSchema<T> schema,StorageRegistry registry,int count,TestContext c)
    {
        using var output=new MemoryStream(262144);
        using var meter=new AllocationMeter();var watch=new Stopwatch();
        meter.Start();watch.Start();var session=new StorageSerializer(registry);session.WriteBinary(output,ref source,schema);
        watch.Stop();double firstWrite=watch.Elapsed.TotalMilliseconds;var firstWriteAlloc=meter.Stop();
        byte[] encoded=output.ToArray();using var input=new MemoryStream(encoded,false);
        meter.Start();watch.Restart();var readSession=new StorageSerializer(registry);T result=readSession.ReadBinary(input,schema);
        watch.Stop();double firstRead=watch.Elapsed.TotalMilliseconds;var firstReadAlloc=meter.Stop();
        c.Equal(Convert.ToBase64String(encoded),Convert.ToBase64String(Binary(session,result,schema)),name+" exact roundtrip");
        for(int i=0;i<20;i++){output.Position=0;session.WriteBinary(output,ref source,schema);input.Position=0;result=readSession.ReadBinary(input,schema);}
        var writes=new double[5];var reads=new double[5];
        for(int round=0;round<5;round++)
        {
            watch.Restart();for(int i=0;i<count;i++){output.Position=0;session.WriteBinary(output,ref source,schema);}watch.Stop();writes[round]=watch.Elapsed.TotalMilliseconds;
            watch.Restart();for(int i=0;i<count;i++){input.Position=0;result=readSession.ReadBinary(input,schema);}watch.Stop();reads[round]=watch.Elapsed.TotalMilliseconds;
        }
        meter.Start();for(int i=0;i<count;i++){output.Position=0;session.WriteBinary(output,ref source,schema);}var wa=meter.Stop();
        meter.Start();for(int i=0;i<count;i++){input.Position=0;result=readSession.ReadBinary(input,schema);}var ra=meter.Stop();
        GC.KeepAlive(result);Array.Sort(writes);Array.Sort(reads);
        return "\n"+name+" count="+count+" bytes="+encoded.Length+" firstWriteMs="+firstWrite+" firstWriteAlloc="+firstWriteAlloc.Bytes+
            " firstReadMs="+firstRead+" firstReadAlloc="+firstReadAlloc.Bytes+" writeMedianMs="+writes[2]+" readMedianMs="+reads[2]+
            " writeAlloc="+wa.Bytes+" writeEvents="+wa.Events+" readAlloc="+ra.Bytes+" readEvents="+ra.Events;
    }

    // Independent canonical WTRW2 input: every field is an unknown byte blob.
    static byte[] UnknownBytes(int fields,int size)
    {
        using var stream=new MemoryStream();
        void Var(uint n){while(n>=128){stream.WriteByte((byte)(n|128));n>>=7;}stream.WriteByte((byte)n);}
        stream.Write(new byte[]{87,84,82,87,2},0,5);
        byte[] type=Encoding.UTF8.GetBytes("test.unknown.bench");Var((uint)type.Length);stream.Write(type,0,type.Length);Var(1);Var(1);
        byte[] blob=new byte[size];for(int i=0;i<size;i++)blob[i]=(byte)i;
        for(int i=0;i<fields;i++){Var(((uint)i+1)<<5|10);Var((uint)size);stream.Write(blob,0,blob.Length);}
        Var(0);return stream.ToArray();
    }
    static string MeasureUnknown(string name,byte[] encoded,int count,TestContext c)
    {
        var schema=StorageContractTestAccess.Schema<UnknownSample>("test.unknown.bench",v=>default,new[]{Layout(1,1)});
        var registry=new StorageRegistry();using var input=new MemoryStream(encoded,false);
        using var output=new MemoryStream(encoded.Length+16);using var meter=new AllocationMeter();var watch=new Stopwatch();
        meter.Start();watch.Start();var session=new StorageSerializer(registry);var value=session.ReadBinary(input,schema);
        watch.Stop();var first=meter.Stop();double firstMs=watch.Elapsed.TotalMilliseconds;
        session.WriteBinary(output,ref value,schema);c.Equal(Convert.ToBase64String(encoded),Convert.ToBase64String(output.ToArray()),name+" unknown bytes preserved");
        for(int i=0;i<10;i++){input.Position=0;value=session.ReadBinary(input,schema);}
        var times=new double[5];for(int round=0;round<5;round++)
        {watch.Restart();for(int i=0;i<count;i++){input.Position=0;value=session.ReadBinary(input,schema);}watch.Stop();times[round]=watch.Elapsed.TotalMilliseconds;}
        // Bound event batches: unknown-field capture deliberately creates several objects per field.
        int allocationCount=Math.Min(count,100);meter.Start();
        for(int i=0;i<allocationCount;i++){input.Position=0;value=session.ReadBinary(input,schema);}var allocation=meter.Stop();
        GC.KeepAlive(value);Array.Sort(times);
        return "\n"+name+" count="+count+" bytes="+encoded.Length+" firstReadMs="+firstMs+" firstReadAlloc="+first.Bytes+
            " readMedianMs="+times[2]+" allocationCount="+allocationCount+" readAlloc="+allocation.Bytes+" readEvents="+allocation.Events;
    }

    // Unity's Mono runtime may return a constant zero from GC.GetAllocatedBytesForCurrentThread.
    // GC.Alloc samples count events; their Value is a timing, never an allocation size.
    // Byte deltas use the live editor-wide counter inside a synchronous main-thread interval.
    sealed class AllocationMeter : IDisposable
    {
        ProfilerRecorder events,bytes;
        long initial;
        public AllocationMeter()
        {
            events=new ProfilerRecorder(ProfilerCategory.Internal,"GC.Alloc",65536,ProfilerRecorderOptions.CollectOnlyOnCurrentThread);
            bytes=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC Allocated In Frame",1);
            if(!events.Valid||!bytes.Valid)throw new IOException("Allocation recorders unavailable.");
        }
        public void Start(){events.Reset();events.Start();initial=bytes.CurrentValue;}
        public Allocation Stop()
        {
            long delta=bytes.CurrentValue-initial;events.Stop();
            if(events.Count>=events.Capacity||delta<0)throw new IOException("Allocation samples overflowed or crossed a frame boundary.");
            return new Allocation{Bytes=delta,Events=events.Count};
        }
        public void Dispose(){events.Dispose();bytes.Dispose();}
    }
    struct Allocation { public long Bytes;public int Events; }
}
