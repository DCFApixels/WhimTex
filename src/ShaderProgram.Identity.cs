using System;
using System.Collections.Generic;

namespace DCFApixels.WhimTex
{
    public sealed partial class ShaderProgram
    {
        // One map covers both snapshots: Working and Draft retain the same logical
        // parameter identities even when the two lists have different order/content.
        internal void RenewParameterIds()
        {
            var ids = new Dictionary<string, string>(StringComparer.Ordinal);
            var visited = new HashSet<ShaderParameter>();
            string Renew(string id)
            {
                if (string.IsNullOrEmpty(id)) return Guid.NewGuid().ToString("N");
                if (!ids.TryGetValue(id, out var replacement)) ids.Add(id, replacement = Guid.NewGuid().ToString("N"));
                return replacement;
            }
            void Parameters(List<ShaderParameter> parameters)
            {
                if (parameters != null) foreach (var parameter in parameters)
                    if (parameter != null && visited.Add(parameter)) parameter.id = Renew(parameter.id);
            }
            Parameters(draftCodeParameters); Parameters(workingCodeParameters);
            Parameters(draftGraph?.parameters); Parameters(workingGraph?.parameters);
            RemapParameterReferences(draftGraph, ids);
            if (!ReferenceEquals(draftGraph, workingGraph)) RemapParameterReferences(workingGraph, ids);
        }

        internal static void RemapParameterReferences(ShaderGraph graph, IReadOnlyDictionary<string, string> ids)
        {
            if (graph == null) return;
            string Reference(string id) => id != null && ids.TryGetValue(id, out var replacement) ? replacement : id;
            foreach (var node in graph.AllNodes())
                if (node?.kind == ShaderGraphNodeKind.Parameter) node.parameterId = Reference(node.parameterId);
            foreach (var item in ShaderGraphParameterLayout.All(graph))
            {
                if (item.IsParameter) { item.parameterId = Reference(item.parameterId); item.id = item.parameterId; }
                item.headerParameterId = Reference(item.headerParameterId);
            }
        }
    }

    /// <summary>A parameter address scoped to its owning document. A null FX ID selects a Shader layer.</summary>
    public readonly struct ShaderParameterAddress : IEquatable<ShaderParameterAddress>
    {
        public readonly string LayerId, FxId, ParameterId;
        public ShaderParameterAddress(string layerId, string fxId, string parameterId)
        { LayerId = layerId; FxId = fxId; ParameterId = parameterId; }

        public bool TryResolve(WhimTexDocument document, out ShaderParameter parameter)
        {
            var program = ResolveProgram(document);
            return Find(program, program?.mode ?? default, out parameter);
        }

        /// <summary>Resolves the saved draft of an explicitly selected mode, including an inactive mode.</summary>
        public bool TryResolve(WhimTexDocument document, ShaderProgramMode mode, out ShaderParameter parameter)
            => Find(ResolveProgram(document), mode, out parameter);

        private ShaderProgram ResolveProgram(WhimTexDocument document)
        {
            var layer = document == null || string.IsNullOrEmpty(LayerId) ? null : document.FindLayer(LayerId);
            if (layer == null) return null;
            if (string.IsNullOrEmpty(FxId)) return (layer.Behaviour as ShaderLayerBehaviour)?.program;
            if (layer.fx != null) foreach (var fx in layer.fx) if (fx != null && fx.Id == FxId) return fx.Program;
            return null;
        }
        private bool Find(ShaderProgram program, ShaderProgramMode mode, out ShaderParameter parameter)
        {
            parameter = null;
            if (program == null || string.IsNullOrEmpty(ParameterId)) return false;
            var parameters = mode == ShaderProgramMode.Graph ? program.draftGraph?.parameters :
                mode == ShaderProgramMode.Code ? program.draftCodeParameters : null;
            if (parameters != null) foreach (var candidate in parameters)
                if (candidate != null && candidate.id == ParameterId) { parameter = candidate; return true; }
            return false;
        }
        public bool Equals(ShaderParameterAddress other) => LayerId == other.LayerId &&
            string.Equals(FxId ?? "", other.FxId ?? "", StringComparison.Ordinal) && ParameterId == other.ParameterId;
        public override bool Equals(object obj) => obj is ShaderParameterAddress other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(LayerId, FxId ?? "", ParameterId);
    }
}
