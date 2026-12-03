using System;
using System.IO;
using DCFApixels.WhimTex.Storage;
using Registration = DCFApixels.WhimTex.Storage.Storage;
using Unity.Mathematics;
using UnityEngine;
using WhimTex.Tests;
using static WhimTex.Tests.StorageContractTestAccess;

// Optional integration exercised by the host project. No Mathematics reference in the storage module.
public static class StorageMathematicsLayoutTests
{
    public struct Value<T>:ITransferable, IStorageExtensible
    {
        public T Data;
        public ExtensionData Storage{get;set;}
        public void Transfer(ReadWriter rw){while(rw.Next())switch(rw.FieldID){case 0:rw.Field(ref Data, "value");break;default:rw.EndWrite();break;}}
    }
    static RecordSchema<Value<T>> Schema<T>()=>StorageContractTestAccess.Schema<Value<T>>("test.float4-interchange",v=>default,new[]{Layout(1,1,Key(0,"value"))});
    static byte[] Write<T>(StorageSerializer s,T value)
    {using var stream=new MemoryStream();var wrapper=new Value<T>{Data=value};s.WriteBinary(stream,ref wrapper,Schema<T>());return stream.ToArray();}
    static T Read<T>(StorageSerializer s,byte[] bytes)
    {using var stream=new MemoryStream(bytes,false);return s.ReadBinary(stream,Schema<T>()).Data;}
    static void Transfer(ReadWriter rw,ref float4 v)=>rw.Components(ref v.x,ref v.y,ref v.z,ref v.w);
    public static string Run()=>TestContext.Run("Optional Mathematics adapter shares one Float4 representation",t=>
    {
        Registration.RegisterValueAdapter<float4>(StorageLayouts.Float4,Transfer);
        try
        {
            var s=new StorageSerializer(new StorageRegistry().Seal());
            var value=new float4(-1,.125f,BitConverter.Int32BitsToSingle(0x7fc01234),BitConverter.Int32BitsToSingle(unchecked((int)0x80000000)));
            byte[] bytes=Write(s,value);
            Color color=Read<Color>(s,bytes);Vector4 unity=Read<Vector4>(s,bytes);System.Numerics.Vector4 numeric=Read<System.Numerics.Vector4>(s,bytes);
            t.Equal(Convert.ToBase64String(bytes),Convert.ToBase64String(Write(s,color)),"Color identical bytes");
            t.Equal(Convert.ToBase64String(bytes),Convert.ToBase64String(Write(s,unity)),"Unity Vector4 identical bytes");
            t.Equal(Convert.ToBase64String(bytes),Convert.ToBase64String(Write(s,numeric)),"Numerics Vector4 identical bytes");
            using var text=new StringWriter();var wrapper=new Value<float4>{Data=value};s.WriteJson(text,ref wrapper,Schema<float4>());
            using var input=new StringReader(text.ToString());var restored=s.ReadJson(input,Schema<float4>()).Data;
            t.Equal(Convert.ToBase64String(bytes),Convert.ToBase64String(Write(s,restored)),"JSON preserves all four components");
            Registration.UnregisterValueAdapter<float4>();
            color=Read<Color>(s,bytes);t.Equal(Convert.ToBase64String(bytes),Convert.ToBase64String(Write(s,color)),"reader does not require original adapter");
        }
        finally{Registration.UnregisterValueAdapter<float4>();}
    });
}
