using System.Collections.Generic;

namespace DCFApixels.WhimTex
{
    public sealed partial class WhimTexDocument
    {
        internal const string CommentsBlockName = "comments";

        internal byte[] EncodeCommentsBlock(WhimTexDocumentContainer container)
        {
            EnsureCommentNumbers();
            if ((comments == null || comments.Count == 0) && storagePreservation?.HasRoot("comments") != true) return null;
            if (container == null) throw CommentError("A document container is required to preserve comments.");
            byte[] bytes = CommentStorage.EncodePreserving(comments ?? new List<WhimTexComment>(), storagePreservation);
            if (bytes.Length > MaximumCommentsBlockBytes) throw CommentError("The comments block exceeds 16 MiB.");
            return bytes;
        }

        internal void WriteCommentsBlock(WhimTexDocumentContainer container, byte[] bytes)
        {
            if (bytes != null) container.Set(CommentsBlockName, bytes);
            else if (container != null && container.Contains(CommentsBlockName)) container.Remove(CommentsBlockName);
        }

    }
}
