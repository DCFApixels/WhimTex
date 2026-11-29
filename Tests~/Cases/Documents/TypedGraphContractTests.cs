using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DCFApixels.WhimTex;
using UnityEditor;
using UnityEngine;
using WhimTex.Tests;

public static partial class DocumentVersioningTests
{
    public static string RunTypedGraphs() => TestContext.Run("Typed graphs: independent migration, all stored states, resources, Undo and invalid input", t =>
    {
        using var owned = new Owned(); using var container = new WhimTexDocumentContainer();
        const string folder = "Packages/com.dcfapixels.whimtex/Tests~/Fixtures/StorageGraphsV4/";
        var manifest = Json.Parse(File.ReadAllText(folder + "manifest.json"));
        using (var sha = SHA256.Create()) for (int i=0;i<manifest["files"].Count;i++)
        {
            var file=manifest["files"][i]; var bytes=File.ReadAllBytes(folder+(string)file["file"]);
            t.Equal((string)file["sha256"],BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant(),"Authenticate old graph "+(string)file["file"]);
        }
        var names=File.ReadAllLines(folder+"before-graph-blocks.txt");
        for(int i=0;i<names.Length;i++)container.Set(names[i],File.ReadAllBytes(folder+"before-graph-block-"+i+".bin"));
        var codec=typeof(WhimTexDocument).Assembly.GetType("DCFApixels.WhimTex.WhimTexDocumentSerializer",true);
        byte[] Write(WhimTexDocument value)=>(byte[])Invoke(codec.GetMethod("Serialize",BindingFlags.Static|BindingFlags.Public),null,value,container);
        WhimTexDocument Read(byte[] bytes)
        {
            var value=Invoke(codec.GetMethod("Deserialize",BindingFlags.Static|BindingFlags.Public),null,bytes,container,typeof(WhimTexDocument),null,false);
            return owned.Track((WhimTexDocument)value.GetType().GetProperty("Model",Instance).GetValue(value));
        }
        var document=Read(File.ReadAllBytes(folder+"before-graph.bin"));
        var expected=Json.Parse(File.ReadAllText(folder+"before-graph-model.json"));
        AddFrozenTextureArrayDefaults(expected);
        SameJson(t,expected,Full(document),"Frozen program v1 graph payload remains readable");
        var bytes2=Write(document); var loaded=Read(bytes2);
        SameJson(t,expected,Full(loaded),"Program v1 -> v2 typed graph -> reopen matches every stored field");
        SameJson(t,expected,Full(document),"Capture leaves authored graph unchanged");
        var record=Storage("ReadRecords",bytes2); var wire=Json.Parse((string)Storage("EncodeRecordsJson",record));
        Json Program(Json root)=>root["$root"]["$fields"]["layers"]["$items"][0]["$fields"]["behaviour"]["$fields"]["program"];
        Json Graph(Json root)=>Program(root)["$fields"]["draftGraph"]["$fields"];
        t.Equal(2,(int)Program(wire)["recordVersion"],"Typed graph changes program layout, not old field kinds");
        t.Equal(2,(int)Program(wire)["$minimumReaderVersion"],"Old program reader must reject typed graph layout");
        t.True(Program(wire)["$fields"]["draftGraphV1"]==null,"Retired JSON field absent");
        t.True(Graph(wire)["nodes"]["$items"].Count>60,"Nodes are independent typed records");
        var graph=((ShaderLayerBehaviour)loaded.layers[0].Behaviour).program.draftGraph;
        var retained=((ShaderLayerBehaviour)loaded.layers[0].Behaviour).program.workingGraph;
        t.True(!ReferenceEquals(graph,retained)&&!ReferenceEquals(graph.nodes[0],retained.nodes[0]),"Draft and Working are independent");
        var node=graph.nodes.Find(n=>n.kind==ShaderGraphNodeKind.Expression);
        node.option=3; node.valueType=ShaderGraphValueType.Float3;node.expression="float3(0.1, 0.2, 0.3)";
        node.matrixRows=new[] {new Vector4(1,2,3,4),new Vector4(5,6,7,8)};
        node.constant=ShaderGraphConstant.PHI;node.swizzle="yzx";node.position=new Vector2(-13.25f,19.5f);
        node.codeSize=new Vector2(250,190);node.codeExpanded=false;node.previewExpanded=false;node.previewHeight=true;node.previewOutput="Out";node.userColor="#123456";
        node.noiseDimensions=ShaderGraphNoiseDimensions.ThreeD;node.noiseDistribution=ShaderGraphNoiseDistribution.FixedRadius;
        node.noiseMetric=ShaderGraphNoiseMetric.Hybrid;node.noiseOutput=ShaderGraphNoiseOutput.F2;
        node.noiseFiltering=true;node.noisePeriodic=true;node.noiseInverted=true;node.causticsWhiteBalance=false;
        node.scatterPeriodic=true;node.floorPredicate=false;node.adaptiveSharpen=true;node.kuwaharaHighPrecision=true;node.paletteKeys=true;node.rangeLuminance=true;
        node.halftoneFixedShape=true;node.halftoneInverted=true;node.hdr=false;node.filterQuality=ShaderGraphFilterQuality.High;
        node.wrap=ShaderGraphWrap.Transparent;node.filter=ShaderGraphFilter.Point;node.bufferResolution=ShaderGraphBufferResolution.Custom;node.bufferSize=new Vector2Int(37,61);
        node.inputAngleUnit=ShaderGraphAngleUnit.Turns;node.outputAngleUnit=ShaderGraphAngleUnit.Degrees;node.rotationOrder=ShaderGraphRotationOrder.YZX;
        node.inputColorSpace=ShaderGraphColorSpace.HSV;node.outputColorSpace=ShaderGraphColorSpace.Oklab;node.channel=ShaderGraphChannel.Alpha;node.derivative=ShaderGraphDerivative.Sobel;node.heightSource=ShaderGraphHeightSource.Value;
        var curve=graph.nodes.Find(n=>n.kind==ShaderGraphNodeKind.SampleCurve);
        curve.inputs.Add(new ShaderGraphInput { port="Curve",type=ShaderGraphValueType.Curve,resource=new ShaderParameter {type=ShaderParameterType.Curve,
            curveValue=new AnimationCurve(new Keyframe(0,.25f,float.PositiveInfinity,0),new Keyframe(1,.75f))} });
        graph.sources.Add(new ShaderGraphSource { id="leaf",code="float StoredValue() { return 0.75; }" });
        graph.sources.Add(new ShaderGraphSource { id="root",code="#include \"leaf.hlsl\"\nResult = In * StoredValue();",includes=new List<ShaderGraphInclude> {new ShaderGraphInclude {requested="leaf.hlsl",sourceId="leaf"}} });
        graph.functions[0].sourceId="root";graph.functions[0].body=graph.sources[1].code;
        graph.functions[0].draft="BROKEN draft remains editable";
        var authored=Full(loaded); var changed=Read(Write(loaded));
        SameJson(t,authored,Full(changed),"All inactive node fields, resource values and include archive survive");
        var copy=owned.Track((WhimTexDocument)Invoke(typeof(WhimTexDocumentFile).GetMethod("CreateEditableCopy",BindingFlags.Static|BindingFlags.NonPublic),null,loaded,false));
        t.True(!ReferenceEquals(((ShaderLayerBehaviour)copy.layers[0].Behaviour).program.draftGraph,graph),"Document copy owns separate graph");
        t.Equal(graph.nodes.Count,((ShaderLayerBehaviour)copy.layers[0].Behaviour).program.draftGraph.nodes.Count,"Copy retains all nodes");
        // Native inline serialization materializes null managed fields. Normalize once before the native baseline.
        EditorJsonUtility.FromJsonOverwrite(EditorJsonUtility.ToJson(changed),changed);
        var nativeBefore=Full(changed); var nativeGraph=((ShaderLayerBehaviour)changed.layers[0].Behaviour).program.draftGraph;
        Undo.IncrementCurrentGroup();Undo.RegisterCompleteObjectUndo(changed,"Owned typed graph test");
        nativeGraph.nodes[2].position+=new Vector2(41,23);
        nativeGraph.edges.RemoveAt(0); nativeGraph.parameterLayout[0].title="Undo layout";
        Undo.FlushUndoRecordObjects();Undo.PerformUndo();
        SameJson(t,nativeBefore,Full(changed),"Native Undo retains every graph field");
        Undo.PerformRedo();SameJson(t,Full(changed),Full(Read(Write(changed))),"Native Redo -> binary save -> reopen");
        var diagnostic=new Json(Storage("DecodeJson",wire.ToString()));
        t.Equal(graph.nodes.Count,diagnostic["layers"][0]["behaviour"]["data"]["program"]["draftGraph"]["nodes"].Count,"Diagnostic Transfer JSON retains typed graph");
        var missing=wire.DeepClone(); var oldNodes=Graph(missing)["nodes"]["$items"];
        for(int i=0;i<oldNodes.Count;i++)
        {
            var fields=oldNodes[i]["$fields"]; fields.Remove("option");fields.Remove("noiseFiltering");fields.Remove("bufferSize");
        }
        var defaults=new Json(Storage("DecodeJson",missing.ToString()))["layers"][0]["behaviour"]["data"]["program"]["draftGraph"]["nodes"];
        for(int i=0;i<graph.nodes.Count;i++)
        {
            t.Equal(512,(int)defaults[i]["bufferSize"][0],"Missing size uses frozen v1 default");
            if(graph.nodes[i].kind==ShaderGraphNodeKind.CausticsNoise) t.Equal(1,(int)defaults[i]["option"],"Missing caustics algorithm uses v1 Simplex default");
            if(graph.nodes[i].kind==ShaderGraphNodeKind.Fractal) t.True(defaults[i]["noiseFiltering"].ToString()=="True" || defaults[i]["noiseFiltering"].ToString()=="true","Missing Fractal filtering uses historical default");
        }
        var broken=wire.DeepClone();Graph(broken)["nodes"]["$items"][0]["$fields"]["kind"]=99999;
        Throws<Exception>(t,()=>Storage("DecodeJson",broken.ToString()),"Unknown kind rejected");
        broken=wire.DeepClone();Graph(broken)["nodes"]["$items"][0]["$fields"]["future"]="data";
        Throws<Exception>(t,()=>Storage("DecodeJson",broken.ToString()),"Unknown node field not discarded");
        broken=wire.DeepClone();Graph(broken)["nodes"]["$items"][0]["$fields"]["position"]=Json.Parse("{\"v\":[\"f32:7FC00000\",0]}")["v"];
        Throws<Exception>(t,()=>Storage("DecodeJson",broken.ToString()),"Nonfinite graph position rejected");
        var texture=owned.Track(new Texture2D(2,2,TextureFormat.RGBA32,false,true));
        texture.hideFlags=HideFlags.HideAndDontSave;
        var pixels=new[] {new Color32(1,2,3,255),new Color32(20,40,60,128),new Color32(255,64,32,1),new Color32(0,9,5,42)};
        texture.SetPixels32(pixels);texture.Apply();
        var resource=new ShaderParameter {type=ShaderParameterType.Texture2D,textureValue=texture};
        var literal=new ShaderGraphNode {kind=ShaderGraphNodeKind.Value,literal=resource};
        graph.nodes.Add(literal); graph.parameters.Add(new ShaderParameter {name="Texture",type=ShaderParameterType.Texture2D,textureValue=texture});
        graph.parameterLayout.Add(new ShaderGraphParameterItem {id=graph.parameters[1].id,parameterId=graph.parameters[1].id});
        var sample=new ShaderGraphNode {kind=ShaderGraphNodeKind.SampleTexture};graph.nodes.Add(sample);
        sample.inputs.Add(new ShaderGraphInput {port="Texture",type=ShaderGraphValueType.Texture,resource=resource});
        var textured=Read(Write(loaded));var texturedGraph=((ShaderLayerBehaviour)textured.layers[0].Behaviour).program.draftGraph;
        var restoredTexture=texturedGraph.nodes.Find(n=>n.id==literal.id).literal.textureValue;
        t.True(restoredTexture!=null,"Graph literal embedded texture restored");
        for(int i=0;i<pixels.Length;i++)t.Equal(pixels[i],restoredTexture.GetPixels32()[i],"Graph embedded pixel "+i);
        t.True(ReferenceEquals(restoredTexture,texturedGraph.parameters[1].textureValue),"Graph parameter/literal share restored texture");
        t.True(ReferenceEquals(restoredTexture,texturedGraph.nodes.Find(n=>n.id==sample.id).FindInput("Texture").resource.textureValue),"Inline resource shares restored texture");
        resource.textureValue=null;graph.parameters[1].textureValue=null;
        typeof(ShaderParameter).GetField("missingTextureAsset",Instance).SetValue(resource,"{\"$asset\":{\"guid\":\"22222222222222222222222222222222\",\"path\":\"Assets/MissingGraphTexture.png\",\"localId\":\"2800000\",\"type\":\"UnityEngine.Texture2D\"}}");
        SameJson(t,Full(loaded),Full(Read(Write(loaded))),"Missing graph asset descriptor retained");
        graph.edges[0].inputNode="missing_node";
        Throws<Exception>(t,()=>Write(loaded),"Missing edge endpoint still fails validation");
    });

