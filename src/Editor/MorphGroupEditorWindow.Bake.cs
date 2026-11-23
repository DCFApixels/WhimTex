using System;
using UnityEditor;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    internal sealed partial class MorphGroupEditorWindow
    {
        private void BakeSelectedMap()
        {
            if (modelDirty || !IsRaster || from == null || to == null) return;
            var sourceDocument = document;
            var first = from;
            var second = to;
            string path = EditorUtility.SaveFilePanelInProject("Bake Morph Map", "Morph-" + morph.interpolation, "exr",
                "Save the selected transition’s motion map for WhimTex/Sprites/Baked Morph.");
            if (string.IsNullOrEmpty(path) || modelDirty || sourceDocument != document || first != from || second != to) return;
            RenderTexture keyA = null, keyB = null;
            Texture2D map = null;
            try
            {
                double time = timelineVisible ? document.PreviewTime : starts[pairs.index] + .5 * (transition?.duration ?? 1f);
                using (document.EvaluateAtTime(time))
                {
                    keyA = document.RenderMorphEndpoint(group, from, document.width, document.height);
                    keyB = document.RenderMorphEndpoint(group, to, document.width, document.height);
                }
                map = MorphRasterRenderer.BakeMap(keyA, keyB, morph, transition);
                SaveBakedMap(map, path);
                EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<Texture2D>(path));
            }
            catch (Exception error)
            {
                EditorUtility.DisplayDialog("Bake Morph Map", error.Message, "OK");
            }
            finally
            {
                if (map != null) DestroyImmediate(map);
                if (keyB != null) ProfiledRenderTexture.ReleaseTemporary(keyB);
                if (keyA != null) ProfiledRenderTexture.ReleaseTemporary(keyA);
            }
        }

        internal static void SaveBakedMap(Texture2D map, string path)
        {
            byte[] bytes = map.EncodeToEXR(Texture2D.EXRFlags.CompressZIP);
            WhimTexDocumentContainer.WriteStaged(path, stream => stream.Write(bytes, 0, bytes.Length));
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("Unity could not import the morph map at " + path);
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = false;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = false;
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            var platform = importer.GetDefaultPlatformTextureSettings();
            platform.maxTextureSize = Mathf.Max(32, Mathf.NextPowerOfTwo(Mathf.Max(map.width, map.height)));
            platform.format = TextureImporterFormat.RGBAHalf;
            importer.SetPlatformTextureSettings(platform);
            importer.SaveAndReimport();
        }
    }
}
