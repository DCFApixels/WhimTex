using Newtonsoft.Json.Linq;

namespace DCFApixels.WhimTex
{
    internal static partial class WhimTexDocumentStorage
    {
        // Diagnostic materialization of freshly decoded records only. Production loading
        // restores values directly through the owning Reader and its resource lifetime.
        static JToken GraphJson(ShaderGraphStorage.GraphRecord record)
        {
            if (record == null) return JValue.CreateNull();
            var graph = new ShaderGraphStorage.RestoreContext(_ => { }, block => block).Graph(record);
            var json = WhimTexDocumentJson.StorageOwnerFields(graph);
            void Parameter(JToken target, ShaderParameter.StorageRecord parameter)
            {
                if (parameter != null) WriteParameterTextureReferences(target, parameter);
            }
            void Nodes(JToken target, ShaderGraphStorage.NodeRecord[] nodes)
            {
                if (nodes == null) return;
                for (int i = 0; i < nodes.Length; i++)
                {
                    var node = nodes[i]; if (node == null) continue;
                    Parameter(target[i]["literal"], node.literalRecords);
                    if (node.inputsRecords != null)
                        for (int j = 0; j < node.inputsRecords.Length; j++)
                            if (node.inputsRecords[j] != null)
                                Parameter(target[i]["inputs"][j]["resource"], node.inputsRecords[j].resourceRecords);
                }
            }
            if (record.parametersRecords != null)
                for (int i = 0; i < record.parametersRecords.Length; i++) Parameter(json["parameters"][i], record.parametersRecords[i]);
            Nodes(json["nodes"], record.nodesRecords);
            if (record.subGraphsRecords != null)
                for (int i = 0; i < record.subGraphsRecords.Length; i++)
                    if (record.subGraphsRecords[i] != null) Nodes(json["subGraphs"][i]["nodes"], record.subGraphsRecords[i].nodesRecords);
            if (record.functionsRecords != null)
                for (int i = 0; i < record.functionsRecords.Length; i++)
                {
                    var function = record.functionsRecords[i]; if (function == null) continue;
                    json["functions"][i]["body"] = CodeReference(function.bodyBlock);
                    json["functions"][i]["draft"] = CodeReference(function.draftBlock);
                }
            if (record.sourcesRecords != null)
                for (int i = 0; i < record.sourcesRecords.Length; i++)
                    if (record.sourcesRecords[i] != null) json["sources"][i]["code"] = CodeReference(record.sourcesRecords[i].codeBlock);
            return json;
        }
    }
}
