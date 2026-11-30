using System;
using System.Collections.Generic;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    // Current document facade. All persisted values use explicit streaming records.
    internal static class WhimTexDocumentSerializer
    {
        public static byte[] Serialize(object root, WhimTexDocumentContainer container)
        {
            if (root is WhimTexDocument document)
                return WhimTexDocumentJson.SerializeStorage(document, container);
            throw new WhimTexDocumentException("Only documents can be written through this facade.");
        }

        public static ModelReadResult Deserialize(byte[] bytes, WhimTexDocumentContainer container, Type expectedType,
            string sourcePath = null, bool deferDrawingTextures = false)
        {
            if (expectedType != typeof(WhimTexDocument))
                throw new WhimTexDocumentException("Only current document records are supported.");
            return WhimTexDocumentJson.DeserializeStorage(bytes, container, sourcePath, deferDrawingTextures);
        }

        internal sealed class ModelReadResult
        {
            internal object Model { get; }
            internal IReadOnlyList<string> SkippedFields { get; }
            internal IReadOnlyList<string> MissingTypes { get; }
            internal IReadOnlyList<string> UnresolvedReferences { get; }

            internal ModelReadResult(object model, List<string> skippedFields, List<string> missingTypes,
                List<string> unresolvedReferences)
            {
                Model = model;
                SkippedFields = Array.AsReadOnly(skippedFields.ToArray());
                MissingTypes = Array.AsReadOnly(missingTypes.ToArray());
                UnresolvedReferences = Array.AsReadOnly(unresolvedReferences.ToArray());
            }
        }

        internal static byte[] EncodeTexture(Texture2D texture, WhimTexDocumentContainer container, int index)
            => texture == null ? null : TextureStorageRecord.Capture(texture, container, index).Encode();

        internal static Texture2D DecodeTexture(byte[] metadata, WhimTexDocumentContainer container,
            string sourcePath, DrawingLayerBehaviour deferredOwner)
            => metadata == null ? null : TextureStorageRecord.Decode(metadata).Load(container, sourcePath, deferredOwner);
    }
}
