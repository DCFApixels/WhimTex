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
The shared model stores independent `{id,name,active,program}` records. Legacy layer-v1
`{ref:id}` entries migrate to separate instances; deterministic new FX IDs and layer-v2
`formerIds` preserve old owner-scoped addresses. Parameter IDs and all program snapshots remain
unchanged during this migration. New saves never share mutable FX objects. No
`fxVersion` is added: the owning layer's `layerVersion` governs FX records and their programs.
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

Its payload uses WTRW encoding 1 with a `whimtex.comments` record (layout 1), whose field 0
contains threads. The previous version-1 tagged `List<WhimTexComment>` remains readable.
Malformed WTRW is rejected without retrying the legacy reader. Each thread has a stable `id`, permanent `number`,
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
read before document migrations run. Auxiliary tagged payloads also retain version 1.
These are internal encodings, with no additional public JSON schema field.
The model has three semantic versions: `documentVersion`, each `layerVersion`, and each
`behaviourVersion`. The registry, migrations and minimum lossless document/layer/behaviour version
selection are shared with [document JSON](JSON_FORMAT.md#versions-and-persistent-identities).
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

The first logical block is `document`. New writes start with `WTRW` and encoding byte 1,
followed by streaming document/layer records with permanent field IDs. The previous
`WTDocument\0` + UTF-8 JSON v1 block remains readable; it changes only on explicit save.
Other model encodings fail explicitly, and malformed WTRW is never retried as JSON.
The WTRW encoding version is independent of the layer layout revision below.
Older builds without a WTRW reader cannot open newly saved editable models.

### Streaming model records

The typed binary `whimtex.document` now uses `documentVersion: 2`, minimum reader 2.
Field 3 (`settingsV1`) is retired, and field 6 contains required typed settings.
The previous document layout 1 remains readable; oversized otherwise valid histories
retain that layout together with the previous tagged comments encoding, so its
reader requirements remain honest. Public authoring/clipboard JSON remains documentVersion 1.
New binary layers use
`layerVersion: 3` for ordinary typed owners, or 4 for Shader layers and layers
with FX. Their minimum reader is 3 or 4 respectively. Layouts 1/2/3 remain readable;
layouts 1/2 have their original JSON bodies and layout 2 retains former FX IDs. The streaming
codec marker, wire kinds, varints, little-endian scalars and framing are unchanged.
The registry accepts `document`/`layer` aliases and emits permanent IDs.

Current typed settings and layer/FX records restore directly into the live model,
without a JSON hierarchy or repeated migration clones. Identity/reference checks
run before allocating owned objects; model validation and failed-load cleanup are
shared with the JSON reader. Historical envelopes, JSON behaviour bridges and older
FX bodies retain the migration path, including mixed old/current documents. This
changes neither record versions nor the binary encoding. Shader texture references
use the typed record layouts below; historical JSON strings remain readable.

| Record / layout | ID → key | Missing-field default |
| --- | --- | --- |
| Document 1 | 0 → width; 1 → height | 512; 512 |
| Document 1 | 2 → pixelScale; 3 → settingsV1 | 1; `{}` |
| Document 1 | 4 → layers; 5 → writeMode | empty array; `FullOptimized` |
| Document 2 | 0–2, 4–5 unchanged; 6 → settings | typed settings required |
| Layer 1–4 | 0 → id; 1 → name | missing ID rejects load; `New Layer` |
| Layer 1–4 | 2 → enabled; 3 → clippingMask; 4 → children | true; false; null |
| Layer 1/2 only | 5 → settingsV1; 6 → behaviourV1 | `{}`; missing behaviour rejects load |
| Layer 3/4 | 7 → settings; 8 → behaviour | both required |
| Layer 3 only | 9 → effectsV1 | empty FX list |
| Layer 4 only | 10 → effects | empty typed FX array |

`whimtex.document-settings` layout 1 fixes fields 0 outputFilter, 1 outputPrecision,
2 outputSrgb, 3 uvReferenceMesh, 4 uvReferenceChannel, 5 uvReferenceSubmesh,
6 colorHistory, 7 lights, 8 ambientColor, 9 layerNameCounters, 10 nextCopyNumber,
11 commentNumberSequence and 12 agentReceipts. Nested light, asset, naming-counter
and receipt records use explicit fields. Asset GUID/local ID/path/type and missing
references are retained; light cookies share the existing texture resource cache.
Production restoration assigns typed settings directly before normal model validation.
Frozen defaults and old-reader requirements belong to these storage layouts.

Comments use nested `whimtex.comment`, `whimtex.comment-message`,
`whimtex.comment-attachment` and `whimtex.comment-mask` layout 1 records. Mask
Deflate/base64 data, checksums and double-precision placement are unchanged.
All previous ID, timestamp, text, count, mask and 16 MiB block checks still apply.
Unknown fields/records are rejected before committed comments are replaced.

Layer slots 5/6 are retired in layout 3 and slot 9 in layout 4; none is reused. Settings contain a typed
`whimtex.layer-settings` record: opacity, blending/routing, transform, source canvas
metric, filtering, group flags and recovery identity. Transform components and all
nine projective-matrix entries remain float64, including inactive values.
`whimtex.color` and `whimtex.noise` are polymorphic records with `behaviourVersion: 1`;
`color`/`noise` aliases read the same types. Their patterns, gradients, custom gradient
keys and weighted animation curves have explicit nested records. Owners capture and
restore their own private fields; these paths do not use reflected JSON field walks.

Shader layers and FX use the following additional records. FX follow the owner's
`layerVersion: 4`; there is no independent `fxVersion`. The program and parameter
records have their own layouts inside that owner contract: programs now use layout 2,
parameters select layouts 1–4 according to the stored data.

| Record / layout | Permanent FieldIDs |
| --- | --- |
| `whimtex.fx` / layer 4 | 0 id; 1 name; 2 active; 3 program; 4 formerIds |
| `whimtex.shader` / behaviour 1 | 0 program; 1 inputMode; 2 inputTexture; 3 inputLayerId; 4 recoveryId |
| `whimtex.shader` / behaviour 2 | 0/1/3/4 unchanged; 5 inputTextureReference (`whimtex.texture`); slot 2 retired; minimum reader 2 |
| `whimtex.shader-program` / 1 | 0 mode; 1 draftGraphV1; 2 workingGraphV1; 3 draftCodeBlock; 4 workingCodeBlock; 5 draftCodeParameters; 6 workingCodeParameters; 7 presetId; 8 presetVersion |
| `whimtex.shader-program` / 2 | 0 mode; 3–8 unchanged; 9 draftGraph; 10 workingGraph (typed graph records; minimum reader 2) |
| `whimtex.shader-parameter` / 1 | 0 id; 1 name; 2 type; 3 valueType; 4 integerValues; 5 floatValue; 6 colorValue; 7 vectorValue; 8 texture; 9 textureSource; 10 textureLayerId; 11 gradientValue; 12 curveValue; 13 transformValue; 14 hasMinimum; 15 hasMaximum; 16 softMinimum; 17 softMaximum; 18 cyclicRange; 19 pixelUnits; 20 minimum; 21 maximum; 22 controls |
| `whimtex.shader-parameter` / 2 | layout 1 plus 23 textureArray (historical JSON string); minimum reader 2 |
| `whimtex.shader-parameter` / 3 | layout 2 plus 24 texture3D (historical JSON string); minimum reader 3 |
| `whimtex.shader-parameter` / 4 | 0–7/9–22 unchanged; 25 textureReference (`whimtex.texture`); 26 textureArrayReference and 27 texture3DReference (`whimtex.asset`); slots 8/23/24 retired; minimum reader 4 |

New captures store every non-null texture reference as a nested record, including
inactive slots and missing assets. Texture2D uses the common asset/embedded descriptor;
arrays and volumes retain asset identities (GUID, local file ID, path and type).
There is no JSON string or base64 descriptor inside these new Shader fields.
Pixel/sampling container blocks and shared resource identity are unchanged. Diagnostic
and authoring JSON still expose the existing `$asset`/`$texture` projections.
Absent typed fields mean null. A parameter without any texture references selects
layout 1, 2 or 3 depending on its declared type; an empty Shader input retains behaviour
layout 1. The writer does not recreate legacy JSON strings to downgrade non-null
references. Historical parameter layouts 1/2/3 and behaviour layout 1 remain readable,
including mixed old/typed descriptors for one resource. The WTRW encoding, FieldIDs,
wire kinds and public serializer API are unchanged; only the affected application
record layouts acquire new versions. Unsupported required readers fail explicitly.

Both Code parameter lists use typed values and typed control metadata, including
groups, conditions, ranges, options, gradients, curves and double transforms.
Inactive fields, null values, IDs and preset fallback state are retained. A program
requires its Draft graph, Draft source reference and both parameter arrays; its
Working graph/source may be null. FX require a program; missing `active` is true
and missing `formerIds` is empty. Parameter defaults are explicitly frozen in
`ShaderParameter.StorageRecord.CreateV1`. Identical immutable source text shares
the existing SHA-256 archive; FX, programs and mutable parameter values remain
independent. Source validation and texture/layer-reference validation still apply.

Program layout 1 remains readable through its complete JSON graph bodies in slots
1/2. New writes retire those slots and use typed graphs in slots 9/10; the nested
program minimum reader is 2. This does not change the WTRW encoding byte, document
version, layer version or behaviour version. The minimum is for the selected typed
representation; the writer does not recreate a legacy JSON graph to downgrade it.
Even inactive Draft/Working graphs use the same record path. The authoring graph's
`version` remains 1 and is distinct from each storage record layout.

Graph records use fixed layout 1, with explicit defaults independent of the node
factory. Nodes retain inactive values, matrix rows, preview selection, annotations,
loop partners and resource values. Links retain the existing string node IDs and
port keys. Function accepted/draft ports, their explicit-empty flag, source include
bindings and Sub Graph interface IDs are preserved. Group/parameter-layout ordering
and empty containers are retained. Readers run the existing graph/reference validators;
the serializer does not compile or apply a draft.

Texture fields retain the existing resource descriptors rather than embedding
pixels in a parameter record. Function bodies, drafts and archived modules refer to
the existing shared immutable source blocks. Full diagnostic JSON materializes
these owners; the production graph path does not construct reflected JSON bodies.

The permanent graph FieldIDs are:

| Record (all layout 1) | FieldID → key |
| --- | --- |
| `whimtex.graph` | 0 version; 1 parameters; 2 parameterLayout; 3 nodes; 4 edges; 5 functions; 6 sources; 7 notes; 8 groups; 9 subGraphs |
| `whimtex.graph-node` | 0 id; 1 kind; 2 position; 3 valueType; 4 literal; 5 matrixRows; 6 constant; 7 swizzle; 8 expression; 9 loopPartnerId; 10 parameterId; 11 option; 12 filterQuality; 13 floorPredicate; 14 adaptiveSharpen; 15 kuwaharaHighPrecision; 16 paletteKeys; 17 rangeLuminance; 18 switchCases; 19 fractal; 20 noiseDimensions; 21 noiseDistribution; 22 noiseMetric; 23 noiseOutput; 24 noiseFiltering; 25 noisePeriodic; 26 scatterPeriodic; 27 halftoneFixedShape; 28 halftoneInverted; 29 noiseInverted; 30 causticsWhiteBalance; 31 inputAngleUnit; 32 outputAngleUnit; 33 rotationOrder; 34 inputColorSpace; 35 outputColorSpace; 36 channel; 37 derivative; 38 heightSource; 39 hdr; 40 wrap; 41 filter; 42 bufferResolution; 43 bufferSize; 44 inputs; 45 functionId; 46 subGraphId; 47 codeSize; 48 codeExpanded; 49 previewExpanded; 50 previewHeight; 51 previewOutput; 52 userColor |
| `whimtex.graph-input` | 0 port; 1 type; 2 value; 3 source; 4 resource |
| `whimtex.graph-edge` | 0 outputNode; 1 outputPort; 2 inputNode; 3 inputPort |
| `whimtex.graph-note` | 0 id; 1 title; 2 contents; 3 position; 4 size; 5 theme; 6 fontSize; 7 hueShift |
| `whimtex.graph-group` | 0 id; 1 title; 2 position; 3 elements |
| `whimtex.graph-parameter-layout` | 0 id; 1 parameterId; 2 kind; 3 containerId; 4 title; 5 hideTitle; 6 headerParameterId; 7 children |
| `whimtex.graph-switch-case` | 0 port; 1 comparison; 2 threshold |
| `whimtex.graph-interface` | 0 id; 1 name; 2 type; 3 value; 4 uvDefault |
| `whimtex.graph-function-port` | 0 name; 1 label; 2 type; 3 direction; 4 value; 5 uvDefault; 6 option; 7 visibleIf; 8 hasRange; 9 minimum; 10 maximum |
| `whimtex.graph-enable-condition` | 0 parameter; 1 notEqual; 2 value |
| `whimtex.graph-function` | 0 id; 1 name; 2 menuPath; 3 inline; 4 fullSource; 5 entryPoint; 6 returnType; 7 returnName; 8 returnValueType; 9 ports; 10 draftPorts; 11 hasDraftPorts; 12 bodyBlock; 13 draftBlock; 14 sourceId; 15 sourcePath; 16 presetId; 17 sourceFingerprint; 18 presetVersion; 19 reflected |
| `whimtex.graph-source` | 0 id; 1 codeBlock; 2 includes |
| `whimtex.graph-include` | 0 requested; 1 sourceId |
| `whimtex.graph-subgraph` | 0 id; 1 name; 2 inputs; 3 outputs; 4 nodes; 5 edges; 6 notes; 7 groups |

Each owner schema declares permanent FieldIDs. C# member order/names may change
without changing those IDs. Enum numeric values in these layouts are frozen wire
identities: reassigning them requires a new layout/migration. Missing fields use
layout-specific defaults; explicit null stays null. Nonfinite numbers and unknown
enum values fail, except that animation-curve tangents may contain infinity.

Gradient, Shape, Group, Boolean Group, Morph Group, Blur, Sharpen, Normal Map and
Make Seamless also use explicit behaviour-layout-1 records. Their canonical IDs
are `whimtex.gradient`, `whimtex.shape`, `whimtex.group`, `whimtex.booleangroup`,
`whimtex.morphgroup`, `whimtex.blur`, `whimtex.sharpen`, `whimtex.normalmap` and
`whimtex.makeseamless`; short IDs are reader aliases. Layer stays at 3 (4 with FX),
document at 1 and WTRW at byte 1. Older readers without a registered behaviour
reject it explicitly; a known layer version alone does not imply support for all owners.

| Behaviour record | Permanent fields, in FieldID order starting at 0 |
| --- | --- |
| `whimtex.gradient` | 0 gradientType; 1 gradient; 2 freeform; 3 mesh; 4 circularRepetitions; 5 circularStartAngle; 6 circularWrapMode; 7 recoveryId |
| `whimtex.shape` | 0 kind; 1 fillColor; 2 fillMode; 3 gradient; 4 freeform; 5 gradientStart; 6 gradientEnd; 7 gradientRepetitions; 8 fill; 9 stroke; 10 strokeColor; 11 strokeMode; 12 strokeGradient; 13 strokeFreeform; 14 strokeGradientStart; 15 strokeGradientEnd; 16 strokeGradientRepetitions; 17 strokeWidth; 18 arcThickness; 19 strokePosition; 20 strokeJoin; 21 strokeCap; 22 miterLimit; 23 dashPattern; 24 dashOffset; 25 lineCap; 26 edgeMode; 27 feather; 28 featherPosition; 29 rectangleCorners; 30 polygonCorners; 31 outerCorner; 32 innerCorner; 33 linkCorners; 34 sides; 35 innerRadius; 36 startAngle; 37 sweepAngle; 38 recoveryId |
| `whimtex.group` | 0 recoveryId |
| `whimtex.booleangroup` | 0 style; 1 referenceSize; 2 edgeMode; 3 appearance; 4 recoveryId |
| `whimtex.morphgroup` | 0 mode; 1 classicLiao; 2 matching; 3 visibilityMask; 4 maskBlend; 5 preserveGeometry; 6 preserveStationaryDetails; 7 interpolation; 8 transitions; 9 recoveryId |
| `whimtex.blur` | 0 strength; 1 radius; 2 distance; 3 angle; 4 arc; 5 center; 6 direction; 7 edges; 8 mode; 9 inputMode; 10 targetLayerId; 11 recoveryId |
| `whimtex.sharpen` | 0 algorithm; 1 strength; 2 radius; 3 threshold; 4 noiseReduction; 5 haloSuppression; 6 channelMode; 7 edges; 8 inputMode; 9 targetLayerId; 10 recoveryId |
| `whimtex.normalmap` | 0 mode; 1 sourceChannel; 2 inputSpace; 3 edges; 4 derivative; 5 alphaMode; 6 output; 7 encoding; 8 strength; 9 blackLevel; 10 whiteLevel; 11 gamma; 12 smoothing; 13 mediumRadius; 14 largeRadius; 15 fineDetail; 16 mediumDetail; 17 largeDetail; 18 lightRemoval; 19 inverted; 20 flipX; 21 flipY; 22 ignoreTransparent; 23 inputMode; 24 targetLayerId; 25 recoveryId |
| `whimtex.makeseamless` | 0 quiltingEdges; 1 quiltingWidth; 2 quiltingAlongSearch; 3 quiltingFeather; 4 quiltingContrastCompensation; 5 quiltingContrast; 6 quiltingQuality; 7 quiltingSeed; 8 quiltingChannels; 9 quiltingSeamCorrection; 10 quiltingPoissonEdges; 11 quiltingCorrectionRadius; 12 poissonEdges; 13 mirrorPoissonEdges; 14 offsetPoissonEdges; 15 mode; 16 horizontal; 17 vertical; 18 blendWidth; 19 mirrorTransitionStart; 20 falloff; 21 mirrorContrastCompensation; 22 mirrorContrast; 23 mirrorSeamCorrection; 24 mirrorAutoRadius; 25 mirrorCorrectionRadius; 26 leftEdge; 27 rightEdge; 28 bottomEdge; 29 topEdge; 30 screeningRadius; 31 edgeWidth; 32 offsetTransitionStart; 33 histogramContrast; 34 offsetContrastCompensation; 35 offsetSeamCorrection; 36 offsetAutoRadius; 37 offsetCorrectionRadius; 38 processRed; 39 processGreen; 40 processBlue; 41 processAlpha; 42 inputMode; 43 targetLayerId; 44 recoveryId |

Freeform points, Mesh controls/modes/priorities, Shape corners, Boolean appearance
and Morph transitions/anchors/segments/shared nodes/paths/knots have nested
layout-1 contracts in `LayerDataStorage.cs`. Numeric fields, inactive settings,
empty/null lists and persistent IDs are retained. Reader defaults are explicit
and independent of future tool defaults. Shape corner counts/ranges, all stored
Freeform data, Mesh dimensions and Morph guide/key references retain their validation.
Targeted owners expose their input mode and target ID to pre-bind reference validation.

The wire limit remains 65,536 items per sequence. Valid larger application lists
use layout 2 and nested ordinary sequences, with no JSON fallback. Non-final chunks
contain exactly 65,536 items; the final chunk contains 1–65,536. Null and empty
outer sequences remain distinct; null/empty chunks and short interior chunks are
rejected. The model's 64 MiB budget still applies; at most 1,024 chunks are allowed.
Small lists retain layout 1. A parent may retain its old layout while a nested record
requires reader 2. Previous JSON bridges and old sequence fields remain readable.

| Record requiring layout 2 | Previous field IDs (reserved) → chunk field IDs |
| --- | --- |
| `whimtex.shape` | 23 dashPattern → 39 dashPatternChunks |
| `whimtex.morphgroup` | 8 transitions → 10 transitionChunks |
| `whimtex.morph-transition` | 3 segments → 8 segmentChunks; 4 anchors → 9 anchorChunks; 6 nodes → 10 nodeChunks; 7 guides → 11 guideChunks |
| `whimtex.morph-segment` | 15 marks → 16 markChunks |
| `whimtex.morph-path` | 0 from → 8 fromChunks; 1 to → 9 toChunks; 7 marks → 10 markChunks |
| `whimtex.brush-dynamics` | 21 hlslParameters → 29 parameterChunks |
| `whimtex.document-settings` | 6 colorHistory → 13 colorHistoryChunks; 9 layerNameCounters → 14 layerNameCounterChunks |

Each new layout declares minimum reader 2; replaced slots are never reinterpreted.
The generic serializer API, WTRW encoding 1 and wire kinds are unchanged. Geometry
limits are independent: Vector/Boolean contour, point and dash limits, Shape corner
counts and the MARCO anchor limit are not relaxed. The `large-collections-storage`
profile covers old-file migration, chunk boundaries, malformed partitions, native
Undo/Redo and TIFF save/reopen, including 65,537 and 131,073 items.
The authenticated pre-change fixtures and `typed-behaviour-storage` profile cover
all nine owners, nested settings, Undo/Redo, copy, production TIFF reopen and pixels.

Vector, SDF, Outline and Pending also use behaviour layout 1, with canonical IDs
and short reader aliases. Layer/document/wire versions remain unchanged.

| Behaviour record | Permanent fields, in FieldID order starting at 0 |
| --- | --- |
| `whimtex.vector` | 0 shapes; 1 referenceSize; 2 edgeMode; 3 feather; 4 featherPosition; 5 brushDraft; 6 recoveryId |
| `whimtex.sdf` | 0 metric; 1 sharpMode; 2 miterLimit; 3 contourMergeDistance; 4 sourceChannel; 5 threshold; 6 distancePosition; 7 inverted; 8 maxDistanceNormalization; 9 sourceOffset; 10 sourceEdges; 11 contourOffset; 12 insideDistance; 13 outsideDistance; 14 profile; 15 encoding; 16 gradient; 17 inputMode; 18 targetLayerId; 19 recoveryId |
| `whimtex.outline` | 0 metric; 1 sharpMode; 2 miterLimit; 3 sourceChannel; 4 outlineColor; 5 outlineWidth; 6 outlineSoftness; 7 outlineOffset; 8 fillCenter; 9 fillColor; 10 outlinePosition; 11 inputMode; 12 targetLayerId; 13 recoveryId |
| `whimtex.pending` | 0 jobId; 1 recoveryId |

Vector reuses the existing shape/contour/point contracts. The nested
`whimtex.vector-brush-draft` layout 1 stores 0 width, 1 height, 2 coverage,
3 tolerance, 4 expansion, 5 frame and 6 shapeId. Coverage is a byte blob, supporting
the full 1024×1024 mask without raising the sequence limit. Frame is Vector4
`(x,y,width,height)`. SDF threshold uses the checked UInt32 representation for byte;
values above 255 fail. Geometry IDs/counts, mask dimensions, finite coordinates,
algorithm restrictions and input references keep their existing validation.
Pending retains its job ID and remains visually empty; storing the ID does not
restart an external job. Runtime raster/distance caches are not serialized.
The `typed-vector-storage` profile checks frozen previous records, all four rendered
outputs, maximum masks, independent copies, native Undo/Redo and TIFF reopen.

Drawing and File now use layout-1 `whimtex.drawing` and `whimtex.file` records.
Drawing fields 0–34 retain original pixels, both baked projective frames, processor
flags, brush/fill/symmetry settings, sparse tiles, source-frame state and recovery ID.
File fields 0–5 retain texture, external path, assignment flag, portable GUID/local ID
and recovery ID. Nested records cover brush dynamics, pressure curves, projective
matrices and signed tile coordinates. Brush Code parameters reuse the common typed
parameter contract, including texture references. Absent fields use frozen defaults.

`whimtex.texture` layout 1 describes an embedded texture or external asset: kind,
block, width, height, format name, mip count, linear flag, GUID, local ID, path and
asset type use fields 0–10. Owned pixel bytes and the 24-byte sampling block keep
their existing format, compression, checksums and budgets. Asset references retain
GUID/local ID lookup and missing-reference preservation. A shared texture is restored
once across Drawing, File, brush tips and remaining stored JSON fields. Drawing owners
are bound before restoring resources; shared deferred pixels can then materialize
without creating an unintended second layer. Unshared base pixels remain deferred.

The `typed-raster-storage` profile authenticates pre-transfer files and checks bytes,
sampling, sparse tiles, binary/JSON parity, independent copies, native Undo/Redo,
TIFF save/reopen and rendered pixels. Older texture descriptors remain readable.

Text uses `whimtex.text` layout 1, fields 0–36: editable text/font/layout/fill,
the saved glyph mask, saved per-character paint and their matching keys/bounds,
plus recovery ID. `whimtex.text-spacing` stores the four em spacing values.
Saved PNG/Deflate strings keep their original representation; this migration
does not change text rasterization or rebake a missing font. The writer prepares
the saved appearance through the same Text method as before. Diagnostic record
JSON retains read values without attempting to render through a missing document.
Missing-font notices and invalid-layout/gradient checks remain in both read paths.
The `typed-text-storage` profile covers previous-file migration, exact stored values,
native Undo/Redo and TIFF reopen with the fixture font available or unavailable.

Oversized legacy lists use an explicit `whimtex.behaviour-json` bridge containing the
complete `{type,behaviourVersion,data}` envelope. Oversized document histories retain
the previous document-settings bridge. Those remaining
JSON keys are frozen contracts and cannot be reinterpreted without migration.

The same typed Transfer supports binary and diagnostic ReadWriter JSON. Public
file/clipboard JSON retains its own envelope and selects lossless layer v1 or v2.
Minimum-version selection is representation-specific: the new typed binary layer
requires v3, or v4 for Shader/FX owners; it does not silently downgrade into the
old JSON-body layout. Earlier readers reject an unsupported minimum reader before dropping data.
Record readers still accept previous WTRW layouts and the preceding WTDocument
v1 model. Opening does not rewrite a file; only explicit saving changes layout.

The live document adapter currently **rejects unknown fields and future records before
creating Unity objects**, even when their minimum reader version is compatible. The generic
serializer can preserve them, but the live model does not yet retain their resource blocks
and unknown state across Undo/copy/save. Rejecting them prevents silent data loss. This stage
therefore does not promise full forward-compatible editing. Model data stays within 64 MiB
and 1024 layers. Typed sequences allow up to 65,536 items for animation-curve keys;
the independent 1024-layer document bound remains enforced. Authoring JSON keeps
the `rendering` wrapper; binary settings use fixed numeric IDs.

Storage-only `{"$texture":"..."}` values hold base64-encoded small binary texture descriptors;
pixel data remains in separate named raw/Deflate blocks. `{"$code":"shader-source:sha256:..."}`
references deduplicate/compress HLSL text in shared blocks. These descriptors are not accepted
in standalone JSON or clipboard content. Ordinary JSON keeps source strings and external
asset identities and requires explicit permission to omit Drawing pixels. Drawing layers use separate named
pixel blocks. Other embedded textures may use their own blocks. Block names and lengths are recorded
in the directory before the block payloads, so the reader can validate bounds before allocating data.
Sparse Drawing data retains the original source frame and a list of signed tile keys.
Each occupied tile is stored as an independent 256 × 256 linear RGBAHalf block with
premultiplied RGB; untouched original-source pixels remain in the original texture.
Tile coordinates do not resize or move the layer's Transform or change its UV frame.
New texture descriptors use WTRW v1 records; legacy descriptor and auxiliary comments readers
retain their binary helpers. New document settings and comments use typed records.
Absent tile fields describe a dense source. Unknown document
fields, types and unsupported versions fail before an incomplete model can be saved.
Embedded pixel storage is limited to 512 MiB per texture and 1 GiB per document before
compression. The original texture and all replacement tiles count toward that total;
an 8192 × 8192 RGBAHalf original fits the individual limit without reducing precision.

Each block is either stored raw or with raw Deflate. The directory records which encoding was used;
there is no assumption that compression makes a block smaller. The required `integrity:sha256` block
contains SHA-256 digests of the stored bytes. It detects truncation or accidental modification; it is
not a cryptographic signature and does not protect against deliberate replacement.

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

Current TIFF saves use explicit typed contracts for every built-in layer behaviour.
The retired reflection-based tagged writer and the JSON behaviour fallback are
removed. Missing typed contracts are rejected explicitly. Historical tagged
texture/comment data, JSON document envelopes and mixed `whimtex.behaviour-json`
records remain readable for migration; a restored document is saved as typed records.
The legacy JSON behaviour record itself cannot be written.

No public ReadWriter API, WTRW encoding, field ID or record layout changed. The
empty `fx` envelope in layer v3 remains byte-for-byte unchanged to preserve the
minimum compatible layout; it is a fixed empty value, not a fallback serializer.
Explicit record JSON diagnostics and public authoring/clipboard JSON remain available.

## Explicit embedded JSON API

The streaming module exposes `rw.JsonField(ref value, schema)` for an explicitly
selected record. It uses normal serializer JSON inside the existing binary String
kind, with Null for nullable records. This additive API does not select JSON as a
fallback for document owners or change existing TIFF layouts. Schemas, migrations,
unknown-data reports and limits apply across the JSON boundary. See the
[module API and format contract](https://github.com/DCFApixels/WhimTex/blob/dev/src/Experimental/StreamingStorage/README.md#explicit-json-fields-in-a-binary-record).
