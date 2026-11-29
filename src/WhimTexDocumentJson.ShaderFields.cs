using System;
using System.Collections.Generic;
using System.Reflection;

namespace DCFApixels.WhimTex
{
    public static partial class WhimTexDocumentJson
    {
        // Literal keys are the file contract. nameof identifies only the backing member:
        // a C# rename or a new runtime field must not silently change stored documents.
        private static readonly Dictionary<FieldInfo, string> ShaderStorageNames = new();
        private static readonly Dictionary<Type, FieldInfo[]> ShaderStorageFields = BuildShaderStorageFields();
        internal static string StorageFieldName(FieldInfo field) =>
            ShaderStorageNames.TryGetValue(field, out var name) ? name : field.Name;

        private static Dictionary<Type, FieldInfo[]> BuildShaderStorageFields()
        {
            var result = new Dictionary<Type, FieldInfo[]>();
            void Contract<T>(params (string key, string member)[] entries)
            {
                var fields = new FieldInfo[entries.Length];
                for (int i = 0; i < entries.Length; i++)
                {
                    var entry = entries[i];
                    var field = typeof(T).GetField(entry.member, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                        ?? throw new InvalidOperationException("Missing storage member: " + typeof(T).Name + "." + entry.member);
                    fields[i] = field;
                    ShaderStorageNames.Add(field, entry.key);
                }
                result.Add(typeof(T), fields);
            }
            Contract<ShaderProgram>(
                ("mode", nameof(ShaderProgram.mode)),
                ("draftGraph", nameof(ShaderProgram.draftGraph)),
                ("workingGraph", nameof(ShaderProgram.workingGraph)),
                ("draftCode", nameof(ShaderProgram.draftCode)),
                ("workingCode", nameof(ShaderProgram.workingCode)),
                ("draftCodeParameters", nameof(ShaderProgram.draftCodeParameters)),
                ("workingCodeParameters", nameof(ShaderProgram.workingCodeParameters)),
                ("presetId", nameof(ShaderProgram.presetId)),
                ("presetVersion", nameof(ShaderProgram.presetVersion)));
            Contract<ShaderParameter>(
                ("id", nameof(ShaderParameter.id)),
                ("name", nameof(ShaderParameter.name)),
                ("type", nameof(ShaderParameter.type)),
                ("valueType", nameof(ShaderParameter.valueType)),
                ("integerValues", nameof(ShaderParameter.integerValues)),
                ("floatValue", nameof(ShaderParameter.floatValue)),
                ("colorValue", nameof(ShaderParameter.colorValue)),
                ("vectorValue", nameof(ShaderParameter.vectorValue)),
                ("textureValue", nameof(ShaderParameter.textureValue)),
                ("textureArrayValue", nameof(ShaderParameter.textureArrayValue)),
                ("texture3DValue", nameof(ShaderParameter.texture3DValue)),
                ("textureSource", nameof(ShaderParameter.textureSource)),
                ("textureLayerId", nameof(ShaderParameter.textureLayerId)),
                ("gradientValue", nameof(ShaderParameter.gradientValue)),
                ("curveValue", nameof(ShaderParameter.curveValue)),
                ("transformValue", nameof(ShaderParameter.transformValue)),
                ("hasMinimum", nameof(ShaderParameter.hasMinimum)),
                ("hasMaximum", nameof(ShaderParameter.hasMaximum)),
                ("softMinimum", nameof(ShaderParameter.softMinimum)),
                ("softMaximum", nameof(ShaderParameter.softMaximum)),
                ("cyclicRange", nameof(ShaderParameter.cyclicRange)),
                ("pixelUnits", nameof(ShaderParameter.pixelUnits)),
                ("minimum", nameof(ShaderParameter.minimum)),
                ("maximum", nameof(ShaderParameter.maximum)),
                ("controls", nameof(ShaderParameter.controls)));
            Contract<ShaderParameterControl>(
                ("tooltip", nameof(ShaderParameterControl.tooltip)),
                ("label", nameof(ShaderParameterControl.label)),
                ("previewFunction", nameof(ShaderParameterControl.previewFunction)),
                ("previewParameters", nameof(ShaderParameterControl.previewParameters)),
                ("headers", nameof(ShaderParameterControl.headers)),
                ("helpBoxes", nameof(ShaderParameterControl.helpBoxes)),
                ("hidden", nameof(ShaderParameterControl.hidden)),
                ("seed", nameof(ShaderParameterControl.seed)),
                ("inGroup", nameof(ShaderParameterControl.inGroup)),
                ("groupId", nameof(ShaderParameterControl.groupId)),
                ("groupTitle", nameof(ShaderParameterControl.groupTitle)),
                ("groupHeaderParameter", nameof(ShaderParameterControl.groupHeaderParameter)),
                ("containers", nameof(ShaderParameterControl.containers)),
                ("type", nameof(ShaderParameterControl.type)),
                ("order", nameof(ShaderParameterControl.order)),
                ("hasMinimum", nameof(ShaderParameterControl.hasMinimum)),
                ("hasMaximum", nameof(ShaderParameterControl.hasMaximum)),
                ("softMinimum", nameof(ShaderParameterControl.softMinimum)),
                ("softMaximum", nameof(ShaderParameterControl.softMaximum)),
                ("cyclicRange", nameof(ShaderParameterControl.cyclicRange)),
                ("minimum", nameof(ShaderParameterControl.minimum)),
                ("maximum", nameof(ShaderParameterControl.maximum)),
                ("optionNames", nameof(ShaderParameterControl.optionNames)),
                ("optionValues", nameof(ShaderParameterControl.optionValues)),
                ("valueType", nameof(ShaderParameterControl.valueType)),
                ("rgba", nameof(ShaderParameterControl.rgba)),
                ("valueMinimum", nameof(ShaderParameterControl.valueMinimum)),
                ("valueMaximum", nameof(ShaderParameterControl.valueMaximum)),
                ("visibleIfParameter", nameof(ShaderParameterControl.visibleIfParameter)),
                ("visibleIfNotEqual", nameof(ShaderParameterControl.visibleIfNotEqual)),
                ("visibleIfValue", nameof(ShaderParameterControl.visibleIfValue)),
                ("enableIf", nameof(ShaderParameterControl.enableIf)));
            Contract<ShaderLayoutContainer>(
                ("kind", nameof(ShaderLayoutContainer.kind)),
                ("id", nameof(ShaderLayoutContainer.id)),
                ("title", nameof(ShaderLayoutContainer.title)),
                ("headerParameter", nameof(ShaderLayoutContainer.headerParameter)));
            Contract<ShaderEnableCondition>(
                ("parameter", nameof(ShaderEnableCondition.parameter)),
                ("notEqual", nameof(ShaderEnableCondition.notEqual)),
                ("value", nameof(ShaderEnableCondition.value)));
            return result;
        }
    }
}
