using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using System.Text;
using System.Security.Cryptography;
using System.Threading;
using System.Runtime.InteropServices;
using Unity.Mathematics;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    internal static class BrushPresetLibrary
    {
        internal const string Extension = "sebrush";
        private const int Magic = 0x42525348;
        private const int Version = 2;
        private const int MaxJsonBytes = 512 * 1024;
        private const int MaxTipPixels = 16 * 1024 * 1024;
        internal static string Folder => Path.GetFullPath(Path.Combine(WhimTexUserSettings.PresetsFolder, "Brushes"));

        [Serializable]
        internal sealed class Preset
        {
            public string presetId;
            [NonSerialized] internal string revision;
            public float size = 32f, hardness = .8f, spacing = .16f;
            public BrushMix mix = new BrushMix();
            public BrushDynamics dynamics = new BrushDynamics();
            public List<BrushParameterTextureReference> parameterTextures = new List<BrushParameterTextureReference>();
            public int width, height;
            public bool srgb;
            public FilterMode filter;
            public TextureWrapMode wrapU, wrapV;
        }

        internal static Preset Capture(PaintToolSettings settings)
        {
            var dynamics = JsonUtility.FromJson<BrushDynamics>(JsonUtility.ToJson(settings.dynamics));
            dynamics.tip = null;
            dynamics.Normalize();
            return new Preset { size = settings.brushSize, hardness = settings.brushHardness,
                spacing = settings.brushSpacing, dynamics = dynamics, mix = settings.mix?.Copy() ?? new BrushMix(),
                parameterTextures = BrushParameterTextureReference.Capture(settings.dynamics.hlslParameters) };
        }

        internal static string[] List()
        {
            var paths = new HashSet<string>(Application.platform == RuntimePlatform.WindowsEditor ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
            foreach (string path in PresetLibraryPaths.ProjectFiles(Extension)) paths.Add(PresetLibraryPaths.PhysicalPath(path));
            foreach (string path in PresetLibraryPaths.UserFiles(Folder, Extension)) paths.Add(Path.GetFullPath(path));
            string[] files = new string[paths.Count];
            paths.CopyTo(files);
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            return files;
        }

        internal static string MenuLabel(string path)
        {
            string label = LibraryPath(path);
            return label.Substring(0, label.Length - Path.GetExtension(path).Length);
        }

        internal static string LibraryPath(string path)
        {
            string label;
            if (PresetLibraryPaths.IsInside(path, Folder))
                label = "User/" + Path.GetRelativePath(Folder, path).Replace('\\', '/');
            else
            {
                string assetPath = PresetLibraryPaths.AssetPath(path);
                if (assetPath == null)
                    foreach (string candidate in PresetLibraryPaths.ProjectFiles(Extension))
                        if (string.Equals(PresetLibraryPaths.PhysicalPath(candidate), path,
                            Application.platform == RuntimePlatform.WindowsEditor ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
                        { assetPath = candidate; break; }
                label = "Project/" + (assetPath ?? Path.GetFileName(path));
            }
            return label;
        }

        private static string Digest(Stream file)
        {
            using var hash = SHA256.Create();
            return Convert.ToBase64String(hash.ComputeHash(file));
        }

        internal static string Revision(string path)
        {
            using var file = File.OpenRead(path);
            return Digest(file);
        }

        // Read only the header for identified presets. Older v2 files can be
        // recognized by their exact contents without modifying the user's files.
        internal static string Identity(string path)
        {
            using var file = File.OpenRead(path);
            using var zip = new GZipStream(file, CompressionMode.Decompress, true);
            using var reader = new BinaryReader(zip);
            string id = DiskHeader.Parse(ReadSettings(reader)).presetId;
            if (Guid.TryParseExact(id, "N", out var guid)) return guid.ToString("N");
            file.Position = 0;
            return Digest(file);
        }

        private sealed class DiskHeader
        {
            public string presetId { get; set; }
            public int width { get; set; }
            public int height { get; set; }
            public bool srgb { get; set; }

            internal static DiskHeader Parse(string text)
            {
                using var reader = new Newtonsoft.Json.JsonTextReader(new StringReader(text));
                return Newtonsoft.Json.JsonSerializer.Create().Deserialize<DiskHeader>(reader)
                    ?? throw new IOException("Missing brush settings.");
            }
        }

        internal static string TryIdentity(string path)
        {
            try { return Identity(path); }
            catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or
                Newtonsoft.Json.JsonException or ArgumentException) { return null; }
        }

        internal static void Save(string path, PaintToolSettings settings, bool overwrite)
        {
            SaveChecked(path, settings, overwrite && File.Exists(path) ? Revision(path) : null);
        }

        internal static Preset SaveChecked(string path, PaintToolSettings settings, string expectedRevision)
        {
            path = ValidateDestination(path);
            bool overwrite = expectedRevision != null;
            if (settings.MissingTip)
                throw new IOException("The brush tip is unavailable. Restore it or reset Tip before saving the preset.");
            Preset preset = Capture(settings);
            string previousId = overwrite ? TryIdentity(path) : null;
            preset.presetId = Guid.TryParseExact(previousId, "N", out var id) ? id.ToString("N") : Guid.NewGuid().ToString("N");
            byte[] pixels = CaptureTip(settings.dynamics.tip, preset);
            byte[] json = Encoding.UTF8.GetBytes(JsonUtility.ToJson(preset));
            if (json.Length > MaxJsonBytes) throw new IOException("Brush settings are too large.");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (var zip = new GZipStream(file, System.IO.Compression.CompressionLevel.Optimal))
                using (var writer = new BinaryWriter(zip))
                {
                    writer.Write(Magic); writer.Write(Version);
                    writer.Write(json.Length); writer.Write(json);
                    writer.Write(pixels.Length); writer.Write(pixels);
                }
                preset.revision = Revision(temporary);
                if (File.Exists(path))
                {
                    if (!overwrite) throw new IOException("A preset with this name already exists.");
                    if (Revision(path) != expectedRevision)
                        throw new IOException("The preset changed again. Review it before saving.");
                    File.Replace(temporary, path, path + ".bak");
                }
                else
                {
                    if (overwrite) throw new IOException("The preset was removed before it could be saved.");
                    File.Move(temporary, path);
                }
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
            PresetLibraryPaths.ImportSavedFile(path);
            return preset;
        }

        internal static string ValidateDestination(string path)
        {
            string full = PresetLibraryPaths.ValidateDestination(path, Folder, Extension);
            string root = PresetLibraryPaths.IsInside(full, Folder) ? Folder : Application.dataPath;
            if (ThroughLink(full, root)) throw new IOException("Cannot save brushes through a link.");
            return full;
        }

        // Callers supply a normalized path inside root. Do not follow linked ancestors.
        internal static bool ThroughLink(string path, string root)
        {
            for (string part = path; part != null && part.Length >= root.Length; part = Path.GetDirectoryName(part))
                if ((Directory.Exists(part) || File.Exists(part)) && (File.GetAttributes(part) & FileAttributes.ReparsePoint) != 0)
                    return true;
            return false;
        }

        internal sealed class UnsupportedVersionException : IOException
        {
            internal readonly int version;
            internal UnsupportedVersionException(int version)
                : base($"Unsupported brush preset version {version}. Expected version {Version}.") => this.version = version;
        }

        private static string ReadSettings(BinaryReader reader)
        {
            if (reader.ReadInt32() != Magic) throw new IOException("Unsupported brush preset format.");
            int version = reader.ReadInt32();
            if (version != Version) throw new UnsupportedVersionException(version);
            int jsonLength = reader.ReadInt32();
            if (jsonLength < 2 || jsonLength > MaxJsonBytes) throw new IOException("Invalid brush settings length.");
            return Encoding.UTF8.GetString(ReadExactly(reader, jsonLength));
        }

        [Serializable]
        private sealed class RecipeHeader { public BrushMix mix = new BrushMix(); }

        internal static BrushRecipe ReadRecipe(string path)
        {
            using var file = File.OpenRead(path);
            using var zip = new GZipStream(file, CompressionMode.Decompress);
            using var reader = new BinaryReader(zip);
            var header = JsonUtility.FromJson<RecipeHeader>(ReadSettings(reader));
            if (header == null) throw new IOException("Missing brush settings.");
            header.mix?.Normalize();
            return header.mix?.Recipe ?? BrushRecipe.Paint;
        }

        // Worker payload owns managed bytes only. All object creation and asset
        // lookups are deferred until the requesting row is still bound on the editor thread.
        internal sealed class Payload
        {
            internal string settings, revision;
            internal byte[] pixels;
            internal int previewWidth, previewHeight;
        }

        internal static Payload ReadPayload(string path, CancellationToken cancellation, bool trackRevision = false) =>
            ReadFile(path, cancellation, trackRevision, false);

        internal static Payload ReadPreviewPayload(string path, CancellationToken cancellation) =>
            ReadFile(path, cancellation, false, true);

        private static Payload ReadFile(string path, CancellationToken cancellation, bool trackRevision, bool preview)
        {
            cancellation.ThrowIfCancellationRequested();
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read,
                trackRevision ? FileShare.Read : FileShare.Read | FileShare.Delete);
            var data = new Payload();
            if (trackRevision)
            {
                data.revision = Digest(file);
                file.Position = 0;
            }
            using var zip = new GZipStream(file, CompressionMode.Decompress);
            using var reader = new BinaryReader(zip);
            data.settings = ReadSettings(reader);
            int bytes = reader.ReadInt32();
            var header = DiskHeader.Parse(data.settings);
            if (bytes != TipByteCount(header.width, header.height, header.srgb)) throw new IOException("Invalid brush tip length.");
            cancellation.ThrowIfCancellationRequested();
            int extent = Math.Max(header.width, header.height);
            if (preview && extent > 256)
            {
                // Four times the largest dab in the catalogue. Keep the source format,
                // including HDR, and never materialize a full-size tip on either thread.
                data.previewWidth = Math.Max(1, (header.width * 128 + extent / 2) / extent);
                data.previewHeight = Math.Max(1, (header.height * 128 + extent / 2) / extent);
                data.pixels = ReadThumbnail(zip, header, data.previewWidth, data.previewHeight, cancellation);
            }
            else
            {
                data.pixels = bytes == 0 ? Array.Empty<byte>() : new byte[bytes];
                ReadPixels(zip, data.pixels, bytes, cancellation);
            }
            if (zip.ReadByte() != -1) throw new IOException("Unexpected data after the brush preset.");
            return data;
        }

        private static void ReadPixels(Stream stream, byte[] pixels, int bytes, CancellationToken cancellation)
        {
            for (int offset = 0; offset < bytes;)
            {
                cancellation.ThrowIfCancellationRequested();
                int read = stream.Read(pixels, offset, Math.Min(65536, bytes - offset));
                if (read == 0) throw new EndOfStreamException("The brush preset is incomplete.");
                offset += read;
            }
        }

        // Stream whole scanlines through a bounded buffer. Sample the centres of
        // four quadrants per texel so a thin or patterned tip is not point sampled.
        private static byte[] ReadThumbnail(Stream stream, DiskHeader source, int width, int height, CancellationToken cancellation)
        {
            int stride = source.srgb ? 4 : 8;
            int rowBytes = source.width * stride, rows = 65536 / rowBytes;
            var block = new byte[rowBytes * rows];
            var pixels = new byte[width * height * stride];
            var first = new byte[rowBytes];
            int sample = 0;
            for (int y = 0; y < source.height; y += rows)
            {
                int count = Math.Min(rows, source.height - y);
                ReadPixels(stream, block, count * rowBytes, cancellation);
                while (sample < height * 2)
                {
                    // Round ties towards the centre to avoid sampling just one
                    // parity of a repeating pattern when reducing by a power of two.
                    int sy = ((2 * sample + 1) * source.height - sample % 2) / (4 * height);
                    if (sy >= y + count) break;
                    int offset = (sy - y) * rowBytes;
                    if (sample % 2 == 0)
                        Buffer.BlockCopy(block, offset, first, 0, rowBytes);
                    else
                        ReduceRow(first, block.AsSpan(offset, rowBytes), pixels.AsSpan(sample / 2 * width * stride, width * stride), stride);
                    sample++;
                }
            }
            return pixels;
        }

        private static void ReduceRow(ReadOnlySpan<byte> top, ReadOnlySpan<byte> bottom, Span<byte> row, int stride)
        {
            int src = top.Length / stride, dst = row.Length / stride;
            var u = MemoryMarshal.Cast<byte, half4>(top);
            var v = MemoryMarshal.Cast<byte, half4>(bottom);
            var hdr = MemoryMarshal.Cast<byte, half4>(row);
            for (int x = 0; x < dst; x++)
            {
                int a = (4 * x + 1) * src / (4 * dst);
                int b = ((4 * x + 3) * src - 1) / (4 * dst);
                if (stride == 4)
                {
                    for (int i = 0; i < 4; i++)
                        row[x*4+i] = (byte)((top[a*4+i] + top[b*4+i] + bottom[a*4+i] + bottom[b*4+i] + 2) / 4);
                }
                else
                {
                    // Flat areas, especially transparent margins, need no conversion.
                    var first = u[a];
                    hdr[x] = first.Equals(u[b]) && first.Equals(v[a]) && first.Equals(v[b]) ? first :
                        (half4)(((float4)first + (float4)u[b] + (float4)v[a] + (float4)v[b]) * .25f);
                }
            }
        }

        internal static Preset Load(string path, out Texture2D tip) =>
            Materialize(path, ReadPayload(path, default, true), out tip);

        internal static Preset Materialize(string path, Payload data, out Texture2D tip)
        {
            tip = null;
            Preset preset = JsonUtility.FromJson<Preset>(data.settings);
            if (preset == null || preset.dynamics == null) throw new IOException("Missing brush settings.");
            preset.revision = data.revision;
            if (!Guid.TryParseExact(preset.presetId, "N", out var guid)) preset.presetId = data.revision;
            else preset.presetId = guid.ToString("N");
            preset.mix ??= new BrushMix();
            preset.mix.Normalize();
            preset.dynamics.tip = null;
            preset.dynamics.Normalize();
            BrushParameterTextureReference.Restore(preset.dynamics.hlslParameters, preset.parameterTextures);
            preset.size = FiniteRange(preset.size, 1f, 4096f);
            preset.hardness = FiniteRange(preset.hardness, 0f, 1f);
            preset.spacing = FiniteRange(preset.spacing, DrawingLayerBehaviour.MinimumBrushSpacing, DrawingLayerBehaviour.MaximumBrushSpacing);
            byte[] raw = data.pixels;
            int bytes = raw.Length;
            if (data.previewWidth > 0)
            {
                TipByteCount(preset.width, preset.height, preset.srgb);
                preset.width = data.previewWidth;
                preset.height = data.previewHeight;
            }
            if (bytes != TipByteCount(preset.width, preset.height, preset.srgb)) throw new IOException("Invalid brush tip length.");
            if (bytes == 0)
            {
                if (preset.dynamics.source == BrushTipSource.HLSL && !BrushTipProgram.ReadDynamic(preset.dynamics.hlslCode))
                    throw new IOException("The preset is missing its baked brush tip.");
                return preset;
            }
            if (!Enum.IsDefined(typeof(FilterMode), preset.filter) || !Enum.IsDefined(typeof(TextureWrapMode), preset.wrapU) ||
                !Enum.IsDefined(typeof(TextureWrapMode), preset.wrapV)) throw new IOException("Invalid tip sampling settings.");
            try
            {
                tip = new Texture2D(preset.width, preset.height, preset.srgb ? TextureFormat.RGBA32 : TextureFormat.RGBAHalf, false, !preset.srgb)
                {
                    name = Path.GetFileNameWithoutExtension(path) + " Tip", hideFlags = HideFlags.HideAndDontSave,
                    filterMode = preset.filter, wrapModeU = preset.wrapU, wrapModeV = preset.wrapV
                };
                tip.LoadRawTextureData(raw);
                tip.Apply(false, true);
                return preset;
            }
            catch { if (tip != null) UnityEngine.Object.DestroyImmediate(tip); tip = null; throw; }
        }

        private static int TipByteCount(int width, int height, bool srgb)
        {
            if (width == 0 && height == 0) return 0;
            if (width < 1 || height < 1 || width > 8192 || height > 8192 || (long)width * height > MaxTipPixels)
                throw new IOException("Brush tips must be at most 8192 pixels per side and 16 megapixels in total.");
            return checked(width * height * (srgb ? 4 : 8));
        }

        private static byte[] ReadExactly(BinaryReader reader, int count)
        {
            byte[] data = reader.ReadBytes(count);
            if (data.Length != count) throw new EndOfStreamException("The brush preset is incomplete.");
            return data;
        }

        private static float FiniteRange(float value, float min, float max)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) throw new IOException("Nonfinite brush setting.");
            return Mathf.Clamp(value, min, max);
        }

        private static byte[] CaptureTip(Texture2D tip, Preset preset)
        {
            if (tip == null) return Array.Empty<byte>();
            preset.width = tip.width; preset.height = tip.height; preset.srgb = tip.isDataSRGB;
            TipByteCount(preset.width, preset.height, preset.srgb);
            preset.filter = tip.filterMode; preset.wrapU = tip.wrapModeU; preset.wrapV = tip.wrapModeV;
            RenderTexture previous = RenderTexture.active;
            bool previousSrgb = GL.sRGBWrite;
            RenderTexture target = ProfiledRenderTexture.GetTemporary(tip.width, tip.height, 0,
                preset.srgb ? RenderTextureFormat.ARGB32 : RenderTextureFormat.ARGBHalf,
                preset.srgb ? RenderTextureReadWrite.sRGB : RenderTextureReadWrite.Linear);
            Texture2D copy = null;
            try
            {
                GL.sRGBWrite = preset.srgb && QualitySettings.activeColorSpace == ColorSpace.Linear;
                Graphics.Blit(tip, target);
                copy = new Texture2D(tip.width, tip.height, preset.srgb ? TextureFormat.RGBA32 : TextureFormat.RGBAHalf, false, !preset.srgb)
                    { hideFlags = HideFlags.HideAndDontSave };
                RenderTexture.active = target;
                WhimTexProfiler.ReadPixels(copy, new Rect(0, 0, tip.width, tip.height), 0, 0, false);
                return copy.GetRawTextureData<byte>().ToArray();
            }
            finally
            {
                GL.sRGBWrite = previousSrgb;
                RenderTexture.active = previous;
                if (copy != null) UnityEngine.Object.DestroyImmediate(copy);
                ProfiledRenderTexture.ReleaseTemporary(target);
            }
        }
    }
}
