using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Security.Cryptography;
using Unity.Profiling;
using UnityEngine;
using DCFApixels.WhimTex;
using WhimTex.Tests;

public static partial class DocumentVersioningTests
{
    const string AutomaticFolder = "Temp/WhimTex/AutomaticSchemas";
    public static string AutomaticSchemaBefore() => AutomaticSchemaDocuments(true);
    public static string AutomaticSchemaAfter() => AutomaticSchemaDocuments(false);
    public static string AutomaticSchemaBeforeAllocations() => AutomaticSchemaAllocationReport("before");
    public static string AutomaticSchemaAfterAllocations() => AutomaticSchemaAllocationReport("after");
    static WhimTexDocument AutomaticRead(byte[] bytes, WhimTexDocumentContainer container)
    { using var copy = RasterCopy(container); return RasterRead(bytes, copy); }

    static Json AutomaticAllocations(Action action)
    {
        using var events = new ProfilerRecorder(ProfilerCategory.Internal, "GC.Alloc", 2097152, ProfilerRecorderOptions.CollectOnlyOnCurrentThread);
        using var frame = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", 1);
        if (!events.Valid || !frame.Valid) throw new IOException("Allocation recorders unavailable");
        events.Start(); long start = frame.CurrentValue; action(); long bytes = frame.CurrentValue - start; events.Stop();
        if (events.Count >= events.Capacity || bytes < 0) throw new IOException("Allocation interval overflow");
        long count = 0;
        for (int i = 0; i < events.Count; i++) count += events.GetSample(i).Count;
        var result = Json.Parse("{}"); result["events"] = (double)count; result["bytes"] = (double)bytes;
        return result;
    }

    static string AutomaticSchemaAllocationReport(string phase) => TestContext.Run("Automatic schema document allocation counters", t =>
    {
        string output = AutomaticFolder + "/documents-" + phase + "-allocations.json";
        if (File.Exists(output)) throw new IOException("Refusing to overwrite allocation evidence");
        var report = Json.Parse("{}"); using var owned = new Owned();
        for (int i = 0; i < 3; i++)
        {
            string path = AutomaticFolder + "/document-" + i;
            var bytes = File.ReadAllBytes(path + ".bin");
            using var resources = WhimTexDocumentContainer.Parse(File.ReadAllBytes(path + ".container"));
            var document = owned.Track(AutomaticRead(bytes, resources));
            using var outputResources = new WhimTexDocumentContainer();
            RasterWrite(document, outputResources);
            var row = Json.Parse("{}");
            row["write"] = AutomaticAllocations(() => RasterWrite(document, outputResources));
            WhimTexDocument read = null;
            row["read"] = AutomaticAllocations(() => read = AutomaticRead(bytes, resources));
            UnityEngine.Object.DestroyImmediate(read);
            var writeTimes = new double[15]; var readTimes = new double[15]; var watch = new Stopwatch();
            for (int iteration = 0; iteration < 18; iteration++)
            {
                watch.Restart(); RasterWrite(document, outputResources); watch.Stop();
                if (iteration >= 3) writeTimes[iteration - 3] = watch.Elapsed.TotalMilliseconds;
                watch.Restart(); read = AutomaticRead(bytes, resources); watch.Stop();
                if (iteration >= 3) readTimes[iteration - 3] = watch.Elapsed.TotalMilliseconds;
                UnityEngine.Object.DestroyImmediate(read);
            }
            Array.Sort(writeTimes); Array.Sort(readTimes);
            row["warmWriteMs"] = writeTimes[7]; row["warmReadMs"] = readTimes[7];
            report["fixture" + i] = row;
            t.True((double)row["write"]["bytes"] > 0, "Supported allocation byte counter " + i);
        }
        File.WriteAllText(output, report.ToString());
    });

