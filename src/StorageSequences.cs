using System;
using System.Collections.Generic;
using DCFApixels.WhimTex.Storage;

namespace DCFApixels.WhimTex
{
    // Application layouts use nested ordinary sequences. The WTRW wire/API is unchanged.
    internal static class StorageSequences
    {
        const int ChunkSize = WhimTexDocumentStorage.MaximumSequenceItems;
        // A model is at most 64 MiB; each encoded element occupies at least one byte.
        const int MaximumChunks = 64 * 1024 * 1024 / ChunkSize;
        internal static bool Fits<T>(ICollection<T> values) => values == null || values.Count <= ChunkSize;

        internal static RecordLayout[] Layouts(FieldKey[] original, params (int OldId, int NewId, string Name)[] replacements)
        {
            var fields = new List<FieldKey>(original);
            foreach (var replacement in replacements)
            {
                fields.RemoveAll(field => field.Id == replacement.OldId);
                fields.Add(new FieldKey(replacement.NewId, replacement.Name));
            }
            return new[] { new RecordLayout(1, 1, original), new RecordLayout(2, 2, fields.ToArray()) };
        }

        static T[][] Transfer<T>(ReadWriter rw, IList<T> values, TransferItem<T> item, out int count)
        {
            T[][] chunks = null;
            if (!rw.IsReading && values != null)
            {
                int chunkCount = (int)(((long)values.Count + ChunkSize - 1) / ChunkSize);
                if (chunkCount > MaximumChunks) throw new WhimTexDocumentException("Stored sequence exceeds the document budget.");
                chunks = new T[chunkCount][];
                for (int i = 0, offset = 0; i < chunks.Length; i++, offset += ChunkSize)
                {
                    int length = Math.Min(ChunkSize, values.Count - offset);
                    var chunk = chunks[i] = new T[length];
                    if (values is T[] array) Array.Copy(array, offset, chunk, 0, length);
                    else if (values is List<T> list) list.CopyTo(offset, chunk, 0, length);
                    else for (int j = 0; j < length; j++) chunk[j] = values[offset + j];
                }
            }
            int seen = 0, previousLength = ChunkSize, total = 0;
            rw.Items(ref chunks, (ReadWriter cursor, ref T[] chunk) =>
            {
                if (++seen > MaximumChunks || previousLength != ChunkSize)
                    throw new WhimTexDocumentException("Invalid stored sequence chunks.");
                cursor.Items(ref chunk, item);
                if (chunk == null || chunk.Length == 0 || chunk.Length > ChunkSize)
                    throw new WhimTexDocumentException("Invalid stored sequence chunk.");
                previousLength = chunk.Length;
                total = checked(total + chunk.Length);
            });
            count = total;
            return chunks;
        }

        internal static void List<T>(ReadWriter rw, ref List<T> values, TransferItem<T> item)
        {
            var chunks = Transfer(rw, values, item, out int count);
            if (!rw.IsReading) return;
            values = chunks == null ? null : new List<T>(count);
            if (chunks != null) foreach (var chunk in chunks) values.AddRange(chunk);
        }

        internal static void Items<T>(ReadWriter rw, ref T[] values, TransferItem<T> item)
        {
            var chunks = Transfer(rw, values, item, out int count);
            if (!rw.IsReading) return;
            values = chunks == null ? null : new T[count];
            if (chunks != null)
                foreach (var chunk in chunks) { Array.Copy(chunk, 0, values, values.Length - count, chunk.Length); count -= chunk.Length; }
        }
    }
}
