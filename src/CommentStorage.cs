using StorageApi = DCFApixels.WhimTex.Storage.Storage;
using System;
using System.Collections.Generic;
using System.IO;
using DCFApixels.WhimTex.Storage;

namespace DCFApixels.WhimTex
{
    internal static class CommentStorage
    {
        static readonly StorageLimits Limits = new StorageLimits(maxDepth:128,maxItems:65536,
            maxStringBytes:WhimTexDocument.MaximumCommentsBlockBytes,maxBytes:WhimTexDocument.MaximumCommentsBlockBytes);
        static readonly StorageRegistry Registry = new StorageRegistry().Register(CommentsRecord.Schema);
        internal static byte[] Encode(List<WhimTexComment> values) => EncodePreserving(values, null);
        internal static byte[] EncodePreserving(List<WhimTexComment> values, StoragePreservation retained)
        {
            var record=new CommentsRecord { Values=values };
            using var stream=new MemoryStream();
            var serializer = new StorageSerializer(Registry,Limits);
            if (retained?.Any == true) serializer.Observer = retained.Writer("comments", new StorageSerializer(Registry,Limits));
            serializer.WriteBinary(stream,ref record,CommentsRecord.Schema);
            return stream.ToArray();
        }
        internal static List<WhimTexComment> ReadPreserving(byte[] bytes, ref StoragePreservation retained)
            => StoragePreservation.Read(bytes, new StorageSerializer(Registry,Limits), CommentsRecord.Schema, "comments", ref retained).Values;
        internal static List<WhimTexComment> Decode(byte[] bytes)
        {
            using var stream=new MemoryStream(bytes,false);
            var serializer=new StorageSerializer(Registry,Limits);
            var record=serializer.ReadBinary(stream,CommentsRecord.Schema);
            if(serializer.LastReadReport is not StorageReadReport report || !report.IsFullyUnderstood)
                throw new WhimTexDocumentException("The comments block contains unsupported records or fields.");
            return record.Values;
        }
        internal sealed class CommentsRecord : ITransferable, IStorageExtensible
        {
            public ExtensionData Extensions { get; set; }
            internal List<WhimTexComment> Values=new();
            public void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.comments", "recordVersion");
                rw.DefineVersion(1, 1);
                while(rw.Next()) switch(rw.FieldID) {
                    case 0: LayerDataStorage.List(rw, ref Values, ThreadRecord.Item, "threads"); break;
                    default: rw.EndWrite(); break;
                }
                if (rw.IsPreparing) return;
                WhimTexDocument.ValidateCommentList(Values);
            }
            internal static readonly RecordSchema<CommentsRecord> Schema =
                StorageApi.CreateSchema<CommentsRecord>(_ => new CommentsRecord());
        }
        internal sealed class ThreadRecord : ITransferable, IStorageExtensible
        {
            public ExtensionData Extensions { get; set; }
            internal WhimTexComment Data;
            internal ThreadRecord(WhimTexComment value) { Data=value; }
            internal static readonly TransferItem<WhimTexComment> Item = (ReadWriter rw, ref WhimTexComment value) => TransferValue(rw, ref value);
            internal static void TransferValue(ReadWriter rw, ref WhimTexComment value, string name = null)
            {
                if (name != null && rw.PrepareCustomField(name)) return;
                var record = rw.IsReading || value==null ? null : new ThreadRecord(value);
                rw.Value(ref record,Schema);
                if(rw.IsReading) value=record?.Data;
            }
            public void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.comment", "recordVersion");
                rw.DefineVersion(1, 1);
                while(rw.Next()) switch(rw.FieldID)
                {
                    case 0: rw.Field(ref Data.id, "id"); break;
                    case 1: rw.Field(ref Data.number, "number"); break;
                    case 2: OwnerStorage.Field(rw, ref Data.anchor, "anchor"); break;
                    case 3: OwnerStorage.Field(rw, ref Data.color, "color"); break;
                    case 4: rw.Field(ref Data.useAuthorColor, "useAuthorColor"); break;
                    case 5: rw.Field(ref Data.colorAuthorId, "colorAuthorId"); break;
                    case 6: rw.Field(ref Data.resolved, "resolved"); break;
                    case 7: rw.Field(ref Data.awaitingReview, "awaitingReview"); break;
                    case 8: LayerDataStorage.List(rw, ref Data.messages, MessageRecord.Item, "messages"); break;
                    default: rw.EndWrite(); break;
                }
            }
            internal static readonly RecordSchema<ThreadRecord> Schema =
                StorageApi.CreateSchema<ThreadRecord>(_ => new ThreadRecord(new WhimTexComment { id=null, number=0, anchor=default, color=new UnityEngine.Color32(48,96,133,255), useAuthorColor=false, colorAuthorId=null, resolved=false, awaitingReview=false, messages=new List<WhimTexCommentMessage>() }));
        }
        internal sealed class MessageRecord : ITransferable, IStorageExtensible
        {
            public ExtensionData Extensions { get; set; }
            internal WhimTexCommentMessage Data;
            internal MessageRecord(WhimTexCommentMessage value) { Data=value; }
            internal static readonly TransferItem<WhimTexCommentMessage> Item = (ReadWriter rw, ref WhimTexCommentMessage value) => TransferValue(rw, ref value);
            internal static void TransferValue(ReadWriter rw, ref WhimTexCommentMessage value, string name = null)
            {
                if (name != null && rw.PrepareCustomField(name)) return;
                var record = rw.IsReading || value==null ? null : new MessageRecord(value);
                rw.Value(ref record,Schema);
                if(rw.IsReading) value=record?.Data;
            }
            public void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.comment-message", "recordVersion");
                rw.DefineVersion(1, 1);
                while(rw.Next()) switch(rw.FieldID)
                {
                    case 0: rw.Field(ref Data.id, "id"); break;
                    case 1: rw.Field(ref Data.author, "author"); break;
                    case 2: rw.Field(ref Data.authorId, "authorId"); break;
                    case 3: OwnerStorage.Field(rw, ref Data.authorColor, "authorColor"); break;
                    case 4: rw.Field(ref Data.text, "text"); break;
                    case 5: rw.Field(ref Data.createdUtcTicks, "createdUtcTicks"); break;
                    case 6: rw.Field(ref Data.editedUtcTicks, "editedUtcTicks"); break;
                    case 7: LayerDataStorage.List(rw, ref Data.attachments, AttachmentRecord.Item, "attachments"); break;
                    case 8: rw.Field(ref Data.agentWorkId, "agentWorkId"); break;
                    case 9: rw.Field(ref Data.agentContentHash, "agentContentHash"); break;
                    default: rw.EndWrite(); break;
                }
            }
            internal static readonly RecordSchema<MessageRecord> Schema =
                StorageApi.CreateSchema<MessageRecord>(_ => new MessageRecord(new WhimTexCommentMessage { id=null, author="User", authorId=null, authorColor=default, text=null, createdUtcTicks=0, editedUtcTicks=0, attachments=new List<WhimTexCommentAttachment>(), agentWorkId=null, agentContentHash=null }));
        }
        internal sealed class AttachmentRecord : ITransferable, IStorageExtensible
        {
            public ExtensionData Extensions { get; set; }
            internal WhimTexCommentAttachment Data;
            internal AttachmentRecord(WhimTexCommentAttachment value) { Data=value; }
            internal static readonly TransferItem<WhimTexCommentAttachment> Item = (ReadWriter rw, ref WhimTexCommentAttachment value) => TransferValue(rw, ref value);
            internal static void TransferValue(ReadWriter rw, ref WhimTexCommentAttachment value, string name = null)
            {
                if (name != null && rw.PrepareCustomField(name)) return;
                var record = rw.IsReading || value==null ? null : new AttachmentRecord(value);
                rw.Value(ref record,Schema);
                if(rw.IsReading) value=record?.Data;
            }
            public void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.comment-attachment", "recordVersion");
                rw.DefineVersion(1, 1);
                while(rw.Next()) switch(rw.FieldID)
                {
                    case 0: rw.Field(ref Data.layerId, "layerId"); break;
                    case 1: rw.Field(ref Data.assetGuid, "assetGuid"); break;
                    case 2: rw.Field(ref Data.localId, "localId"); break;
                    case 3: rw.Field(ref Data.name, "name"); break;
                    case 4: MaskRecord.TransferValue(rw, ref Data.mask, "mask"); break;
                    default: rw.EndWrite(); break;
                }
            }
            internal static readonly RecordSchema<AttachmentRecord> Schema =
                StorageApi.CreateSchema<AttachmentRecord>(_ => new AttachmentRecord(new WhimTexCommentAttachment { layerId=null, assetGuid=null, localId=0, name=null, mask=null }));
        }
        internal sealed class MaskRecord : ITransferable, IStorageExtensible
        {
            public ExtensionData Extensions { get; set; }
            internal WhimTexCommentMask Data;
            internal MaskRecord(WhimTexCommentMask value) { Data=value; }
            internal static readonly TransferItem<WhimTexCommentMask> Item = (ReadWriter rw, ref WhimTexCommentMask value) => TransferValue(rw, ref value);
            internal static void TransferValue(ReadWriter rw, ref WhimTexCommentMask value, string name = null)
            {
                if (name != null && rw.PrepareCustomField(name)) return;
                var record = rw.IsReading || value==null ? null : new MaskRecord(value);
                rw.Value(ref record,Schema);
                if(rw.IsReading) value=record?.Data;
            }
            public void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.comment-mask", "recordVersion");
                rw.DefineVersion(1, 1);
                while(rw.Next()) switch(rw.FieldID)
                {
                    case 0: rw.Field(ref Data.version, "version"); break;
                    case 1: rw.Field(ref Data.id, "id"); break;
                    case 2: rw.Field(ref Data.width, "width"); break;
                    case 3: rw.Field(ref Data.height, "height"); break;
                    case 4: rw.Field(ref Data.coverageDeflate, "coverageDeflate"); break;
                    case 5: rw.Field(ref Data.sha256, "sha256"); break;
                    case 6: ProjectiveStorageRecord.TransferValue(rw, ref Data.localToCanvas, "localToCanvas"); break;
                    default: rw.EndWrite(); break;
                }
            }
            internal static readonly RecordSchema<MaskRecord> Schema =
                StorageApi.CreateSchema<MaskRecord>(_ => new MaskRecord(new WhimTexCommentMask { version=1, id=null, width=0, height=0, coverageDeflate=null, sha256=null, localToCanvas=ProjectiveMatrix.Identity }));
        }
    }
}
