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
        static readonly StorageRegistry Registry = new StorageRegistry().Register(CommentsRecord.Schema).Seal();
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
        internal sealed class CommentsRecord : StorageObject
        {
            internal List<WhimTexComment> Values=new();
            internal static readonly RecordSchema<CommentsRecord> Schema = new RecordSchema<CommentsRecord>(
                "whimtex.comments", _ => new CommentsRecord(),new[]{new RecordLayout(1,1,new FieldKey(0,"threads"))});
            public override void Transfer(ReadWriter rw)
            {
                while(rw.Next()) switch(rw.FieldID) {
                    case 0: LayerDataStorage.List(rw,ref Values,ThreadRecord.Item); break;
                    default: rw.EndWrite(); break;
                }
                WhimTexDocument.ValidateCommentList(Values);
            }
        }
        internal sealed class ThreadRecord : StorageObject
        {
            internal WhimTexComment Data;
            internal ThreadRecord(WhimTexComment value) { Data=value; }
            internal static readonly RecordSchema<ThreadRecord> Schema = new RecordSchema<ThreadRecord>(
                "whimtex.comment", _ => new ThreadRecord(new WhimTexComment { id=null, number=0, anchor=default, color=new UnityEngine.Color32(48,96,133,255), useAuthorColor=false, colorAuthorId=null, resolved=false, awaitingReview=false, messages=new List<WhimTexCommentMessage>() }), new[] { new RecordLayout(1,1,
                new FieldKey(0,"id"),
                new FieldKey(1,"number"),
                new FieldKey(2,"anchor"),
                new FieldKey(3,"color"),
                new FieldKey(4,"useAuthorColor"),
                new FieldKey(5,"colorAuthorId"),
                new FieldKey(6,"resolved"),
                new FieldKey(7,"awaitingReview"),
                new FieldKey(8,"messages")) });
            internal static readonly TransferItem<WhimTexComment> Item = TransferValue;
            internal static void TransferValue(ReadWriter rw, ref WhimTexComment value)
            {
                var record = rw.IsReading || value==null ? null : new ThreadRecord(value);
                rw.Value(ref record,Schema);
                if(rw.IsReading) value=record?.Data;
            }
            public override void Transfer(ReadWriter rw)
            {
                while(rw.Next()) switch(rw.FieldID)
                {
                    case 0: rw.Field(ref Data.id, "id"); break;
                    case 1: rw.Field(ref Data.number, "number"); break;
                    case 2: OwnerStorage.Field(rw,ref Data.anchor); break;
                    case 3: OwnerStorage.Field(rw,ref Data.color); break;
                    case 4: rw.Field(ref Data.useAuthorColor, "useAuthorColor"); break;
                    case 5: rw.Field(ref Data.colorAuthorId, "colorAuthorId"); break;
                    case 6: rw.Field(ref Data.resolved, "resolved"); break;
                    case 7: rw.Field(ref Data.awaitingReview, "awaitingReview"); break;
                    case 8: LayerDataStorage.List(rw,ref Data.messages,MessageRecord.Item); break;
                    default: rw.EndWrite(); break;
                }
            }
        }
        internal sealed class MessageRecord : StorageObject
        {
            internal WhimTexCommentMessage Data;
            internal MessageRecord(WhimTexCommentMessage value) { Data=value; }
            internal static readonly RecordSchema<MessageRecord> Schema = new RecordSchema<MessageRecord>(
                "whimtex.comment-message", _ => new MessageRecord(new WhimTexCommentMessage { id=null, author="User", authorId=null, authorColor=default, text=null, createdUtcTicks=0, editedUtcTicks=0, attachments=new List<WhimTexCommentAttachment>(), agentWorkId=null, agentContentHash=null }), new[] { new RecordLayout(1,1,
                new FieldKey(0,"id"),
                new FieldKey(1,"author"),
                new FieldKey(2,"authorId"),
                new FieldKey(3,"authorColor"),
                new FieldKey(4,"text"),
                new FieldKey(5,"createdUtcTicks"),
                new FieldKey(6,"editedUtcTicks"),
                new FieldKey(7,"attachments"),
                new FieldKey(8,"agentWorkId"),
                new FieldKey(9,"agentContentHash")) });
            internal static readonly TransferItem<WhimTexCommentMessage> Item = TransferValue;
            internal static void TransferValue(ReadWriter rw, ref WhimTexCommentMessage value)
            {
                var record = rw.IsReading || value==null ? null : new MessageRecord(value);
                rw.Value(ref record,Schema);
                if(rw.IsReading) value=record?.Data;
            }
            public override void Transfer(ReadWriter rw)
            {
                while(rw.Next()) switch(rw.FieldID)
                {
                    case 0: rw.Field(ref Data.id, "id"); break;
                    case 1: rw.Field(ref Data.author, "author"); break;
                    case 2: rw.Field(ref Data.authorId, "authorId"); break;
                    case 3: OwnerStorage.Field(rw,ref Data.authorColor); break;
                    case 4: rw.Field(ref Data.text, "text"); break;
                    case 5: rw.Field(ref Data.createdUtcTicks, "createdUtcTicks"); break;
                    case 6: rw.Field(ref Data.editedUtcTicks, "editedUtcTicks"); break;
                    case 7: LayerDataStorage.List(rw,ref Data.attachments,AttachmentRecord.Item); break;
                    case 8: rw.Field(ref Data.agentWorkId, "agentWorkId"); break;
                    case 9: rw.Field(ref Data.agentContentHash, "agentContentHash"); break;
                    default: rw.EndWrite(); break;
                }
            }
        }
        internal sealed class AttachmentRecord : StorageObject
        {
            internal WhimTexCommentAttachment Data;
            internal AttachmentRecord(WhimTexCommentAttachment value) { Data=value; }
            internal static readonly RecordSchema<AttachmentRecord> Schema = new RecordSchema<AttachmentRecord>(
                "whimtex.comment-attachment", _ => new AttachmentRecord(new WhimTexCommentAttachment { layerId=null, assetGuid=null, localId=0, name=null, mask=null }), new[] { new RecordLayout(1,1,
                new FieldKey(0,"layerId"),
                new FieldKey(1,"assetGuid"),
                new FieldKey(2,"localId"),
                new FieldKey(3,"name"),
                new FieldKey(4,"mask")) });
            internal static readonly TransferItem<WhimTexCommentAttachment> Item = TransferValue;
            internal static void TransferValue(ReadWriter rw, ref WhimTexCommentAttachment value)
            {
                var record = rw.IsReading || value==null ? null : new AttachmentRecord(value);
                rw.Value(ref record,Schema);
                if(rw.IsReading) value=record?.Data;
            }
            public override void Transfer(ReadWriter rw)
            {
                while(rw.Next()) switch(rw.FieldID)
                {
                    case 0: rw.Field(ref Data.layerId, "layerId"); break;
                    case 1: rw.Field(ref Data.assetGuid, "assetGuid"); break;
                    case 2: rw.Field(ref Data.localId, "localId"); break;
                    case 3: rw.Field(ref Data.name, "name"); break;
                    case 4: MaskRecord.TransferValue(rw,ref Data.mask); break;
                    default: rw.EndWrite(); break;
                }
            }
        }
        internal sealed class MaskRecord : StorageObject
        {
            internal WhimTexCommentMask Data;
            internal MaskRecord(WhimTexCommentMask value) { Data=value; }
            internal static readonly RecordSchema<MaskRecord> Schema = new RecordSchema<MaskRecord>(
                "whimtex.comment-mask", _ => new MaskRecord(new WhimTexCommentMask { version=1, id=null, width=0, height=0, coverageDeflate=null, sha256=null, localToCanvas=ProjectiveMatrix.Identity }), new[] { new RecordLayout(1,1,
                new FieldKey(0,"version"),
                new FieldKey(1,"id"),
                new FieldKey(2,"width"),
                new FieldKey(3,"height"),
                new FieldKey(4,"coverageDeflate"),
                new FieldKey(5,"sha256"),
                new FieldKey(6,"localToCanvas")) });
            internal static readonly TransferItem<WhimTexCommentMask> Item = TransferValue;
            internal static void TransferValue(ReadWriter rw, ref WhimTexCommentMask value)
            {
                var record = rw.IsReading || value==null ? null : new MaskRecord(value);
                rw.Value(ref record,Schema);
                if(rw.IsReading) value=record?.Data;
            }
            public override void Transfer(ReadWriter rw)
            {
                while(rw.Next()) switch(rw.FieldID)
                {
                    case 0: rw.Field(ref Data.version, "version"); break;
                    case 1: rw.Field(ref Data.id, "id"); break;
                    case 2: rw.Field(ref Data.width, "width"); break;
                    case 3: rw.Field(ref Data.height, "height"); break;
                    case 4: rw.Field(ref Data.coverageDeflate, "coverageDeflate"); break;
                    case 5: rw.Field(ref Data.sha256, "sha256"); break;
                    case 6: ProjectiveStorageRecord.TransferValue(rw,ref Data.localToCanvas); break;
                    default: rw.EndWrite(); break;
                }
            }
        }
    }
}
