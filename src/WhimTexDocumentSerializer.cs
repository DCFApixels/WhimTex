using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    /// <summary>
    /// Routes current document and texture writes through typed streaming records.
    /// The tagged reader is retained only for legacy texture/comment data and migrations.
    /// Its field-name/type tables describe the historical format, never new writes.
    /// </summary>
    internal static class WhimTexDocumentSerializer
    {
        // Auxiliary tagged records (comments/texture descriptors), not documentVersion.
        private const int FormatVersion = 1;

        private const byte TagNull = 0;
        private const byte TagBool = 1;
        private const byte TagByte = 2;
        private const byte TagSByte = 3;
        private const byte TagShort = 4;
        private const byte TagUShort = 5;
        private const byte TagInt = 6;
        private const byte TagUInt = 7;
        private const byte TagLong = 8;
        private const byte TagULong = 9;
        private const byte TagFloat = 10;
        private const byte TagDouble = 11;
        private const byte TagChar = 12;
        private const byte TagString = 13;
        private const byte TagEnum = 14;
        private const byte TagVector2 = 15;
        private const byte TagVector3 = 16;
        private const byte TagVector4 = 17;
        private const byte TagVector2Int = 18;
        private const byte TagVector3Int = 19;
        private const byte TagQuaternion = 20;
        private const byte TagColor = 21;
        private const byte TagColor32 = 22;
        private const byte TagRect = 23;
        private const byte TagRectInt = 24;
        private const byte TagBounds = 25;
        private const byte TagCurve = 26;
        private const byte TagReference = 27;
        private const byte TagTexture = 28;
        private const byte TagObject = 29;
        private const byte TagList = 30;
        private const byte TagObjectRef = 31;
        // Coverage masks are a single bounded blob, not a million graph values.
        private const byte TagBytes = 32;
        // A source string stored once per container, independent of graph/module identity.
        private const byte TagShaderSource = 33;
        private const string ShaderSourceBlockPrefix = "shader-source:sha256:";
        private const int MaxByteArrayLength = 64 * 1024 * 1024;

        /// <summary>Derived or transient state: rebuilt from the rest of the document, never stored.</summary>
        private static readonly HashSet<string> SkippedFields = new HashSet<string>(StringComparer.Ordinal)
        {
            "transformCache",
            "outputTexture", "documentLoadWarning", "documentBinding", "outputSrgb"
        };

        private static readonly Dictionary<string, Type> KnownTypes = new Dictionary<string, Type>(StringComparer.Ordinal);
        private static readonly Dictionary<Type, FieldInfo[]> CachedFields = new Dictionary<Type, FieldInfo[]>();

        public static byte[] Serialize(object root, WhimTexDocumentContainer container)
        {
            if (root is WhimTexDocument versionedDocument)
                return WhimTexDocumentJson.SerializeStorage(versionedDocument, container);
            throw new WhimTexDocumentException("Only documents can be written through this facade; use a typed storage contract for " +
                (root?.GetType().FullName ?? "null") + ".");
        }

        public static ModelReadResult Deserialize(byte[] bytes, WhimTexDocumentContainer container, Type expectedType,
            string sourcePath = null, bool deferDrawingTextures = false)
        {
            if (expectedType == typeof(WhimTexDocument))
                return WhimTexDocumentJson.DeserializeStorage(bytes, container, sourcePath, deferDrawingTextures);
            using var stream = new MemoryStream(bytes, false);
            using var reader = new BinaryReader(stream, System.Text.Encoding.UTF8, true);
            int version = reader.ReadInt32();
            if (version != FormatVersion)
                throw new WhimTexDocumentException("Unsupported document payload version: " + version + ".");
            var context = new Reader(reader, container, sourcePath, deferDrawingTextures);
            try
            {
                object result = context.Read(expectedType);
                if (result != null && expectedType != null && !expectedType.IsInstanceOfType(result))
                    throw new WhimTexDocumentException("Unexpected document root type.");
                if (stream.Position != stream.Length) throw new WhimTexDocumentException("Unexpected trailing model data.");
                if (result is WhimTexDocument document)
                {
                    document.ReadCommentsBlock(container);
                    WhimTexDocumentJson.ValidateStoredShaderPrograms(document);
                }
                return context.Result(result);
            }
            catch (OperationCanceledException)
            {
                context.ReleaseCreatedObjects();
                throw;
            }
            catch (Exception error)
            {
                context.ReleaseCreatedObjects();
                throw new WhimTexDocumentException("Cannot read the document model: " + error.Message, error);
            }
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
        {
            return texture==null ? new[]{TagNull} : TextureStorageRecord.Capture(texture,container,index).Encode();
        }

        internal static Texture2D DecodeTexture(byte[] metadata, WhimTexDocumentContainer container,
            string sourcePath, DrawingLayerBehaviour deferredOwner)
        {
            if(TextureStorageRecord.IsRecord(metadata))
                return TextureStorageRecord.Decode(metadata).Load(container,sourcePath,deferredOwner);
            using var stream = new MemoryStream(metadata, false);
            using var binary = new BinaryReader(stream);
            var reader = new Reader(binary, container, sourcePath, deferredOwner != null);
            try
            {
                var texture = (Texture2D)(deferredOwner != null
                    ? reader.ReadDeferredDrawingTexture(deferredOwner) : reader.Read(typeof(Texture2D)));
                if (stream.Position != stream.Length) throw new WhimTexDocumentException("Trailing texture metadata.");
                return texture;
            }
            catch { reader.ReleaseCreatedObjects(); throw; }
        }

        // --- fields ---

        private static FieldInfo[] Fields(Type type)
        {
            lock (CachedFields) if (CachedFields.TryGetValue(type, out FieldInfo[] cached)) return cached;
            var fields = new List<FieldInfo>();
            for (Type current = type; current != null && current != typeof(object); current = current.BaseType)
            {
                string space = current.Namespace ?? string.Empty;
                if (space.StartsWith("UnityEngine", StringComparison.Ordinal) || space.StartsWith("UnityEditor", StringComparison.Ordinal))
                    break;
                foreach (FieldInfo field in current.GetFields(BindingFlags.Instance | BindingFlags.Public |
                                                             BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (field.IsStatic || field.IsInitOnly || field.IsNotSerialized) continue;
                    // [SerializeReference] alone is enough for a private field: Unity serializes those too,
                    // and the whole layer behaviour polymorphism relies on it.
                    if (!field.IsPublic && field.GetCustomAttribute<SerializeField>() == null &&
                        field.GetCustomAttribute<SerializeReference>() == null) continue;
                    if (SkippedFields.Contains(field.Name) || ShaderProgramStorage.IsTransientField(field.Name)) continue;
                    if (field.DeclaringType == typeof(WhimTexDocument) && field.Name == "comments") continue;
                    fields.Add(field);
                }
            }
            FieldInfo[] result = fields.ToArray();
            lock (CachedFields) CachedFields[type] = result;
            return result;
        }

        /// <summary>Unity types are never walked by reflection: each one needs an explicit handler.</summary>
        private static bool IsUnityType(Type type)
        {
            string space = type.Namespace ?? string.Empty;
            return space.StartsWith("UnityEngine", StringComparison.Ordinal) || space.StartsWith("UnityEditor", StringComparison.Ordinal);
        }

        // --- canonical file names and diagnostics ---

        private static readonly Dictionary<Type, Dictionary<string, FieldInfo>> FieldNames =
            new Dictionary<Type, Dictionary<string, FieldInfo>>();
        /// <summary>Current serialized field names, without previous-name aliases.</summary>
        private static Dictionary<string, FieldInfo> FieldNameMap(Type type)
        {
            lock (FieldNames)
            {
                if (FieldNames.TryGetValue(type, out Dictionary<string, FieldInfo> cached)) return cached;
            }
            var map = new Dictionary<string, FieldInfo>(StringComparer.Ordinal);
            foreach (FieldInfo field in Fields(type))
            {
                if (!map.ContainsKey(field.Name)) map[field.Name] = field;
            }
            lock (FieldNames) FieldNames[type] = map;
            return map;
        }

        /// <summary>
        /// Returns null for an unavailable type. Missing extension behaviours are reported so
        /// a document can be inspected without silently authorizing loss on the next save.
        /// </summary>
        private static Type ResolveType(string name)
        {
            lock (KnownTypes) if (KnownTypes.TryGetValue(name, out Type known)) return known;
            Type resolved = typeof(WhimTexDocumentSerializer).Assembly.GetType(name);
            if (resolved == null)
                foreach (Assembly assembly in GetLoadedAssemblies())
                {
                    resolved = assembly.GetType(name);
                    if (resolved != null) break;
                }
            if (resolved == null) return null;
            lock (KnownTypes) KnownTypes[name] = resolved;
            return resolved;
        }

        // UnityEngine.Assemblies was added after the first Unity 6 releases. Keep the
        // compatibility path isolated here so the serializer compiles on 6000.0/6000.3
        // while newer editors avoid the AppDomain API (which Unity warns about).
        private static IEnumerable<Assembly> GetLoadedAssemblies()
        {
#if UNITY_6000_7_OR_NEWER
            return UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies();
#else
            return AppDomain.CurrentDomain.GetAssemblies();
#endif
        }

        internal readonly struct DeferredTextureInfo
        {
            internal readonly string sourcePath, block;
            internal readonly long sourceLength, sourceWriteTicksUtc;
            internal readonly int width, height, mipCount;
            internal readonly TextureFormat format;
            internal readonly bool linear;

            internal DeferredTextureInfo(string sourcePath, string block, int width, int height,
                TextureFormat format, int mipCount, bool linear, long sourceLength, long sourceWriteTicksUtc)
            {
                this.sourcePath = sourcePath;
                this.block = block;
                this.sourceLength = sourceLength;
                this.sourceWriteTicksUtc = sourceWriteTicksUtc;
                this.width = width;
                this.height = height;
                this.format = format;
                this.mipCount = mipCount;
                this.linear = linear;
            }
        }

        internal static Texture2D MaterializeDeferredTexture(DeferredTextureInfo info)
        {
            var file = new FileInfo(info.sourcePath);
            if (!file.Exists || file.Length != info.sourceLength || file.LastWriteTimeUtc.Ticks != info.sourceWriteTicksUtc)
                throw new WhimTexDocumentException("The TIFF changed after opening; reopen the document before using its deferred Drawing pixels.");
            using var container = WhimTexTiffCarrier.OpenContainer(info.sourcePath);
            long length = container.LengthOf(info.block);
            long total = 0;
            WhimTexDocumentLimits.CheckTexture(length, ref total, "Deferred Drawing block '" + info.block + "'");
            if (WhimTexDocumentLimits.ExpectedBytes(info.width, info.height, info.format, info.mipCount, info.linear) != length)
                throw new WhimTexDocumentException("Embedded texture byte count does not match its dimensions.");
            byte[] raw = container.Get(info.block);
            var texture = new Texture2D(info.width, info.height, info.format, info.mipCount, info.linear)
            {
                hideFlags = HideFlags.HideAndDontSave
            };
            try
            {
                if (texture.GetRawTextureData<byte>().Length != raw.Length)
                    throw new WhimTexDocumentException("Embedded texture byte count does not match its dimensions.");
                texture.LoadRawTextureData(raw);
                texture.Apply(false, false);
                string sampling = info.block + ":sampling";
                if (container.LengthOf(sampling) == 24)
                {

                    using var stream = new MemoryStream(container.Get(sampling), false);
                    using var settings = new BinaryReader(stream);
                    texture.filterMode = (FilterMode)settings.ReadInt32();
                    texture.wrapModeU = (TextureWrapMode)settings.ReadInt32();
                    texture.wrapModeV = (TextureWrapMode)settings.ReadInt32();
                    texture.wrapModeW = (TextureWrapMode)settings.ReadInt32();
                    texture.anisoLevel = settings.ReadInt32();
                    texture.mipMapBias = settings.ReadSingle();
                }
                else throw new WhimTexDocumentException("Invalid texture sampling settings.");
                return texture;
            }
            catch
            {
                UnityEngine.Object.DestroyImmediate(texture);
                throw;
            }
        }

        // --- reader ---

        private sealed class Reader : IWhimTexDocumentReader
        {
            private readonly List<string> _skippedFields = new List<string>();
            private readonly HashSet<string> _skippedFieldNames = new HashSet<string>(StringComparer.Ordinal);
            private readonly List<string> _missingTypes = new List<string>();
            private readonly HashSet<string> _missingTypeNames = new HashSet<string>(StringComparer.Ordinal);
            private readonly List<string> _unresolvedReferences = new List<string>();

            internal ModelReadResult Result(object model) => new ModelReadResult(model,
                _skippedFields, _missingTypes, _unresolvedReferences);

            private void RecordSkippedField(Type type, string name)
            {
                string label = type.Name + "." + name;
                if (_skippedFieldNames.Add(label)) _skippedFields.Add(label);
            }

            private Type ResolveReadType(string name)
            {
                Type type = ResolveType(name);
                if (type == null && _missingTypeNames.Add(name)) _missingTypes.Add(name);
                return type;
            }

            private readonly BinaryReader _reader;
            private readonly WhimTexDocumentContainer _container;
            private readonly string _sourcePath;
            private readonly bool _deferDrawingTextures;
            private readonly List<object> _objects = new List<object>();
            private int _depth, _values;
            private long _textureBytes;
            private const int MaxValues = 1000000;
            private readonly Dictionary<string, string> _shaderSources = new Dictionary<string, string>(StringComparer.Ordinal);
            private long _shaderSourceBytes;

            private sealed class DeferredTextureReference
            {
                private readonly DrawingLayerBehaviour _owner;
                internal DeferredTextureReference(DrawingLayerBehaviour owner) { _owner = owner; }
                internal Texture2D Resolve() => _owner.StoredTexture;
            }

            public void ReleaseCreatedObjects()
            {
                for (int i = _objects.Count - 1; i >= 0; i--)
                    if (_objects[i] is UnityEngine.Object value && value != null && !UnityEditor.AssetDatabase.Contains(value))
                        UnityEngine.Object.DestroyImmediate(value);
            }

            private string ReadText()
            {
                uint length = 0;
                for (int shift = 0; shift <= 28; shift += 7)
                {
                    byte part = _reader.ReadByte();
                    if (shift == 28 && part > 7) throw new WhimTexDocumentException("Invalid string length.");
                    length |= (uint)(part & 127) << shift;
                    if ((part & 128) != 0) continue;
                    if (length > 1024 * 1024 || length > _reader.BaseStream.Length - _reader.BaseStream.Position)
                        throw new WhimTexDocumentException("Document string exceeds safety limits.");
                    return System.Text.Encoding.UTF8.GetString(_reader.ReadBytes((int)length));
                }
                throw new WhimTexDocumentException("Invalid string length.");
            }

            public Reader(BinaryReader reader, WhimTexDocumentContainer container, string sourcePath, bool deferDrawingTextures)
            {
                _reader = reader;
                _container = container;
                _sourcePath = sourcePath;
                _deferDrawingTextures = deferDrawingTextures && !string.IsNullOrEmpty(sourcePath);
            }

            public object Read(Type declared)
            {
                if (++_values > MaxValues || ++_depth > 128) throw new WhimTexDocumentException("Document graph exceeds safety limits.");
                try { return ReadTagged(_reader.ReadByte(), declared); }
                finally { _depth--; }
            }

            private int ReadCount(int maximum, int minimumBytes)
            {
                int count = _reader.ReadInt32();
                if (count < 0 || count > maximum || (long)count * minimumBytes > _reader.BaseStream.Length - _reader.BaseStream.Position)
                    throw new WhimTexDocumentException("Invalid collection length in the document.");
                return count;
            }

            private object ReadTagged(byte tag, Type declared)
            {
                switch (tag)
                {
                    case TagNull: return null;
                    case TagBool: return _reader.ReadBoolean();
                    case TagByte: return _reader.ReadByte();
                    case TagSByte: return _reader.ReadSByte();
                    case TagShort: return _reader.ReadInt16();
                    case TagUShort: return _reader.ReadUInt16();
                    case TagInt: return _reader.ReadInt32();
                    case TagUInt: return _reader.ReadUInt32();
                    case TagLong: return _reader.ReadInt64();
                    case TagULong: return _reader.ReadUInt64();
                    case TagFloat: return _reader.ReadSingle();
                    case TagDouble: return _reader.ReadDouble();
                    case TagChar: return _reader.ReadChar();
                    case TagString: return ReadText();
                    case TagShaderSource: return ReadShaderSource(declared);
                    case TagBytes: return _reader.ReadBytes(ReadCount(MaxByteArrayLength, 1));
                    case TagVector2: return new Vector2(_reader.ReadSingle(), _reader.ReadSingle());
                    case TagVector3: return new Vector3(_reader.ReadSingle(), _reader.ReadSingle(), _reader.ReadSingle());
                    case TagVector4: return new Vector4(_reader.ReadSingle(), _reader.ReadSingle(), _reader.ReadSingle(), _reader.ReadSingle());
                    case TagVector2Int: return new Vector2Int(_reader.ReadInt32(), _reader.ReadInt32());
                    case TagVector3Int: return new Vector3Int(_reader.ReadInt32(), _reader.ReadInt32(), _reader.ReadInt32());
                    case TagQuaternion: return new Quaternion(_reader.ReadSingle(), _reader.ReadSingle(), _reader.ReadSingle(), _reader.ReadSingle());
                    case TagColor: return new Color(_reader.ReadSingle(), _reader.ReadSingle(), _reader.ReadSingle(), _reader.ReadSingle());
                    case TagColor32: return new Color32(_reader.ReadByte(), _reader.ReadByte(), _reader.ReadByte(), _reader.ReadByte());
                    case TagRect: return new Rect(_reader.ReadSingle(), _reader.ReadSingle(), _reader.ReadSingle(), _reader.ReadSingle());
                    case TagRectInt: return new RectInt(_reader.ReadInt32(), _reader.ReadInt32(), _reader.ReadInt32(), _reader.ReadInt32());
                    case TagBounds: return new Bounds(new Vector3(_reader.ReadSingle(), _reader.ReadSingle(), _reader.ReadSingle()),
                        new Vector3(_reader.ReadSingle(), _reader.ReadSingle(), _reader.ReadSingle()));
                    case TagCurve: return ReadCurve();
                    case TagReference:
                        if (declared == typeof(ShaderFX)) throw new WhimTexDocumentException(ShaderFX.HlslOnlyMessage);
                        return ReadReference();
                    case TagTexture: return ReadTexture();
                    case TagEnum: return ReadEnum(declared);
                    case TagList: return ReadList(declared);
                    case TagObject: return ReadObjectValue(declared);
                    case TagObjectRef:
                        int id = _reader.ReadInt32();
                        if (id < 0 || id >= _objects.Count) throw new WhimTexDocumentException("Invalid object reference " + id + " in the document.");
                        return _objects[id] is DeferredTextureReference deferred ? deferred.Resolve() : _objects[id];
                    default: throw new WhimTexDocumentException("Unknown value tag " + tag + " in the document.");
                }
            }

            private string ReadShaderSource(Type declared)
            {
                if (declared != null && declared != typeof(string))
                    throw new WhimTexDocumentException("A shader source block must decode to a string.");
                string block = ReadText();
                if (!block.StartsWith(ShaderSourceBlockPrefix, StringComparison.Ordinal) || block.Length != ShaderSourceBlockPrefix.Length + 64)
                    throw new WhimTexDocumentException("Invalid shader source block name.");
                for (int i = ShaderSourceBlockPrefix.Length; i < block.Length; i++)
                    if (!(block[i] >= '0' && block[i] <= '9' || block[i] >= 'a' && block[i] <= 'f'))
                        throw new WhimTexDocumentException("Invalid shader source block digest.");
                if (_shaderSources.TryGetValue(block, out string code)) return code;
                long length = _container.LengthOf(block);
                if (length < 0 || length > ShaderGraphSources.MaximumSourceBytes || length > ShaderGraphSources.MaximumArchiveBytes - _shaderSourceBytes)
                    throw new WhimTexDocumentException("Shader source blocks exceed the 8 MiB per-file or 32 MiB shared-table limit.");
                byte[] bytes = _container.Get(block);
                if (bytes.LongLength != length || block != ShaderSourceBlockPrefix + ShaderGraphSources.Digest(bytes))
                    throw new WhimTexDocumentException("Shader source block content does not match its digest.");
                code = ShaderGraphSources.Utf8.GetString(bytes);
                _shaderSources.Add(block, code);
                _shaderSourceBytes += length;
                return code;
            }

            private object ReadCurve()
            {
                var curve = new AnimationCurve
                {
                    preWrapMode = ParseEnum<WrapMode>(ReadText()),
                    postWrapMode = ParseEnum<WrapMode>(ReadText())
                };
                int count = ReadCount(65536, 28);
                var keys = new Keyframe[count];
                for (int i = 0; i < count; i++)
                    keys[i] = new Keyframe(_reader.ReadSingle(), _reader.ReadSingle(), _reader.ReadSingle(),
                        _reader.ReadSingle(), _reader.ReadSingle(), _reader.ReadSingle())
                    { weightedMode = (WeightedMode)_reader.ReadInt32() };
                curve.keys = keys;
                return curve;
            }

            private object ReadEnum(Type declared)
            {
                string typeName = ReadText();
                string name = ReadText();
                long number = _reader.ReadInt64();
                if (declared == null) return null;
                Type type = ResolveReadType(typeName);
                if (type == null) return null;
                if (!type.IsEnum) throw new WhimTexDocumentException("Invalid enum type: " + typeName);
                if (type == typeof(BlendMode))
                {
                    if (!Enum.IsDefined(type, name))
                        throw new WhimTexDocumentException("Unsupported blend mode: " + name + ". This document requires a matching editor version.");
                    return Enum.Parse(type, name);
                }
                if (type == typeof(GradientLayerBehaviour.GradientType) || type == typeof(VectorFillMode))
                {
                    if (!Enum.IsDefined(type, name))
                        throw new WhimTexDocumentException("Unsupported gradient type: " + name + ". This document requires a matching editor version.");
                    return Enum.Parse(type, name);
                }
                if (type == typeof(NoiseLayerBehaviour.OutputEncoding) ||
                    type == typeof(NormalMapLayerBehaviour.InputSpace) || type == typeof(NormalMapLayerBehaviour.OutputEncoding))
                {
                    if (Array.IndexOf(Enum.GetNames(type), name) < 0)
                        throw new WhimTexDocumentException("Unsupported color encoding: " + name + ". This document requires a matching editor version.");
                    return Enum.Parse(type, name);
                }
                return Enum.IsDefined(type, name) ? Enum.Parse(type, name) : Enum.ToObject(type, number);
            }

            private object ReadReference()
            {
                string guid = ReadText();
                long localId = _reader.ReadInt64();
                if (string.IsNullOrEmpty(guid) && localId == 0) return null;
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                if (string.IsNullOrEmpty(path)) { _unresolvedReferences.Add(guid + ":" + localId); return null; }
                if (localId == 0)
                {
                    var main = UnityEditor.AssetDatabase.LoadMainAssetAtPath(path);
                    if (main != null) return main;
                    foreach (var asset in UnityEditor.AssetDatabase.LoadAllAssetsAtPath(path)) return asset;
                    _unresolvedReferences.Add(guid + ":" + localId);
                    return null;
                }
                foreach (var asset in UnityEditor.AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    UnityEditor.AssetDatabase.TryGetGUIDAndLocalFileIdentifier(asset, out string _, out long id);
                    if (id == localId) return asset;
                }
                _unresolvedReferences.Add(guid + ":" + localId);
                return null;
            }

            private object ReadTexture()
            {
                int width = _reader.ReadInt32();
                int height = _reader.ReadInt32();
                string formatName = ReadText();
                int mipCount = _reader.ReadInt32();
                bool linear = _reader.ReadBoolean();
                string block = ReadText();
                if (width <= 0 || height <= 0 || width > 16384 || height > 16384 || mipCount < 1 ||
                    mipCount > 1 + (int)Math.Floor(Math.Log(Math.Max(width, height), 2)))
                    throw new WhimTexDocumentException("Invalid embedded texture dimensions.");
                long length = _container.LengthOf(block);
                WhimTexDocumentLimits.CheckTexture(length, ref _textureBytes, "Drawing block '" + block + "'");
                if (!Enum.TryParse(formatName, out TextureFormat format) || !Enum.IsDefined(typeof(TextureFormat), format))
                    throw new WhimTexDocumentException("Invalid embedded texture format.");
                if (WhimTexDocumentLimits.ExpectedBytes(width, height, format, mipCount, linear) != length)
                    throw new WhimTexDocumentException("Embedded texture byte count does not match its dimensions.");
                // Do not prefetch neighbouring Drawing blocks here. Opening a document only needs
                // the block currently being materialized; prefetching four blocks keeps all of their
                // decompressed byte arrays alive next to the Texture2D objects and can briefly double
                // memory for large documents. The container remains lazy, so reading one block at a
                // time lets each temporary byte array be released immediately after Apply().
                WhimTexDocumentOperation.Report("Reading and verifying Drawing pixels", .25f);
                byte[] raw = _container.Get(block);
                var texture = new Texture2D(width, height, format, mipCount, linear) { hideFlags = HideFlags.HideAndDontSave };
                _objects.Add(texture);
                if (texture.GetRawTextureData<byte>().Length != raw.Length)
                    throw new WhimTexDocumentException("Embedded texture byte count does not match its dimensions.");
                texture.LoadRawTextureData(raw);
                texture.Apply(false, false);
                string sampling = block + ":sampling";
                if (_container.LengthOf(sampling) == 24)
                {

                    using var stream = new MemoryStream(_container.Get(sampling), false);
                    using var settings = new BinaryReader(stream);
                    texture.filterMode = (FilterMode)settings.ReadInt32();
                    texture.wrapModeU = (TextureWrapMode)settings.ReadInt32();
                    texture.wrapModeV = (TextureWrapMode)settings.ReadInt32();
                    texture.wrapModeW = (TextureWrapMode)settings.ReadInt32();
                    texture.anisoLevel = settings.ReadInt32(); texture.mipMapBias = settings.ReadSingle();
                }
                else throw new WhimTexDocumentException("Invalid texture sampling settings.");
                // The texture owns the pixels now, so the inflated copy can be collected.
                _container.Remove(block);
                return texture;
            }

            internal object ReadDeferredDrawingTexture(DrawingLayerBehaviour drawing)
            {
                byte tag = _reader.ReadByte();
                if (tag == TagNull) return null;
                if (tag != TagTexture)
                    return ReadTagged(tag, typeof(Texture2D));

                int width = _reader.ReadInt32();
                int height = _reader.ReadInt32();
                string formatName = ReadText();
                int mipCount = _reader.ReadInt32();
                bool linear = _reader.ReadBoolean();
                string block = ReadText();
                if (width <= 0 || height <= 0 || width > 16384 || height > 16384 || mipCount < 1 ||
                    mipCount > 1 + (int)Math.Floor(Math.Log(Math.Max(width, height), 2)))
                    throw new WhimTexDocumentException("Invalid embedded texture dimensions.");
                long length = _container.LengthOf(block);
                WhimTexDocumentLimits.CheckTexture(length, ref _textureBytes, "Drawing block '" + block + "'");
                if (!Enum.TryParse(formatName, out TextureFormat format) || !Enum.IsDefined(typeof(TextureFormat), format))
                    throw new WhimTexDocumentException("Invalid embedded texture format.");
                if (WhimTexDocumentLimits.ExpectedBytes(width, height, format, mipCount, linear) != length)
                    throw new WhimTexDocumentException("Embedded texture byte count does not match its dimensions.");
                var file = new FileInfo(_sourcePath);
                if (!file.Exists)
                    throw new WhimTexDocumentException("The TIFF disappeared while loading its Drawing metadata.");
                if (_container.LengthOf(block + ":sampling") != 24)
                    throw new WhimTexDocumentException("Invalid texture sampling settings.");
                drawing.SetDeferredTexture(new DeferredTextureInfo(_sourcePath, block, width, height, format, mipCount, linear,
                    file.Length, file.LastWriteTimeUtc.Ticks));
                // The writer registered the texture before emitting TagTexture. Keep the same object-table
                // slot so a later back-reference can materialize it instead of desynchronizing the graph.
                _objects.Add(new DeferredTextureReference(drawing));
                return null;
            }

            private object ReadList(Type declared)
            {
                int count = ReadCount(MaxValues, 1);
                Type element = declared != null && declared.IsArray ? declared.GetElementType() : ElementType(declared);
                if (declared != null && declared.IsArray)
                {
                    var array = Array.CreateInstance(element ?? typeof(object), count);
                    for (int i = 0; i < count; i++) array.SetValue(Read(element), i);
                    return array;
                }
                var listType = typeof(List<>).MakeGenericType(element ?? typeof(object));
                var list = (IList)Activator.CreateInstance(listType);
                for (int i = 0; i < count; i++)
                {
                    object item = Read(element);
                    list.Add(item);
                }
                return list;
            }

            private object ReadObjectValue(Type declared)
            {
                Type type = ResolveReadType(ReadText());
                if (type == null || declared == null)
                {
                    // Keep the object numbering in step with the writer, then consume the values.
                    int missing = ReadCount(65536, 2);
                    _objects.Add(null);
                    for (int i = 0; i < missing; i++)
                    {
                        ReadText();
                        Read(null);
                    }
                    return null;
                }
                if (type.IsAbstract || type.ContainsGenericParameters || IsUnityType(type) ||
                    declared != null && !declared.IsAssignableFrom(type) ||
                    type.Assembly != typeof(WhimTexDocument).Assembly && !typeof(LayerBehaviour).IsAssignableFrom(type) &&
                    (declared == typeof(object) || declared == null || declared.Assembly != type.Assembly) ||
                    typeof(UnityEngine.Object).IsAssignableFrom(type) && type != typeof(WhimTexDocument) && type != typeof(ShaderFX) ||
                    !typeof(UnityEngine.Object).IsAssignableFrom(type) && !type.IsSerializable)
                    throw new WhimTexDocumentException("Unsupported or incompatible object type: " + type.FullName);
                object instance = typeof(ScriptableObject).IsAssignableFrom(type)
                    ? ScriptableObject.CreateInstance(type)
                    : Activator.CreateInstance(type, true);
                if (instance is MeshGradient mesh) mesh.patchPriorities = null;
                _objects.Add(instance);
                if (instance is UnityEngine.Object owned) owned.hideFlags = HideFlags.HideAndDontSave;
                if (instance is IWhimTexDocumentSerializable manual)
                {
                    // A manual type consumes its own values. Generated code falls back to this same
                    // automatic pass when it does not cover every field, so neither side can lose values.
                    int outer = _manualCount;
                    Type outerType = _manualType;
                    _manualCount = -1;
                    _manualType = type;
                    manual.ReadDocument(this);
                    _manualCount = outer;
                    _manualType = outerType;
                }
                else
                {
                    ReadAutomaticFields(instance);
                }
                if (instance is ISerializationCallbackReceiver receiver) receiver.OnAfterDeserialize();
                WhimTexDocumentJson.ValidateVectorStorage(instance);
                WhimTexDocumentJson.ValidateMeshStorage(instance);
                WhimTexDocumentJson.ValidateShaderGraphStorage(instance);
                if (instance is WhimTexGradient gradient) WhimTexDocumentJson.ValidateGradientStorage(gradient);
                // This reader reconstructs a file/copy, not a Unity Undo operation. Keep the
                // deserialization hooks, but establish a clean baseline for later Undo events.
                if (instance is WhimTexDocument document) document.ResetUndoTrackingAfterLoad();
                else if (instance is ShaderFX effect) effect.ResetUndoTrackingAfterLoad();
                return instance;
            }

            private FieldInfo FindField(Type type, string name)
            {
                // Index and base type are irrelevant: the value in the payload carries its field name, and
                // Unknown names are reported, never dropped quietly.
                if (FieldNameMap(type).TryGetValue(name, out FieldInfo known)) return known;
                RecordSkippedField(type, name);
                return null;
            }

            private static T ParseEnum<T>(string name) where T : struct => (T)Enum.Parse(typeof(T), name);

            // --- manual mode: a type reads its own fields, in the automatic encoding ---

            private int _manualCount = -1;
            private Type _manualType;
            private string _manualName;

            public int Count
            {
                get
                {
                    if (_manualCount < 0) _manualCount = ReadCount(65536, 2);
                    return _manualCount;
                }
            }

            public string NextName() => _manualName = ReadText();
            // A value is read straight from its tag, so nothing is boxed on the way in. A tag that does not
            // match the field (a field whose type changed between versions, or a null) falls back to the
            // shared pass, which is exactly how the automatic path treats such a value.
            public int ReadInt() { byte tag = _reader.ReadByte(); if (tag == TagInt) return _reader.ReadInt32(); return ReadTagged(tag, typeof(int)) is int value ? value : default; }
            public long ReadLong() { byte tag = _reader.ReadByte(); if (tag == TagLong) return _reader.ReadInt64(); return ReadTagged(tag, typeof(long)) is long value ? value : default; }
            public float ReadFloat() { byte tag = _reader.ReadByte(); if (tag == TagFloat) return _reader.ReadSingle(); return ReadTagged(tag, typeof(float)) is float value ? value : default; }
            public double ReadDouble() { byte tag = _reader.ReadByte(); if (tag == TagDouble) return _reader.ReadDouble(); return ReadTagged(tag, typeof(double)) is double value ? value : default; }
            public bool ReadBool() { byte tag = _reader.ReadByte(); if (tag == TagBool) return _reader.ReadBoolean(); return ReadTagged(tag, typeof(bool)) is bool value && value; }
            public char ReadChar() { byte tag = _reader.ReadByte(); if (tag == TagChar) return _reader.ReadChar(); return ReadTagged(tag, typeof(char)) is char value ? value : default; }
            public string ReadString()
            {
                byte tag = _reader.ReadByte();
                if (tag == TagString) return ReadText();
                return ReadTagged(tag, typeof(string)) as string;
            }
            public Vector2 ReadVector2()
            {
                byte tag = _reader.ReadByte();
                if (tag == TagVector2) return new Vector2(_reader.ReadSingle(), _reader.ReadSingle());
                return ReadVectorFallback<Vector2>(tag);
            }
            public Vector3 ReadVector3()
            {
                byte tag = _reader.ReadByte();
                if (tag == TagVector3) return new Vector3(_reader.ReadSingle(), _reader.ReadSingle(), _reader.ReadSingle());
                return ReadVectorFallback<Vector3>(tag);
            }
            public Vector4 ReadVector4()
            {
                byte tag = _reader.ReadByte();
                if (tag == TagVector4) return new Vector4(_reader.ReadSingle(), _reader.ReadSingle(), _reader.ReadSingle(), _reader.ReadSingle());
                return ReadVectorFallback<Vector4>(tag);
            }
            public Vector2Int ReadVector2Int()
            {
                byte tag = _reader.ReadByte();
                if (tag == TagVector2Int) return new Vector2Int(_reader.ReadInt32(), _reader.ReadInt32());
                return ReadVectorFallback<Vector2Int>(tag);
            }
            public Vector3Int ReadVector3Int()
            {
                byte tag = _reader.ReadByte();
                if (tag == TagVector3Int) return new Vector3Int(_reader.ReadInt32(), _reader.ReadInt32(), _reader.ReadInt32());
                return ReadVectorFallback<Vector3Int>(tag);
            }
            private T ReadVectorFallback<T>(byte tag) where T : struct
            {
                if (ReadTagged(tag, typeof(T)) is T value) return value;
                // Match automatic-field safety: an incompatible value must still block saving.
                if (_manualType != null) RecordSkippedField(_manualType, _manualName ?? "unknown");
                return default;
            }
            public Quaternion ReadQuaternion()
            {
                byte tag = _reader.ReadByte();
                if (tag == TagQuaternion) return new Quaternion(_reader.ReadSingle(), _reader.ReadSingle(), _reader.ReadSingle(), _reader.ReadSingle());
                return ReadTagged(tag, typeof(Quaternion)) is Quaternion value ? value : default;
            }
            public Color ReadColor()
            {
                byte tag = _reader.ReadByte();
                if (tag == TagColor) return new Color(_reader.ReadSingle(), _reader.ReadSingle(), _reader.ReadSingle(), _reader.ReadSingle());
                return ReadTagged(tag, typeof(Color)) is Color value ? value : default;
            }
            public Color32 ReadColor32()
            {
                byte tag = _reader.ReadByte();
                if (tag == TagColor32) return new Color32(_reader.ReadByte(), _reader.ReadByte(), _reader.ReadByte(), _reader.ReadByte());
                return ReadTagged(tag, typeof(Color32)) is Color32 value ? value : default;
            }
            public Rect ReadRect()
            {
                byte tag = _reader.ReadByte();
                if (tag == TagRect) return new Rect(_reader.ReadSingle(), _reader.ReadSingle(), _reader.ReadSingle(), _reader.ReadSingle());
                return ReadTagged(tag, typeof(Rect)) is Rect value ? value : default;
            }
            public RectInt ReadRectInt()
            {
                byte tag = _reader.ReadByte();
                if (tag == TagRectInt) return new RectInt(_reader.ReadInt32(), _reader.ReadInt32(), _reader.ReadInt32(), _reader.ReadInt32());
                return ReadTagged(tag, typeof(RectInt)) is RectInt value ? value : default;
            }
            public Bounds ReadBounds()
            {
                byte tag = _reader.ReadByte();
                if (tag == TagBounds)
                    return new Bounds(new Vector3(_reader.ReadSingle(), _reader.ReadSingle(), _reader.ReadSingle()),
                        new Vector3(_reader.ReadSingle(), _reader.ReadSingle(), _reader.ReadSingle()));
                return ReadTagged(tag, typeof(Bounds)) is Bounds value ? value : default;
            }
            AnimationCurve IWhimTexDocumentReader.ReadCurve() => (AnimationCurve)Read(typeof(AnimationCurve));
            // An enum carries its own type name, so it keeps the shared pass.
            public T ReadEnum<T>() where T : struct, Enum => (T)Read(typeof(T));
            public object ReadObject(Type type) => Read(type);
            // These names already exist on the reader's own value dispatch, so they are implemented
            // explicitly: through the interface they mean "read the next value as this type".
            IList IWhimTexDocumentReader.ReadList(Type type) => (IList)Read(type);
            UnityEngine.Object IWhimTexDocumentReader.ReadReference() => Read(null) as UnityEngine.Object;
            Texture2D IWhimTexDocumentReader.ReadTexture() => Read(typeof(Texture2D)) as Texture2D;
            public void Skip()
            {
                if (_manualType != null) RecordSkippedField(_manualType, _manualName ?? "unknown");
                Read(null);
            }


            /// <summary>The automatic pass: reads a value count and assigns every value to its field by name.</summary>
            public void ReadAutomaticFields(object value)
            {
                Type type = value.GetType();
                int count = ReadCount(65536, 2);
                bool readLayerFx = false;
                bool readLayerMesh = false;
                var shaderFields = value is ShaderProgram || value is ShaderFX || value is ShaderLayerBehaviour
                    ? new HashSet<string>(StringComparer.Ordinal) : null;
                var gradientFields = value is WhimTexGradient || value is WhimTexGradientCurveKey || value is MeshGradient
                    ? new HashSet<string>(StringComparer.Ordinal) : null;
                for (int i = 0; i < count; i++)
                {
                    string fieldName = ReadText();
                    if (shaderFields != null && !shaderFields.Add(fieldName))
                        throw new WhimTexDocumentException("Duplicate Shader field: " + fieldName);
                    if (gradientFields != null && !gradientFields.Add(fieldName))
                        throw new WhimTexDocumentException("Duplicate gradient field: " + fieldName);
                    if (type == typeof(Layer) && fieldName == "fx")
                    {
                        if (readLayerFx) throw new WhimTexDocumentException("Duplicate layer FX field in the document.");
                        readLayerFx = true;
                    }
                    if (value is GradientLayerBehaviour && fieldName == "mesh")
                    {
                        if (readLayerMesh) throw new WhimTexDocumentException("Duplicate layer Mesh field in the document.");
                        readLayerMesh = true;
                    }
                    FieldInfo field = FindField(type, fieldName);
                    if (shaderFields != null && field == null)
                        throw new WhimTexDocumentException("Unsupported Shader storage field: " + fieldName + ". A shared program is required.");
                    if (value is ShaderGraphNode && field == null)
                        throw new WhimTexDocumentException("Unsupported Shader node field: " + fieldName);
                    if (gradientFields != null && field == null)
                        throw new WhimTexDocumentException("Unsupported gradient field: " + fieldName);
                    object fieldValue = type == typeof(DrawingLayerBehaviour) && field?.FieldType == typeof(Texture2D) &&
                        string.Equals(field.Name, "pixels", StringComparison.Ordinal) && _deferDrawingTextures
                        ? ReadDeferredDrawingTexture((DrawingLayerBehaviour)value)
                        : Read(field?.FieldType);
                    if (field == null) continue;
                    if (shaderFields != null && fieldValue == null && (fieldName == "program" || field.FieldType.IsValueType))
                        throw new WhimTexDocumentException("Missing Shader value: " + fieldName);
                    if (gradientFields != null && fieldValue == null && field.FieldType.IsValueType)
                        throw new WhimTexDocumentException("Missing gradient value: " + fieldName);
                    try
                    {
                        if (fieldValue != null || !field.FieldType.IsValueType) field.SetValue(value, fieldValue);
                    }
                    catch (ArgumentException)
                    {
                        if (shaderFields != null) throw new WhimTexDocumentException("Invalid Shader field: " + fieldName);
                        if (gradientFields != null) throw new WhimTexDocumentException("Invalid gradient field: " + fieldName);
                        RecordSkippedField(type, fieldName);
                    }
                    catch (InvalidCastException)
                    {
                        if (shaderFields != null) throw new WhimTexDocumentException("Invalid Shader field: " + fieldName);
                        if (gradientFields != null) throw new WhimTexDocumentException("Invalid gradient field: " + fieldName);
                        RecordSkippedField(type, fieldName);
                    }
                }
                if ((value is ShaderFX || value is ShaderLayerBehaviour) && !shaderFields.Contains("program"))
                    throw new WhimTexDocumentException("Shader storage requires a shared program object.");
                if (value is ShaderProgram program && shaderFields.Contains("draftCode") && !shaderFields.Contains("workingCode"))
                    program.workingCode = null;
                if (value is WhimTexGradient gradient && gradient.HasCustomCurves && !gradientFields.Contains("customColorMode"))
                    throw new WhimTexDocumentException("customColorMode is required with saved customKeys.");
                if (value is WhimTexGradientCurveKey)
                    foreach (string required in new[] { "id", "channel", "time", "value", "inMode", "outMode", "broken" })
                        if (!gradientFields.Contains(required)) throw new WhimTexDocumentException("Missing Custom key field: " + required);
                if (value is MeshGradient)
                    foreach (string required in new[] { "columns", "rows", "colorMode", "positions", "colors", "nodeModes" })
                        if (!gradientFields.Contains(required)) throw new WhimTexDocumentException("Missing Mesh field: " + required);
                if (value is GradientLayerBehaviour layerGradient &&
                    layerGradient.gradientType == GradientLayerBehaviour.GradientType.Mesh && !readLayerMesh)
                    throw new WhimTexDocumentException("Missing Mesh data in the Gradient layer.");
                if (value is DrawingLayerBehaviour drawing) drawing.ValidateTiledPixels();
            }
        }

        private static Type ElementType(Type type)
        {
            if (type == null) return null;
            if (type.IsArray) return type.GetElementType();
            if (type.IsGenericType) return type.GetGenericArguments()[0];
            return null;
        }
    }
}