    static string AutomaticSchemaDocuments(bool before) => TestContext.Run("Automatic schemas: exact document wire, resources and IO", t =>
    {
        Directory.CreateDirectory(AutomaticFolder);
        string resultPath = AutomaticFolder + (before ? "/documents-before.json" : "/documents-after.json");
        if (File.Exists(resultPath)) throw new IOException("Refusing to overwrite measurement evidence: " + resultPath);
        using var owned = new Owned();
        var reports = Json.Parse("{}");
        var fixtures = before ? CurrentFixtures(owned) : new WhimTexDocument[3];
        for (int index = 0; index < fixtures.Length; index++)
        {
            string path = AutomaticFolder + "/document-" + index;
            WhimTexDocument document;
            using var resources = new WhimTexDocumentContainer();
            byte[] bytes;
            var watch = new Stopwatch();
            double firstWrite, firstRead;
            if (before)
            {
                document = fixtures[index];
                watch.Start(); bytes = RasterWrite(document, resources); watch.Stop(); firstWrite = watch.Elapsed.TotalMilliseconds;
                File.WriteAllBytes(path + ".bin", bytes);
                File.WriteAllBytes(path + ".container", resources.Serialize());
                watch.Restart(); var restored = AutomaticRead(bytes, resources); watch.Stop(); firstRead = watch.Elapsed.TotalMilliseconds;
                UnityEngine.Object.DestroyImmediate(restored);
            }
            else
            {
                bytes = File.ReadAllBytes(path + ".bin");
                using var frozen = WhimTexDocumentContainer.Parse(File.ReadAllBytes(path + ".container"));
                watch.Start(); document = owned.Track(AutomaticRead(bytes, frozen)); watch.Stop(); firstRead = watch.Elapsed.TotalMilliseconds;
                watch.Restart(); var written = RasterWrite(document, resources); watch.Stop(); firstWrite = watch.Elapsed.TotalMilliseconds;
                t.True(bytes.SequenceEqual(written), "Before/after exact binary document " + index);
                // WriteTo adds the integrity manifest; compare equally serialized containers.
                using var writtenResources = WhimTexDocumentContainer.Parse(resources.Serialize());
                t.True(frozen.Names.OrderBy(x => x).SequenceEqual(writtenResources.Names.OrderBy(x => x)), "Resource names unchanged " + index);
                foreach (string name in frozen.Names)
                    t.True(frozen.Get(name).SequenceEqual(writtenResources.Get(name)), "Before/after exact resource " + name);
            }
            string recordJson = (string)Storage("EncodeRecordsJson", Storage("ReadRecords", bytes));
            var state = RasterSnapshot(document);
            if (before)
            {
                File.WriteAllText(path + "-records.json", recordJson);
                File.WriteAllText(path + "-state.json", state.ToString());
            }
            else
            {
                t.Equal(File.ReadAllText(path + "-records.json"), recordJson, "Exact record JSON " + index);
                SameJson(t, Json.Parse(File.ReadAllText(path + "-state.json")), state, "All values and resources " + index);
            }
            t.True(bytes.SequenceEqual((byte[])Storage("EncodeRecords", Storage("ReadRecordsJson", recordJson))), "JSON/binary contract parity " + index);
            var writeTimes = new double[9]; var readTimes = new double[9];
            for (int i = 0; i < 11; i++)
            {
                watch.Restart(); RasterWrite(document, resources); watch.Stop(); if (i >= 2) writeTimes[i - 2] = watch.Elapsed.TotalMilliseconds;
                watch.Restart(); var restored = AutomaticRead(bytes, resources); watch.Stop(); if (i >= 2) readTimes[i - 2] = watch.Elapsed.TotalMilliseconds;
                UnityEngine.Object.DestroyImmediate(restored);
            }
            Array.Sort(writeTimes); Array.Sort(readTimes);
            using var gc = new ProfilerRecorder(ProfilerCategory.Internal, "GC.Alloc", 2097152, ProfilerRecorderOptions.CollectOnlyOnCurrentThread);
            if (!gc.Valid) throw new IOException("GC.Alloc unavailable");
            Json CountAllocations(Action action)
            {
                gc.Reset(); gc.Start(); action(); gc.Stop();
                if (gc.Count >= gc.Capacity) throw new IOException("GC.Alloc capacity exceeded");
                long sum = 0, count = 0;
                for (int n = 0; n < gc.Count; n++) { var sample = gc.GetSample(n); sum += sample.Value; count += sample.Count; }
                var result = Json.Parse("{}"); result["events"] = (double)count; result["samples"] = gc.Count; result["markerValueSum"] = (double)sum; return result;
            }
            var writeAlloc = CountAllocations(() => RasterWrite(document, resources));
            WhimTexDocument allocated = null;
            var readAlloc = CountAllocations(() => allocated = AutomaticRead(bytes, resources));
            UnityEngine.Object.DestroyImmediate(allocated);
            var row = Json.Parse("{}"); row["fixture"] = index; row["binaryBytes"] = bytes.Length;
            row["firstObservedWriteMs"] = firstWrite; row["firstObservedReadMs"] = firstRead;
            row["warmWriteMs"] = writeTimes[4]; row["warmReadMs"] = readTimes[4];
            row["writeAlloc"] = writeAlloc; row["readAlloc"] = readAlloc;
            using (var sha = SHA256.Create()) row["sha256"] = BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
            reports["fixture" + index] = row;
        }
        File.WriteAllText(resultPath, reports.ToString());
    });
}
