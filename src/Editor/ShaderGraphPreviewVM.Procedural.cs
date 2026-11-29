using UnityEngine;

namespace DCFApixels.WhimTex
{
    internal sealed partial class ShaderGraphPreviewVM
    {
        sealed partial class Builder
        {
            Value Halftone(ShaderGraphNode node, string port)
            {
                int R(string name) => Input(node, name).register;
                var op = new Instruction { op = 40, o = (int)ShaderGraphNodeKind.Halftone, i = node.option };
                Value Screen()
                {
                    string key = node.id + ":$halftoneScreen";
                    if (values.TryGetValue(key, out var cached)) return cached;
                    var point = op;
                    point.a = R("UV"); point.b = R("CellSize"); point.c = R("Angle");
                    var screen = Add(point, ShaderGraphValueType.Float2);
                    values.Add(key, screen);
                    return screen;
                }
                Value Center()
                {
                    string key = node.id + ":$halftoneCenter";
                    if (values.TryGetValue(key, out var cached)) return cached;
                    var center = op;
                    center.m = 2; center.a = Screen().register; center.b = R("CellSize"); center.c = R("Angle");
                    var result = Add(center, ShaderGraphValueType.Float2);
                    values.Add(key, result);
                    return result;
                }
                if (port == "CellUV")
                {
                    var cell = op;
                    cell.m = 1; cell.a = Screen().register;
                    return Add(cell, ShaderGraphValueType.Float2);
                }
                if (port == "CellCenterUV") return Center();

                string coverageKey = node.id + ":$halftoneCoverage";
                if (!values.TryGetValue(coverageKey, out var coverage))
                {
                    var map = op;
                    map.m = 4;
                    map.a = node.halftoneFixedShape && incoming.ContainsKey(node.id + ":Ink")
                        ? SampleSpan(node, "Ink", new Instruction { op = 32, i = 3, a = Center().register }, 1).register : R("Ink");
                    map.b = R("CoverageRange");
                    coverage = Add(map, ShaderGraphValueType.Float);
                    values.Add(coverageKey, coverage);
                }
                if (port == "Coverage") return coverage;

                Value Threshold()
                {
                    string key = node.id + ":$halftoneThreshold";
                    if (values.TryGetValue(key, out var cached)) return cached;
                    var point = op;
                    point.m = 3; point.a = Screen().register;
                    var threshold = Add(point, ShaderGraphValueType.Float);
                    values.Add(key, threshold);
                    return threshold;
                }
                var mask = op;
                mask.m = 5; mask.j = node.halftoneInverted ? 1 : 0;
                mask.a = Threshold().register; mask.b = coverage.register;
                // Fixed Shape can replay Ink in the same program. Use the captured
                // pixel footprint so derivatives never run inside that varying loop.
                mask.c = Add(SpatialDerivative(Threshold, out _, forceSampled: true), ShaderGraphValueType.Float).register;
                mask.d = R("Softness");
                return Add(mask, ShaderGraphValueType.Float);
            }

            Value Procedural(ShaderGraphNode node, string port)
            {
                bool periodic = node.kind is ShaderGraphNodeKind.Checkerboard or ShaderGraphNodeKind.Grid or
                    ShaderGraphNodeKind.Stripes or ShaderGraphNodeKind.Rings;
                Value Field()
                {
                    string key = node.id + ":$field";
                    if (values.TryGetValue(key, out var cached)) return cached;
                    var op = new Instruction { op = 40, o = (int)node.kind, i = node.option };
                    int R(string name) => Input(node, name).register;
                    switch (node.kind)
                    {
                        case ShaderGraphNodeKind.Truchet:
                            op.a=R("UV"); op.b=R("Scale"); op.c=R("Width"); op.d=R("Seed"); break;
                        case ShaderGraphNodeKind.Spherize:
                            op.a = R("UV"); op.b = R("Center"); op.c = R("Radius"); op.m = 1; break;
                        case ShaderGraphNodeKind.Checkerboard: case ShaderGraphNodeKind.Grid:
                            op.a=R("UV"); op.b=R("Scale"); op.c=R("Offset");
                            if (node.kind == ShaderGraphNodeKind.Grid) op.d=R("Width");
                            break;
                        case ShaderGraphNodeKind.Stripes:
                            op.a=R("UV"); op.b=R("Angle"); op.c=R("Frequency"); op.d=R("Phase"); break;
                        case ShaderGraphNodeKind.Rings:
                            op.a=R("UV"); op.b=R("Center"); op.c=R("Frequency"); op.d=R("Phase"); break;
                        case ShaderGraphNodeKind.CombineDistance:
                            op.a=R("A"); op.b=R("B"); op.c=R("Smoothness"); break;
                        case ShaderGraphNodeKind.Shape:
                            op.a=R("UV");
                            if (node.option == 6) { op.b=R("Start"); op.c=R("End"); op.d=R("Width"); }
                            else
                            {
                                op.b=R("Center"); op.c=R("Size");
                                if (node.option is 3 or 4 or 8)
                                {
                                    op.d=R("Sides"); op.e=node.option==3?Number(1).register:R("InnerRadius"); op.f=R("Rotation");
                                    if (node.option == 8) op.g=R("Roundness");
                                }
                                else if (node.option == 7)
                                { op.d=R("Sides"); op.e=R("Roundness"); op.f=R("Rotation"); }
                                else if (node.option == 5) op.d=R("Rotation");
                                else op.d=R("Radius");
                            }
                            break;
                    }
                    var type = periodic ? (node.kind is ShaderGraphNodeKind.Checkerboard or ShaderGraphNodeKind.Grid
                        ? ShaderGraphValueType.Float4 : ShaderGraphValueType.Float2) : ShaderGraphValueType.Float;
                    var result = Add(op, type); values.Add(key, result); return result;
                }
                var field = Field();
                if (!periodic && (port == "Distance" || node.kind == ShaderGraphNodeKind.CombineDistance && port == "Out")) return field;
                var width = SpatialDerivative(Field, out _);
                if (periodic) width.i = ShaderGraphNodes.Components(field.type);
                int fw = Add(width, ShaderGraphValueType.Float4).register;
                if (node.kind == ShaderGraphNodeKind.Spherize)
                    return Add(new Instruction { op=45, a=field.register, b=fw, d=Input(node, "Radius").register, i=(int)node.kind },
                        ShaderGraphValueType.Float);
                int edge = node.kind == ShaderGraphNodeKind.Checkerboard ? Number(0).register : Input(node, periodic ? "Width" : "Feather").register;
                int lineWidth = node.kind == ShaderGraphNodeKind.Truchet ? Input(node, "Width").register : 0;
                return Add(new Instruction { op=45, a=field.register, b=fw, c=edge, d=lineWidth, i=(int)node.kind, j=node.option }, ShaderGraphValueType.Float);
            }
        }
    }
}
