using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;

namespace DCFApixels.WhimTex
{
    internal static class FxOwnership
    {
        internal static string AllocateId(string layerId, string sourceId, int slot, HashSet<string> used)
        {
            using var hash = SHA256.Create();
            for (int salt = 0; ; salt++)
            {
                string key = layerId.Length + ":" + layerId + sourceId.Length + ":" + sourceId + ":" + slot + ":" + salt;
                var bytes = hash.ComputeHash(Encoding.UTF8.GetBytes(key));
                string id = BitConverter.ToString(bytes, 0, 16).Replace("-", "").ToLowerInvariant();
                if (used.Add(id)) return id;
            }
        }
    }

    public sealed partial class WhimTexDocument
    {
        // Repairs legacy native snapshots as well as direct list assignments. New authoring
        // paths already create an independent FX. No shader is compiled during this pass.
        private void NormalizeFxOwnership()
        {
            var owners = new HashSet<ShaderFX>();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var identities = new Dictionary<string, ShaderFX>(StringComparer.Ordinal);
            void Reserve(List<Layer> entries)
            {
                if (entries == null) return;
                foreach (var layer in entries)
                {
                    if (layer == null) continue;
                    if (layer.fx != null) foreach (var fx in layer.fx) if (fx != null)
                    {
                        if (identities.TryGetValue(fx.Id, out var other) && other != fx)
                            throw new WhimTexDocumentException("Different FX instances have the same persistent id: " + fx.Id);
                        identities[fx.Id] = fx; ids.Add(fx.Id);
                    }
                    Reserve(layer.children);
                }
            }
            void Visit(List<Layer> entries)
            {
                if (entries == null) return;
                foreach (var layer in entries)
                {
                    if (layer == null) continue;
                    if (layer.fx != null) for (int i = 0; i < layer.fx.Count; i++)
                    {
                        var fx = layer.fx[i];
                        if (fx == null || AssetDatabase.Contains(fx)) continue;
                        bool first = owners.Add(fx);
                        if (!first || fx.EmbeddedOwner != null && fx.EmbeddedOwner != this)
                        {
                            var copy = fx.CloneForOwnership(this, FxOwnership.AllocateId(layer.Id, fx.Id, i, ids));
                            layer.fx[i] = copy;
                            AdoptAgentShaderFX(copy, null);
                        }
                        else
                        {
                            fx.RestoreDocumentOwner(this);
                            AdoptAgentShaderFX(fx, null);
                        }
                    }
                    Visit(layer.children);
                }
            }
            Reserve(layers); Visit(layers);
        }
    }
}
