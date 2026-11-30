using System.Collections.Generic;

namespace DCFApixels.WhimTex
{
    internal sealed class ShaderGraphConnections
    {
        internal static string ImplicitDependency(ShaderGraphNode node) => node.kind == ShaderGraphNodeKind.ForEnd ? node.loopPartnerId : null;

        internal static HashSet<string> FindUnusedNodes(ShaderGraph graph)
        {
            var interfaceUses = new Dictionary<string, HashSet<string>>();
            var output = graph.activeSubGraph == null ? ShaderGraphNodeKind.Output : ShaderGraphNodeKind.SubGraphOutput;
            var used = Trace(graph.nodes, graph.edges, output);
            var unused = new HashSet<string>();
            if (used.Count != 0)
                foreach (var node in graph.nodes)
                    if (node?.id != null && !used.Contains(node.id)) unused.Add(node.id);
            return unused;

            HashSet<string> UsedInputs(string definitionId)
            {
                if (string.IsNullOrEmpty(definitionId)) return null;
                if (interfaceUses.TryGetValue(definitionId, out var inputs)) return inputs;
                var definition = graph.FindSubGraph(definitionId);
                if (definition?.nodes == null || definition.edges == null) return null;
                // Conservatively retain all connected arguments on unresolved or recursive calls.
                interfaceUses.Add(definitionId, null);
                inputs = new HashSet<string>();
                var internalUses = Trace(definition.nodes, definition.edges, ShaderGraphNodeKind.SubGraphOutput);
                if (internalUses.Count == 0) return null;
                foreach (var node in definition.nodes)
                    if (node?.id != null && internalUses.Contains(node.id) && !string.IsNullOrEmpty(node.parameterId) &&
                        node.kind is ShaderGraphNodeKind.SubGraphInput or ShaderGraphNodeKind.BranchOnInputConnection)
                        inputs.Add(node.parameterId);
                return interfaceUses[definitionId] = inputs;
            }

            HashSet<string> Trace(List<ShaderGraphNode> nodes, List<ShaderGraphEdge> edges, ShaderGraphNodeKind terminal)
            {
                var byId = new Dictionary<string, ShaderGraphNode>();
                var pending = new Stack<ShaderGraphNode>();
                foreach (var node in nodes)
                {
                    if (node?.id == null || !byId.TryAdd(node.id, node)) continue;
                    if (node.kind == terminal) pending.Push(node);
                }
                var incoming = new Dictionary<string, List<ShaderGraphEdge>>();
                // Use stored wiring so inactive modes and every Dropdown option remain reachable.
                foreach (var edge in edges)
                {
                    if (edge?.inputNode == null || edge.outputNode == null) continue;
                    if (!incoming.TryGetValue(edge.inputNode, out var sources)) incoming.Add(edge.inputNode, sources = new());
                    sources.Add(edge);
                }
                var reached = new HashSet<string>();
                while (pending.TryPop(out var node))
                {
                    if (!reached.Add(node.id)) continue;
                    // Deleting either endpoint deletes the loop pair, so count them together.
                    if (ShaderGraphLoops.IsEndpoint(node.kind) && node.loopPartnerId != null && byId.TryGetValue(node.loopPartnerId, out var partner))
                        pending.Push(partner);
                    if (!incoming.TryGetValue(node.id, out var sources)) continue;
                    var inputs = node.kind == ShaderGraphNodeKind.SubGraph ? UsedInputs(node.subGraphId) : null;
                    foreach (var edge in sources)
                        if ((inputs == null || inputs.Contains(edge.inputPort)) && byId.TryGetValue(edge.outputNode, out var source)) pending.Push(source);
                }
                return reached;
            }
        }

        // Structural dependencies include visible inactive inputs. Callers supply their
        // validated connection map; open reroutes are removed after cycle validation.
        internal static bool IsFeedbackRead(ShaderGraphNode source, string port) =>
            source?.kind == ShaderGraphNodeKind.FeedbackBuffer && port == "Previous";

        internal static DependencyEnumerable Dependencies(ShaderGraphNode node, IReadOnlyDictionary<string, ShaderGraphEdge> incoming,
            IReadOnlyDictionary<string, ShaderGraphNode> stopAtFeedback = null)
            => new DependencyEnumerable(node, incoming, stopAtFeedback);

