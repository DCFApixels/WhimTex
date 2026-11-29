using System;
using System.IO;
using System.Text;
using System.Security.Cryptography;
using System.Collections.Generic;
using System.Reflection;
using DCFApixels.WhimTex;
using UnityEditor;
using UnityEngine;
using WhimTex.Tests;

public static partial class DocumentVersioningTests
{
    public static string RunTypedShaders() => TestContext.Run("Typed shader storage: frozen migration, private ownership, parameters and malformed data", t =>
    {
        using var owned=new Owned();
        using var container=new WhimTexDocumentContainer();
        const string folder="Packages/com.dcfapixels.whimtex/Tests~/Fixtures/StorageShadersV3/";
        var manifest=Json.Parse(File.ReadAllText(folder+"manifest.json"));
        using(var sha=SHA256.Create()) for(int i=0;i<manifest["files"].Count;i++)
        {
            var file=manifest["files"][i];
            var bytes=File.ReadAllBytes(folder+(string)file["file"]);
            t.Equal((string)file["sha256"],BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant(),"Authenticate pre-change input "+(string)file["file"]);
        }
        var names=File.ReadAllLines(folder+"before-fx-blocks.txt");
        for(int i=0;i<names.Length;i++) container.Set(names[i],File.ReadAllBytes(folder+"before-fx-block-"+i+".bin"));
        var codec=typeof(WhimTexDocument).Assembly.GetType("DCFApixels.WhimTex.WhimTexDocumentSerializer",true);
        byte[] Write(WhimTexDocument doc) => (byte[])Invoke(codec.GetMethod("Serialize",BindingFlags.Static|BindingFlags.Public),null,doc,container);
        WhimTexDocument Read(byte[] data)
        {
            var result=Invoke(codec.GetMethod("Deserialize",BindingFlags.Static|BindingFlags.Public),null,data,container,typeof(WhimTexDocument),null,false);
            return owned.Track((WhimTexDocument)result.GetType().GetProperty("Model",Instance).GetValue(result));
        }
        var document=Read(File.ReadAllBytes(folder+"before-fx.bin"));
        var expected=Json.Parse(File.ReadAllText(folder+"before-fx-model.json"));
        AddFrozenTextureArrayDefaults(expected);
        SameJson(t,expected,Full(document),"Frozen layer v3 restores all Shader/FX fields");
        var bytes4=Write(document);
        var loaded=Read(bytes4);
        SameJson(t,expected,Full(loaded),"Layer v3 -> typed v4 -> reopen preserves both Code/Graph branches");
        SameJson(t,expected,Full(document),"Capture does not mutate source");
        var record=Storage("ReadRecords",bytes4);
        string diagnostic=(string)Storage("EncodeRecordsJson",record);
        var wire=Json.Parse(diagnostic);
        var first=wire["$root"]["$fields"]["layers"]["$items"][0];
        t.Equal(4,(int)first["layerVersion"],"Nonempty FX requires layer v4");
        t.Equal(4,(int)first["$minimumReaderVersion"],"Earlier layer readers must reject typed FX");
        t.True(first["$fields"]["effectsV1"]==null,"Retired FX JSON slot is absent");
        var fxRecord=first["$fields"]["effects"]["$items"][0];
        t.True(fxRecord["fxVersion"]==null,"No independent fxVersion");
        t.Equal(4,(int)fxRecord["layerVersion"],"FX record follows layer contract");
        t.Equal(2,container.Names.Count,"Identical shader text is shared in the source archive");
        t.True(!ReferenceEquals(document.layers[0].fx[0],loaded.layers[0].fx[0]),"FX instance is independently restored");
        var program=(ShaderProgram)typeof(ShaderFX).GetProperty("Program",Instance).GetValue(loaded.layers[0].fx[0]);
        var other=(ShaderProgram)typeof(ShaderFX).GetProperty("Program",Instance).GetValue(loaded.layers[2].fx[0]);
        t.True(!ReferenceEquals(program,other),"Equal shader sources do not share mutable programs");
        t.True(!ReferenceEquals(program.draftCodeParameters[0],other.draftCodeParameters[0]),"Parameter instances are independent");

        var parameter=program.draftCodeParameters[0];
        parameter.valueType="uint4"; parameter.type=ShaderParameterType.Vector;
        parameter.integerValues=new long[] { 0, 4294967295L, 17, 2147483648L };
        parameter.transformValue=new ShaderTransform { position=new Double2(.123456789012345, -.75), size=new Double2(3.125, .25), rotation=12.1234567890123,
            storage=TransformStorage.Projective, matrix=new ProjectiveMatrix { m00=1.25, m11=.75, m22=1, m02=.5, m20=.001 } };
        parameter.curveValue=new AnimationCurve(new Keyframe(0,0,float.PositiveInfinity,.25f,.25f,.5f) { weightedMode=WeightedMode.Both },new Keyframe(1,1))
            { preWrapMode=WrapMode.Loop, postWrapMode=WrapMode.PingPong };
        parameter.gradientValue=new WhimTexGradient();
        program.draftCode="float4 ApplyFX(float4 c) { BROKEN DRAFT";
        program.workingGraph=program.draftGraph; // Stored values survive; no shared runtime state is required.
        program.presetId="11111111111111111111111111111111"; program.presetVersion=7;
        Call(loaded.layers[0].fx[0],"RestoreFormerIds",(object)new string[] { "former-effect" });
        var authored=Full(loaded);
        var reopened=Read(Write(loaded));
        SameJson(t,authored,Full(reopened),"Integer extremes, private aliases, weighted curves, HDR and broken draft retained");
        var restored=(ShaderProgram)typeof(ShaderFX).GetProperty("Program",Instance).GetValue(reopened.layers[0].fx[0]);
        t.Equal(program.draftCode,restored.draftCode,"Invalid draft is editable");
        t.Equal(program.workingCode,restored.workingCode,"Last working source retained");
        t.Equal(4294967295L,restored.draftCodeParameters[0].integerValues[1],"Unsigned integer bits retained");
        t.Equal(BitConverter.DoubleToInt64Bits(parameter.transformValue.position.x),BitConverter.DoubleToInt64Bits(restored.draftCodeParameters[0].transformValue.position.x),"Exact double transform");
        // Native inline serialization materializes null managed values. Establish its
        // normal form before the Undo baseline; the file checks above retain exact nulls.
        var undoFx=owned.Track(reopened.layers[0].fx[0]);
        EditorJsonUtility.FromJsonOverwrite(EditorJsonUtility.ToJson(undoFx),undoFx);
        restored=(ShaderProgram)typeof(ShaderFX).GetProperty("Program",Instance).GetValue(undoFx);
        t.Equal(4294967295L,restored.draftCodeParameters[0].integerValues[1],"Native baseline retains integer value");
        var nativeBefore=Full(reopened);
        Undo.IncrementCurrentGroup(); Undo.RegisterCompleteObjectUndo(undoFx,"Owned typed FX");
        restored.draftCodeParameters[0].integerValues[1]=27;
        Undo.FlushUndoRecordObjects(); Undo.PerformUndo();
        SameJson(t,nativeBefore,Full(reopened),"FX native Undo restores private program and all values");
        Undo.PerformRedo();
        SameJson(t,Full(reopened),Full(Read(Write(reopened))),"FX native Redo -> save -> reopen");

        var textureParameter=program.draftCodeParameters[1];
        textureParameter.type=ShaderParameterType.Texture2D;
        const string missing="{\"$asset\":{\"guid\":\"22222222222222222222222222222222\",\"path\":\"Assets/MissingTypedShaderTexture.png\",\"localId\":\"2800000\",\"type\":\"UnityEngine.Texture2D\"}}";
        var missingField=typeof(ShaderParameter).GetField("missingTextureAsset",Instance);
        missingField.SetValue(textureParameter,missing);
        var missingExpected=Full(loaded);
        SameJson(t,missingExpected,Full(Read(Write(loaded))),"Missing asset descriptor survives typed parameter restore");
        var texture=owned.Track(new Texture2D(2,2,TextureFormat.RGBA32,false,true));
        texture.hideFlags=HideFlags.HideAndDontSave;
        var pixels=new[] { new Color32(1,2,3,4),new Color32(25,50,75,100),new Color32(255,128,0,64),new Color32(42,43,44,45) };
        texture.SetPixels32(pixels);texture.Apply();
        textureParameter.textureValue=texture;missingField.SetValue(textureParameter,null);
        program.workingCodeParameters[1].type=ShaderParameterType.Texture2D;
        program.workingCodeParameters[1].textureValue=texture;
        var textured=Read(Write(loaded));
        var textureProgram=(ShaderProgram)typeof(ShaderFX).GetProperty("Program",Instance).GetValue(textured.layers[0].fx[0]);
        var restoredTexture=textureProgram.draftCodeParameters[1].textureValue;
        t.True(restoredTexture!=null,"Embedded texture restored");
        var actualPixels=restoredTexture.GetPixels32();
        for(int i=0;i<pixels.Length;i++)t.Equal(pixels[i],actualPixels[i],"Embedded RGBA bytes "+i);
        t.True(ReferenceEquals(restoredTexture,textureProgram.workingCodeParameters[1].textureValue),"Resource sharing survives independent parameter records");
        textureParameter.textureValue=null; program.workingCodeParameters[1].textureValue=null;
        textureParameter.textureSource=ShaderTextureSource.Layer;
        textureParameter.textureLayerId="missing-layer";
        Throws<WhimTexDocumentException>(t,()=>Write(loaded),"Invalid texture layer address still rejected");
        textureParameter.textureSource=ShaderTextureSource.None;textureParameter.textureLayerId=null;
        var shader=(ShaderLayerBehaviour)loaded.layers[1].Behaviour;
        shader.program.draftCodeParameters[0].type=ShaderParameterType.Texture2D;
        shader.program.draftCodeParameters[0].textureSource=ShaderTextureSource.Self;
        Throws<WhimTexDocumentException>(t,()=>Write(loaded),"Shader layer Self remains forbidden in inactive Code");

        // The diagnostic representation uses the same Transfer and keeps source references.
        var diagnosticModel=new Json(Storage("DecodeJson",diagnostic));
        t.Equal(4,(int)diagnosticModel["layers"][0]["layerVersion"],"Same Transfer JSON decodes typed owner");
        var broken=wire.DeepClone(); broken["$root"]["$fields"]["layers"]["$items"][0]["$minimumReaderVersion"]=5;
        Throws<Exception>(t,()=>Storage("DecodeJson",broken.ToString()),"Unsupported minimum rejected");
        broken=wire.DeepClone(); broken["$root"]["$fields"]["layers"]["$items"][0]["$fields"]["effects"]["$items"][0]["$fields"]["program"]["$fields"]["mode"]=17;
        Throws<Exception>(t,()=>Storage("DecodeJson",broken.ToString()),"Unknown program mode rejected");
        broken=wire.DeepClone(); broken["$root"]["$fields"]["layers"]["$items"][0]["$fields"]["effects"]["$items"][0]["$fields"]["program"]["$fields"]["draftCodeParameters"]["$items"][0]["$fields"]["floatValue"]="f32:7FC00000";
        Throws<Exception>(t,()=>Storage("DecodeJson",broken.ToString()),"Nonfinite inactive parameter rejected");
        broken=wire.DeepClone(); broken["$root"]["$fields"]["layers"]["$items"][0]["$fields"]["effects"]["$items"][0]["$fields"]["futureField"]=17;
        Throws<Exception>(t,()=>Storage("DecodeJson",broken.ToString()),"Unknown FX fields cannot be silently lost");
    });
}