    public static string RunTypedGraphFile() => TestContext.Run("Typed graph: active function/Sub Graph, TIFF reopen and exact rendered pixels",t=>
    {
        using var owned=new Owned();using var container=new WhimTexDocumentContainer();
        const string folder="Packages/com.dcfapixels.whimtex/Tests~/Fixtures/StorageGraphsV4/";
        var names=File.ReadAllLines(folder+"before-graph-blocks.txt");
        for(int i=0;i<names.Length;i++)container.Set(names[i],File.ReadAllBytes(folder+"before-graph-block-"+i+".bin"));
        var codec=typeof(WhimTexDocument).Assembly.GetType("DCFApixels.WhimTex.WhimTexDocumentSerializer",true);
        var read=Invoke(codec.GetMethod("Deserialize",BindingFlags.Static|BindingFlags.Public),null,File.ReadAllBytes(folder+"before-graph.bin"),container,typeof(WhimTexDocument),null,false);
        var document=owned.Track((WhimTexDocument)read.GetType().GetProperty("Model",Instance).GetValue(read));
        var shader=(ShaderLayerBehaviour)document.layers[0].Behaviour;var graph=shader.program.draftGraph;
        var output=graph.nodes.Find(n=>n.kind==ShaderGraphNodeKind.Output);
        var custom=graph.nodes.Find(n=>n.kind==ShaderGraphNodeKind.CustomFunction);
        var call=graph.nodes.Find(n=>n.kind==ShaderGraphNodeKind.SubGraph);var sub=graph.subGraphs[0];
        var edge=graph.edges.Find(e=>e.inputNode==output.id);edge.inputNode=custom.id;edge.inputPort="In";
        graph.edges.Add(new ShaderGraphEdge {outputNode=custom.id,outputPort="Result",inputNode=call.id,inputPort=sub.inputs[0].id});
        graph.edges.Add(new ShaderGraphEdge {outputNode=call.id,outputPort=sub.outputs[0].id,inputNode=output.id,inputPort="RGBA"});
        graph.functions[0].hasDraftPorts=false;graph.functions[0].draft=graph.functions[0].body;
        t.True((bool)Call(shader,"CompileGraph",document),"Active function and Sub Graph compile before save");
        var pixels=owned.Track(document.ComposeCanvas()).GetPixels();
        t.True(pixels[0].r>0.01f,"Fixture actually produces a visible graph result");
        var before=Full(document);
        string path=WhimTexDocumentFile.Save(document,owned.Folder()+"/typed-graph.tiff");
        var reopened=owned.Track(WhimTexDocumentFile.Load(path));
        SameJson(t,before,Full(reopened),"TIFF retains all typed Graph data");
        var actual=owned.Track(reopened.ComposeCanvas()).GetPixels();
        t.Equal(pixels.Length,actual.Length,"Canvas pixel count retained");
        for(int i=0;i<pixels.Length;i++)for(int c=0;c<4;c++)t.Near(pixels[i][c],actual[i][c],.00001,"Reopened graph pixel "+i+"/"+c);
        var second=Full(reopened);WhimTexDocumentFile.Save(reopened,path);
        SameJson(t,second,Full(owned.Track(WhimTexDocumentFile.Load(path))),"Second TIFF save and reopen");
    });
}