        internal readonly struct DependencyEnumerable
        {
            readonly ShaderGraphNode node;
            readonly IReadOnlyDictionary<string, ShaderGraphEdge> incoming;
            readonly IReadOnlyDictionary<string, ShaderGraphNode> stopAtFeedback;
            internal DependencyEnumerable(ShaderGraphNode node, IReadOnlyDictionary<string, ShaderGraphEdge> incoming,
                IReadOnlyDictionary<string, ShaderGraphNode> stopAtFeedback)
            { this.node = node; this.incoming = incoming; this.stopAtFeedback = stopAtFeedback; }
            public Enumerator GetEnumerator() => new Enumerator(node, incoming, stopAtFeedback);
            internal struct Enumerator
            {
                readonly ShaderGraphNode node;
                readonly IReadOnlyList<ShaderGraphPort> ports;
                readonly IReadOnlyDictionary<string, ShaderGraphEdge> incoming;
                readonly IReadOnlyDictionary<string, ShaderGraphNode> stopAtFeedback;
                int index;
                public string Current { get; private set; }
                internal Enumerator(ShaderGraphNode node, IReadOnlyDictionary<string, ShaderGraphEdge> incoming,
                    IReadOnlyDictionary<string, ShaderGraphNode> stopAtFeedback)
                { this.node = node; this.incoming = incoming; this.stopAtFeedback = stopAtFeedback; ports = ShaderGraphNodes.Inputs(node); index = -1; Current = null; }
                public bool MoveNext()
                {
                    if (index < 0)
                    {
                        index = 0;
                        Current = ImplicitDependency(node);
                        if (Current != null) return true;
                    }
                    while (index < ports.Count)
                        if (incoming.TryGetValue(node.id + ":" + ports[index++].name, out var edge) &&
                            (stopAtFeedback == null || !IsFeedbackRead(stopAtFeedback[edge.outputNode], edge.outputPort)))
                        { Current = edge.outputNode; return true; }
                    return false;
                }
            }
        }

        enum State { Visiting, Bound, Unbound }
        readonly Dictionary<string, string> sources = new();
        readonly Dictionary<string, State> routes = new();
        readonly List<string> path = new();

        internal bool IsUnbound(string nodeId) => nodeId != null && routes.TryGetValue(nodeId, out var state) && state == State.Unbound;

        internal void Prepare(IReadOnlyDictionary<string, ShaderGraphNode> nodes, ShaderGraph graph)
        {
            sources.Clear(); routes.Clear(); path.Clear();
            void AddEdges(List<ShaderGraphEdge> edges)
            {
                if (edges == null) return;
                foreach (var edge in edges)
                    if (edge?.inputNode != null && edge.outputNode != null && edge.inputPort == "In" &&
                        nodes.TryGetValue(edge.inputNode, out var target) && target.kind == ShaderGraphNodeKind.Reroute &&
                        nodes.TryGetValue(edge.outputNode, out var source) && ShaderGraphNodes.OutputVisible(source, edge.outputPort))
                        sources.TryAdd(target.id, source.id);
            }
            AddEdges(graph?.edges);
            if (graph?.subGraphs != null) foreach (var definition in graph.subGraphs)
                if (definition != null && definition != graph.activeSubGraph) AddEdges(definition.edges);
            foreach (var node in nodes.Values)
            {
                if (node.kind != ShaderGraphNodeKind.Reroute || routes.ContainsKey(node.id)) continue;
                path.Clear();
                var current = node;
                var result = State.Bound;
                while (current.kind == ShaderGraphNodeKind.Reroute)
                {
                    if (routes.TryGetValue(current.id, out var state))
                    {
                        // Cycles remain connected for the ordinary cycle validator.
                        result = state == State.Unbound ? State.Unbound : State.Bound;
                        break;
                    }
                    routes.Add(current.id, State.Visiting); path.Add(current.id);
                    if (!sources.TryGetValue(current.id, out var source)) { result = State.Unbound; break; }
                    current = nodes[source];
                }
                foreach (string id in path) routes[id] = result;
            }
            path.Clear();
        }

        internal void RemoveUnboundInputs(Dictionary<string, ShaderGraphEdge> incoming)
        {
            path.Clear();
            foreach (var pair in incoming) if (IsUnbound(pair.Value.outputNode)) path.Add(pair.Key);
            foreach (string key in path) incoming.Remove(key);
            path.Clear();
        }
    }
}
