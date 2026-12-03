using System;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;

namespace DCFApixels.WhimTex.Storage
{
    public sealed partial class ReadWriter
    {
        // Filters run before scope finally blocks pop the frames. Returning false preserves the
        // original exception, stack and type, including exceptions from caller-owned transfers/IO.
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal bool CaptureError(Exception error, RecordSchema fallback = null)
        {
            if (ReferenceEquals(error, diagnosedException)) return false;
            diagnosedException = error;
            try
            {
                // A caller may throw the same exception in several operations/encodings.
                error.Data.Remove("StorageByteOffset");
                error.Data.Remove("StorageLine");
                error.Data.Remove("StorageColumn");
                error.Data.Remove("StorageFormat");
                error.Data.Remove("StoragePosition");
                if (error is StorageException previous) previous.StoragePosition = null;
                if (wire != null)
                {
                    error.Data["StorageFormat"] = wire.Format;
                    string position = wire.CapturePosition(error);
                    error.Data["StoragePosition"] = position;
                    if (error is StorageException located) located.StoragePosition = position;
                }
                const string key = "StoragePath";
                var path = new StringBuilder();
                for (int i = 0; i < depth; i++)
                {
                    ref var frame = ref frames[i];
                    if (frame.Item)
                    {
                        path.Append('[').Append(frame.Index.ToString(CultureInfo.InvariantCulture)).Append(']');
                        continue;
                    }
                    if (path.Length != 0) path.Append(" -> ");
                    path.Append(frame.Schema?.TypeId ?? "record");
                    if (frame.StoredVersion > 0)
                        path.Append(" (v").Append(frame.StoredVersion.ToString(CultureInfo.InvariantCulture)).Append(')');
                    if (!frame.Active) continue;
                    string name = frame.Name ?? frame.Layout?.Name(frame.Id);
                    if (name != null) path.Append('.').Append(name);
                    if (frame.Id >= 0)
                        path.Append(" [field ").Append(frame.Id.ToString(CultureInfo.InvariantCulture)).Append(']');
                }
                if (path.Length == 0) path.Append((rootSchema ?? fallback)?.TypeId ?? "storage");
                string location = path.ToString();
                if (error is StorageException storage) storage.StoragePath = location;
                error.Data[key] = location;
            }
            catch { /* Diagnostics must never replace the original failure. */ }
            return false;
        }
    }
}
