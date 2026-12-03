using System;
using System.Collections.Generic;
using System.IO;
using DCFApixels.WhimTex.Storage;
using Unity.Profiling;
using WhimTex.Tests;

public static class StorageBoxingTests
{
    public struct Point
    {
        public int X;
        public override bool Equals(object other) => true;
        public override int GetHashCode() => X;
    }
    sealed class PointAdapter : StorageAdapter<Point>
    {
        public override void Transfer(ReadWriter rw, ref Point value)
        {
            rw.Record("boxing.point");
            while (rw.Next()) switch (rw.FieldID)
            { case 0: rw.Field(ref value.X, "x"); break; default: rw.EndWrite(); break; }
        }
    }
    sealed class NullableAdapter : StorageAdapter<Point?>
    {
        internal bool LeaveNull;
        public override void Transfer(ReadWriter rw, ref Point? value)
        {
            rw.Record("boxing.nullable");
            var point = value.GetValueOrDefault();
            while (rw.Next()) switch (rw.FieldID)
            { case 0: rw.Field(ref point.X, "x"); break; default: rw.EndWrite(); break; }
            if (rw.IsReading && !LeaveNull) value = point;
        }
    }
    public struct Map : ITransferable, IStorageExtensible
    {
        public Dictionary<int?, int> Values;
        public ExtensionData Storage { get; set; }
        public static bool NullKey;
        static readonly TransferItem<int?> Key = (ReadWriter rw, ref int? value) =>
        { rw.Item(ref value); if (rw.IsReading && NullKey) value = null; };
        static readonly TransferItem<int> Item = (ReadWriter rw, ref int value) => rw.Item(ref value);
        static readonly TransferItem<Dictionary<int?, int>> Collection =
            (ReadWriter rw, ref Dictionary<int?, int> value) => rw.Items(ref value, Key, Item);
        public void Transfer(ReadWriter rw)
        {
            rw.Record("boxing.map");
            while (rw.Next()) switch (rw.FieldID)
            { case 0: rw.Field(ref Values, "values", Collection); break; default: rw.EndWrite(); break; }
        }
    }
    public struct PlainMap : ITransferable, IStorageExtensible
    {
        public Dictionary<int, int> Values;
        public ExtensionData Storage { get; set; }
        public void Transfer(ReadWriter rw)
        {
            rw.Record("boxing.plain.map");
            while (rw.Next()) switch (rw.FieldID)
            { case 0: rw.Field(ref Values, "values"); break; default: rw.EndWrite(); break; }
        }
    }
    static Exception Error(Action action)
    { try { action(); return null; } catch (Exception e) { return e; } }
    public static string Run() => TestContext.Run("Nullable validation and allocation budget", t =>
    {
        var adapter = new NullableAdapter();
        var plain = new PointAdapter();
        var s = new StorageSerializer(new StorageRegistry().RegisterAdapter(adapter).RegisterAdapter(plain)
            .RegisterTransfer<Map>().RegisterTransfer<PlainMap>().Seal());
        var value = adapter.Wrap(new Point { X = 37 });
        using var output = new MemoryStream(1024);
        s.WriteBinary(output, ref value);
        using var input = new MemoryStream(output.ToArray());
        var bytes = output.ToArray();
        void ReadWrite()
        {
            input.Position = 0; var copy = s.ReadBinary<AdaptedValue<Point?>>(input);
            output.Position = 0; s.WriteBinary(output, ref copy);
        }
        for (int i = 0; i < 8; i++) ReadWrite();
        t.Equal(Convert.ToBase64String(bytes), Convert.ToBase64String(output.ToArray()), "nullable root byte roundtrip");
        using var allocations = new ProfilerRecorder(ProfilerCategory.Internal, "GC.Alloc", 4096,
            ProfilerRecorderOptions.CollectOnlyOnCurrentThread);
        allocations.Start(); GC.KeepAlive(new byte[777]); allocations.Stop();
        t.True(allocations.Valid && allocations.Count == 1, "allocation recorder calibration");
        allocations.Reset(); allocations.Start();
        for (int i = 0; i < 100; i++) ReadWrite();
        allocations.Stop();
        t.Equal(0, allocations.Count, "nullable validation uses no boxing, delegates or cache");
        using var json = new StringWriter(); s.WriteJson(json, ref value);
        t.Equal(37, s.ReadJson<AdaptedValue<Point?>>(new StringReader(json.ToString())).Value.Value.X, "nullable JSON roundtrip");
        var empty = adapter.Wrap(null);
        t.True(Error(() => s.WriteBinary(output, ref empty)) is StorageException, "null concrete root rejected on write");
        adapter.LeaveNull = true;
        t.True(Error(() => { input.Position = 0; s.ReadBinary<AdaptedValue<Point?>>(input); }) is StorageException,
            "null concrete result rejected after read");
        adapter.LeaveNull = false;
        ReadWrite();

        var plainValue = plain.Wrap(default);
        output.SetLength(0); s.WriteBinary(output, ref plainValue);
        t.Equal(0, s.ReadBinary<AdaptedValue<Point>>(new MemoryStream(output.ToArray())).Value.X,
            "default nonnullable struct with Equals(null)==true remains valid");

        var ordinary = new PlainMap { Values = new Dictionary<int, int>() };
        for (int i = 0; i < 64; i++) ordinary.Values.Add(i, i * 17);
        output.SetLength(0); s.WriteBinary(output, ref ordinary);
        using var ordinaryInput = new MemoryStream(output.ToArray());
        for (int i = 0; i < 4; i++) { ordinaryInput.Position = 0; s.ReadBinary<PlainMap>(ordinaryInput); }
        allocations.Reset(); allocations.Start();
        for (int i = 0; i < 100; i++) { ordinaryInput.Position = 0; s.ReadBinary<PlainMap>(ordinaryInput); }
        allocations.Stop();
        t.True(allocations.Count <= 300, "ordinary keys allocate only the dictionary and its two arrays, without key boxing");

        var map = new Map { Values = new Dictionary<int?, int> { [0] = 31, [7] = 91 } };
        output.SetLength(0); s.WriteBinary(output, ref map); var mapBytes = output.ToArray();
        using var mapJson = new StringWriter(); s.WriteJson(mapJson, ref map);
        t.Equal(31, s.ReadBinary<Map>(new MemoryStream(mapBytes)).Values[0], "default numeric key is not null");
        t.Equal(91, s.ReadJson<Map>(new StringReader(mapJson.ToString())).Values[7], "nullable dictionary JSON roundtrip");
        try
        {
            Map.NullKey = true;
            foreach (bool binary in new[] { true, false })
            {
                var error = Error(() => { if (binary) s.ReadBinary<Map>(new MemoryStream(mapBytes));
                    else s.ReadJson<Map>(new StringReader(mapJson.ToString())); });
                t.True(error is StorageException && error.Message.Contains("Null dictionary key"), "null nullable key rejected");
                t.True(((string)error.Data["StoragePath"]).Contains(".values [field 0][0]"), "null key retains field ID and collection index");
            }
        }
        finally { Map.NullKey = false; }
        t.Equal(31, s.ReadBinary<Map>(new MemoryStream(mapBytes)).Values[0], "session reusable after invalid key");
    });
}
