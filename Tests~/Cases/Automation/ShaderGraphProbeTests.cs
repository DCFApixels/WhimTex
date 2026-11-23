using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using DCFApixels.WhimTex;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class ShaderGraphProbeTests
{
    const string Sample = "00000000000000000000000000000001";
    const string Output = "00000000000000000000000000000002";
    const string Noise = "00000000000000000000000000000003";
    const string Definition = "00000000000000000000000000000004";
    const string InnerValue = "00000000000000000000000000000005";
    const string InnerOutput = "00000000000000000000000000000006";
    const string Note = "00000000000000000000000000000007";
    const string Group = "00000000000000000000000000000008";
    const string Function = "00000000000000000000000000000009";
    const string Custom = "0000000000000000000000000000000a";
    const string Parameter = "0000000000000000000000000000000b";
    const string FunctionBody = @"#include \""probe-scale.hlsl\""\nOut = In * PROBE_SCALE;";
    const BindingFlags Internal = BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

    // Resolve the JSON type from WhimTex itself when the project has more than one Newtonsoft assembly.
    static readonly MethodInfo Parse = typeof(WhimTexApi).GetMethod("GraphProbe", Internal).GetParameters()[0].ParameterType
        .GetMethod("Parse", new[] { typeof(string) });
    static object Read(string text) => Parse.Invoke(null, new object[] { text });
    static object Field(object obj, string key) => obj.GetType().GetProperty("Item", new[] { typeof(string) }).GetValue(obj, new object[] { key });
    static object At(object obj, int index) => obj.GetType().GetProperty("Item", new[] { typeof(int) }).GetValue(obj, new object[] { index });
    static string Text(object obj, string key) => Field(obj, key)?.ToString();

    const string MainGraph = @"{
      ""nodes"":[
        {""id"":""" + Noise + @""",""kind"":""PerlinNoise"",""position"":[10,20],""previewExpanded"":false,
         ""noisePeriodic"":false,""inputs"":[{""port"":""Period"",""type"":""Float2"",""value"":[3,2,0,0]}]},
        {""id"":""" + Custom + @""",""kind"":""CustomFunction"",""functionId"":""" + Function + @""",""position"":[230,40]},
        {""id"":""" + Output + @""",""kind"":""Output"",""position"":[450,10]}
      ],
      ""edges"":[
        {""outputNode"":""" + Noise + @""",""outputPort"":""Value"",""inputNode"":""" + Custom + @""",""inputPort"":""In""},
        {""outputNode"":""" + Custom + @""",""inputNode"":""" + Output + @""",""inputPort"":""RGBA""}
      ],
      ""parameters"":[{""id"":""" + Parameter + @""",""name"":""_Scale"",""type"":""Float"",""floatValue"":0.42}],
      ""functions"":[{""id"":""" + Function + @""",""inline"":true,""sourceId"":""root"",""body"":""" + FunctionBody + @""",""draft"":""Out = In * 0.25;"",
        ""ports"":[{""name"":""In"",""type"":""Float"",""direction"":""Input""},{""name"":""Out"",""type"":""Float"",""direction"":""Output""}]}],
      ""sources"":[{""id"":""root"",""code"":""" + FunctionBody + @""",""includes"":[{""requested"":""probe-scale.hlsl"",""sourceId"":""scale""}]},
        {""id"":""scale"",""code"":""#define PROBE_SCALE 0.5\n""}],
      ""subGraphs"":[{""id"":""" + Definition + @""",""name"":""Inner"",
        ""outputs"":[{""id"":""height"",""name"":""Height"",""type"":""Float""}],
        ""nodes"":[{""id"":""" + InnerValue + @""",""kind"":""Value""},{""id"":""" + InnerOutput + @""",""kind"":""SubGraphOutput""}],
        ""edges"":[{""outputNode"":""" + InnerValue + @""",""inputNode"":""" + InnerOutput + @""",""inputPort"":""height""}]}],
      ""notes"":[{""id"":""" + Note + @""",""contents"":""Layout"",""position"":[-80,10]}],
      ""groups"":[{""id"":""" + Group + @""",""position"":[10,20],""elements"":[""" + Noise + @"""]}]
    }";

    const string FxGraph = @"{
      ""nodes"":[{""id"":""" + Sample + @""",""kind"":""SampleInput"",""previewExpanded"":false,""previewOutput"":""R""},
        {""id"":""" + Output + @""",""kind"":""Output""}],
      ""edges"":[{""outputNode"":""" + Sample + @""",""inputNode"":""" + Output + @""",""inputPort"":""RGBA""}]
    }";

    public static object Run()
    {
        var outputs = new List<string>();
        var checks = new List<string>();
        void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
            checks.Add(message);
        }
        object Result(string json, string expectedError = null)
        {
            var result = Read(json);
            bool success = bool.Parse(Text(result, "success"));
            if (expectedError == null ? !success : success || Text(result, "errorCode") != expectedError)
                throw new InvalidOperationException(json);
            return result;
        }
        var window = ScriptableObject.CreateInstance<WhimTexWindow>();
        WhimTexDocument document = null;
        try
        {
            document = (WhimTexDocument)typeof(WhimTexWindow).GetProperty("AgentDocument", Internal).GetValue(window);
            document.width = document.height = 64;
            string session = (string)typeof(WhimTexWindow).GetProperty("AgentSessionId", Internal).GetValue(window);
            object Document() => Field(Result(WhimTexApi.LiveJson($@"{{""apiVersion"":1,""op"":""inspect"",""sessionId"":""{session}""}}")), "document");
            object Edit(string operations)
            {
                string revision = Text(Document(), "revision");
                return Result(WhimTexApi.AssistantExecuteJson(
                    $@"{{""apiVersion"":1,""sessionId"":""{session}"",""expectedRevision"":""{revision}"",""operations"":[{operations}]}}"));
            }
            string AddShader(string graph) => Text(At(Field(Edit($@"{{""op"":""add"",""type"":""shader"",
              ""settings"":{{""shader"":{{""mode"":""Graph"",""draftGraph"":{graph},""compile"":true}}}}}}"), "operations"), 0), "layerId");
            object Probe(string layer, string fields = "", string expectedError = null) => Result(WhimTexApi.GraphProbeJson(
                $@"{{""apiVersion"":1,""assistantSessionId"":""{session}"",""layer"":""{layer}""{fields}}}"), expectedError);
            object Render(string layer, string node, string fields = "")
            {
                var result = Probe(layer, $@",""op"":""render"",""size"":32,""node"":""{node}""{fields}");
                outputs.Add(Text(result, "outputPath"));
                return result;
            }
            Color32 Center(string file)
            {
                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                try
                {
                    if (!texture.LoadImage(File.ReadAllBytes(file)) || texture.width != 32 || texture.height != 32)
                        throw new InvalidOperationException("Expected a 32×32 PNG.");
                    return texture.GetPixels32()[16 * 32 + 16];
                }
                finally { Object.DestroyImmediate(texture); }
            }

            string first = AddShader(MainGraph);
            string before = Text(Document(), "revision");
            var compact = Field(Probe(first), "draftGraph");
            var firstNode = At(Field(compact, "nodes"), 0);
            Check(Text(firstNode, "id") == Noise && Field(firstNode, "noiseDimensions") == null &&
                Text(firstNode, "previewExpanded") == "False" && Field(firstNode, "inputs") != null,
                "Compact JSON omits defaults and retains inactive inputs, IDs and collapsed state.");
            Check(Field(compact, "functions") != null && Field(compact, "sources") != null && Field(compact, "subGraphs") != null &&
                Field(compact, "parameters") != null && Field(compact, "groups") != null && Field(compact, "notes") != null,
                "Compact JSON retains the HLSL include archive, Sub Graphs, parameters and layout.");
            var original = Render(first, Output);
            var nodePreview = Render(first, Noise, @",""port"":""Value""");
            Check(Text(nodePreview, "port") == "Value" && Center(Text(nodePreview, "outputPath")).a == 255,
                "An explicitly selected output renders on a collapsed node.");
            Render(first, InnerValue, $@",""subGraphId"":""{Definition}""");
            Probe(first, $@",""op"":""render"",""node"":""{Noise}"",""port"":""Missing""", "preview_output");
            Check(Text(Document(), "revision") == before, "Inspection, rendering and invalid requests leave the live revision intact.");

            string second = AddShader(compact.ToString());
            var pasted = Field(Probe(second), "draftGraph");
            Check(pasted.ToString() == compact.ToString(), "Reinserting the compact object keeps the entire graph structure.");
            var copy = Render(second, Output);
            Check(File.ReadAllBytes(Text(original, "outputPath")).SequenceEqual(File.ReadAllBytes(Text(copy, "outputPath"))),
                "Original and reinserted graphs produce identical PNG bytes.");
            Edit($@"{{""op"":""set"",""layer"":""{second}"",""settings"":{{""shader"":{{""draftGraph"":{FxGraph}}}}}}}");
            Check(Text(At(Field(Field(Probe(second), "draftGraph"), "nodes"), 0), "id") == Sample &&
                Text(At(Field(Field(Probe(second, @",""version"":""working"""), "draftGraph"), "nodes"), 0), "id") == Noise,
                "An unsaved draft and the last applied graph can be read separately.");

            string fill = Text(At(Field(Edit(@"{""op"":""add"",""type"":""color"",
                ""settings"":{""color"":[1,0,0,1]}}"), "operations"), 0), "layerId");
            Edit($@"{{""op"":""fx"",""layer"":""{fill}"",""edits"":[
              {{""op"":""add"",""mode"":""Code"",""draftCode"":""float4 ApplyFX(PinnedUV uv, float4 color) {{ return float4(0.18, 0.5, 0.75, 1); }}"",""compile"":true}},
              {{""op"":""add"",""mode"":""Graph"",""draftGraph"":{FxGraph},""compile"":true}}]}}");
            var fx = Probe(fill, @",""index"":1");
            string fxId = Text(fx, "fxId");
            var sample = Render(fill, Sample, $@",""fxId"":""{fxId}"",""port"":""Out""");
            var pixel = Center(Text(sample, "outputPath"));
            var red = Render(fill, Sample, $@",""fxId"":""{fxId}""");
            var redPixel = Center(Text(red, "outputPath"));
            Check(pixel.r < pixel.g && pixel.g < pixel.b && pixel.a == 255 &&
                Text(red, "port") == "R" && Math.Abs(pixel.r - redPixel.r) <= 1 && redPixel.r == redPixel.g && redPixel.g == redPixel.b,
                "FX previews sample the actual incoming image and honour both named and saved output selections.");
            return new { success = true, checks };
        }
        finally
        {
            if (document != null) Undo.ClearUndo(document);
            window.DiscardChanges();
            Object.DestroyImmediate(window);
            foreach (string output in outputs) if (File.Exists(output)) File.Delete(output);
        }
    }
}
