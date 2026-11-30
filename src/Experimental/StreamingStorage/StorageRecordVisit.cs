using System;
using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("DCFApixels.WhimTex")]

namespace DCFApixels.WhimTex.Storage
{
    // Adapter-only observation; no additional bytes or public serializer contract.
    internal sealed class StorageRecordVisit
    {
        internal StorageRecordVisit Parent;
        internal ITransferable Record;
        internal RecordSchema Schema;
        internal string Slot;
        internal bool Indexed;
    }
}
