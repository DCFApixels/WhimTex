---
layout: default
search_exclude: true
title: TIFF document format
parent: Technical reference
nav_order: 2
lang: en
permalink: /reference/tiff-format/
---

# TIFF document format
{: .no_toc }

TIFF has been WhimTex's main editable document format since version 0.11.0.
An image-backed document is stored as one `*.tiff` file. The file is both a normal
Unity-importable texture and a document container. The visible TIFF image is the last saved
composite; the editable model and Drawing data are stored after the image data in a WhimTex
container.

This page describes the current format implemented by the package. It is an implementation
reference, not a promise that arbitrary image editors will preserve the document payload.

## HLSL effect ownership and unsupported references

The editable model's `Layer.fx` is a `List<ShaderFX>` of document-owned HLSL effects.
The model stores independent `{id,name,active,program}` records. Optional `formerIds`
resolve owner-scoped aliases; canonical IDs take priority. Shared mutable FX and `{ref:id}`
entries are rejected. No `fxVersion` is added; the layer and explicit program contracts
own their versions. Shared source code does not share parameter state.
Old `$type/$id/$name/$ref/shaderKey` FX metadata is rejected. The same
explicit shader persistence field lists drive JSON and TIFF records. Each
instance has independent parameter values and enabled state. Project/package and user-library presets may link
to marked `.hlsl` sources by declared ID and exact version, with embedded fallback programs; inline HLSL remains
supported. Shared source code does not share mutable FX settings. Compiled Unity Shaders and
internal Materials are execution resources, not external FX entries.

For a linked `.hlsl` preset, **Code → Embed Copy** detaches the source link and keeps editable
code and values in the document. It does not reintroduce external ShaderFX asset references.

