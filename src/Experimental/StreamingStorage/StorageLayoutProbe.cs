using System;
using System.IO;

namespace DCFApixels.WhimTex.Storage
{
    // A structural contract plus deterministic adversarial samples, not proof for all possible values.
    internal static class StorageLayoutProbe
    {
        static readonly RecordSchema.Definition Definition = new RecordSchema.Definition("storage.layout-probe", "recordVersion", new[] { new RecordLayout(1, 1, new FieldKey(0, "value")) });
        static readonly RecordSchema<Pattern> PatternSchema = new RecordSchema<Pattern>(Definition, v => null, null, null);
        static readonly int[] FloatBits = { 0, unchecked((int)0x80000000), 1, unchecked((int)0x80000001),
            0x3f800000, unchecked((int)0xbf800000), 0x7f7fffff, unchecked((int)0xff7fffff),
            0x7f800000, unchecked((int)0xff800000), 0x7fc01234, unchecked((int)0xffc05678), 0x3eaaaaab, unchecked((int)0xc1234567) };

        internal static void Verify<T>(StorageValueHandler<T> handler)
        {
            var schema = new RecordSchema<Destination<T>>(Definition, v => new Destination<T>(handler), null, null);
            var serializer = new StorageSerializer(new StorageRegistry().Seal(), null, registrationProbe: true);
            for (int sample = 0; sample < FloatBits.Length; sample++)
            {
                var source = new Pattern(handler.Layout, sample);
                using var expected = new MemoryStream();
                serializer.WriteBinary(expected, ref source, PatternSchema);
                expected.Position = 0;
                var restored = serializer.ReadBinary(expected, schema);
                using var actual = new MemoryStream();
                serializer.WriteBinary(actual, ref restored, schema);
                RequireEqual(expected, actual, handler.Layout, "binary read/write");
                using var expectedJson = new StringWriter(System.Globalization.CultureInfo.InvariantCulture);
                using var actualJson = new StringWriter(System.Globalization.CultureInfo.InvariantCulture);
                serializer.WriteJson(expectedJson, ref source, PatternSchema);
                serializer.WriteJson(actualJson, ref restored, schema);
                if (expectedJson.ToString() != actualJson.ToString()) Throw.Storage("StorageLayout " + handler.Layout.Id + " probe failed: JSON writer differs from the declared representation.");
                using var input = new StringReader(expectedJson.ToString());
                restored = serializer.ReadJson(input, schema);
                actual.SetLength(0); serializer.WriteBinary(actual, ref restored, schema);
                RequireEqual(expected, actual, handler.Layout, "JSON read/binary write");
            }
        }
        static void RequireEqual(MemoryStream expected, MemoryStream actual, StorageLayout layout, string phase)
        {
            if (expected.Length != actual.Length || !expected.GetBuffer().AsSpan(0, (int)expected.Length).SequenceEqual(actual.GetBuffer().AsSpan(0, (int)actual.Length)))
                Throw.Storage("StorageLayout " + layout.Id + " probe failed: " + phase + " loses or changes data.");
        }
        sealed class Destination<T> : ITransferable
        {
            readonly StorageValueHandler<T> handler;
            T value;
            public ExtensionData Storage { get; set; }
            internal Destination(StorageValueHandler<T> handler) { this.handler = handler; }
            public void Transfer(ReadWriter rw)
            { while (rw.Next()) switch (rw.FieldID) { case 0: rw.TransferValue(ref value, handler); break; default: rw.EndWrite(); break; } }
        }
        sealed class Pattern : ITransferable
        {
            readonly StorageLayout layout;
            readonly int sample;
            readonly StorageValueHandler<Pattern> handler;
            public ExtensionData Storage { get; set; }
            internal Pattern(StorageLayout layout, int sample)
            { this.layout = layout; this.sample = sample; handler = new StorageValueHandler<Pattern>(layout, TransferPattern); }
            public void Transfer(ReadWriter rw)
            {
                var self = this;
                while (rw.Next()) switch (rw.FieldID) { case 0: rw.TransferValue(ref self, handler); break; default: rw.EndWrite(); break; }
            }
            static void TransferPattern(ReadWriter rw, ref Pattern value) => value.Emit(rw);
            int Bits(int component = 0) => FloatBits[(sample + component * 3) % FloatBits.Length];
            void Emit(ReadWriter rw)
            {
                int count = layout.ComponentCount;
                switch (layout.Component)
                {
                    case WireKind.Float32:
                        Span<float> floats = count <= 32 ? stackalloc float[count] : new float[count];
                        for (int i = 0; i < count; i++) floats[i] = BitConverter.Int32BitsToSingle(Bits(i));
                        rw.Components(floats); return;
                    case WireKind.Int32:
                        Span<int> ints = count <= 32 ? stackalloc int[count] : new int[count];
                        for (int i = 0; i < count; i++) ints[i] = Bits(i);
                        if (layout.Representation == WireKind.Decimal) ints[3] = sample % 2 == 0 ? 0 : unchecked((int)0x801c0000);
                        rw.Components(ints); return;
                    case WireKind.Bool: bool b = sample % 2 != 0; rw.Scalar(ref b); return;
                    case WireKind.UInt32: uint u = unchecked((uint)Bits()); rw.Scalar(ref u); return;
                    case WireKind.Int64: long l = ((long)Bits() << 32) | unchecked((uint)Bits(1)); rw.Scalar(ref l); return;
                    case WireKind.UInt64: ulong ul = ((ulong)unchecked((uint)Bits()) << 32) | unchecked((uint)Bits(1)); rw.Scalar(ref ul); return;
                    case WireKind.Float64: double d = BitConverter.Int64BitsToDouble(((long)Bits() << 32) | unchecked((uint)Bits(1))); rw.Scalar(ref d); return;
                    case WireKind.String: string text = sample % 2 == 0 ? "" : "\u03bb\n\"\\\0\ud83c\udf08"; rw.Text(ref text); return;
                    case WireKind.Bytes:
                        if (layout.Kind == WireKind.Bytes)
                        {
                            byte[] blob = new byte[sample]; for (int i = 0; i < blob.Length; i++) blob[i] = unchecked((byte)(Bits(i) + i));
                            rw.Blob(ref blob);
                        }
                        else
                        {
                            Span<byte> raw = layout.ByteCount <= 256 ? stackalloc byte[layout.ByteCount] : new byte[layout.ByteCount];
                            for (int i = 0; i < raw.Length; i++) raw[i] = unchecked((byte)(sample * 37 + i * 71));
                            rw.Raw(raw);
                        }
                        return;
                    default: Throw.Storage("StorageLayout has no value probe."); return;
                }
            }
        }
    }
}