Current JSON/TIFF models containing external Material, Shader or ShaderFX `.asset` references in
`fx` are rejected by the shared strict reader, including unresolved references. Pre-v1 TIFF
encodings are rejected by the container reader before reading the model.
External FX references are not treated as missing optional assets or converted to HLSL.
There is no automatic migration or document rewrite;
keep originals and use a matching older checkout. The same boundary applies to
[document/clipboard JSON](JSON_FORMAT.md#asset-references). It does not remove external texture
parameters or marked HLSL source links.

## Custom gradient keys

The native model retains both automatic gradient data and independent manual
`customKeys`/`customColorMode`, including inactive curves and the conversion diagnostic
`customApproximationError`. A manual key stores `id`, `channel`, `time`, `value`,
`inTangent`, `outTangent`, `inMode`, `outMode`, `broken`, `inWeight`, `outWeight` and
`weightedMode`. `customCurveFormat:1` identifies weighted Bezier data; unsupported older
Custom records are rejected without migration. Values, handles and IDs are preserved;
there are no persistent links or marker groups. The strict gradient-field reader rejects
an explicit obsolete `link` field, including zero, without migration or rewriting the file.

Markers are derived from all channels sorted by time/ID. Keys within 0.00001 of each
earliest cluster anchor share a marker; this is not transitive. Track filtering happens
inside those clusters. This presentation does not change stored times or curve evaluation.
See the [shared curve contract](AI/README.md#custom-channel-curves) and the
[atomic movement/deletion API](AgentAPI.md#custom-gradient-settings).

## Optional comments

Canvas annotations are stored in the optional `comments` block, separate from the main
`document` model and composite pixels. The block is omitted when the thread list is empty;
resolved threads remain stored. Missing blocks load as an empty list. A malformed known
block fails loading with a comment-specific diagnostic rather than silently losing notes.

Its payload uses WTRW encoding 2 with a `whimtex.comments` record (layout 1), whose field 0
contains threads. Previous tagged comment payloads are unsupported.
Malformed WTRW is rejected without trying another decoder. Each thread has a stable `id`, permanent `number`,
bottom-left normalized canvas `anchor`, opaque RGB `color`, mutually exclusive `resolved` / `awaitingReview`
flags and `messages`. Both flags false means In Progress; `awaitingReview` means Awaiting Review;
`resolved` means Resolved. Missing flags default to false. Conflicting flags are rejected. These are explicit
document task states, never per-user read receipts; opening or reading a discussion does not modify them.
Each message contains
`id`, `author`, plain `text`, `createdUtcTicks`, `editedUtcTicks` and optional `attachments`. Attachments retain
a local document layer ID or an asset GUID plus local file ID, and a fallback name. They
reference content rather than embedding it; missing targets remain identifiable. A message
may carry `agentWorkId` and `agentContentHash` for the agent feedback contract.
Thread and message IDs are globally unique
within the document. Coordinates must be finite but may fall outside 0..1 after a crop.
Crop, flips and quarter turns remap anchors; Scale preserves normalized positions.

Assigned numbers are positive and unique within the document. Omitted/zero numbers are assigned once
in list order after the highest existing number. The main document's `commentNumberSequence` stores
the high-water mark, including after deleting every discussion; it is omitted from layer fragments.
An exhausted Int32 sequence rejects new threads instead of reusing a number. `editedUtcTicks` defaults
to zero (never edited); nonzero values must be at or after creation and within DateTime's UTC range.
Editor drafts, search/filter settings and card layout are not document data and are not written to TIFF/JSON.

Limits: 4096 threads, 1..128 messages per thread, 16384 UTF-16 code units per message and
128 per author. IDs, authors and messages must be nonblank valid Unicode; timestamps are
valid UTC ticks. Marker color components are finite 0..1, with alpha exactly 1. The default
for an omitted stored color is RGB (48, 96, 133) / 255. Optional `useAuthorColor` defaults to
false, preserving every older color as manual. New UI threads default to automatic color:
a deterministic nickname hue with the original blue's HSV saturation/value, or the creator's
chosen preference. `colorAuthorId` is an optional local profile GUID (32 hexadecimal characters,
null/empty when unassigned), not a Unity account ID. It keeps local ownership across nickname
changes. `color` retains the latest portable snapshot: other profiles keep it; matching local
profiles refresh it on opening the document or changing preferences. Manual colors remain fixed.
Messages separately retain optional `authorId` (the same local profile GUID format) and
`authorColor` (opaque RGBA in 0..1). An omitted/all-zero `authorColor` means no saved snapshot;
the displayed color resolves from the matching local profile, then the saved snapshot or the
author-name hue. Older messages can match the root thread's profile or, without an ID, the current
nickname. This colors the stripe beside the author independently of manual thread colors.
New UI messages keep this identity and color across renaming, replies, edits, Undo and saves.
The encoded block is limited to 16 MiB and uses the normal
compression/integrity handling. Draft text is UI-local until Post/Save. Comments never
enter layer composition, thumbnails, image export or pixel clipboard data. Each message
allows at most 32 attachments; names are limited to 1024 UTF-16 code units.

Selection attachments contain a `WhimTexCommentMask` in the same optional `comments` block,
with no external texture asset. Version 1 stores nonzero-bounds-cropped R8 coverage in
`coverageDeflate` (Deflate bytes as base64), decoded-byte `sha256` (SHA-256/base64), width/height,
a document-unique GUID `id` and affine `localToCanvas`. Rows are bottom-first; values 0..255
retain exact coverage. The map places local UV in canvas UV and changes with Crop/Orientation;
Scale changes the canvas size while keeping the UV map. Original pixels, including those outside
a cropped canvas, survive. Restore/generation uses nearest source samples at canvas pixel centres.
Decoding validates size, checksum, nonempty cropped bounds and placement. Unsupported mask versions,
corrupt data and budgets fail explicitly. Limits: 16,777,216 source pixels per mask, 67,108,864 total,
16384 per axis, plus the existing 16 MiB encoded comments block. Layer/asset/mask are mutually
exclusive per attachment. JSON retains the same mask data; layer fragments omit it with comments.

Optional `agentReceipts` belong to the main document model. They record completed work/request
IDs, canonical request hashes, result JSON and UTC ticks. The limits are 2048 entries,
262144 characters per result and 4 MiB of combined metadata. Empty histories are omitted
from document JSON; layer fragments omit them. They do not force an empty comments block
to be written. See [agent work recovery](AgentAPI.md#comment-discussions).

## Physical layout

```text
TIFF header, directory and image strips
  └─ native composite image used by Unity's TextureImporter
WHIMTXV1 container
  ├─ magic + binary framing version (1) + block count
  ├─ block directory (name, compression, raw length, stored length)
  ├─ stored block bytes
  └─ integrity:sha256 manifest
footer: int64 container length + WHIMTXV1
```

The current format is **v1**, identified by the new `WHIMTXV1` marker. The binary framing
version is fixed at 1, independently of future model revisions, so the container can still be
read before document migrations run. Comments and texture descriptors also use typed WTRW records.
These are internal encodings, with no additional public JSON schema field.
The model has three semantic versions: `documentVersion`, each `layerVersion`, and each
`behaviourVersion`. The registry, migrations and minimum lossless document/layer/behaviour version
selection remain available. Binary schemas and [authoring JSON](JSON_FORMAT.md#versions-and-persistent-identities)
have independent registered layouts.
Old `WHIMTEXD` containers and tagged document models are rejected without conversion.
Channel routing is stored at `layers[].rendering.channelMapping`.

The container is a binary appendage, not a ZIP archive and not a second Unity asset. The TIFF
part remains a valid image for Unity. The footer gives WhimTex the exact start and length of the
appendage without scanning the whole file. A cheap document check reads the TIFF signature and
footer; the importer also keeps a `whimtex.document` marker in `.meta` after import.

The image strips use the TIFF carrier's normal encoding. WhimTex writes LDR data as 8-bit samples
and can write Float32 samples for HDR or explicit `Precision → Float32`. The RGB sRGB flag is stored
in the small `carrier` block; alpha is always linear. GPU compression, mipmaps, sprite slicing and
platform overrides belong to Unity's normal Texture Importer and are not part of this container.

## Blocks and model

The `document` block uses `WTRW` encoding 2 and explicit typed records. This pre-release
cleanup deliberately stops reading the preceding tagged model, `WTDocument\0` JSON,
and intermediate WTRW layouts, including encoding 1. Their originals are never converted
or overwritten on open. TIFF/container framing is unchanged. StreamingStorage encoding 2
adds extended StorageLayout IDs with bounded payloads; record versions remain independent.

### Streaming model records

The current supported record layouts are:

| Record | Layout / minimum reader | Contents |
| --- | --- | --- |
| `whimtex.document` | 3 / 3 | Dimensions, pixel scale, layers, typed document settings, write mode |
| `whimtex.layer` | 4 / 4 | Stable ID, name, enable/clipping flags, children, settings, typed behaviour and independent FX |
| Shader program | 2 / 2 | Both Graph/Code branches, source-block references, parameters and preset link |
| Shader parameter | 4 / 4 | Values, controls and typed Texture2D/Texture2DArray/Texture3D references |
| Shader layer | 2 / 2 | Input settings, typed texture reference and program |
| Graph node | 3 / 3 | Node state, ports, preview state, Dropdown options and collapsed ports |
| Evolved chunked collection owners | 2 / 2 | Chunked Shape/Morph arrays, brush parameters and document history/settings |
| Other typed behaviours, texture descriptors and comments | 1 / 1 | Their explicit current schemas |

Field IDs remain stable and retired IDs are reserved. Current application contracts
register one supported layout each. New post-release layouts can use the existing
migration, minimum-reader and lossless version-selection mechanisms; removing old
application adapters does not remove those mechanisms from StreamingStorage.

Every built-in layer has a typed behaviour contract: Color/Noise, Shader, Gradient,
Shape, Vector, Text, Drawing/File, SDF/Outline/Pending, groups and processing layers.
Unsupported custom behaviours fail clearly instead of being serialized as JSON.
Document settings, comments, attachments, curves, gradients, brush dynamics, graph
functions/subgraphs, ports and parameter layouts also use explicit records.

The live model is restored directly from records. There is no intermediate full JSON
tree, JSON behaviour record, empty FX JSON envelope, graph JSON string or texture-reference
JSON string. Small resource resolvers are shared with authoring JSON; this is validation
reuse, not a second persisted representation. Public document/clipboard JSON remains
supported and distinct from diagnostic record JSON. Its document/layer/behaviour
versions are currently 1; binary layout numbers do not appear in that authoring contract.

HLSL text is stored in deduplicated `code:sha256:<hash>` blocks. Original Drawing pixels
and sparse tiles use separate texture blocks and sampling metadata; they are not base64
strings in the model. External assets retain GUID/local file ID and fallback path.
Texture3D and Texture2DArray remain project-asset references. Missing optional assets
keep their identity for later resolution. Text retains saved appearance data when its
font is unavailable. Disabled and inactive authoring values remain stored.

Large collections use ordinary WTRW sequences of chunks of at most 65,536 items.
Non-final chunks must be full; the final chunk is nonempty. Null and empty collections
remain distinct. Aggregate budgets and semantic limits still apply. No collection size
switches back to JSON. The `current-storage` test profile covers boundaries, malformed
partitions, large-list Undo/Redo and save/reopen.

## Lazy Drawing loading

Opening a TIFF reads the footer, directory and model first. Original Drawing textures remain as stream-backed
metadata until a render, preview, edit or save actually needs them. Sparse tile blocks are materialized
with the model and validated individually; empty space allocates no blocks. Only requested blocks are read;
its stored-byte checksum is verified before decompression. Unity `Texture2D` objects are created on the main thread;
container I/O and byte-level verification can run in the streaming operation scope.

This keeps a large document from materializing every Drawing layer at once, but it does not make a
large render free: a composite or a changed Drawing layer still needs its working pixels and GPU/CPU
resources. If the file changes after opening, deferred reads are rejected and the document must be
reopened so that the model and its blocks come from one revision.

## Unknown fields of known binary records

The live document retains optional unknown fields of registered records, including a
future record version whose minimum reader is supported. Field IDs and encoded bytes
are replayed unchanged. Native Undo/Redo, editable copies and layer duplication retain
this metadata; fields follow persistent layer, FX, node and parameter IDs rather than
list positions. The public serializer API and WTRW/container framing are unchanged.

Because this reader cannot discover resource references inside unknown fields, it keeps
all original resource blocks in a compressed, Unity-serialized sidecar. New textures use
separate content-derived names while retaining independent mutable texture ownership.
Unchanged saves do not grow the resource set. Editing can retain obsolete resources;
forward-compatible documents therefore use more memory and disk space. The normal,
fully understood path does not create a sidecar. No temporary cache file is required.

For collection records without stable IDs, a fingerprint of their known contents guards
positional ownership. A changed item is rejected rather than assigning its extension
to another item. Use a compatible newer editor to perform such structural edits.
Deleting an owner removes its fields from the saved file; Undo can restore them.
Opaque reference values are copied verbatim: their unknown internal semantics and IDs
cannot be rewritten. Cross-document copies reject conflicting resource names rather
than replacing either block. Copying an FX with unknown fields by itself is refused;
copy its containing layer to preserve the FX metadata and resources. Fully unknown concrete types and unsupported minimum
reader versions remain rejected before creating the working document.

Authoring/clipboard JSON cannot represent these binary extensions. Its normal export
refuses this loss; `AllowDataLoss` explicitly permits exporting only understood data.
TIFF is the preservation path. Malformed retained fields are validated again after
native serialization, and saving remains staged and atomic.

## Save and compatibility rules

Saving is staged to a sibling temporary file, flushed, validated and atomically replaced. The previous
TIFF remains in place until the commit succeeds. An unchanged document can reuse verified compressed
blocks and skip composition/import work when there are no external inputs or time-dependent effects.

Unknown authoring JSON fields, unregistered behaviour IDs and unsupported minimum reader versions
are rejected. Compatible binary extensions follow the preservation rules above. Unresolved optional asset identities are retained and reported. Saving blocks
known incomplete-document data loss by default. Interactive Save/Save As offers a recovery copy, cancellation,
or explicitly accepted saving of the loaded data only; the latter can discard unread data. A copy preserves
the original for recovery, not unread data inside the new file. C# callers can opt in with
`Save(..., allowDataLoss:true)`; automatic saves remain protected. The shared document value reader validates scalar/vector values; binary auxiliary payloads
require exact field tags. Legacy `.asset` documents and TIFF documents using the previous
container marker or tagged document model are unsupported. A matching older checkout
is required to edit them; this checkout does not provide migration.
[Unified JSON](JSON_FORMAT.md) is also supported for editable settings without Drawing pixels or an image carrier.
Ordinary PNG, JPEG, TGA,
EXR and PSD export produces flattened/export files; those exports do not carry editable WhimTex layers.

Do not resave a WhimTex TIFF in an external image editor. Such an editor may rewrite the TIFF and drop
the trailing container, leaving only the composite image. Use **Save As** (TIFF) or the recovery command
to produce a new WhimTex document instead.

## Limits and tooling

The current reader limits the file to 4 GiB, the container to the documented block and model budgets,
and each canvas side to 16384 pixels. These limits are validated before allocation. Agents can inspect
the block directory without materializing the model with `whimtex_storage_inspect`, validate structure with
`whimtex_document_validate`, and compare model/storage/render output with
`whimtex_document_compare`.

For path-based authoring and the window-independent live session, see the [Agent API](AgentAPI.md).

## Typed-only document writes

Current files are read and written only through typed contracts. The reflected tagged
reader/writer, historical JSON adapters and old application layouts are removed.
`current-storage` checks current Save/reopen, copies, native Undo/Redo, retained future
fields/resources, malformed data and rejection of old input without rewriting it.
Generic StreamingStorage migration and binary/JSON compatibility tests remain active.

## Explicit embedded JSON API

The streaming module exposes `rw.JsonField(ref value, schema)` for an explicitly
selected record. It uses normal serializer JSON inside the existing binary String
kind, with Null for nullable records. This additive API does not select JSON as a
fallback for document owners or change existing TIFF layouts. Schemas, migrations,
unknown-data reports and limits apply across the JSON boundary. See the
[module API and format contract](https://github.com/DCFApixels/WhimTex/blob/dev/src/Experimental/StreamingStorage/README.md#explicit-json-fields-in-a-binary-record).
