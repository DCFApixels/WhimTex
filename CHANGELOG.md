# Changelog

All notable changes to WhimTex are documented in this file.

## [Unreleased]

### Removed

- Removed six experimental algorithms from SDF and Outline, including their
  document and API options. The retired algorithms are AAEDT + 8SED, Contour AA,
  Corner Fit AA, Spring Simulation, RBF Your SDF and RBF Dual Contouring.
  The six remaining algorithms keep their IDs (4–9) and Round AA remains the default.

- Removed the Live Quality slider from Canvas View. Painting now uses the previous
  100% setting and still adapts to zoom and screen density. Brush and Pencil
  share the tiled preview and commit path. Preset thumbnails discard temporary
  strokes after rendering.

- Streaming storage removes the public minimum-reader version parameter. Transfer,
  attributes and adapters accept only declared versions, including implicit version 1.
  Compatible optional fields retain their version; structural changes use explicit
  migrations and the oldest lossless writer. Unsupported polymorphic records can
  remain opaque. Binary headers, field encoding and unknown-field preservation stay intact.

- Streaming storage hides the explicit Seal step and unnamed JsonField overloads;
  serializer construction validates and closes registries before IO. Extension data
  is exposed as IStorageExtensible.Extensions. Removed unused lookup/default-value
  helpers and a repeated root-handler lookup. Invalid adapted-root calls now report
  StorageException with adapter.Wrap guidance. Binary encoding, migrations and
  unknown-data preservation are unchanged.

- Streaming storage no longer requires StorageObject or AttributedStorageObject.
  Attribute contracts work on ordinary classes and structs; ITransferable only
  declares Transfer. Optional IStorageExtensible owns unknown data, and reads
  reject unknown data without an owner by default. WhimTex records retain that state explicitly;
  wire encoding, migrations and validation are unchanged.

- Streaming storage no longer exposes handwritten FieldKey/RecordLayout tables,
  RecordSchema constructors, the legacy adapter constructor/CanWrite hook or the
  ActiveStreams counter. Declare contracts and version selection in Transfer or
  attributes; prepared schemas remain usable. Wire encoding, migrations and
  validation are preserved; independent test oracles use a test-only helper.

### Added

- **Color Pickup** in **Brushes → Mix** lets Paint carry a 16×16 sample of
  the colors present at the start of a stroke. Adjust Radius and Detail, or
  control Amount and Retention with pen pressure. Paint Reservoir's Refill
  gradually adds fresh color. Turn off **Auto Clean** to keep color between
  strokes on each mouse button. **Loaded Color** shows the selected brush's
  sample and **Clean** clears it. Settings and library previews start clean.
- Brush settings now draw the sample on a private Drawing layer with the
  canvas brush engine. A colored grid reveals Blur and Smudge. Large tips
  automatically zoom out with the stroke. **Simulate Pressure** switches
  between pen and mouse input and remembers the choice across sessions.
- **Mix Pressure** gives Paint, Erase, Blur and Smudge independent response
  curves. **Paint Reservoir** controls the initial load, refill and depletion
  over distance. Each mouse button keeps its own settings. Switching brush
  recipes preserves the curves and reservoir settings.

- Brush Library restores mouse assignments, favorites and recent entries after
  a preset moves while the editor is closed. New presets carry a stable ID.
  Existing v2 files without an ID are matched by content. If several copies
  match, choose one manually. **Save As…** gives a new file its own ID.
- If a selected preset changed on disk, saving offers **Save As…**, **Cancel**
  or **Overwrite**. A second change during confirmation stops the overwrite
  and preserves the existing file and backup.
- Brush Library unpacks tips in the background and draws visible strokes with
  the same engine as brush settings. Retouch thumbnails use wide color bands
  and two faint horizontal lines. The library spreads costly strokes over
  multiple updates, pauses during fast scrolling and cancels unfinished
  previews when rows leave the viewport.
- Each window caches up to 128 recent brush thumbnails. Reopening the drawer,
  renaming a preset or moving its folder reuses the cached images. Editing
  a preset refreshes only its thumbnail.
- Project and Inspector previews use the canvas blur and smudge algorithms
  for round retouching brushes.

- Open Brush Library from the right toolbar in Canvas View or the preset name
  in Brushes. Browse 11 built-in brushes alongside user and project presets.
  Filter by Paint, Erase, Blur, Smudge or Mix, search names and folders, or
  revisit favorites and the last 12 brushes.
- Create nested brush folders next to Save As or by right-clicking empty space
  in the list. Each folder appears immediately with a unique name selected
  for editing. Press Enter or click away to rename it, or press Esc to keep
  the suggested name. New folders stay visible when empty. Save into the open folder
  or drag brushes and folders within a library. Moves keep mouse assignments,
  favorites and recent history. Dragging a built-in brush creates a copy.
- Click a folder in the Brush Library path to jump to it. On narrow panels,
  **…** lists hidden levels. The mouse Back button goes up one level.
  The window remembers the scroll position for each folder and brush type.
  On return, a fading outline marks the folder you left. Hold a drag over a
  folder for 0.6 seconds to open it, or drop onto a folder in the path.
- Brush Library detects external changes to personal folders and presets,
  and refreshes project brushes after import. It keeps unchanged visible previews
  and defers list updates during a stroke, drag or rename. The ↻ button in the
  footer rescans both sources. When the library identifies an external rename,
  it keeps mouse assignments, favorites, recent entries and the open folder.
- Brush Library row menus rename folders and brushes in place. Built-in and
  package brushes support local names and Reset Name. Open in Explorer opens
  a folder or reveals a preset file. Delete Folder previews the contents before
  confirmation and protects folders with unrelated files.
- Left-click or right-click a stroke to assign it to that mouse button.
  A mouse icon next to the star shows both assignments. Click either preset
  above the filters to find and highlight its row. Only filters hiding that
  preset are cleared. Edit brushes from the row menu.

- Brush now combines Paint, Erase, Blur and Smudge. Set up independent left
  and right mouse brushes in Canvas View or Brushes, with separate tips, colors,
  dynamics and presets. Mix amounts and the sampling source travel with presets.
  The default pair paints with the left button and erases with the right.

- Streaming storage adds KnownType declarations and an inherited unregistered-type
  policy. Opt-in AssemblyQualifiedName references resolve loaded compatible records;
  missing types retain existing unknown-data behavior. Registered IDs and WTRW 2
  encoding remain unchanged; `$clr:` is reserved for runtime type references.

- Streaming storage supports Error/Ignore defaults and per-record Inherit/Ignore/Error
  policies through StorageUnknownData or Transfer. Policies flow through nested records,
  collections and embedded JSON, with local overrides and early conflict checks.
  IStorageExtensible retains each owner's unknown data without stopping policy inheritance.
  Wire validation, limits and mandatory reader-version checks remain enforced;
  discarded data is included in LastReadReport.

- Streaming storage errors include a logical binary byte offset or JSON line/column,
  including embedded JSON envelopes and trailing data, alongside the full field path.
  Original exceptions are preserved; successful IO needs no extra tracking allocations.
- Streaming storage has a reproducible randomized reliability profile: nested
  Transfer/attribute records, lossless version selection, structural migrations,
  unknown-field preservation through older owners, bounded binary/JSON mutations,
  injected IO failures and nested native-allocation rollback. Runtime API and
  encoding are unchanged.
- Streaming storage adapters can declare their contract in Transfer after construction.
  Attribute records can own version-selection and after-read hooks; aliases and custom
  factories no longer require a handwritten field table. Registered roots support IO
  without an explicit schema argument.
- Streaming storage can prepare cached record contracts directly from named
  Transfer fields and version declarations. Compatible additions retain their
  version; owners choose the oldest lossless write and migrate structural changes.
  New version declarations need only one version number; prepared schemas
  remain usable, and the binary layout is unchanged.
- Stable enum IDs and JSON keys can be declared with attributes or registered
  explicitly for external enums, including Flags, nullable values and collections.
  Unknown values and ambiguous mappings fail with diagnostics; unconfigured enums
  keep their numeric representation. The asset-reference record now uses a
  Transfer-defined contract with the same stored fields.

- Streaming storage adds permanent numeric `StorageLayout` IDs, shared registrations,
  cached value handlers and explicit Raw/component transfers. Compatible CLR types
  share one layout; registration verifies binary and JSON test streams before
  publication. Overrides are refused while any serialization operation is active.
  Binary encoding is now WTRW 2, with bounded extended-layout payloads; WTRW 1 is
  intentionally unsupported. Record migrations and unknown-field retention remain.

- Streaming storage supports external `StorageAdapter<T>` contracts with one Transfer
  method and automatic field/collection resolution.
  Adapters retain migrations, polymorphism and unknown fields; `AdaptedValue<T>`
  carries extension state for roots and editable collection elements. Raw collection
  slots reject detectable ambiguous edits instead of silently losing retained data.

- Streaming storage automatically handles Dictionary, HashSet, Queue, Stack,
  NativeArray, NativeList and rectangular arrays in manual and attribute contracts.
  Comparers remain caller-owned; queue/stack order, native allocation ownership,
  collection limits and duplicate checks are explicit. Existing APIs and binary
  wire kinds are retained.

- Streaming storage validates nested dependencies of attribute contracts when the
  registry is sealed. Failures report record, field and collection-index paths
  without allocating diagnostic paths on successful transfers; existing exception
  types, serializer APIs and binary encoding are preserved.

- Optional attribute-driven storage contracts generate cached typed transfers for
  binary and JSON serialization. Explicit field IDs, keys, versions, private fields,
  lists, nested/polymorphic records and embedded JSON reuse the existing wire format,
  migration hooks and unknown-data protection. Existing manual records are unchanged.

- Streaming storage supports explicit `ReadWriter.JsonField` records inside a binary
  stream. The shared serializer writes and reads their JSON with normal migrations,
  unknown-field preservation and aggregate safety limits, using the existing String
  wire kind. Ordinary binary fields and document writing behaviour are unchanged.

- Known binary records retain optional unknown fields and compatible future version
  headers through TIFF save/reopen, native Undo/Redo and document/layer copies.
  Their resource blocks are retained conservatively without overwriting new pixels.
  Ambiguous edits to unaddressed collection items and conflicting resource names
  fail explicitly; authoring JSON requires explicit acceptance of data loss.
  The serializer API and binary encoding remain unchanged.

- **Preview** displays a numeric branch in Image or Height mode with RGBA and
  individual channel selection. The branch value passes through unchanged.
- **Feedback Buffer** feeds an image into the next simulation step at a fixed 30 Hz.
  Use document playback or **Step** and **Reset**, then **Bake to Layer** to keep
  the current RGBA image as a Drawing layer.
- **Nand** returns false only when both Boolean inputs are true.
- **Dropdown** inside a Sub Graph exposes named modes on each instance.
  HLSL and SVM evaluate only the selected branch, and the document saves each instance's choice.
- **Convert to Parameter** exposes a Value in the inspector. **Convert to Value**
  makes a single Parameter node independent. Both preserve the existing connections and support Undo/Redo.
- **Select Unused Nodes** selects nodes outside the output branches in the current graph.
  The selection accounts for every Sub Graph output and Dropdown option.
- The node graph **View** menu can collapse or expand all or selected previews, and
  collapse or expand unconnected ports on selected nodes. The document retains both states.

- Valid large Shape/Morph lists, brush shader parameters, color histories and
  naming counters use typed storage chunks instead of JSON fallback. Undo/Redo
  and TIFF save/reopen retain all elements beyond 65,536. Small and large collections
  share the current layout; serializer APIs, binary encoding and geometry limits
  are unchanged.

- Shader texture references now use typed records for Texture2D, Texture2DArray,
  Texture3D and the layer input. Shared textures, missing asset identities,
  inactive values, Undo/Redo and TIFF save/reopen are preserved. Serializer APIs,
  binary encoding and public authoring JSON remain unchanged.

- Document settings and comments now use explicit typed storage records, including
  lights, UV-mesh references, attachments and selection masks. Missing asset
  references, Undo/Redo and TIFF save/reopen are retained. The serializer API and
  binary encoding are unchanged.

- Text now uses explicit typed storage records while preserving editable text,
  layout, gradients and saved appearance when the font is unavailable. Undo/Redo
  and TIFF save/reopen remain supported; the serializer API and binary encoding
  are unchanged.

- Drawing and File now use explicit typed records, including brush settings and
  texture descriptions. SDR/HDR pixels, mipmaps, sampling, sparse tiles, shared
  texture references and deferred loading are retained. The serializer API and
  binary encoding are unchanged.

- Vector, SDF, Outline and Pending now use explicit typed storage records.
  Vector geometry, editable brush masks, processing input links and reservation
  IDs survive Undo/Redo and TIFF save/reopen; public
  APIs and binary encoding are unchanged.

- Gradient, Shape, Group, Boolean Group, Morph Group, Blur, Sharpen, Normal Map
  and Make Seamless now save through explicit typed storage records. Inactive
  settings, Morph key links and processing input links are retained;
  the binary encoding and public authoring API are unchanged.

- **Spherize** warps UV around a center and supplies a separate antialiased
  circular mask for lenses, droplets and spherical bulges.

- **Sample Texture 3D** reads Unity Texture3D assets at UVW with Point or
  Trilinear filtering, wrap on all three axes, and RGBA and individual outputs.
  Documents retain the asset reference.

- **Gather Texture 2D** reads four neighboring texels of a selected channel,
  with texel offsets, per-tap wrapping and individual corner outputs.

- **Branch On Input Connection** selects a branch inside a Sub Graph according
  to whether its chosen input is connected on each instance. HLSL and SVM
  evaluate the selected branch.

- **Sample Texture 2D Array** reads a slice of a Unity Texture2DArray asset.
  Assign the array directly or share it through a graph parameter.

- **Sample Flow Map** reads a texture at both flow phases and blends the samples.
  It offers Wrap, Filter, RGBA and individual channel outputs.

- **Flow Map** in Shader Graph provides two offset UV outputs and a blend weight
  for smoothly looping texture or procedural sampling.

- **Halftone** in Shader Graph creates an ink mask with round dots, square dots or
  lines, adjustable coverage and soft edges. Fixed Shape evaluates Ink at each
  rotated cell's center. The node and Halftone FX share the screen calculation.

- Added a streaming storage module with one explicit
  ReadWriter contract for JSON and binary data, stable field/type IDs, versioned
  layouts, minimum compatible export versions and preservation of unknown fields.
  The buffered binary path supports packed numeric arrays and avoids per-field
  allocations for known numeric records. TIFF document/layer envelopes now use it.
  Presets, public authoring JSON and native Undo retain their contracts.

- **Measure** displays length at the midpoint of an editable canvas segment and the angle beside an arc at the first endpoint. The Canvas View header shows the horizontal and vertical offsets. Create a guide from the segment to paint along it with Brush or Pencil.

- **Sample Flipbook Blending** samples neighboring atlas frames and blends their RGBA channels by the fractional frame. It shares Flipbook's row order and Sample Texture's wrap and filter controls.
- **Channel Mask**, **Flip** and **Invert Colors** keep, negate or invert selected channels. The output retains the numeric input width. Invert Colors starts with RGB selected and leaves alpha unchanged by default. All four nodes support HLSL and SVM previews.

- Added a Shader Graph probe for agents. Read a Shader layer or FX as compact JSON that can be reused directly as `draftGraph`, or render an individual node output to PNG.

- Edit Morph can bake a Raster pair’s Linear or Automatic Curve motion into a signed EXR in frame A coordinates. The new **WhimTex/Sprites/Baked Morph** shader plays the transition on a SpriteRenderer using the two frames and one map.

- Document format **v1** adds independent `documentVersion`, `layerVersion` and
  `behaviourVersion` contracts, permanent behaviour IDs and short aliases. JSON
  and TIFF share the same records and data-only migration pipeline. Document, layer and
  behaviour writers select the earliest registered lossless export, verifying
  it by upgrading back to the complete current state, including inactive settings
  and disabled effects. TIFF retains separate Drawing pixels and shared shader sources.

- The Transform tool fits its handles to painted pixels on a single Drawing layer, including strokes beyond the canvas. The handles edit the layer's existing Transform and preserve source UVs. On large drawings, the first fit skips tiles already enclosed by the measured bounds and shows the handles as soon as the bounds are ready.

- **Morph Group** animates enabled child layers in order on the experimental timeline. Each transition has its own duration and paired control points.
  Raster guides support local source choice and tone correction with editable width, feather and strength. At the midpoint, drag the handles on **Result** to adjust width and feather. Closed paired curves can separate foreground and background during interpolation.
  Raster uses **Liao** for all image pairs. Groups saved with Local Contrast open in Liao with their guides and transition durations intact. The **Raster Method** selector has been removed from **Edit Morph** and **Layer Settings**.
  Liao compares rotated patches with nearby motions before subpixel refinement. Contrasting edges reduce the influence of matches across a contour. Distributed guide pairs can set the initial rotation, translation and stretch, and guide corrections propagate to nearby features. Vector interpolates matching Bézier contours.
  In **Edit Morph**, **Result** shows the interpolated frame beside both source images. With the timeline hidden, **Result** shows the midpoint of the selected transition.
  **Edit Morph** follows the selected Morph Group in one window. Drag the dividers to resize the settings area and image columns. Each image supports cursor-centered zoom and middle-button panning.
  Zooming draws the transparency grid in one quad per image. Panning moves the image and its guides together without rebuilding their geometry.
  **Layer Settings** offers the **Raster**/**Vector** mode and **Edit Morph**. In the editor, expand **Motion** for **Trajectory**, **Preserve Geometry**, **Preserve Stationary Details** and **Blending**. **Linear** moves details along straight paths. **Automatic Curve** bends their paths during a turn.
  **Motion → Blending** combines **Crossfade**, **Visibility** (the default), **Separate Tone** and **Normalize Detail**. Crossfade blends along the same motion paths with the visibility mask disabled. Visibility reduces double outlines where aligned details disagree. Local compression and fine detail in both warped keys guide the width and strength of the transition along each contour. Contrast elsewhere in the image no longer tips the blend toward either source. The two tone modes transition surface lighting independently of visible texture and can suppress narrow light or dark outlines, including along opaque photo borders. Normalize Detail also transitions detail contrast.
  The collapsed **Experimental** section names the active nonstandard mode. **Classic Liao** restores the earlier correspondence and blending for comparison on the same frame. Turning it off restores the group's matching and blending selections.
  **Experimental → Matching** offers **Liao**, **Three Hypotheses**, and **MARCO**. In **Edit Morph**, **Analyze Pair** finds MARCO matches locally in the background and saves them for that transition. Switching methods preserves authored guides and the current frame.
  **Preserve Geometry** lets both Liao versions fit local rotations and translations to the image matches and optional guide pairs.
  **Preserve Stationary Details** helps fixed texture stay in place between keys in Liao and Classic Liao. It defaults off, works with both interpolation paths, and gives manual point and edge guides priority. When guides and both keys agree on an object sliding across a fixed background, its silhouette keeps its thickness and background marks reappear where the object uncovers them. With **Automatic Curve**, two separated guide pairs can also preserve a turning silhouette over that background.
  A Raster guide pairs two independently drawn contours. Each side can have its own knots and Bézier handles. Switch to B to finish A, then press **Enter** or click **Finish Guide** to finish B. Clicking once in each image creates a point pair. Match marks follow distances along the whole guide. Double-click or use **Continue Guide** to add knots on one side. **Reverse Direction** reverses a closed side around its first knot and reorders the marks in place. Older individual segments keep their motion and remain editable.
  The Agent API reads and writes each transition’s `guides` array in `settings.morphGroup.transitions`. Each match mark specifies a fraction of the path length on each contour.
  In **Edit Morph**, select a point or curve to set its influence radius and see its extent in both images. Straight and cubic guides can also be marked as motion boundaries.

- **Cellular Noise** and **Triangle Voronoi Noise** add per-axis **Jitter**:
  Float/Float2/Float3 for Cellular dimensions and Float2 for Triangle Voronoi.
  Components clamp independently to 0–1; equal components retain the scalar result.
  Periodic, Evolution, Filtering and sampled Fractal branches use the same axis
  amplitudes in native HLSL and SVM. WT family settings expose Float3/Float2 jitter;
  scalar HLSL assignments and scalar graph connections broadcast.

- Color-field labels throughout WhimTex support horizontal Hue dragging, including
  unconnected color ports in Shader Graph. Saturation, Value, HDR brightness and
  alpha are preserved; Escape restores the starting color and Undo covers one gesture.

- **Shape** adds **Rounded Star**, with **InnerRadius** and **Roundness** controlling
  the notches and circular corner fillets in HLSL and SVM. Rounded Polygon follows
  Polygon in the shape menu; Rounded Star follows Star. Existing mode identities remain unchanged.

- **Math → Quaternion** adds **Euler to Quaternion**, **Quaternion to Euler**,
  **Rotate by Quaternion**, **Quaternion Multiply**, **Quaternion Inverse** and
  **Quaternion Slerp**, using ordinary Float4 `(x,y,z,w)` ports in HLSL and SVM.
  Both converters expose Unit and all six Rotation Orders, defaulting to Degrees
  and ZXY. Slerp follows the shortest path and permits extrapolation. Quaternion
  defaults are identity; Quaternion to Euler, Rotate by Quaternion and Slerp
  normalize quaternion inputs. Inverse also handles non-unit quaternions.
  Each node has a shared static catalog thumbnail; converter diagrams place the
  source on the left and destination on the right, with left-to-right arrows.

- **Arrange Selected** in Shader Graph lays out selected nodes along their connections, accounting for node sizes and inline fields. Shader and FX agent edits arrange newly authored nodes when their positions are omitted, including in Sub Graphs.

- Dragging from the Shader Graph Nodes catalog displays the node, its ports and controls under the pointer at the current canvas zoom. Placement occurs only on a valid drop; cancellation does not change the graph or compile a shader preview.

- **Bilateral Blur** adds **Quality: Standard / High**, independent of Source/Custom
  Guide. Standard retains its full-radius sampling; High halves spacing in both
  axes over the same area. Spatial and similarity weights now share one exponential,
  preserving the filter within float precision. Signed HDR and independent RGBA remain
  intact; High is optional because it approaches four times the source evaluations.
  Documentation and agent schema also correct the obsolete sparse-nine-sample Median
  description and the obsolete premultiplied-color description of Bilateral.

- **Nodes** and **Create Node** add a shared, remembered **Compact / Thumbnails** choice. Procedural thumbnails are baked examples loaded from one atlas; browsing never renders or compiles their shaders. The search popup now recycles visible rows while preserving navigation, search and category colors.
  Parameters comes first. Other root categories are grouped by color, then alphabetically within each color. UV follows the red input categories, then Procedural; the remaining colors retain spectrum order. Sub Graphs and HLSL follow the ordinary categories, with HLSL last; replacement and connection-drop menus use the same order.
  Categories and entries without thumbnails keep compact rows. Thumbnail rows retain 32px images with half the previous vertical padding; mixed-height lists remain virtualized and preserve category scroll position.
  Noise examples use individually tuned scale and display levels, coarser grain,
  clearer Gabor waves and a deformed grid for Warp. Flow uses a nonzero phase.
  These static examples leave newly created node defaults unchanged.
  All 16 Filter and 21 UV nodes have examples evaluated on one shared reference
  image. Both catalogs reuse the same static atlas.
  The shared image combines an outlined cyan arrow, a white ring and a reflected
  orange wedge over a coarse grid and bottom grayscale ramp. Height-driven examples
  use a smooth auxiliary height map, keeping sharp image edges out of the displacement.
  Twenty Color nodes now show their actual operation on a separate color table with
  a grayscale ramp, covering adjustments, curves, gradients, selection and mixing.
  All thirteen Height and Normal nodes use a common relief with a rounded mound,
  bevelled block and recessed groove; their static examples preserve signed-normal
  display and leave node creation defaults unchanged.
  Eight more examples cover Fractal, Scatter, Range Mask, Step, Smoothstep, One Minus,
  Power and Blackbody. They show repeated shapes, scattered arrows, range boundaries,
  inversion, a power curve and a temperature ramp using the actual node calculations.
  Both catalogs share the baked images; browsing adds no shader compilation.
  Noise Sine Wave, Sawtooth Wave, Square Wave and Triangle Wave also show comparable
  three-period examples. Sphere Mask, Combine Distance, Sample Gradient and Sample
  Curve add soft-mask, shape-union and resource-sampling examples to the same atlas.
  Sample Curve, Power, Smoothstep and Triangle Wave include baked green curve
  overlays. Smoothstep keeps one pixel of horizontal plateau at each edge at 32px,
  making its smooth entry and exit visible without changing node defaults.
  Range Mask, Step, Sawtooth Wave and Square Wave also show curve overlays;
  Absolute and Saturate gain matching thumbnails. Discontinuous functions retain
  sharp jumps, and all examples remain static atlas images while browsing.
  Add examples for Square Root, Exponential, Log, Soft Sign, Hyperbolic Tangent,
  Fresnel Effect, Distance, DDX, DDY, FWidth, Premultiply and Unpremultiply.
  The derivative examples share a shape with vertical, horizontal and diagonal edges.
  Set Alpha and Convert Color gain catalog examples, along with curves for Sine,
  Cosine and Inverse Soft Sign and ray diagrams for Reflection and Refract.
  Thirty-eight more examples cover coordinate spaces, sampled input, Scatter Instance,
  seeded random values, light falloff, vector operations, conditions and math curves.
  Rounding curves share a scale and Tangent ends at the plot edges near its pole.
  And, Or, Not, All and Any use circle diagrams to show the regions each logic node selects.
  Is NaN and Is Infinite display NaN and ∞ in the catalog.
  Clamp and Saturate show a shared sine wave clipped at inner limits or the image
  edges, respectively; Saturate keeps its green curve visible along both borders.
  Constant and Value show π and 1.0; UV shows a coordinate gradient inside its
  rotated rectangle, while Canvas Position fills the tile with canvas coordinates.
  Added 26 diagrams and symbols for channels, matrices, arithmetic, inputs,
  lighting, Buffer, code nodes and loop endpoints.
  For Begin and For End highlight opposite curly braces around a circular arrow.
  Sample Texture and Sample Input use the same landscape thumbnail from Texture Size.
  Lerp, Inverse Lerp and Remap illustrate their ranges with linked gradient strips.
  All 214 nodes in the standard creation catalog now have thumbnails.
  Shape shows a triangle example; newly created Shape nodes retain their Ellipse default.

- **Kuwahara** adds an **Anisotropic** mode with eight weighted elliptical sectors
  oriented by a smoothed structure tensor. **Sharpness**, **Uniformity** and **Eccentricity**
  are active only in that mode; In/UV/Radius remain shared. Anisotropic Radius retains
  fractional pixels; Uniformity uses whole pixels. Classic stays the default, and
  High Precision applies only to Classic. All active components, including alpha,
  follow the same filtering rules. Eligible root evaluation uses prepared images with
  SVM hybrid continuation; connected controls and sampled contexts use native HLSL.

- `WHIMTEX_PAINT_UNDO_HOME` can place the paint Undo journal in an absolute directory
  on another volume without changing its limits or data format.
- **Nodes** and **Create Node** share category colors and compact operation icons,
  including search, replacement and connection-drop menus. Category colors match
  the graph palette without changing row heights or adding preview compilation.
  Category and node color strips fill the row height at the left edge, independent
  of category nesting; category icons use the neutral theme color. Clicking anywhere
  on a category row in Nodes expands or collapses it.
  The Nodes panel uses tighter foldout and icon spacing while retaining native icon
  sizes, with a 3px left inset for row contents; color strips remain at the edge.
  Nodes uses a 9% darker catalog background and lighter node rows that darken on
  hover, retaining native selection styling. Create Node keeps its existing background.
- **Sample Input** now exposes **RGBA**, **R**, **G**, **B** and **A**, matching Sample Texture.
  HLSL and SVM share the color sample across channel outputs; existing RGBA connections keep their port key.
- Shader Graph adds **Soft Sign** and **Inverse Soft Sign** under **Math → Advanced**,
  with component-wise Float–Float4 arithmetic, matching HLSL/SVM execution and agent discovery.
  The inverse has no implicit domain clamp; its valid inverse interval is `(-1, 1)`.
- **Brush/Pencil now use sparse Raster source pages:** paint survives beyond the
  original Transform and canvas without rescaling source UV. Native brush tips,
  selection, HDR and the shared exact pixel history retain their behavior. Sparse
  pixels participate in thumbnails, export, duplication, Fill, live-image edits and
  agent revisions. Native TIFF stores signed Half tiles through its existing tagged
  encoding; JSON omits pixels and their internal metadata only with explicit permission.
  Native brush, consumer, full viewport, Undo/Redo and 8K TIFF checks passed.
  Performance comparisons include regressions;
  cold source allocation and history synchronization costs are documented separately
  from backend-only timings.

- Height and mask inputs share a **Channel** selector (Luminance/Red/Green/Blue/Alpha),
  including Height Source **Value**. Scalar inputs remain unchanged; sampled branches
  keep different channel selections independent. **Range Mask** adds Input **Luminance**
  with scalar output alongside its existing **Components** mode. Ordinary math casts
  retain their component rules. Both native HLSL and SVM use the same channel calculation.

- Shader Graph parameters use compact blocks and an ordered **Group**, **Foldout**,
  **Tabs** and **Tab** hierarchy. Drag declarations between containers or reorder whole
  groups; Inspector, Shader layers and FX share the existing parameter renderer.
  Layout, header bindings and empty containers survive document/preset roundtrips and
  Undo. The agent API can edit the hierarchy by stable IDs; parameter-node clipboard
  preserves the relevant groups. Blocks keep a neutral idle outline; hovering a parameter
  highlights every matching parameter node with a blue outline and translucent overlay.
  Removing a used parameter asks for confirmation and replaces all referencing nodes,
  including those in Sub Graphs, with independent Value nodes while preserving connections;
  one Undo restores the declaration and its nodes. Layout edits do not change executable HLSL.
  Group and Tabs title fields now have an eye button to hide their heading without erasing
  its text. Visibility persists in documents/presets and applies to all shared parameter views.
- Shader Graph adds **Flow Warp** for midpoint integration along a vector field,
  **Median** for component-wise full-neighborhood filtering, **Kuwahara** for four-quadrant smoothing,
  **Normal Curvature** for convex/concave masks from normal detail, and **Truchet** for
  seeded arc or line patterns with pixel-footprint antialiasing, including transformed UV
  and sampled branches. Truchet also exposes **Feather** for a centered soft edge and
  signed **Distance** before smoothing; Feather defaults to zero. All five nodes support
  native HLSL and SVM previews.
- **Sharpen** adds an optional **Adaptive** setting with a fixed 3 × 3 local-contrast
  path. It retains Radius and Strength; the setting starts off, preserving ordinary sharpening.

- Shader Graph adds a detachable **Inspector** tab with the same parameter controls and
  label/value layout as Layer Settings. **Parameters** now contains declarations and control
  settings only; its **Values** foldout is removed. Inspector joins the existing tab,
  section, resizing and edge-snapping workspace. Vector components remain on one row
  at narrow widths; the graph Inspector uses a narrower label column to leave more room
  for values without changing label widths in Layer Settings or FX.
- Shader Graph panels support nested tab stacks and horizontal/vertical groups of any
  length, including columns above a full-width lower section. Docking and group menus
  operate locally, split proportions persist, and Escape restores the previous grouping.
  The default layout docks one 282px-wide panel to the left at full height: Parameters/Inspector
  tabs above (38%, Parameters selected), Nodes below. Reset Panel Layout restores it.
- Panel tabs can be reordered by dragging along the header or inserted at a chosen
  position when docking another panel. A ghost tab follows the pointer, neighboring
  headers make room, and the target row has a faint blue highlight. The order persists,
  and Escape restores the original arrangement.

- Shader Graph adds **Height Curvature** with convex/concave masks and signed curvature,
  **Height to AO** with local tangent-relative occlusion that leaves flat ramps lit, and
  **Height Shadow** with an approximate directional height-field shadow mask.
- **Palette Quantize** selects from uniform **Samples** or authored **Gradient Keys**,
  using **Linear** (linear-RGB distance) or **Perceptual** (default, Oklab distance),
  preserving source alpha. Gradient parameters expose `<name>_KeyCount()` and
  `<name>_Key(index)` in Code for direct access to authored colors; ordinary gradient
  sampling retains its existing result.
  **Supersample** offers 2 × 2, 3 × 3 and 4 × 4 subpixel
  sampling. **Make Tileable** blends four samples shifted by half a tile, keeping their
  UVs inside 0–1 and suppressing seams with both Clamp and Repeat sources. **BlendWidth**
  controls the edge blend zone: 0.5 keeps full-tile blending; narrower zones preserve the
  center. Distinct shapes can still ghost where copies overlap. Both sampled nodes process
  RGBA components independently; alpha-weighted blending requires explicit Premultiply
  and Unpremultiply nodes. All six nodes support native HLSL and SVM with the existing
  sampled-branch budget fallback, and have matching EN/RU/ZH guides and authoring reference.

- **UV/Distortion** adds **Parallax Mapping** and **Parallax Occlusion Mapping**, with a
  Texture or procedural Value height source, explicit view direction and UV-scale amplitude.
  Both output displaced UV without writing depth. POM uses Steps as a minimum and adapts
  its bounded 1–64-step search to UV displacement length, moving one of three final
  refinements into the denser search when extra steps are needed. Costly Value sources
  can use an explicit Buffer. Both have HLSL and
  SVM paths, with HLSL fallback for unsupported derivative contexts or work/nesting limits.

- Shader Graph adds **Append** for joining channels; **Switch** with ordered editable
  comparisons, fallback and optional predicate flooring; **All**, **Any**, **Is NaN** and
  **Is Infinite** for numeric conditions. Enum parameters can supply Switch's predicate;
  cases remain explicitly authored.
- New graph nodes include **Fade Transition**, **Replace Color**, native **Contrast**,
  **Normal Reconstruct Z**, **Normal Unpack** and **Radial Shear**. Color adjustments retain
  source alpha; native Contrast uses a linear-RGB midpoint of `pow(0.5,2.2)` and remains
  separate from the existing HLSL library function. Normal Unpack decodes imported tangent
  normal packing or ordinary object-space RGB. **Shape → Rounded Polygon** adds Sides and
  Roundness alongside the existing placement and feather controls. The new nodes and shape
  mode have native HLSL and SVM implementations.

- Shader Graph's toolbar has **Color Mode**: `<None>`, **Category**, **Heatmap**,
  **Precision** and **User Defined**. Header strips show category colors, static local
  cost estimates or float precision. Custom colors can be changed/reset for selected
  nodes and stay with the document. Switching color modes does not compile shaders.
  Toolbar controls wrap onto another row in narrow windows to remain accessible.

- Shader Graph Parameters and Nodes can detach into floating panels or combine as
  tabs or vertical/horizontal sections. They share edge/corner snapping and resizing with Layer
  Preview. Resizing to opposite edges stretches the panel with the viewport;
  sections retain their proportions. Tabs also serve as panel headings, with a shared
  single-row style and an inline ellipsis menu. Compact rectangular tabs have subtle
  dividers and muted inactive labels; the active tab joins the content background
  without a lower divider. The header menu reuses the Layers dots and hover-only
  background. Parameter creation uses the shared FX plus icon at the right edge
  of its toolbar, with a background only on hover. Panel layouts persist between sessions.

- Shader Graph has a **Nodes** tab beside **Parameters**, with searchable categories
  and drag-and-drop node creation. It shares the Create Node catalog, including
  parameters, HLSL functions, Sub Graphs and the SVM-only filter.

- **Math → Derivative** adds **DDX**, **DDY** and **FWidth** with HLSL and SVM
  previews. Search for `DDXY` to find **FWidth**.

- **Math → Vector** adds **Projection**, **Rejection**, **Fresnel Effect**,
  **Sphere Mask** and **Transform**. Transform converts positions between layer and
  canvas coordinates in Shader layers and FX. The five nodes support native HLSL
  and SVM previews.

- **Math → Matrix** adds **Matrix Construction**, **Matrix Determinant**, **Matrix Split**
  and **Matrix Transpose** for 2×2, 3×3 and 4×4 matrices. Construction and Split support
  rows and columns.

- **Input → Value** adds local editable numbers, vectors, colors, toggles, textures,
  gradients, curves, 2D transforms and 2×2, 3×3 and 4×4 matrices. Matrices start as
  identity and connect to matching **Custom Function** ports. Dropping a wire from an
  input onto empty canvas offers a Value of the matching type and connects it on selection.

- New math nodes include **Random Range** with a two-component seed and editable bounds,
  **Truncate** for rounding toward zero, and **Reciprocal** and **Reciprocal Square Root**.
- **Math → Trigonometry** adds **Tangent**, **Arctangent**, three hyperbolic functions
  and explicit angle conversion between radians, degrees and turns.
- **Math → Wave** adds **Noise Sine Wave**, **Sawtooth Wave**, **Square Wave** and
  **Triangle Wave** with component-wise numeric inputs.

- Shader Graph input fields offer **Reset** in the context menu. It restores the default
  for one unconnected port, retains its numeric type, and restores automatic UV or Canvas
  sources where applicable.

- Shader Graph saves each node's Image/Height preview mode and selected output in the
  document, including Sub Graph nodes. Choices survive reopening and copying, support Undo,
  and do not invalidate the final shader or rendered-image cache.

- **Caustics** and **Caustics Noise** add **Dispersion** (default 1, nonnegative with no upper limit)
  and a **Color** output with alpha 1. Both combine six spectral samples.
  Caustics anchors IOR at 550 nm, uses gentle low Dispersion values and stronger separation
  near 1, with a linear continuation above 1 that preserves value and slope. Noise
  displacement remains linear. Both nodes expose an editable/connected **Spectrum** gradient and a **White Balance**
  setting (on by default). Balance keeps overlapping colors neutral; switching it off retains
  the palette tint. Both nodes use **CIE/D65** by default. Choose **Custom** to edit the
  gradient, or connect a Gradient parameter. **Caustics** uses the existing **Softness**
  and fits the signed sum to nonnegative HDR RGB. **Caustics Noise** keeps its spectral
  sample positions and fits the signed sum to 0–1 RGB at constant luminance.
  Caustics Noise uses half the previous dispersion displacement (0.2 noise units per
  unit Dispersion and signed spectral shift) and shifts sample positions
  along a smooth local field direction,
  retaining the same Strength, profile, Seed, Scale and Evolution for all six samples;
  both algorithms support Periodic, Filtering and SVM previews. With the default balanced palette, zero dispersion gives
  grayscale Value, with a single noise trace for Caustics Noise; physical Caustics still
  performs six projections sharing one height pass. Nonzero dispersion can change Color's
  green channel relative to Value. Existing Value outputs are unchanged and skip the
  dispersion branch and extra spectral work. The public HLSL library adds `WTNoiseCausticsColor` with explicit
  or default caustics settings; scalar `WTNoiseCaustics` remains unchanged. Omitted
  Dispersion inputs default to 1, with no document migration.

- Shader Graph **RGB Shift**, formerly **Chromatic Aberration**, separates color channels
  from a texture or procedural branch.
  Radial is the default. Directional shifts red and blue along a line. Triangle shifts all
  three channels the same distance in directions 120° apart and uses Angle to rotate them.
  Amount uses canvas pixels, Blend mixes with the original, and the node retains alpha and HDR.
  Unused unconnected ports are hidden per mode, and inactive connections stay visible and dimmed.

- Height preview settings include **Highlight Outside 0–1** for layers and individual
  graph nodes. Values below zero or above one in the selected height channel show
  as solid unlit error magenta, independent of Height Scale, without rebuilding the relief.

- Built-in Shader Graph nodes Scatter and Scatter Instance place overlapping procedural
  motifs on a jittered grid, with center-sampled density, mask, size and rotation controls.
  Local UV, stable instance ID, random value and center support per-instance source variation;
  Max, Add and Alpha Over modes combine instances, with optional periodic placement.
  These nodes use native HLSL, including fallback for SVM previews.

- Built-in **Procedural → Noise → Erosion Noise** builds branching terrain detail from WT Perlin
  and directional Gabor, with Scale, Seed, Strength, Detail, SlopeStrength,
  Branching and octave controls. Value, Base and signed Erosion share one evaluation
  per sample. Periodic
  with a per-axis UV Period tiles the base and all detail octaves, including
  fractional scales and lacunarity. Disabled by default, it preserves the previous
  nonperiodic result. This 2D version uses the existing HLSL fallback.
  The catalog shows a terrain thumbnail. Periodic enables Period and Offset.
  Its thumbnail uses an authored terrain composition with UV offset, Scale 0.2 and Levels.
  Previously placed HLSL nodes continue to use their saved source.

- Noise nodes expose Offset when Periodic is enabled, with zero defaults and matching
  1D/2D/3D widths. Native and SVM paths share the translation; disabled inputs retain
  their values and wires without affecting the result. Caustics Noise applies it to
  its procedural input position; White/Blue grain keep their existing controls.

- Shader Graph node previews offer independent Image/Height modes, height channel,
  scale and textured/neutral relief controls. Height reuses each node's completed
  preview for native and SVM rendering, preserves HDR values and releases its extra
  buffers when hidden. Display settings leave graph calculations unchanged.

- Layer Preview offers Image and Height modes. Height displays the source texture
  on a 45-degree orthographic relief using parallel Floating Horizon, with independent
  height channel, scale (default 0.25) and texture controls. Native-depth column rendering preserves
  HDR and narrow depth features without allocating a full-size relief texture or mesh;
  mode changes leave the document and export unchanged.

- SVM previews prepare supported Global Lighting inputs together in a multi-output
  pass, retaining the exact lighting evaluator, tiled float32 surfaces and HLSL fallback.
  Nested lighting preserves full-image sampling across tiles; unsupported branches
  and executor failures retain native preparation.

- SVM previews support integer scalar/vector and pixel-unit parameters, plus nested
  Sub Graphs through the shared validated expansion. Pixel Scale is read at render time;
  instance values, output mapping and explicit Buffer boundaries retain native behavior.
  Supported Sub Graphs also appear with SVM Nodes Only enabled.

- SVM previews support Texture Size, Sample Texture, Sample Input and texture inputs
  of Height to Normal/Distortion. Shared sampling preserves HDR, channels, wrapping,
  filtering and texture-view coordinates. Layer/FX input resolution and texture binding
  reuse the native path; texture images share the existing eight boundary slots.

- Extended SVM previews with White/Blue Noise, Spots, Triangle Voronoi and all three
  Warp noises, retaining native dimensions, outputs, filtering and periodicity.
  Edge Detection reuses sampled instruction spans and evaluates every RGBA component;
  Apply Transform2D shares native document-sized transform matrices for inline resources
  and parameters, including inverse and projective transforms.

- SVM noise previews support Perlin, Value, Value Cubic, OpenSimplex 2/2S, Gabor
  and Cellular in all three dimensions, plus Flow Noise with animated Phase.
  Native WT kernels preserve derivatives, Periodic, Filtering and Fractal behavior.

- Extended SVM node previews with Canvas Position/Data, Gradient Map, Color Curves,
  Pixelate UV, Tile UV, Blackbody, Dither, shapes and periodic patterns. Shared HLSL
  helpers preserve HDR, alpha and anti-aliasing inside Fractal and sampled branches.

- Expanded experimental SVM node previews: noise Filtering, Shard Noise in 1D/2D/3D,
  gradient/curve sampling, value-field Height to Normal/Distortion, Blend and local or
  simplified Global Normal Lighting. Neighbor sampling replays instructions without
  implicit buffers. Noise-family variants omit unused kernels; supported previews
  waiting for the shared executor no longer launch redundant native consumer shaders.

- Double-click a Shader Graph layer's thumbnail or row background in Layers to open its graph, reusing an existing editor window. Name and parameter fields retain their editing gestures.
- Eligible Global Normal Lighting evaluations compile surface preparation and exact
  document lighting separately. Float32 tile intermediates preserve HDR and alpha;
  sampled/loop/nested producer evaluations keep the inline path. Producer compilation
  is prioritized; scratch images are limited to 512x512 tiles.
- Experimental SVM previews can continue after explicit Buffer/Caustics and separated
  Global Lighting outputs. Native producers retain validation and ownership; supported
  suffixes use the VM without automatic arbitrary graph partitioning. Preparation
  runs on the existing worker queue. Shader FX hybrids retain native fallback.

- Shader Graph's **Accurate Lighting** toggle, persisted in User Settings. Global Normal Lighting
  node previews and downstream Buffer producers use one fixed white directional light by default;
  enabling the toggle restores document lights. Local lighting and final previews/rendering stay exact.
  An Info badge identifies multiple evaluated Global lighting nodes in one pass and suggests mixing
  surface inputs before lighting where appropriate, with a note that this can change the result.

- A frozen 37-node Shader Graph editing benchmark with seeded, replayable edits,
  separate final-shader and visible-node compilation readiness measurements,
  required Buffer programs, compile/cache counters and a matched-run comparison tool.
  The 2–3 second final-shader target is reported separately from correctness checks.

- Buffer and Caustics outputs show a vector storage-cylinder icon after the port
  label, including when unconnected. The icon shares the label's branch highlighting,
  selection and node dragging; connector shapes and colors retain their data-type meaning.

- Graph previews show a small loading indicator while their displayed image is
  awaiting an update. It reuses existing invalidation/compilation/render state;
  hidden previews stop animating and one shared 12 Hz callback repaints active indicators.
  Pending images are dimmed with a soft highlight sweeping downward every 0.75 seconds; the 24-pixel spinner sits
  at the preview center. The highlight shares the same callback and adds no texture
  or shader compilation. Node headers show
  a teal lightning icon for images rendered by SVM; Output reflects the result preview's renderer.
- SVM previews support additional math, Boolean logic, Swizzle, color adjustments,
  normals and UV transformations. Unfiltered 2D Value, Value Cubic and OpenSimplex
  join Perlin, Gabor and Cellular, with optional periodicity. Basis noises expose
  Gradient/Curl; Gabor also supports Phase, Intensity and all Phasor profiles.
  Unfiltered 3D Gabor and Cellular support the same outputs and periodicity through
  a separate executor variant. Repeated typed constants share instruction slots,
  allowing larger branches to fit without raising the executor's limits.
  Native compilation and SVM share the same color/UV helper source. A lightweight
  executor variant keeps the expanded instruction set out of original workloads.
  Completed executor readiness is cached until source or variant changes, removing
  repeated shader diagnostic queries from rendering. Toggle and Normal parameters
  use their existing Boolean/normalization rules.

- Shader Graph adds **SVM Preview (Experimental)**, an opt-in preview renderer for
  supported numeric/UV/time/parameter graphs, selected 2D noises and Fractal modes.
  It covers node previews and supported Shader-layer results in the graph window,
  retaining layer Transform/FX/clipping processing and native HLSL fallback.
  Shader FX result previews, document rendering, export and final graph compilation
  retain the native path. The prototype has instruction and nesting limits; initial
  shared-shader compilation can be lengthy; existing images remain visible until it is ready.
  A separate **SVM Nodes Only** toggle filters node creation/replacement searches and
  connection-drop choices to supported defaults and compatible parameter/output entries.

- Noise nodes expose an opt-in Periodic switch. Disabled periodicity omits the
  Period input and its dependencies from generated calculations; connected inactive
  ports and saved values survive switching. Period defaults to 1 per axis, and new
  noise nodes start with Filtering disabled. Fractal's own filtering default is unchanged.

- Area document lights provide Rectangle/Disk emitters, size and rotation settings,
  canvas size/aim/range handles, HDR and regional FX/graph lighting.
- Spot Cookie projects texture RGB and alpha with rotation. A bounded, shared Half atlas
  preserves HDR and reuses unchanged images. Area sampling and Cookie projection compile
  out when unused, keeping the ordinary lighting path; settings support agent editing,
  TIFF/JSON and Undo.

- Spot document lights add an adjustable cone angle and soft edge to positional lighting,
  with canvas aiming/range handles, HDR, shared FX/graph lighting and regional 8K preview.
  Spot settings are available through the agent API and saved in TIFF/JSON.
- Lights includes a document-wide HDR Ambient Color. Global lighting multiplies its existing
  Ambient strength by this tint; neutral white preserves the previous result. The color supports
  Undo, TIFF/JSON storage and agent editing through the lighting operation.

- Lights supports Ctrl/Command multi-selection in its list and on the canvas.
  Dragging a selected source moves the whole selection while preserving spacing and Z;
  Escape cancels the gesture. Movement and Delete each undo in one step, and Delete does
  not intercept text/numeric editing.

- Internal HLSL source templates select annotated blocks, feature dependencies and
  identifier substitutions from the ordinary WT library. Gabor graph nodes generate
  only their dimension, filtering and requested result paths, sharing samples across
  outputs without changing the public WT API or noise settings.

- Code areas and their line numbers use bundled Cascadia Mono Regular/Bold, including
  read-only generated code. Search controls retain the Unity theme font; no system font
  installation is required. The upstream OFL license accompanies the unmodified fonts.

- Ctrl/Cmd+F opens local search over the focused code area, with visible-match highlighting,
  a counter, next/previous navigation and Escape to return to editing. The compact
  Unity-style bar stays in the upper-right corner without changing code layout;
  FX, Shader layer, graph function and read-only generated code share this behavior.
  The current result becomes a text selection, visible even while typing the query, without
  duplicate search tint. Other matches are more transparent, with drawing limited to the
  visible viewport. The faint caret-row background and bold line number follow the caret
  or a single-line selection; multiline selections hide these indicators.

- Shader Graph adds Enum option tables, float Seed with Random, Point, Normal and
  Transform2D parameters through shared shader controls, with canvas manipulators for
  Point, Normal and Transform2D. Float supports independent hard/soft limits and cyclic
  ranges; Vector2 supports hard/cyclic intervals. Apply Transform 2D maps Transform/UV
  to Local/Input coordinates; inline transforms start as identity and use a Transform
  popup with TRS fields and Reset. Full document copies retain labels, options, ranges
  and pixel units. Agent discovery, the schema generator and EN/RU/ZH guides cover the contract.

- For Begin / For End graph nodes repeat a numeric or Color branch within one shader
  pass, with a zero-based Index and state carried between iterations. Paired creation,
  nested loops, node previews, clipboard, Sub Graphs and Undo preserve the loop binding.
  Buffers can be read in the loop; baking cannot depend on its current Index or Value.

- Create Node and Replace Node use a shared UI Toolkit search dropdown with animated
  category navigation, direct category paths and subtle current-node highlighting.
  The full hierarchy stays available when replacement opens a nested category.

- Replace Node opens the creation catalog at the current node category and retains
  connections with matching port names and types, inline values, position and grouping.
  Replacement and disconnected incompatible ports are restored together by one Undo.
  The action appears first in the node context menu.

- Expression graph node evaluates an inline HLSL formula with automatically named inputs,
  one shared Float–Float4 type, node previews and diagnostics. Named connections survive
  reordering; removed connected variables stay inactive until restored.

- Generated HLSL indents generated function bodies, branches and loops with the code
  editor's four-space step; copied code keeps the indentation.

- Shader Graph output labels highlight and select downstream consumers, including parameter
  outputs, with additive Ctrl/Command-click and native node dragging. Repeated-input markers
  remain visible without a connection; connector dots keep their normal connection behavior.

- Range Mask graph node selects a centered numeric interval with Width, inward Feather
  and Linear/Smooth falloff. Float–Float4 and Color inputs are processed per component
  without implicit color conversion; signed and HDR input values are retained.

- Gabor Noise adds a shared Phasor output with Sine, Triangle and Pulse profiles and Pulse
  Width. Phase Offset shifts Value, Phase, Phasor, Gradient and Curl in cycles while Intensity
  measures the same signal amplitude. WT HLSL shares the shift and the first-octave pattern
  in one impulse traversal. Analytic phase footprints filter small bands across phase wraps.

- Hue & Saturation adds Unify Hue to each Range: 0 keeps the existing correction, while
  100 converges fully selected hues to the range center plus Hue. It retains HSV saturation/value,
  alpha and HDR, with the existing feather, source masks and normalized range overlaps.

- Fractal graph node adds Multifractal, Hybrid Multifractal, Hetero Terrain and Ridged
  Multifractal modes with raw HDR height output and mode-specific Bias/Feedback inputs.
  Existing modes are unchanged; inactive controls retain their values and connections.

- Selected comment pins move together when dragging any selected pin or stack, preserving
  relative positions. Escape cancels the whole move; one Undo restores every moved discussion.

- Caustics Noise generates procedural animated water-light patterns. The separate
  Caustics node projects an arbitrary height branch with refraction, finite light
  footprints, HDR intensity and reusable graph-managed intermediate images.

- Shader Graph retains connections when settings hide a port. Connected hidden ports stay
  visible and inactive; switching back restores their use, including Curl in 1D and Combine components.

- Comment pins support rectangle multiselection, additive Shift selection and Delete with one
  confirmation and one Undo for the selected discussions. The Comments list context menu also
  offers Delete, using the same confirmation as the card's trash button.

- Document lighting with up to 64 Directional and Point sources, HDR colors,
  source-colored canvas manipulators (HSV Value 1 with a thin dark outline) and
  shared Local/Global modes in Normal Lighting and Bevel Emboss.
  HLSL helpers, lighting graph nodes and agent operations use the same
  saved sources; lighting changes invalidate dependent regional previews without
  allocating full-canvas lighting textures.

- Evolution for Cellular and Triangle Voronoi in WT HLSL
  settings and Shader Graph Float inputs. Zero retains existing points; signed values
  animate shared bounded trajectories with spatial periods intact. Jitter remains
  limited to 0..1. FixedRadius keeps its radius in 2D/3D and uses projected motion in 1D.

- Float3 UV inputs keep Z independently editable: the UV selector replaces X/Y inside
  the native vector field, while Z retains numeric input and label dragging. Z is a
  live uniform and survives UV/Custom switching, connections and dimension changes.

- Shard Noise in the WT HLSL library and Shader Graph: Sharpness controls soft slopes
  through sharp facets, with native 1D/2D/3D, seamless per-axis periods, common domain
  precision and footprint filtering. HLSL uses shared fractal settings; graph octaves
  use the existing Fractal node. No Noise Layer changes.

- Triangle Voronoi Noise in the WT HLSL library and Shader Graph: 2D Uniform/FixedRadius
  points, Jitter and Stretch, with common domain precision, periods and filtering.
  Its normalized border Value is accompanied by unfiltered first-octave Distance,
  CellValue, ToPoint and BorderNormal geometry. HLSL uses the shared fractal modes;
  graph octaves use the separate Fractal node. No Gradient/Curl outputs are added.

- Unconnected Shader Graph Texture, Gradient and Curve inputs have inline editors,
  including Sub Graph inputs and Color Curves. Fields are 108 px wide and use the
  existing texture, gradient and curve binding path. Values survive connections,
  serialization and working-graph restoration; edits refresh previews and FX caches.
- Sample Gradient and Sample Curve default T to UV.x. Scalar UV-enabled inputs,
  including 1D noise Position, offer UV.x/UV.y/Custom and save the selected component.
  Explicit numeric values and connections keep their values.
- Sample Gradient and Sample Texture expose RGBA plus scalar R, G, B and A outputs.
  Channel outputs share a single sample; existing full-color connections are retained.

- Shader Graph marks connected repeated-evaluation inputs with an opaque `↻ ` text prefix
  inside the native label. Hovering any connected
  input label (including its icon) highlights its source nodes and connections; connector
  dots retain their connection behavior. Unconnected input labels do not capture pointer
  events or light the connector cap on hover. Clicking selects the branch, and Ctrl-click adds
  it to the current selection. Cached Buffer sources are excluded, with a small boundary
  mark at Buffer outputs; parameters and constants are included in the source branch.
  Nested filters, Sub Graphs and live Buffer UV calculations are supported. Input-label
  hover shows the branch without a tooltip, including inherited port tooltips.

- HLSL adds `WT_DEFINE_FRACTAL(Name, Source, PositionType, ValueType)` for custom
  one-octave functions: independent 1D/2D/3D positions and float through float4 results.
  It uses `WTNoiseSettings`, explicit footprints and normalized component-wise
  accumulation, preserving signed/HDR values in FBm. Positive Period repeats coordinates;
  arbitrary source functions are not automatically made smooth across the seam.
  The library and Shader Graph Fractal now share folds, weights, octave bounds, seed
  arithmetic, frequency updates and footprint filtering. Existing noise entry points,
  family normalization, fitted periods and analytic derivatives retain their behavior.

- HLSL authoring adds the WT-prefixed noise library, automatically available in Shader-layer
  Code, FX and brush tips. Common 1D/2D/3D settings cover per-axis input-space periods and
  None/FBm/Ridged/PingPong fractals up to eight octaves. Cellular keeps Uniform and FixedRadius
  distributions; optional outputs expose first-octave cell geometry and Gabor Value/Phase/Intensity
  alongside the scalar result. Voronoi boundary distance can be recovered from normalized output
  when fractals and footprint filtering are disabled. Shared `WTNoiseSettings.dpdx/dpdy`
  supply explicit footprints in unwrapped input units, defaulting to zero for point sampling.
  Signed gradient/curl fields and domain displacement have explicit output contracts.
  White/Blue grain retains pixel-size, direction, offset, color and inversion controls with
  globally supplied Blue textures. Shader Graph uses the dedicated WT nodes described below; Noise Layer is not migrated.
  The technical reference, authoring guidance and EN/RU/ZH guides describe units and limits.
  Coordinate preparation now keeps float high/low parts and separate integer lattice origins,
  preserving small position changes at large offsets through fractal octaves. A reusable C#
  `WTNoiseDomain`/binding prepares Scale, Offset and Period from doubles; WT HLSL accepts their
  residuals without requiring GPU doubles. Noise Layer reuses the shared precision helpers
  while retaining its existing coordinate preparation and algorithms.
  Periodic density has no artificial upper cap; rounded cell counts retain their precision.
  Cellular/Voronoi neighbor searches have geometry-based bounds independent of density.
  Cellular F1/F2 share a fixed distance scale; combined outputs operate on raw distances
  before normalization. Unfiltered one-level Euclidean Squared retains its square relationship
  to Euclidean.
  This changes scalar Cellular contrast; feature positions and raw geometric data are unchanged.
  Public calls use `(position, settings [, familySettings])`, with fractals inside common settings.
  Former Gabor footprint fields move to common settings without compatibility aliases.
  Filtering uses bounded per-family approximations; nonlinear folds and weighted amplitudes
  are not integrated exactly. Gradient/Curl share operator names with a basis selector.
  Warp reuses the common octave count/lacunarity/gain and keeps its own modes and Strength.
  Duplicate Sample/Noise names and separate filtered/fractal entry points are removed without aliases.
  Gradient/Curl overloads accept Gabor settings and use analytic derivatives of the normalized
  signal, including envelope/carrier derivatives, weighted fractals and explicit filtering.
  Perlin, Value, ValueCubic and OpenSimplex2/2S Gradient/Curl now also use analytic derivatives,
  including weighted-fractal amplitudes. Gradient supports 1D/2D/3D and Curl 2D/3D; periods
  and input-space scale are retained without normalizing vector length. Local clamp/fold
  cusp slopes are zero, with settings and footprints held constant.
  Flow adds rotating OpenSimplex2S gradients with an explicit cycle phase (default 0; 0=1),
  1D/2D/3D scalar calls and analytic Gradient/Curl overloads. Its 1D form is a 2D slice.
  Gabor adds independent envelope bandwidth (default 1, range 0.5–4); 1 retains the original
  envelope and normalization. Spots adds positive soft spots with density, radius, softness,
  elongation and direction controls, shared periods/fractals and approximate footprint filtering.
  Cellular includes cell values, distance combinations and distance to the nearest boundary,
  with common Smoothness and hard auxiliary geometry. It supports 1D/2D/3D, shared periods
  and fractals; filtering uses approximate folded family means, with first-octave geometry
  kept unfiltered.

- Shader Graph replaces the previous noise nodes with dedicated WT-backed kinds: Perlin Noise,
  Value Noise, Value Cubic Noise, OpenSimplex2 Noise, OpenSimplex2S Noise, Flow Noise,
  Cellular Noise, Triangle Voronoi Noise,
  Gabor Noise, Spots Noise, Shard Noise,
  White Noise, Blue Noise, OpenSimplex2 Warp Noise, OpenSimplex2 Reduced Warp Noise
  and Basic Grid Warp Noise. Scalar/warp nodes support 1D/2D/3D and per-axis periods,
  except Triangle Voronoi, which supports only 2D;
  supported bases expose signed analytic Gradient/Curl. Warp retains Progressive/Independent modes.
  Cellular exposes hard first-octave geometry, Gabor Phase/Intensity, warp Displacement/Position,
  and grain independent Value/Color with pixel units. Filtering uses unwrapped Position
  footprints, including sampled branches. Discovery reports dimension-dependent ports,
  output types, defaults and inactive controls. Random keeps its hashing behavior under Math/Random.
  Breaking change: old Noise, Cellular, DomainWarp, TileableNoise and VoronoiEdge nodes
  are unsupported; GaborNoise has a new numeric ID that rejects old storage. No migration
  or aliases are supplied. Noise Layer and WT algorithms are unchanged by this graph integration.

- Shader Graph adds Buffer and a separate Fractal node in both Shader layers and FX.
  Buffer stores numeric/Color branches in reusable linear float32 GPU textures, with Canvas
  or Custom resolution and explicit wrap/filter settings. Dependencies render before their
  consumers; changed parameters, context or image inputs refresh the stored result.
  Fractal repeats a branch over the 2D graph domain with FBm/Ridged/Ping Pong, octave controls,
  filtering and Seed Step. A fixed upstream Buffer requires an unconnected Seed Step of zero;
  a Buffer after Fractal stores the complete result. Scalar noise nodes no longer contain
  fractal controls or octave ports; existing graphs using those settings require editing.
  The WT HLSL library and Noise Layer retain their APIs. Buffer images are transient;
  node settings remain editable in documents, presets, clipboard copies and Sub Graphs.

- Canvas adds document preview time with Play/Pause, Reset, a seconds field and a scrub
  slider that starts at 0–10 seconds and expands as needed. Playback updates at up to 30 Hz
  using a double-precision CPU clock and float shader time. Time is session-only; it does
  not set animation duration or FPS. Graph previews retain their independent clock.
  For documents with Time dependencies, preview caching also retains static procedural
  generators without FX, including Noise, Gradient and Shape, within the existing budget.
  Inexpensive File/Drawing sources are not additionally duplicated; Save/default render
  caching is unchanged.
  Closing the window or switching documents pauses playback.
  User Settings → Experimental → Show Timeline hides the controls immediately and
  pauses playback at the current time. This preference persists between sessions;
  the timeline is hidden by default.

- The live API adds `op:playback` for reading or changing an open document's preview time
  and Play/Pause state, separately from document edits. Sessions and live inspect expose
  `previewTime` and `isPlaying`; requests validate finite double seconds within
  `0..float.MaxValue` before applying either field. No Undo, dirty flag, work receipt or
  automatic save is created. Open/reload resets to 0, paused. Save/export/default renders
  and Live Update remain at time 0; the graph editor keeps its independent clock.
  Animation persistence and frame export remain deferred.

- Shader layers and Shader FX share a ShaderProgram with retained Graph and Code modes,
  parameter values, Code drafts and applied code. Add FX includes Custom Shader Graph;
  both hosts use the same graph editor, and Graph parameters appear in ordinary FX controls.
  FX Sample Input reads the preceding chain image. Layer Input, transforms and blending
  remain host-specific, so changing placement can change the rendered result.

- Shader layers and FX share preset selection and Save Preset. Portable `.whimtexshader`
  presets retain both modes, functions, Sub Graphs and captured includes, with a compressed
  shared source archive; Code presets remain `.hlsl`. Both use the project/user catalog with exact
  GUID/version links. Documents retain editable embedded programs when a source is unavailable.
  JSON/TIFF and native serialization preserve both modes and draft/applied state; failed
  preset changes roll back without replacing the working program. Preset export requires
  document-layer references to be cleared, including inactive references.

- Crossfade blends layers and groups in premultiplied linear RGBA, weighting the transition by
  Opacity without mixing hidden transparent colors. It uses premultiplied before/after interpolation,
  appears beside Overwrite, and is also available in the Shader Graph Blend node. Clipping
  retains base alpha; Overwrite is unchanged. TIFF/JSON/API and documentation cover the new mode.

- Shader Graph adds Canvas Position with Normalized, Aspect X and Aspect Y Float2 outputs.
  Coordinates remain anchored to the document through layer/group transforms and tiling.
  Image Size is renamed Canvas Data (`CanvasData` in JSON/API) and adds Float Pixel Scale,
  using the document pixel multiplier from the Frame tool. Existing Size and Texel outputs remain.

- Shader Graph saves each node's preview expansion in the document and node copies,
  including Sub Graph contents. Reopening and Undo/Redo restore it without changing the shader
  or invalidating the rendered-image cache.

- Shader layers add shared Input with None, Texture, Layer and Composite Below sources,
  available to Code through `SampleInput`/`color` and Graph through Sampling/Sample Input.
  The node supports UV, wrap and filter controls. Source selection changes reading only;
  ordinary layer blending remains. TIFF, JSON, clipboard and API retain inactive source
  selections and remap layer references when copying.

- Shader layers add independent Shader Graph and Code modes. Code uses WhimTex HLSL
  `ApplyFX`, `@param` controls and previews; Compile applies a draft only after successful
  GPU compilation. Switching modes converts nothing and retains both contents and parameter
  values. Code generates its own image with local procedural UV and explicit texture inputs.
  API snapshots and document formats retain the draft and applied Code state; API
  `shader.compile:true` explicitly applies the draft. Stored texture validation/remapping
  covers both modes, while render dependencies and stamps use only the active mode.

- Shader Graph Output adds Alpha Scale (default 1), multiplying RGBA alpha by a value or
  connected mask while preserving RGB and unclamped results.

- Shader Graph adds Height Blend for signed/HDR heights; Tile UV with Grid/Staggered cells,
  repeatable variation and coverage masks; Perspective UV for inverse projective quad mapping;
  directional Gabor Noise with Value/Phase/Intensity; 2D/3D Rotate About Axis; and Blackbody
  temperature color. Slope Blur follows height gradients with Average/Min/Max modes, and
  Bilateral Blur preserves guide edges with Source/Custom numeric or Color guides.
  Both filters process RGBA components independently; alpha-weighted averaging requires
  explicit Premultiply and Unpremultiply nodes. EN/RU/ZH guides and API discovery cover
  ports, modes, units and sampling cost.
  Discovery reports per-port output types and mode-specific sampled inputs; document-space
  filter and height radii use `radiusUnits: "DocumentPixels"`.
  Blackbody uses a generated 16-segment cubic approximation in logarithmic temperature with
  binary coefficient selection and no lookup texture. Slope Blur preserves the original
  evaluation when its path does not move. Gabor's approximate AA includes spatial phase-parameter
  changes and envelope minification; it does not claim exact area filtering.

- Shader Graph adds Pixelate UV with document-pixel Cell Size/Offset, Channel Mixer with
  RGB coefficient rows, White Balance with Temperature/Tint, Directional Blur and Radial Blur
  with Spin/Zoom modes. Path blurs use automatic sample density, preserve numeric types and filter
  RGBA components independently. Color adjustments retain alpha, signed RGB and HDR.

- Shader Graph adds Inverse Lerp: component-wise `(T-A)/(B-A)` with dynamic numeric inputs and
  no result clamping. Instance Index adds Float Start (0) and Scale (1) inputs, producing
  `Start + index * Scale`; Time also adds Start (0), producing `Start + time * Scale`.

- Shader Graph adds Sign, Saturate, Modulo, Arctangent2, Arcsine, Arccosine, Exponential,
  Log, Cross Product, Reflection,
  Refract, And, Or and Not; Normal Encode, Normal Decode, Normal Strength and Normal Lighting
  with specular; Premultiply, Unpremultiply, Flipbook, Tileable Noise, Voronoi Edge and Dither.
- Height to Normal and Height to Distortion add Height Source: Texture or Value. Texture
  remains the default with Radius in bound-source texels; Value reevaluates a scalar branch
  at neighboring UVs with Radius in document pixels. Both retain Strength, Flip X/Y and the
  Scharr, Sobel and Central Difference derivatives.
- Shader Graph adds Blur, Sharpen, Edge Detection, Dilate and Erode over numeric/Color
  branches, evaluated at neighboring UVs without intermediate textures or extra rendering
  passes. Radius uses document pixels; Blur/Sharpen/Dilate/Erode automatically increase
  sampling density with Radius, starting at 3 × 3. Blur uses normalized Gaussian weights, Sharpen controls the input-minus-blur
  detail, Edge Detection uses fixed 3 × 3 Sobel, and morphology works per component.
  Results are not implicitly clamped.
- Embedded Sub Graph definitions provide reusable calculations with stable typed interface
  ports and shared parameters/HLSL sources. Convert a selection, edit by double-clicking,
  return with Back to Graph, adjust sidebar inputs/outputs and reuse definitions from node
  creation. Node copies carry nested definitions, reusing definitions in the same graph and
  importing copies into another. Edits affect all instances; definitions persist in snapshots, JSON and TIFF.
  Nesting is bounded and recursion is rejected. Discovery distinguishes definition-dependent
  instances from ordinary nodes and excludes interface-only nodes from ordinary creation.

- Shader Graph port labels show compact types in parentheses: 1–4 for numeric widths,
  T2 for textures, G for gradients, C for curves, col for colors and bool for Booleans.
  Parameter nodes and HLSL port labels use the same notation without a space before the
  parentheses; labels follow inferred types.

- Shader Graph adds Hue, Saturation, Exposure, Lightness, Levels, Color Balance, Posterize,
  Convert Color, Luminance, Gradient Map, Color Curves, Color Mask, Hue Range, Mix Color and
  Set Alpha under Color. Mix Color supports Perceptual interpolation; curves retain HDR at
  identity and unconnected curve inputs are neutral. Alpha is preserved unless explicitly
  edited; color-space conversion is explicit, with HSV/HSL range limits documented in controls.
  The existing Contrast HLSL node moves into Color/Adjustments.
- Shader Graph adds Height to Normal, Normal Blend, Height to Distortion and Normal to
  Distortion. Height nodes offer source-texel sampling, channel selection and Scharr/Sobel/
  Central Difference. Normal blending supports Reoriented/Whiteout and packed/signed encoding;
  distortion outputs retain vector magnitude and support Signed RG and Packed RG.

- FX, HLSL nodes and Custom Function share automatically supplied `_WhimTexTime` (float seconds)
  and `_WhimTexInstanceIndex` (uint) inputs, bound per evaluation. Graph-result FX share preview
  time; default renders remain at zero, Canvas can use controlled preview time, and instance index currently
  defaults to zero. C# dependency properties cover compiled graph output, FX and layer aggregation;
  expanded helper/include analysis conservatively handles macros and opaque dependencies.
  Controlled context inputs retain pixel locality and do not rewrite saved parameters or Seed.

- Dropping a wire from a Shader Graph input onto empty space opens compatible source-node choices,
  with a separate entry for each output, including declared parameters and HLSL functions.
  Creation and connection share one Undo operation; choosing a source replaces an occupied input's
  old connection, while cancelling leaves it intact. The menu retains its cursor-aligned placement.

- Shader Graph keeps mode-inapplicable input fields and ports visible but disabled, with
  an explanation on hover. Noise/Domain Warp fractal settings, Shape Radius, Stripes Width
  and radial Gradient Factor Angle follow their modes. Unavailable Split components and
  inactive inputs cannot receive new connections; stored values and existing wires remain.

- Unconnected Float inputs in Shader Graph show an X label matching vector components;
  dragging the label adjusts the value through the native numeric field.

- Shader Graph adds Cellular, Random, Checkerboard, Stripes, Grid, Rings, Gradient Factor,
  Combine Distance, Polar Coordinates, Repeat, Mirror, Kaleidoscope, Domain Warp,
  Vector Displacement, Twirl, Bulge / Pinch, Wave and Ripple. Noise gains fractal modes;
  Shape gains Polygon, Star, Capsule, Line Segment and signed-distance output.
  Procedural/Noise, Procedural/Pattern, Procedural/Shape and UV/Distortion are nested search
  categories; Transform UV is under UV. Distortions retain out-of-range UVs, zero strength
  is neutral, and displacement magnitude is preserved. Multi-output generators share calculations.

- Shader Graph adds Input/Instance Index and Input/Time nodes with a Float output and no own
  preview. Time has a Float Scale input (default 1) that multiplies elapsed time. It animates
  dependent node previews and the result inside the graph window
  using Editor time in seconds, without recompilation or document edits. Hidden and static node
  previews remain idle. Canvas has separate document playback; default renders, Save/export
  and Live Update evaluate Time as 0;
  Instance Index remains 0 everywhere.

- Shader Graph now supports editable notes and groups through separate context-menu actions.
  Both save with the document, support Undo/Redo and copying; copying a group includes its contents.
  Notes provide a rainbow Hue slider for background, outline and text colors, preserving saturation,
  brightness and non-color styling; the hue shift survives note theme changes. Note selection uses
  an outward frame matching ordinary nodes; editing keeps the displayed font size and text area.
  Annotation edits do not invalidate shader/render caches.
  Node messages use Info/Warning/Error icons on the right, with hover-only text beside the icon.
  Compiler warnings are retained; node diagnostics no longer repeat below previews or the graph.

- Library HLSL nodes use ordinary node styling without a code panel. Their context menu can
  convert them to independent editable Custom Functions, preserving ports, wiring, values and
  include backups. Converted functions edit the main source and compile without the original files.

- Shader Graph supports copying, pasting and duplicating selected nodes with their settings,
  internal connections and HLSL/include backups. Parameter nodes share existing parameters in
  the same graph and carry parameter values into other graphs. Paste and Duplicate support Undo/Redo.

- Hovering a Shader Graph parameter highlights its row and all matching Parameter nodes without
  changing selection. Layer Preview is now a movable, resizable overlay, initially at the graph's
  bottom-right, with R/G/B/A controls in its header and placement retained in the window state.
  Dragging either its header or image snaps it flush to viewport edges and corners; attachments follow
  viewport resizing and can be released by dragging away. Channel controls and resize handles
  retain their separate actions.

- Shader Graph parameter headers support drag reordering and dropping onto the graph to create
  Parameter nodes. Their context menu contains Use in Graph, Duplicate (including the assigned
  value) and Remove. A matching output-port indicator shows each parameter's type.

- Shader layers add HLSL library nodes and Utility/Custom Function, with configurable ports,
  an inline body editor and explicit Compile that retains saved drafts and the last applied
  signature. File functions and inline includes keep full source/include backups; file refresh
  is explicit. Native TIFF deduplicates HLSL sources across graphs in a shared compressed table;
  restored graphs compile from the embedded include archive without the original files.
  The cached project/user catalog supports @whimtex-node, typed @param metadata, exact preset
  identity/version, return/out/inout ports, UV defaults and visible diagnostics. Unity 6.5+
  optionally imports public reflection metadata into the portable model. A Colors/Contrast
  library example is included; EN/RU/ZH and AI authoring guides describe the workflow. External
  HLSL tooling highlights node markers and validates metadata separately for each function.

- Dragging a Shader Graph output connection onto empty space opens compatible node/input choices named `NodeName(InputName)`, with the menu's left edge anchored at the cursor. Selecting creates and connects the node at the drop position in one Undo operation; cancelling leaves the graph unchanged.

- Generated HLSL uses an initially collapsed draggable footer with the same 20-pixel caption
  and horizontal grip lines as Layer Preview. Drag upward by more than 14 logical pixels
  (requested height > 34 pixels, independent of graph zoom) to reveal the code; drag downward
  to hide it. Clicking alone does nothing. Height is adjustable within the available window
  space, leaving 80 pixels; the window saves the open/closed state and height. The shared FX
  code field is created on first opening and retained but detached while closed, with no code
  drawing, syntax/line-number callbacks or source updates. Reopening shows the current source
  and preserves text selection when the source is unchanged.

- Shader graph Output has a modest visual distinction and no per-node preview.
  Numeric widths convert by truncation or zero-extension, retaining scalar splats; float4 → float2
  drops Z/W. Color is a distinct float4-backed port type: scalar → (x, x, x, 1),
  float2 → (x, y, 0, 1), float3 → (x, y, z, 1), and float4 retains all components.
  Output and Blend color ports, Sample Texture/Sample Gradient color outputs and Color parameters
  use fixed Color types. Dynamic math normalizes Color
  to float4 and uses the widest numeric operand width, with scalar splats and zero-extension,
  without alpha-one defaults. Numeric/Color ports are circles, Boolean ports are diamonds, and
  Texture/Gradient/Curve ports are squares. Generated HLSL reuses the actual FX code field in
  read-only mode, retaining selection, copying, highlighting, line numbers and scrolling.

- Shader graph dragging adds a weak Y snap between connected input/output connector centers,
  accounting for zoom. Native node-rectangle Y snapping takes priority; connector snapping
  leaves X unchanged. Shift disables snapping, and nodes moved together keep their relative positions.

- Shader graph Reroute mini-nodes are inserted by double-clicking an existing connection or choosing Add Reroute from its context menu; they are absent from node search. They have no header, preview or parameter controls and forward the source type and value through In → Out for numbers, vectors, Color, Boolean, Texture, Gradient and Curve without adding HLSL calculations. Move them to arrange wires and branch their output to multiple inputs. Deleting a Reroute reconnects its source directly to downstream inputs, including along Reroute chains; ordinary edge deletion breaks the connection. Positions and connections are saved, and edits support Undo/Redo. JSON uses kind Reroute; chains without a source use each receiving input's saved/default value without an error, while valueType retains the display type for disconnected nodes.

- Shader Graph Constant selects PI, TAU, PHI, E or SQRT2 as a scalar HLSL literal.
  Swizzle rearranges/repeats numeric or Color components with 1–4 xyzw/rgba characters;
  `_` inserts zero, so Float2 with `_x_y` yields Float4 `(0,x,0,y)`.
  Input width follows the maximum required by the source and mask; unconnected fields expose
  the inferred components, connected scalars repeat and shorter vectors gain zeros.
  Invalid mask expressions produce node diagnostics. Choice/mask edits retain Undo/Redo
  and JSON/TIFF storage. The former arbitrary-value Constant format is unsupported without migration;
  use parameters or unconnected input fields for those values.

- Shader Graph previews are reserved for UV, sampling, generators and numeric image-processing
  operations. Constant, Image Size, Texture Size, Split, Compare, Output, Parameter and Reroute
  do not allocate previews. HLSL nodes offer only numeric/Color outputs. The Preview heading is
  replaced by a centered collapse arrow over the image, visible on node hover, and a thin,
  expand row with a compact centered button when collapsed. Previews remain 128 × 128
  and render only when dirty, expanded and visible.
  Nodes without previews size to their contents without the shared 200-pixel minimum width.
  Parameter nodes use a single name/output row; unconnected numeric input fields appear beside
  their ports, while UV inputs retain implicit PixelUV with a Custom/UV choice.

- Shader layers generate their own image from an embedded node graph, with Edit Graph and shared parameters in Properties. The first node set covers numeric/vector math, conditions, UV transforms, texture/gradient/curve sampling, noise, shapes, RGBA blending and Output. Graphs compile to a single HLSL generation pass; parameter-value changes update bindings without recompilation. Color parameters expose Color ports with four numeric components, HDR and negative values remain available, and the result uses the normal layer Transform, FX and composition pipeline. Incomplete graphs remain editable and saveable; compilation errors retain the last working shader when available and report diagnostics without treating the draft as valid output. Lower-stack processing now uses Code with Composite Below and Crossfade, as described below.

- HLSL `// @preset("GUID", 1)` opts project/package and user-library presets into exact-version linking. TIFF/JSON retain the link and portable code when a source is missing, broken or differently versioned, and retry when a matching source returns. Without the directive, presets are independent embedded copies; Unity GUIDs are not used. Built-in presets declare ID/version 1. New Save Preset files receive a new ID/version 1; overwrites keep the destination pair. Duplicate writable copies receive new IDs; read-only conflicts report diagnostics. External HLSL tools add validation, highlighting and a fresh-GUID snippet.

- User Settings path rows include a folder button between Browse and Reset: open the preset library or the folder containing the configured VS Code executable.

- Color Space FX converts between Linear, Gamma and HSV with input/output selectors, defaulting to Gamma → Linear. Linear/Gamma match the output modes of Noise and Normal Map: converting a Linear generator to Gamma matches generating Gamma directly, and vice versa. HSV uses Linear RGB and stores raw H/S/V in RGB. Alpha is preserved, equal spaces bypass conversion, and HDR values remain available.

- File layers accept linked external images through the source field, Browse, canvas/layer-list drops and agent `settings.source`. Direct parsers support PNG, JPEG, TGA, BMP, EXR and compatible RGBA TIFF, including HDR. Links survive Undo and document/JSON saves, report missing sources and refresh changed files; decoded textures are cached per document without importing or embedding them.

- FX presets show a read-only source-file field above their code: click to ping project assets, double-click to open the original in VS Code or Unity's configured editor, and use the context menu to reveal the file. Source navigation does not itself create a link; external presets follow the same optional `@preset` contract.

- HLSL parameters separate controls from numeric types through `toggle(type)`, `color(type)`, `enum(type)` and `seed(type)`. Toggle/color support bool, int, uint, half and float scalars/vectors; integer values retain their full range. Color editing adapts to R/RG/RGB/RGBA, and `rgba` labels vector components without changing values. Mask and Step use one RGBA toggle row. The inspector, presets, document/agent API, shader-input help and VS Code tooling share the new syntax; old `@param bool` and seed modifier syntax are unsupported.

- FX HLSL adds `SampleInputLod` and `SampleTextureLod` for explicit mip-level reads with texture-view UV mapping. LOD reads are classified as spatial, including LOD 0; Shader Inputs and agent guides document the API. Edge Outline and Height to Distortion use the supported helpers for their neighbor reads, removing their unverified-read warnings while retaining full-input rendering and base-level sampling.

- Mask, Chroma Key and Edge Outline add collapsible grayscale inspector previews for the processed mask, retained matte and contour coverage. Standalone previews preserve canvas proportions, fit the available Layer Settings width and cap their height at 128 logical pixels. They resize with the panel and canvas and remain centered. Magnified small canvases retain their native pixel grid and use Point filtering, accounting for Editor DPI; reduced previews retain Bilinear and bounded GPU targets. Shared mask calculations retain the FX output; previews show coverage before header Opacity without switching the canvas output mode and use the existing reduced-resolution inspector path.

- Color History has a shared User Settings limit (default 256, minimum 1). Adding or reusing colors evicts excess entries from the end of each document's history in one Undo step. Picker and gradient labels consistently use Color History; serialized data uses `colorHistory`. Lowering the limit takes effect on the next addition or reuse.

- HLSL preset headers accept `@group("Name")` for flat Add FX blocks separated by lines. Built-in presets use category submenus, with semantic groups inside each category. UV Transform is in Distortion. Groups and presets sort alphabetically without numeric priorities; submenus remain independent. Export and cached catalog discovery retain groups, and agent catalog results expose/search their names.

- FX icon metadata supports inline SVG, relative SVG/PNG paths including parent directories, and Unity asset GUIDs. Add FX categories and nested categories use subdued filled folder icons. Add FX results and effect headers share cached icons; 31 built-in presets reuse nine semantic SVGs. External icons embed with preset/document export and FX copies; missing images fall back without disabling effects. Agent inspection includes icon source and warnings.

- Gradient layers add Mesh gradients with a shared bicubic grid, per-node HDR color and opacity, Bézier handles and Linear/Gamma/Perceptual/Hue color models. Hue favors short circular transitions and smoothly blends toward Perceptual where hues conflict, without a Hue Path selector. Nodes and handles move freely; Smooth aligns opposite handles while Corner keeps them independent, and dragging an edge bends it without moving its endpoints. Folded and overlapping surfaces use a continuous lattice-wide priority and normalized color/alpha blending, with soft transitions near folds and exposed edges. Regions outside overlaps and their narrow transition bands retain their original color and opacity; overlap does not accumulate alpha. Splitting rows or columns preserves geometry, color and overlap priority, carries existing node types and gives new nodes Smooth. Mesh creation remembers its initial row/column counts. Complete grids, node types and retained overlap priorities survive native documents, JSON/clipboard and the agent API; shared mesh actions change node type or move an edge.

- Custom gradient interpolation adds independent channel curves, tangents and keys. Automatic data and manual curves are retained separately; conversion between color models approximately preserves appearance. Gradient presets, clipboard, API inspection, document formats and tool settings retain manual key identities and inactive data. Endpoint-only HLSL preset export rejects retained Custom curves instead of dropping them. Existing GPU palettes are unchanged.
- Custom curve editing aligns the graph and the gradient strip directly below it, with matching side margins and no gap. The bilinear 512-sample preview follows horizontal navigation and Clamp/Repeat/Mirror. Coincident keys use one strip marker with a time tolerance of 0.00001; dragging the marker moves its starting set together, while curve points stay independent. Persistent key links and Link/Unlink controls are removed. Keys snap to time/value boundaries 0 and 1, and Repeat endpoints can snap to the opposite endpoint's height.
- Custom curve editing overlays top/left axis labels, transparent scrollbar tracks and translucent thumbs. The lower row places Output on the left and channel buttons on the right, sharing Canvas View styles and click/drag toggling. The Fit button is removed; F still frames the curves. Scrollbar ends zoom each axis independently; their navigation range stays fixed during panning, track clicks recenter the view, Ctrl+wheel zooms vertically and Escape cancels a drag.

- Quick Selection (`W`) selects connected image regions by brushing, with Add/Subtract, temporary right-mouse or Alt subtraction, brush size, Strength, tolerance and visible/current-layer sampling. Persistent 8-bit tiled hints jointly refine the boundary: gray is unknown, white/black fix foreground/background, and intermediate values provide weaker guidance. The latest stroke replaces earlier hints under the brush; zero Strength clears hints, and background can be marked before the first selection. Native-resolution 8K selections use asynchronous tile readback, a background Burst solver and partial GPU mask uploads; new hints enter an unfinished calculation and pending work can be stopped without losing the selection already shown. Tool preferences are saved with other user settings.

- FX compilation and document inspection expose applied shader locality (`pixelLocal`, `spatial`, `unverified`) with structured reasons and source locations. Pending drafts retain the applied result; failed or uncompiled FX return no locality. Derived diagnostics do not change document revisions.

- Color/Chroma Key adds color-based soft background removal, Chroma/RGB distance, independent Despill and a Matte output as a pixel-local HLSL preset. Distortion/Domain Warp generates raw 2D displacement with three warp types and optional Progressive/Independent fractals; Signed RG and Packed RG retain vector magnitude and work with the existing Displacement Map. Both use the ordinary FX pipeline without renderer changes.

- All tool defaults use a shared user-settings registry, restoring painting/fill, Shape/Text/Gradient, selection/lasso, vector brush, Crop mode, guide switches and UV appearance after reopening or restarting Unity. Queued saves flush before reload/quit; field-level merging prevents unchanged stale windows from overwriting other windows. Existing brush keys and stable asset references are reused, and Reset covers all tools without touching documents or presets.

- Smudge, Blur, Healing, fill and Clear Drawing Layer now share Brush/Pencil’s disk-backed pixel history and texture-operation limit. In-place tools capture original Half tiles before their first write; Undo/Redo preserves exact Half/HDR and hidden RGB while parameter edits keep their ordinary Unity Undo order. Retouch outputs no longer rewrite unrelated tiles.
- Profiler captures separate background history writers/checkpoints, queue delay and available encode/write/hash stages from main-thread wall time. Brush input batches and release link to canvas readiness and asynchronously observed GPU completion. The agent API adds worker/latency summaries, existing paint-pool payload metrics and optional GPU/allocation collection. Global process/pool sampling is throttled to 100 ms; unavailable measurements remain explicit.

- FX texture inputs use read-only `WhimTexTexture` views carrying independent UV mappings and complete-input dimensions. `SampleTexture` keeps its call syntax and handles full or cropped inputs; texture-valued helper and preview arguments now use `WhimTexTexture` instead of `sampler2D`. Shader Inputs and the authoring guides document the contract.
- Verified pixel-local FX now process the visible canvas region, including main, Self and Layer texture reads. Spatial prefixes and texture-layer dependencies keep complete input only on their own branches. Active brush previews stay regional through local FX. Inspector callbacks request separate complete inputs reduced to 512 pixels, including stack-processor backdrops, and no longer consume canvas crops.
- Shader with passthrough Code, Composite Below and a neutral transform reuses the regional stack backdrop for local FX. Moved layers and spatial FX retain full-input rendering. Pass-through external backgrounds are included in standalone Shader inputs, cache invalidation and texture-dependency cycle checks.

- Normal Map/Lighting adds optional Specular with color, independent intensity, Roughness and a Specular Only output. It defaults off, preserving the original lighting; the orthographic highlight follows Light Direction and retains input coverage and HDR intensity.

- `WHIMTEX_DEEP_DEBUG` adds a read-only RGBA curve graph below the gradient editor strip, with independent channel toggles, signed/HDR range and exact Fixed-mode jumps. Graph sampling is cached and excluded from ordinary builds.
- With `WHIMTEX_DEEP_DEBUG`, **Create Debug Graph** replaces the editable Shader layer or FX graph with the available nodes in one undoable action. Previews and inline code start collapsed. Each menu category gets a column, with spacing based on the node and input field bounds.

- Distortion/Height to Distortion generates unnormalized height-gradient maps with Signed RG and Packed RG outputs, Scharr/Sobel/central differences, radius, channel, edge and axis controls. Both outputs work with Displacement Map using the documented neutral/strength settings; signed and steep vectors remain available in HDR.

- Unity 6000.7+ FX Code subtly highlights the focused caret row and its line number, following scrolling without obscuring native text selection or changing editing/Undo behavior.

- Unity 6000.7+ FX Code shows native-positioned line numbers in a fixed left gutter: vertical scrolling follows text, horizontal scrolling leaves numbers in place. Empty/trailing lines, CRLF, external draft updates and Undo/Redo stay synchronized; only visible numbers are drawn, with UI & Input profiling.

- FX Code keeps long lines unwrapped and shows a native horizontal scrollbar on overflow, alongside vertical scrolling.

- Unity 6000.7+ inline FX code highlights HLSL and WhimTex metadata through native glyph postprocessing, without rich-text markup, source rewrites or a text-generator change. Token caching skips unchanged contents; viewport coloring refreshes newly visible lines on scroll. Caret, selection and Undo/Redo remain native. UI & Input profiling separates draft changes, atomic edits, tokenization and glyph coloring.

- FX code auto-indents Enter using the current leading whitespace plus one level after `{`; existing brace pairs split around an indented interior line. Leading `}` aligns with its matching opener, ignoring braces in comments/quoted strings. Selection replacement, line endings and Undo/Redo are preserved.

- The FX code field uses four-space soft tabs: Tab advances to the next tab stop or indents selected lines, and Shift+Tab outdents them without leaving the field. Each action supports Undo/Redo with caret/selection restoration; new ApplyFX bodies use the same indentation rule.

- Gradient's toolbar button offers Linear, Radial, Angular, Square, Freeform and Mesh subtypes through the shared hold/drag picker. Distinct gradient icons show the selected type and stay synchronized with the header. Freeform has a matching three-spot cursor; dragging previews and creates three triangular points sampled from the current palette, preserving HDR/alpha, then immediately opens point editing. Drag previews show all three point colors. Gradient layer Properties and the tool header use a shared single-selection icon row instead of type dropdowns, with larger glyphs sized to match other text and transform actions. Shape/Vector fill and stroke selectors use the same icons, with matching Solid and None squares; the shared text fill selector retains its supported types.
- Angular gradient creation uses the drag only for its center and direction, retaining the creation guide while restoring a canvas-sized square on release. Drag length no longer changes its scale.
- Angular is the consistent gradient type name in layer settings, figure/text fills and strokes, canvas handles and JSON/agent contracts. Native type IDs and stored angle/repetition/wrapping fields are unchanged.

- Editable Shader Inputs fragments highlight individually and show a hand cursor on hover without tooltips. Linked sources show an Embed Copy hint rather than implying that their read-only code can be edited.

- Shader Inputs highlighted code supports double-click insertion at the remembered code caret or selection, including texture-reading snippets. Full ApplyFX declarations replace only the function header, preserving its body and argument names. Editing retains code focus and supports Undo/Redo without compiling automatically.

- FX Code shows the compiled shader's Pixel Local status above the code text area, distinguishing changed drafts and unavailable shaders. Shader Inputs uses separated sections, bulleted declarations and highlighted identifiers. The code-compilation button is now Compile; Apply and Apply All retain their pixel-baking behavior.

- HLSL FX use `ApplyFX(PinnedUV uv, float4 color)` or the color-only entry point. Pinned coordinates support arithmetic and implicit/explicit conversion to `float2`; arithmetic and swizzles lose the pin, while reverse conversion and mutation are rejected. Locality follows coordinate types in reachable `SampleInput`/`SampleTexture` calls, including helpers and includes. Numeric sampling or explicit tiling is spatial; procedural coordinate math alone remains local. Low-level or unresolved reads stay conservative. Compile/inspection reasons identify the applied sampling sites.
- Built-in FX, current authoring examples and Shader Inputs use the same coordinate contract. The former `ApplyFX(float2 uv, float4 color)` entry point is rejected with a clear diagnostic; user document/preset code is not automatically rewritten. New inline FX retain the color-only template.
- Pixel-local classification accepts `SampleTexture(_MainTex, uv)` with `PinnedUV` and texture-size metadata instead of treating the sampler name itself as a bypass. Direct sampling, including mixed helper/direct reads, remains unconfirmed; Shader Inputs explains the distinction.

- Gradient layers offer Freeform color points with direct canvas creation and dragging, per-point HDR color, opacity and influence, and a draggable influence guide. Color Model selects Linear, Gamma, Perceptual (default) or Hue mixing; figure fills and strokes choose it independently. Hue favors short circular transitions and smoothly falls back to Perceptual for conflicting hues, without a Hue Path selector; HDR and independent opacity are retained. Point edits support Undo/Redo, TIFF/JSON storage and the shared agent API; zoomed previews evaluate the visible region at its requested resolution.
- Shape and Vector fills/strokes, including Boolean Group styles, support independent Freeform points with the shared canvas handles and inspector. HDR, Undo/Redo, native TIFF/JSON, Shape-to-Vector conversion and agent editing retain the point fields; Text remains unchanged.
- Individual HLSL tab headers share group-header Copy/Paste/Reset actions for their full page, including hidden, disabled and nested values, with batch Undo. `@tab(Title; _Enabled)` adds an independent bool checkbox before the tab label without switching pages or duplicating its body field; preset export, saved layout and the external HLSL validator retain the binding.
- HLSL `@enableif` / `@endenableif` conditions keep inspector controls visible but unavailable, independently of `@if` visibility. Nested availability conditions use AND and retain values, previews and preset/JSON metadata. HSV shows disabled Range settings instead of hiding them.
- HSV presents Master and Range 1–4 as separate tabs without an overall heading or nested parameter groups. Each Range has an Enabled checkbox before its tab label; Saturation Selection and Output remain shared below the tabs.
- HLSL inspector metadata adds collapsible `@foldout(Title; _Parameter)` sections and window-style `@tabs` / `@tab(Title)` pages alongside existing groups. Tabs may have an optional shared heading; linked header controls remain independent from navigation. Inspector choices are remembered locally without changing shader values, and preset export retains the layout.
- FX previews support explicit ordered `@param` bindings with `preview(Function, _A, _B)` and standalone `@preview(...)`, with exact UV-first signature checks. Function-only declarations retain their existing behavior. HSV reuses shared explicitly bound functions for its master, range selection and correction previews.
- HLSL `[min % max]` ranges support cyclic float2 intervals with wrapping handles, whole-range dragging and inline previews. HSV hue tracks show one 0°–360° turn. Scalar float uses ordinary slider dragging but repeats out-of-range numeric entry instead of clamping it.

- Bounded HLSL `float2` parameters use a native MinMaxSlider with synchronized X/Y endpoints and inline shader previews. HSV uses hue and saturation-selection intervals instead of separate Center/Width and cutoff/feather controls, without compatibility aliases or migration.

- FX HLSL supports standalone `@preview(Function)` images and inline `preview(Function)` controls: Slider track backgrounds and compact right-side previews for other fields. Typed optional values leave real FX parameters unchanged. HSV includes reference-color and range-selection slider previews.
- Shaders can share a globally bound, in-memory float Hue lookup. FX and HLSL brushes expose `WhimTexHue` and `WhimTexHueLinear`; HSV inspector previews reuse it without changing image-processing formulas.
- FX preview sliders use compact outlined triangular markers and fixed track heights. Preview surfaces share source expansion, matching compiled callbacks, parameter fingerprints and parameter preparation; unchanged surfaces skip redraws, and all shared graphics resources are released with the inspector.
- FX inspector previews refresh on parameter changes and Undo/Redo at the next Editor update, coalescing rapid edits and drawing each surface at most once per update. The 100 ms poll remains a fallback rather than delaying interactive edits.

- Text-to-Vector conversion retains Character gradient fill as independent glyph layers inside an isolated group. The group preserves the original transform, layer identity and FX, including their local coordinate frame; clipped glyphs retain their original paint frame. Nested Boolean operands, Undo/Redo and layer-limit checks are supported.

- Text supports the shared solid/gradient fill types with Text-wide or per-Character coordinates and canvas gradient handles. Character repeats one style per glyph; selecting a glyph only changes the handle frame. Existing edge modes and cached glyph coverage are preserved. Saved Character appearance retains float/HDR paint when the source font is missing.

- New layers, omitted JSON settings and Reset Transform use Source tiling. Each source declares its behavior independently of render caches: geometry and procedural generators use Unbounded, finite raster/effect sources use Clip, and File follows its original texture's wrap modes. Explicit choices survive saving and Shape/Text-to-Vector conversion. Shape Clip now crops fill, stroke and Feather at its local frame.

- Vector layers support Feather with Inside, Outside and Centered transitions along fill and actual stroke/dash boundaries. Width uses local reference pixels and scales with the figure; gradients reuse the prepared coverage. Step retains but ignores Feather, and zero keeps the existing rendering path. Settings are retained by Undo/Redo, JSON, clipboard and native documents.

- Brush and Pencil synchronize changed tiles between the CPU and GPU. The session journal keeps exact Half working pixels and stored before/after values outside full-texture Undo records, preserving Ctrl+Z/Redo order and continuity across script reloads.

- Polygonal Lasso offers Straight/Smooth contours, with centripetal Catmull–Rom curves through placed points and individually switchable corners via C or Corner. Smooth calculates a closed shape while displaying an open contour during editing; completing it reveals the closing segment without changing the visible curves. Preview, insertion hit testing and the final selection mask share the same sampled geometry. Editor validation is pending; tests were not run for this prototype.
- Editable Text layers use installed system fonts, with inline canvas editing, Point and Frame layout, wrapping, justification, Auto Size, overflow controls, casing, spacing and horizontal scaling. Font selection includes search and previews; saved raster backups retain the appearance when a font is unavailable.
- Text offers Hinted AA (default), Antialiased and Pixel edge modes. Point text has line underlines and a baseline move handle; Frame text has side, corner and center handles. These edit layout before rasterization without changing the layer transform.
- Text-to-Vector conversion reads original static font outlines through the managed Typography.OpenFont reader, retaining layout, glyph holes, placement and FX. Text can also participate directly in Boolean Groups while remaining editable; text/layout changes rebuild its geometry. No raster tracing or font files are embedded in documents. Original curves are unhinted, and missing/unsupported fonts report an error before conversion.
- Vector layers hold individual editable figures with their own transforms. Vector Pen and Nodes tools create and edit straight or cubic Bezier paths, holes, anchors and tangent handles. Shape-to-Vector conversion retains placement and FX, reporting unsupported styles before replacing the source.
- Vector Brush fits cubic Bezier contours to a painted mask, with Circle, Square and Diamond tips and a cursor matching the tip, size and canvas view. Left strokes add to the active figure; right strokes erase. Enter or Finish Editing ends the figure so the next stroke creates a new layer; Edit Mask resumes a retained mask from the toolbar or Properties. Shift-drag locks screen-horizontal/vertical lines; Shift-click connects the previous endpoint within that figure. Compact controls and `[` / `]` size shortcuts follow the other brushes. Each figure retains its Original Mask for later Tolerance and Expand adjustments, including after save/reopen; manual node editing or Release Mask discards that source. Mask growth preserves old pixels without resampling and rejects strokes beyond its size limit.
- Boolean Group combines independently editable Shape, Vector, Text and nested Boolean operands using Union, Subtract, Intersect or Xor with a common fill and stroke. Combine retains separate figures and can use either group or child appearance. Child styling remains stored; child FX, blending, opacity and Mapping are not applied within the geometry group.
- Shape and Vector share stroke controls with Miter/Round/Bevel joins, Butt/Round/Square caps and Inside/Center/Outside alignment. Dashes have visual presets, a live preview, an always-visible pattern string and synchronized Dash/Gap fields; lengths are multiples of stroke width, and Add Pair copies the preceding pair.
- Shape, Vector and Boolean Group have independent solid or gradient fills and strokes. Linear, Radial, Angular, Square and Freeform use the shared WhimTex gradient engine and canvas handles; Fill/Stroke selection chooses which gradient to edit without moving the figure.
- Angular gradient handles support an editable arc, a separate rotation ray, split-color 0%/100% endpoints and a faint circle-completion guide. Ctrl snaps arc edits to integer Repetitions. Gradient layers also have a drag-to-create tool; palettes offer edit-all-colors, reverse and `.grd` preset import.
- SDF and Outline add Sharp AA, Bevel AA, Diamond AA, Square AA and MTSDF alongside Round AA. SDF offers optional Contour Merge for Sharp AA and MTSDF. MTSDF also offers Multi Channel Data with corner-preserving distances in RGB and true signed contour distance in alpha.
- WhimTex Profiler records editor operations with Unity profiler markers, layer names, nested event trees, duration bars, group filters and sortable summaries. Resizable sections, automatic result updates and script-reload restoration retain the capture and viewing state.
- Profiler coverage includes rendering, tools, input, loading/saving, cache decisions and observed recalculation causes. FX blocks and individual FX separate CPU preparation/submission from available GPU intervals; composition and other common render passes also report GPU timings where supported. CPU, GPU and nested timings overlap and must not be added together.
- Profiler diagnostics expose inclusive/self main-thread managed allocation counts, separate allocated bytes across all Editor threads, tracked texture/native payload and sampled memory. Baseline comparison includes time and allocation deltas with color coding; agent APIs provide captures, comparisons, cause inspection and compact summaries. Cold/warm snapshot benchmarks report median, p95 and range without replacing the capture; cold means fresh owned document caches, not a restarted Editor or driver.
- Canvas comments provide numbered pins, discussion cards, replies, editable messages, author colors,
  search/filter/sort and In Progress/Awaiting Review/Resolved states. Cards support dragging,
  resizing, clustering and navigation links. Several discussions can stay open at once, each
  linked to its pin. **Close All** closes the cards and keeps drafts. Add and edit messages inline.
  Paste a copied discussion link into Comments search to find that discussion. Posted comments
  follow canvas edits and are saved with the document without appearing in rendered output.
- Comments can attach layers, project assets and selection-mask snapshots. Local drafts survive tool switches and script reloads but remain hidden from agents until posted. Live agent workflows can read feedback, use attached regions, reply with change masks and resume eligible interrupted work with revision checks.
- Crop offers Resize and Scale modes, frame handles, content/selection snapping and whole-canvas flips and quarter turns. Document Pixel Scale adjusts logical pixel-sized strokes, text, brushes and effect distances without changing their entered settings; Scale can update it automatically.
- Selection tools add Freehand Lasso, editable Polygonal Lasso vertices and shared Aliased/Antialiased edges, including UV island selection. Polygonal paths support point insertion/removal, snapping and 45-degree constraints before completion.
- Brush input adds Smooth/Stabilizer paths, optional tail completion, independent pressure smoothing and per-Size/Opacity/Flow response curves. Write R/G/B/A protects existing channels independently from the preview channel buttons.
- Dynamic HLSL brush tips can vary by stroke, stamp, path length and movement, with deterministic seeds and resettable sequences. Static and Dynamic tips share FX-style parameter fields, groups, gradients and curves; the code editor supports whole-window scrolling.
- Canvas View gains zoom-adaptive rulers, scrollbars and paired guide creation from the ruler intersection. Transform actions center the pivot or image, flip and rotate selected layers around the shared pivot.
- Named shader parameter groups offer header-only Copy/Paste/Reset menus, with Reset separated by a line. Compatible groups can share values, including hidden fields and linked header controls; Paste and Reset support batch Undo.
- FX block menus offer Reset to restore declared parameter defaults without changing code, the preset link or enabled state.
- Color/Hue & Saturation replaces HSV, with whole-image Master controls, four feathered hue overrides and source range-mask outputs. Saturation scales distance from weighted gray instead of HSV S; Lightness replaces Value with -100…100 darkening/lightening and neutral 0. Source Saturation (HSV) retains the original selection metric. Master opens first, all Ranges start disabled, and the no-range fast path is retained. Slider previews share the correction math. The source GUID is retained; Value parameters are not aliased to Lightness.
- The `seed(type)` field adds integer Random actions to FX/brush parameters, with optional bounds, Undo, preset export and agent randomizeSeeds support. int/uint retain their full ranges; float seeds stay within the exact-integer interval.
- Noise adds Curl, Gradient Vector and Cell Direction fields with packed/signed vector output, Normalize and Strength. Applicable fields share Fractal and Domain Warp controls; Warp has an independent Seed and a Z scale multiplier in 3D. Layer controls, JSON and agent APIs expose the same settings.
- Levels adds separate RGB, R, G, B and Alpha curves. Threshold offers Luminance/R/G/B/Alpha source selection and Transition Width; Halftone's Fixed Shape samples one source color per rotated cell.
- Mapping adds `1 - Luminance` and an inverse-luminance-to-alpha preset. On Windows, pixel-copy commands also publish a transparent PNG to the system clipboard while retaining the internal HDR copy for same-session pasting.

### Changed

- Simplified contour tracing, corner projection and spatial tree traversal in
  SDF and Outline. Sharp AA and MTSDF still update during each brush stroke.
  Cached distance fields now evict the least recently used entry directly.

- Sharp AA and MTSDF in SDF and Outline now simplify contours, fit corners,
  prepare edges and build distance search trees in parallel. Both modes
  use Burst to detect repeated vertices and check intersections and hole
  containment using one index of original and replacement edges. Checks for point contacts,
  narrow gaps and holes still finish in the same frame. Unrestricted Sharp AA
  skips duplicate joins on fitted closed contours. Tracing reuses
  grid crossings across rows, keeps vertices and links in bounded reusable
  buffers and walks unbranched loops directly. Both modes check corner
  support during edge preparation in Burst and build the top-level search
  tree in Burst. Contour merging visits each scan height once, skips
  redundant edge updates on ordered spans and uses faster exact comparisons
  for small coordinate differences. Both modes reuse Clipper buffers between
  calculations and discard oversized buffers. MTSDF colors edges directly in the prepared
  contour buffers with Burst, including long contours that change on every stroke.
  On drawings with many separate shapes, MTSDF and unrestricted Sharp AA
  narrow the search to nearby contours for each block of pixels.
  MTSDF skips more distant contours and branches that cannot improve any
  of their RGB channels or the true distance in alpha. This speeds up
  updates while painting shapes with many sharp tips and narrow gaps.
  Unrestricted Sharp AA limits the extra work caused by acute corners
  to nearby edges. Edits that leave the selected source channel unchanged
  can reuse the cached field. During local edits, Sharp AA and MTSDF reuse
  unchanged contour runs, fitted corners, rounded joins and large local
  search trees. Both modes rebuild small trees in Burst to save memory on dense
  patterns. MTSDF keeps small trees when they also save edge coloring work.
  Before and after corner fitting, both modes reuse the combined
  boundary and topology checks for unchanged groups separated by empty
  horizontal strips. Both modes skip redundant sorting when edges stay in
  order, find scanlines faster and match simplified vertices in a single pass.
  They also build search bounds from shared vertices, round contour coordinates
  faster and reuse consecutive vectors when computing areas.
  Corner fitting now checks only nearby holes and islands
  when the changed arcs have stable endpoints. Aligned vertices and horizontal
  edges no longer force repeated scans of long contours. Joining or splitting
  shapes updates the affected groups and distances in the same frame, including
  on a zoomed-out canvas.

- Sharp AA and MTSDF can now reuse sections of long, continuous contours
  while painting. Each stroke retraces only the affected horizontal strips.
  If the sections cannot be joined unambiguously, the layer retraces the
  full contour in the same frame and skips further attempts to cache strips
  until its distance field cache resets.

- Sharp AA and MTSDF now use less temporary memory and update faster on
  complex contours. They pass points directly to the clipping engine, collect
  bounds during the same pass and skip edges that continue past the current
  scanline when their order is stable. Painting still updates the field
  synchronously with the same subpixel precision and topology checks.

- Sharp AA and MTSDF can update faster while painting masks with many
  separate shapes. Each tile uses nearby contour endpoints to rule out
  distant shapes earlier. Corner rounding uses less temporary memory by
  converting the full outline to integer coordinates only when another
  contour could touch it.

- Round AA combines pending brush dabs into one update per canvas frame.
  With a direct Drawing input, SDF and Outline can update just the affected
  area while painting, even with Max Distance set to 0 (auto).

- Color Pickup batches up to 32 dabs on supported GPUs. Paint can draw a
  batch together on the canvas and in brush previews. Mix and per-stamp
  blending keep their compositing order. The serial path remains available
  on devices without the required compute and texture array support.

- Brush Library downsamples large preset tips on a worker before uploading
  thumbnail textures. Selecting a brush still loads the full tip.

- Fill applies color in parallel and skips the distance map when Expand is zero.
  Contiguous fills release the search queue before allocating expansion buffers.
- Reduced CPU time for Round AA distance fields, vector masks and
  feathering, seamless texture stitching and histogram calculations, and document
  integrity hashing. These optimizations work in the Editor's Debug mode.

- Canvas View repositions the current frame while its margins cover the view at
  the same sampling step. It updates the exact crop when navigation stops.
  Brush input now requests the next editor update without a separate 30 Hz cap.
- When painting on a top-level Drawing layer, Canvas View reuses the static
  part of the stack below it across strokes, including groups, clipping chains,
  procedural layers and FX. Changes to referenced inputs invalidate the snapshot.
  Animated layers and effects that read the live stroke redraw together with
  their clipping chains. HDR pixels and numeric error masks share the existing
  effect cache budget. Interactive blur and sharpening still refine after input.
- Painting reuses layer transforms during input. Finishing a stroke skips
  document structure checks for pixel-only changes. Reading a synchronized
  Drawing no longer waits for other layers' pending Undo transfers.

- Canvas View skips redundant color and error-mask passes when a transformed layer goes straight to compositing without enabled FX or channel remapping. HDR values and numeric error reporting are preserved.

- Canvas View coalesces paint, transform, navigation and playback updates. Panning and zooming no longer request Live Update publication. Reduced effect previews are refined after interaction, including cached results.

- Streaming storage Field uses defaultValue for float, int and bool: equal values
  are omitted when writing, and absent fields receive the declared default before
  migrations, even when the factory initializer differs. Ordinary absent fields
  retain their initializer; invalid present values still fail. Named omitIfEqual
  calls must be updated. The binary/JSON layout and writing rules are unchanged.

- Streaming storage unifies contract preparation under Storage.Schema/CreateSchema
  and registration under Register. Preparation backends and Polymorphic helpers are
  internal; named Field encoding retains polymorphism. Serializer options use one
  constructor/factory, and DiscardField accepts either an ID or name. Cached versus
  independent contracts, explicit-schema IO, collections, wire format and validation
  are preserved.

- Streaming storage uses one collection-handler selection instead of duplicate
  recognition and a separate factory dictionary. Unused preparation helpers were
  removed; API, binary encoding, validation and exception handling are unchanged.

- Streaming storage removes nullable-validation boxing with a direct check, without
  reflection-based method binding or a delegate cache.
  Native numeric handlers are selected once per nonempty container; existing
  native ownership tracking and rollback remain intact.
  APIs, binary encoding, migrations and unknown-data retention are unchanged.

- Built-in document, layer, behaviour, Shader Graph and resource records now derive
  their cached schemas from Transfer. Duplicate field/version tables were removed;
  stored IDs, defaults, version policies and binary bytes are preserved.

- Streaming storage requires a stable name in every public `Field` overload;
  unnamed overloads are removed. WhimTex records, tests and examples use named
  calls. Manual collection callbacks use scoped `Item` instead. WTRW 2 and JSON
  keys, migrations, limits and unknown-data retention remain unchanged.
- Prepared Transfer calls built-in typed handlers directly and records their
  known field keys without repeating handler discovery. Cached names/layouts
  and per-type JSON/polymorphic handlers reduce repeated dispatch; custom
  handlers retain early contract checks. The standalone WhimSerialize copy is
  synchronized with its Russian guides.

- Streaming storage collection handlers perform override checks and item transfer
  in one cached delegate, removing the intermediate closure. Explicit Items and
  non-default element encodings retain their override rules; APIs, binary/JSON
  encodings, migrations, unknown fields and validation remain unchanged.

- Streaming storage prepares built-in metadata on demand and uses a concrete
  append-only value-handler cache without ConcurrentDictionary/Lazy wrappers.
  User registration tables and the auxiliary binary text buffer are allocated
  only when needed. Early errors, probes, API and binary/JSON encodings remain.
  Fresh-module checks reduce allocations through first IO by about 5–6%; a
  consistent cold-start latency improvement is not established.

- Attributed storage prepares schema metadata once before compiling transfers,
  reusing validated UTF-8 type IDs and sorted layouts for default and custom schemas.
  Early contract errors, independent factory/migration callbacks, public APIs and
  binary/JSON encodings remain unchanged. Fresh-assembly measurements reduce first
  schema preparation by 19%; first IO itself shows no established speedup.

- Attributed storage contracts use an append-only type cache with lock-free reads
  and exclusive first construction, replacing ConcurrentDictionary/Lazy contract
  entries. Its private ContractCache stores Contract directly to avoid the extra
  first-use preparation of a generic table in Mono. Failed validation remains
  cached with the original exception; typed static caches, schema/factory laziness,
  serializer APIs and binary/JSON encoding remain.

- Streaming storage resolves only the requested built-in value and collection
  handlers, without scanning all ReadWriter methods or compiling collection
  expressions. Binary numeric sequences avoid per-element record frames for the
  exact built-in handler; custom delegates and registered overrides keep their
  full transfer path. Small vector/matrix blocks and 64-bit scalars share buffer
  checks. APIs, WTRW 2 bytes, JSON, limits and indexed error diagnostics are retained.

- StreamingStorage enables C# compiler optimizations for its own assembly through
  a local response file. Package sources remain editable; the main assembly,
  global Editor mode, serializer API and data encodings are unchanged.

- Streaming storage skips automatic value discovery for manual transferable records,
  caches typed attribute/collection dispatch and binds built-in value delegates
  directly to existing Field methods without expression compilation. Public APIs,
  WTRW 2/JSON output, migrations and replaceable handlers are preserved. Focused
  repeated writes improved; aggregate cold-start timings still overlap.

- Streaming storage requests inlining for cached value dispatch and replaces the
  two ordinary IO registration locks with atomic admission. Exclusive registration,
  failed-probe rollback, binary/JSON validation and the WTRW 2 contract remain.
  Repeated numeric transfers still allocate nothing; measured timing differences
  overlap run-to-run variation, so no stable throughput gain is claimed.

- Document storage now uses only current typed records. Removed the historical tagged
  reader, intermediate JSON/model adapters and pre-release record layouts. Old files
  are rejected without rewriting originals. StreamingStorage APIs, binary encoding,
  migration/version selection and unknown-field/resource preservation are retained.
  Current save/reopen, copies and Undo/Redo replace retired transition tests.

- Document saving now requires typed layer contracts. Removed the old generic
  tagged writer and JSON behaviour fallback. StreamingStorage APIs and binary
  encoding rules remain unchanged.

- Current typed documents restore their layer hierarchy directly, reducing load
  time and managed allocations. Validation and missing asset references are
  retained. Saved bytes and serializer APIs are unchanged by this
  change to loading.

- Each layer FX now owns its values, enabled state and Code/Graph snapshots independently.
  Parameter IDs and graph links are retained; layer-scoped aliases retain existing
  parameter addresses. Layers without these aliases export JSON as v1, while aliases
  require JSON layer v2. There is no separate FX version.

- Common layer settings and Color/Noise behaviour data now save directly through
  typed records, including double transforms, patterns, gradients and weighted curves.
  This reduces model serialization time and allocations. Binary layers use the current
  layout 4; unsupported readers reject it explicitly.
  The streaming serializer API and binary encoding rules are unchanged.

- FX, Shader-layer programs and Code parameter values/metadata now use direct
  typed records, retaining Draft/Working branches, preset fallback, parameter
  links and independent FX state. Binary layers require reader 4. Identical HLSL sources
  keep sharing the immutable archive. Public JSON, the ReadWriter API and the
  binary encoding are unchanged.

- Shader Graph Draft/Working data now uses direct typed storage for nodes, links,
  parameter layouts, functions, source bindings, annotations and Sub Graphs. This
  reduces model size, serialization time and allocations while preserving inactive
  settings and resource links. Program records use layout 2;
  the general serializer API, binary encoding and public authoring JSON are unchanged.

- TIFF model blocks now use streaming records with permanent document/layer field
  IDs. Drawing pixels, comments, resources and inactive Code/Graph data are retained.
  Compatible future fields and resources are preserved; unsupported required
  contracts fail before creating a live document.

- Optimized the experimental binary storage path with block transfer of numeric
  arrays and value components, and direct UTF-8 IO for strings fitting its buffer.
  Buffered tags use faster paths; retaining unknown fields
  copies payload in chunks without allocating a second serializer per field.
  Binary bytes, version contracts, JSON behavior and validation remain unchanged.
  Explicit serialization failures use shared non-inlined exception helpers.
  First-use work is reduced by separating record traversal from JSON and unknown
  data handling, using direct word transfer for small vectors and matrices, and
  avoiding redundant schema lookup tables and single-version sorting.
  Binary IO now shares its buffer-refill and block-copy paths; longer varints
  and all string lengths use straightforward common paths instead of duplicated
  special cases. Redundant record bookkeeping and wrapper methods were removed.

- FX document records now use stable `id`, `name`, `active` and `program` fields.
  Shared `{ref:id}` input is rejected. Their storage evolves through `layerVersion`;
  no `fxVersion` is added. Shader programs and parameter metadata use explicit
  persistence descriptors with fixed keys. `ShaderParameterAddress` resolves editable
  parameters by layer/FX/parameter IDs; agent edits accept `fxId`, `sourceFxId` and
  parameter IDs as alternatives to indices and names. Ordinary edits preserve identity;
  independent copies and detached shared effects remap their IDs. Earlier pre-release
  FX `$type/$id/$name/$ref/shaderKey` records are rejected without conversion.

- Gradient fields, color controls, layer and graph previews, Post FX previews and agent review images now reuse repeating 2×2 transparency tiles. Each view keeps its original cell size and palette.

- **Blur Brush** now edits sparse Drawing regions beyond the Transform frame and
  shares buffered stroke preparation and dispatch with Brush/Pencil. Current Layer
  sampling pins the stroke-start tiles; selection masks, channel protection, HDR and
  one-step Undo/Redo apply to the regional result. Cancellation restores the entire
  stroke. The original frame no longer clamps sampling of adjacent painted tiles.

- Shader Graph port type, component-count and angle-unit annotations use separate
  rounded code-style badges, with a muted background and subdued text.

- Replacing a Shader Graph node with **Reroute** remaps its declared main input and output to In/Out, retaining compatible fan-out connections even when port names differ. Control and secondary-output links are removed. Sources without a data input produce an open reroute, and downstream inputs use their saved defaults.

- **For Begin** and **For End** appear directly under **Utility** in Nodes and
  Create Node, without a separate Loop subcategory.

- Shader Graph's [angle-unit contract](Documentation~/ShaderLayer.md#angle-unit-contract)
  distinguishes radians, degrees and turns, with compact `rad` / `°` / `turn` labels.
  **Convert Angle** replaces **Degrees To Radians** and **Radians To Degrees** under
  **Math → Trigonometry**. From/To support all three units, default Degrees → Radians,
  component-wise Float–Float4 conversion without wrap/clamp, and exact same-unit identity.
  **Rotate About Axis** adds Turns alongside default Radians and Degrees.
  Polar Coordinates' Angle, Scatter's Rotation/RotationRandom/RotationMap, Tile UV's
  RandomRotation and Twirl's Strength use turns; new RotationRandom and Strength defaults
  are `0.5` and `0.25`. Twirl retains the full strength before radial falloff.
  **Hue** replaces Degrees with **Offset** in turns; **Hue Range** uses Range `(11/12,1/12)`
  and Feather `1/24` turns, preserving full-span and equal-endpoint behavior.
  **Noise Sine Wave** takes cycles; other Math/Wave nodes retain period 1. Math trig remains
  radians, manual orientation remains degrees, and existing phase controls remain cycles.
  Wires do not convert units; existing authored values are not migrated.

- **Slope Blur** labels its integration count **Steps** instead of Samples, matching
  other path-based nodes. Calculations, defaults and stored connections are unchanged.
  Its API description now correctly states independent component processing for Color.

- Filled Drawing previews reuse unchanged tile draw bindings, reducing CPU work
  when the whole canvas is visible. Filtering, signed HDR, masks and Undo/Redo
  are preserved; no additional GPU buffers are retained.

- **Directional Blur** and **Radial Blur** replace Samples with automatic density and
  **Quality: Standard / High**. Standard uses at most one document pixel between
  samples; High halves spacing on the same path. Radial density follows the local arc
  or zoom length. Spin shares symmetric sample weights and uses incremental rotation
  with exact anchors. Signed HDR and independent RGBA filtering remain unchanged;
  no Buffer is inserted automatically. Long procedural paths can require more work
  than the former fixed sample count.

- Thin Pencil strokes use less CPU when preparing stamps and geometry. Ordinary
  strokes skip unused pattern work, and native Raster skips duplicate bounded
  tile/index bookkeeping. Stamp spacing, pixel coverage, HDR, selection masks and
  Undo/Redo are preserved.

- Blur, ordinary Sharpen, Dilate and Erode replace **Minimum Kernel** with
  **Quality: Standard / High**, defaulting to Standard. Standard starts at 3 × 3
  and increases density with Radius; High halves sample spacing over the same
  area, retaining Standard positions. Adaptive Sharpen keeps its fixed 3 × 3
  calculation and hides Quality while retaining the selection.

- Fixed-stencil inputs display **Sample Distance** instead of Radius on Height to Normal,
  Height to Distortion, Height Curvature, Normal Curvature, Edge Detection and Adaptive
  Sharpen. Ordinary Sharpen retains Radius; calculations, units, values and connections
  are unchanged.

- Brush/Pencil reuse selection and original-color snapshot buffers between strokes,
  while making a full exact copy every time. This reduces repeated 8K stroke-start
  delays with masks/channel protection. Idle buffers remain charged to the existing
  GPU limit and are evicted under allocation pressure. Only the last painted surface
  retains idle input buffers across layers/documents, avoiding accumulated 8K copies;
  active strokes remain protected. HDR, UV and exact history are unchanged. Initial
  allocation and painting again on an evicted layer still have their original cost.

- Sparse Brush/Pencil Undo/Redo retain untouched GPU tiles and patch changed tiles
  within the existing memory limit. Native/dense restoration, exposed original-base
  pixels and lost or exhausted GPU resources keep the exact CPU reconstruction path.
  The pixel journal format, HDR values, masks and source UV remain unchanged.

- **Median** retains prepared GPU filtering for connected, proven pixel-uniform Radius
  branches, including parameters, Value, Time and supported math. Radius edits keep
  the executable; scalar results are shared by HLSL/SVM and reused for source-only
  changes. Pixel-dependent and opaque branches retain exact direct evaluation.

- **Median Radius** now covers the complete square neighborhood in document pixels
  instead of spreading nine samples apart. Small radii run directly; eligible large
  radii prepare tiled float32 inputs and reuse sorted column windows, with exact
  dense fallback. Signed/HDR values and RGBA remain independent. HLSL and SVM share
  the full-area contract; prepared results support SVM continuation.

- Empty Drawing layers initialize transparent CPU storage directly and upload it once,
  avoiding full-size working/conversion textures and a GPU readback, including on the
  first lazy Brush/Pencil stroke. HDR/Standard storage, source UV, masks and exact
  Undo/Redo remain unchanged; 8K creation and first-result comparisons are recorded.

- **Kuwahara Classic** uses dense four-quadrant neighborhoods with Radius rounded down to whole
  document pixels. **High Precision** defaults off and forces direct calculation when
  enabled. Above radius 5, unconnected Radius and standard current-pixel UV outside sampled/iterative scopes can use
  summed-area tables; both precision settings share a full-document source with an edge
  halo. Prepared results interpolate on that grid and clamp outside the canvas; other
  contexts retain direct input-branch evaluation. In/UV/Radius are unchanged; the
  setting persists in Shader layers, FX and presets and is exposed by agent discovery.

- Sparse Brush/Pencil Undo reuses known previous tile bytes, reading only the new
  Half image from the GPU. Native Undo can recover previous bytes from the journal;
  unknown or retired versions keep the complete snapshot fallback. Memory limits,
  exact HDR/masked Undo/Redo and the independent disk records remain unchanged.

- Shader Graph normal nodes now use **Signed XYZ**, with neutral `(0,0,1)`, consistently in
  HLSL, SVM and lighting preparation. Encoding selectors are removed. Previews show actual
  XYZ without implicit packing; **Normal Encode**, **Normal Decode** and **Normal Unpack**
  remain explicit conversions. Stored `normalEncoding` fields are no longer supported.

- Shader Graph evaluates Color as Float4; `col` only supplies input conversion defaults.
  Generic filters now process RGBA components independently, so inserting neutral math
  no longer changes their alpha behavior. For alpha-weighted averaging, use the existing
  **Premultiply → filter → Unpremultiply** nodes under Color/Alpha. Color samples and
  parameters expose Float4 outputs; final layer compositing remains unchanged.

- Internal icon resources and procedural drawing sources are collected under
  `src/Editor/Icons`, with a reuse index. Existing asset GUIDs and icon artwork are preserved.
- Embedded TIFF textures can now occupy up to 512 MiB each, allowing an 8K RGBAHalf
  source without reducing precision; the combined document limit remains 1 GiB.
  Sparse Drawing exposes **Quantize to 8-bit** to reduce color precision while
  retaining Half tile storage and exact pixel Undo.
- Color Mask, Replace Color and Palette Quantize share **Linear** and **Perceptual**
  distance, with Perceptual selected initially. Mask and replacement also offer **Chroma**
  without perceptual lightness. Both use **Range = 0.1** and **Fuzziness = 0.05** with a
  linear outer fade and a hard edge at zero fuzziness, without an upper range limit.
  Color Mask replaces Tolerance/Softness with Range/Fuzziness; the previous encoded-RGB
  comparison and per-mode distance scaling are removed. Replace Color adds a reusable
  **Mask** output, computes it once for both outputs and preserves source alpha.
  Color model/space selectors use the glossary labels **Linear**, **Gamma**, **Perceptual**.

- **SVM Nodes Only** is available only with `WHIMTEX_DEEP_DEBUG`. Without the define,
  node searches and the Nodes panel remain unfiltered, regardless of saved window state.

- Shader Graph docking retains unaffected panel hosts, tab stacks and their local UI
  state. Drag targets use panel geometry instead of picking through the canvas;
  splitter updates follow relevant size changes. Layout writes are coalesced between
  gestures and flushed on window teardown, preserving cancellation and saved layouts.

- Shader Graph compilation status appears at the right of the **Generated HLSL**
  footer instead of the top toolbar and remains visible with the code collapsed.

- **Log** supports Base E, Base 2 and Base 10. **Rotate About Axis** uses 3D In/Axis,
  Rotation and a Radians/Degrees selector, defaulting to Radians.
- **Refract** uses source/medium IORs, Refracted/Intensity outputs and Safe or
  Critical Angle modes. **Modulo** uses truncating remainder with the dividend's sign.
  These calculations are shared by native HLSL and SVM previews.

- **Math → Basic** groups **Add**, **Divide**, **Multiply**, **Power**, **Square Root**
  and **Subtract**.

- **Math → Interpolation** groups **Inverse Lerp**, **Lerp** and **Smoothstep**.

- Cross Product, Distance, Dot Product, Reflection, Refract and Rotate About Axis
  are under **Math → Vector**. Split, Combine and Swizzle are under **Channel**.

- **Multiply** also accepts matrices and vectors in either operand order. Matrix pairs
  of different sizes use their common upper-left square.

- **Exp** is now **Exponential**, with a **Base** selector for **Base E** (default) and **Base 2**.
  Existing graphs open with their original natural exponential behavior.
- **Abs** is now **Absolute**. Existing graphs retain their absolute-value calculation.
- **Math → Trigonometry** groups the ordinary, inverse and hyperbolic functions and angle conversions.
  **Arcsine**, **Arccosine** and **Arctangent2** retain the ports and connections of the renamed nodes.
- Math and vector nodes use the full names **Minimum**, **Maximum**, **Ceiling**, **Cross Product**,
  **Dot Product**, **Reflection**, **Inverse Lerp** and **Rotate About Axis**. Saved graphs retain their connections and settings.
- **Math → Range** groups **Clamp**, **Fraction**, **Maximum**, **Minimum**, **One Minus**,
  **Random Range**, **Range Mask**, **Remap** and **Saturate**.
- **Compare** and **Select** are under **Logic** with **And**, **Or** and **Not**.
- **Math → Round** groups **Ceiling**, **Floor**, **Round**, **Sign**, **Step** and **Truncate**.
- **Math → Advanced** groups **Absolute**, **Exponential**, **Length**, **Log**, **Modulo**,
  **Negate**, **Normalize**, **Posterize**, **Reciprocal** and **Reciprocal Square Root**.

- Shader layers and FX share a collapsed **Shader** section above their parameters.
  In **Shader Graph** mode, **Edit Graph** appears in the collapsed header and moves
  inside the section when expanded. Linked graph presets show **Open Graph**.
  **Preset** opens the catalog when empty and shows a menu when linked. Right-click
  the field to access its actions in either state. FX can change presets in place.
  A linked preset locks **Mode** and the code editor, and **Open Graph** opens a
  read-only graph. **Open Code** and **Open in VS Code** open editable Code drafts.
  **Clear Preset** clears the link and restores the default program in the current mode.
  The catalog aligns to the right edge of the picker button. **Preset** and **Mode**
  align with the inspector fields, and the picker and menu use standard buttons.

- The Shader Graph **Blend** node's **Mode** menu uses the same names, order, and
  groups as the layer blend selector.

- The built-in **Stylization → Chromatic Aberration** FX is now **RGB Shift**. It adds
  **Triangle**, which shifts the three channels equally in directions 120° apart, with
  **Angle** rotating the triangle. **Radial** is the default, and **Directional** shifts
  red and blue in opposite directions along a line.

- Levels shows Clamp Input as a bottom checkbox instead of an unconnected input port.
  Existing connections and stored values retain their behavior.

- Expression node fields apply the formula and finish editing on Enter; Ctrl+Enter
  inserts a line break without applying the draft. Focus loss still applies edits.

- Caustics Noise is one built-in procedural node with a bottom Algorithm selector:
  OpenSimplex2S or Simplex (default). Both use Position=UV, Scale=(8,8), Seed=1337,
  Evolution=0 and Strength=1, with a complete Value profile ending in Smoothstep to 0–1.
  OpenSimplex2S uses Scale*1.125 and Strength*2 before its exponential profile;
  Simplex uses Evolution*2 and unchanged Strength before its power profile, preserving
  the supplied unnormalized gradients and -6 direction-field coefficient.
  Simplex Periodic rotates its lattice and repeats corner hashes without blending copied
  fields. Each enabled axis fits integer noise-space units: Scale=8/Period=1 keep density 8,
  rather than rounding to 9. The periodic pattern changes orientation; nonperiodic Simplex
  keeps its existing pattern.
  OpenSimplex2S also repeats lattice-corner hashes on both BCC halves without blending
  copies. Its periodic orientation changes; nonperiodic ImproveXY, density calibration
  and the 578-unit Evolution loop remain. Local coordinates reduce precision loss around
  repetition boundaries. Both support footprint filtering. Periodic and
  Filtering default off; Periodic enables Offset=(0,0) and Period=(1,1).
  HLSL and SVM share the internal core; generated shaders specialize by algorithm.
  Public WTNoiseCaustics signatures, raw mapping, nonperiodic result and strength=0.625
  default remain unchanged; periodic calls share the new BCC repetition. Graphs use Fractal for octaves; buffered Caustics is unchanged.
  The temporary Simplex test catalog entry is removed, with its MIT attribution retained
  in WTNoiseCaustics.hlsl. Existing Custom Functions keep their embedded source.

- Height to Normal shows Flip X/Y as checkboxes in its lower settings instead of
  unconnected ports. Existing Flip connections remain visible until disconnected.

- Shader Graph reuses fixed output-port arrays instead of allocating them on each
  query. Port names/order, dimensional noise layouts and editable function/Sub Graph
  outputs are unchanged.

- Shader Graph compilation and branch tracing share validated preparation and pass
  initialization. Cycle and Buffer checks share dependency enumeration, including
  implicit For Begin inputs; preview invalidation and type resolution use the same rule.

- Shader Graph preview readiness is now read-only; explicit preparation advances SVM
  executors and hybrid dependencies. A dedicated node preview owner manages compilation,
  cancellation, rendered textures and disposal, independently of Image/Height presentation.
  Pending replacements retain the last image and ready executables survive hiding.

- Shared kind-specific node defaults between graph creation and JSON loading, and
  shared filter alpha code generation without changing Color/float4, HDR or zero-alpha
  behavior. Removed unused runtime request flags while retaining independent Working copies.

- Warm SVM edits retain the final program when Output dependencies are unchanged.
  Numeric input and parameter changes update existing instruction values and keep
  ready Buffer/lighting producers, including multi-output lighting preparation.
  Resource changes, divergent shared literals and changes affecting executor limits
  or variants retain the validated rebuild path. Sub Graph expansion is unchanged.

- SVM and native HLSL previews share one compilation queue and its two-job limit.
  Matching SVM shader/revision/keyword variants share a request. Final-result demand
  also prioritizes SVM lighting inputs; required producers are queued without waiting
  for the downstream executor. Hidden or released consumers no longer keep stale priority.

- Faster SVM rendering of filtered noise branches: direct UV footprints inside
  Fractal and sampled evaluation avoid repeated interpreter traversal. Noise programs
  omit unused periodic preparation and basis derivatives while retaining their full
  variants when required. Lighting preparation keeps its resolution and exact evaluator.

- Shader Graph specializes nonperiodic Basis/Shard coordinates, shares the scalar
  2D Value Cubic row calculation and uses a compact, equivalent 2D gradient lookup.
  Public noise calls, sampling order and graph controls are retained.

- Explicit Shader Graph Buffer producers and their consumers compile independently
  and reuse unchanged executable programs. Nested passes retain their order, resolution,
  filtering, wrapping and float32 contents; values, textures and time still refresh the
  buffered images. The working result is replaced only when every required program is ready.
  No buffers are inserted automatically.

- Shader Graph prioritizes directly edited node previews, then nearby previews
  relative to the last edit location. Panning and zooming preserve that location;
  the final result still compiles first. Before the first edit, previews use the
  viewport center.
- Node previews cancel obsolete requests immediately when collapsed or when their
  selected output changes. Hidden and invalidated previews cannot start queued
  preparation or native compilation. Returning to a retained, current output reuses
  its runtime; shared native work already in progress remains available to other
  consumers. Ready shader passes are not submitted again.
- Shader Graph retains preview dependency stamps and refreshes only affected branches.
  Refreshing output choices no longer redraws unchanged previews. Detached edits retain
  the compiled layer/FX result when its dependencies are unchanged, while validating
  the complete graph and retaining the full editable working copy. Observed graphs
  share a fingerprint between consumers, with polling for unnotified mutations.
- Generated HLSL reuses lexical data for identical built-in helper blocks through a
  bounded cache. Source diagnostics and semantic validation remain active; custom
  functions, expressions and handwritten code retain ordinary source analysis.

- Layer Preview updates on the next Editor update without fixed 120 ms edit or
  fallback delays. It reuses current Canvas snapshots and already queued full-canvas
  renders; preview requests no longer trigger an additional full-canvas render.
  Standalone updates coalesce per Editor update, retaining the existing rendering,
  clipping, channel display and native shader compilation paths.

- Shader Graph preview requests reuse one validated graph snapshot per edit instead of
  traversing and copying the graph per node. Camera/layout changes update preview priorities
  only when needed. Shader/FX resource-ready events refresh images and diagnostics without
  refreshing unchanged fields or delaying the ready final image; edits and Undo still invalidate data.

- Shader Graph shares validation and subgraph preparation across pending outputs and prepares
  HLSL in the background. Final images take priority over node previews.
  Native compilation remains limited to two concurrent requests.

- Fractal and the remaining built-in noise nodes now select
  their HLSL from shared WT source annotations. Generated shaders select the required
  profiles; Shard and Triangle Voronoi keep their original control flow to preserve GPU performance.
  Public WT overloads, fractal macros, numeric uniforms and evaluation behavior
  remain unchanged.

- Canvas light markers and icons beside source names in Lights distinguish Directional, Point, Spot and Area with separate
  vector icons: outlined when unselected and filled when selected, including multiselection. Canvas handles retain source colors and dark outlines.

- Heavy basis-noise branches compile faster through exact compact 3D gradient lookup,
  a single Perlin/Value lattice traversal and shared Curl loop bodies. ValueCubic keeps
  its nested traversal and direct seed calls to preserve render speed. Noise samples, seed
  mapping, filtering and Fractal octave behavior remain unchanged; native floating-point
  optimization can still produce small rounding differences.

- Shader Graph shares identical pure expressions and simplifies component routing before HLSL
  compilation. Deterministic generated names let equivalent graph copies reuse one executable
  without merging editable values, resource bindings, loop/UV scopes or saved working state.
  Diagnostics continue to identify each copy's own nodes; authored code remains validated.

- Basis and Flow noise nodes share coordinate, period and filter preparation
  across Curl's three 3D fields, including the primary Value/Gradient output.
  Flow evaluates its phase rotation once for the combined sample. Independent
  seeds, per-field filtering/clamping and sampled-branch contexts are preserved.

- Built-in noise graph shaders select only the required low-level kernels, helpers
  and lookup tables from the shared annotated source, reducing first-compilation
  work for simple noise graphs. Flow settings no longer pull in the complete basis
  library. Generic family includes and authored HLSL keep the full-library path;
  public noise APIs and source validation remain unchanged.

- Shader preparation shares comment/string masking, tokens, delimiters and function
  ranges across contract, context and regional-input analysis. Helper overload lookup
  is indexed; user-code validation and source locations remain intact.
- Perlin, Value, Value Cubic, OpenSimplex2/2S and Cellular graph nodes specialize WT
  source templates by dimension, node options and requested outputs. Cellular includes
  edge and smoothed cell-value paths; public WT functions and dynamic port values remain
  unchanged.

- Basis and Flow noise nodes share Value, Gradient and Curl calculations within
  each evaluation context. Value-only branches retain the scalar path; resampled
  UV branches and For bodies keep independent results. 3D Curl preserves its
  independent seeds. Public WT noise functions remain unchanged.

- Shader layers, FX and node previews share a bounded cache of compiled executables and
  prepared shader source. Identical pending requests share compilation; output switches and
  returning to a recent graph revision reuse cached shaders with independent bindings.
  Automatic main-result and preview compilation uses one queue, prioritizes main results,
  discards stale requests and keeps the last working image. Explicit Compile, saving and
  export complete required programs. Working snapshots retain values, controls and resources
  edited during compilation, even before the next render. Automatic window requests skip
  revisions already compiled by document rendering. Authoring controls and inline-value
  metadata no longer change native shader source. Built-in graphs include
  only the required WT noise families and use loop-free single-octave basis kernels;
  Code, Expression and custom functions retain the full noise library and public WT API.

- Shader Graph caches port types and connection lookups and updates only changed node/edge
  views during structural edits. Preview code and value fingerprints follow dependencies:
  uniform edits rerender affected previews without recompilation, while unrelated branches
  retain their compiled shaders and images. Shader layers and FX share this behavior;
  external input changes still invalidate previews. Connected defaults and inactive values
  no longer invalidate images that do not use them; topology validation remains intact.

- Unified Cellular, Voronoi Edge and blended cell noise into Cellular Noise and `WTNoiseCellular`.
  Smoothness defaults to 0 and affects every scalar output; Distance to Edge uses Euclidean geometry and hides Metric.
  Zero smoothing preserves hard results; auxiliary geometry stays hard and unfiltered. Removed the separate
  node kinds/APIs and SmoothF1 selector without migration.

- Shader Graph noise Offset is active only with Periodic, including warp and
  Caustics Noise. White/Blue have no Offset port. Translate Position with Add when
  Periodic is off; WT HLSL offset settings remain available.

- Node preview output selection overlays the bottom-right corner without a label or outer
  spacing, using a translucent dark square-cornered field with white text and arrow.
  It appears on node hover, keeping the preview compact. Its menu opens upward,
  with the right edge aligned to the preview. Menu width and row height never fall below
  the on-screen selector size; zooming in scales the entire menu uniformly, including
  checkmarks, text, borders and spacing, with a minimum scale of 0.7x when zoomed out.
  Native menu relayout retains its anchor instead of resetting the popup position.

- Canvas comments, gradient, light, transform and FX Point/Normal handles share coordinate
  mapping and overlay invalidation. Common handle paths retain existing sizes and colors;
  Point/Normal refresh on changes instead of polling. Document-size changes invalidate
  handle positions even when the displayed canvas rectangle stays the same.

- Removed Wavelet Noise from the WT library, Shader Graph and agent API. Graph nodes
  and HLSL calls using it are no longer supported.

- Sampled Height to Normal, Height to Distortion and Edge Detection now emit a compact
  loop over paired samples instead of up to 12 repeated upstream call sites, retaining
  the same stencil positions and weights. This is intended to limit shader-compilation
  expansion with complex WT noise. GPU validation is complete, with results matching
  the previous formulas.

- Shader layers and FX use explicit draft compilation and working-program restoration with one
  runtime owner for Shader, Material and bindings. FX no longer serializes duplicate executable
  sources, parameter snapshots or Shader objects. Undo restores program data and rebuilds resources;
  status queries do not trigger compilation. Locality, context dependencies and diagnostic snapshots
  pass as structured data instead of being recovered from generated HLSL or formatted messages.

- Unified shader-system naming across C#, documents, presets and the agent API:
  Shader Program, Code/Graph, Draft, Working and Runtime. Common parameters, metadata,
  source generation, diagnostics and preset types no longer carry the FX prefix.
  Program fields use `draftCode`/`draftGraph` and `workingCode`/`workingGraph`; FX compilation
  uses Compile while Apply remains baking. Old names have no migration or compatibility aliases.

- Consolidated Shader layer and FX program preparation, Code declaration parsing and
  render-context binding. FX editor compilation, agent compilation and saved-code restoration
  share one commit path; restoring Code preserves its draft without temporarily replacing it.
  Compiler messages, control-metadata warnings and Unity-time warnings now share one collection path
  for Code/Graph in both hosts. Both editors show their severity; failed compilation preserves warnings
  alongside errors and graph node locations, with shared Console deduplication.
  Parameter matching, cached texture-input lists and parameter uploads now share one implementation,
  retaining name/type and ID matching rules. Preset replacement and rollback use a common transaction;
  derived FX wrapper rebuilds preserve the editable draft and parameter list without swapping them.
  Shared compilation state now tracks attempts and errors for Code/Graph in both hosts. FX retain
  a usable previous program after a failed compilation, report its applied locality, and keep Code
  draft errors when switching modes. FX without a working program remain skipped; error indicators
  remain visible. Shader layers and FX now save separate editable and working Graph/Code state,
  including the last bound values. Reopening uses the stored working source and values without replacing a failed
  draft, including when the preset is missing. Working graphs retain functions and the shared compressed
  include archive; native serialization, Undo and texture-reference remapping preserve the snapshots.
  TIFF accepts pending/failed drafts when a working version exists; saving without one remains blocked.
  Graph presets also handle a null working Code source when that mode has never been compiled.
  Texture-reference remapping and JSON/TIFF exclusions for native shader state now share one policy.
  Removed transition-only shader fields, standalone FX asset-save branches and an unused deep
  parameter copy during Code compilation; native shader restoration and Undo remain supported.

- Shader Processor is merged into Shader: Code returns the input color, Input is Composite
  Below, and Crossfade mixes the result by Opacity. Existing Processor data retains its
  layer identity, transform and FX chain when normalized; non-Normal blends remain explicit.
  Composite Below inherits the backdrop through Pass Through groups and stops at isolated
  or clipped groups, consistently in composition, previews, Target inputs, baking and caches.
  HLSL drops create this Shader setup; the separate Processor menu/API type is removed.
  The built-in passthrough code forwards pixels without an extra shader draw.

- Removed the None blend mode; use layer visibility or zero Opacity to bypass blending.
  Other mode IDs are unchanged, and group menus map choices explicitly across the retired ID.

- Shader Graph nodes center connectors on their inner background edges and use narrower
  layouts, including Parameter and Output. Connectors draw above the selection outline;
  unconnected input fields follow their ports and exposed connector halves remain clickable.
  Connections use shorter end reaches with native rounded turns. Reroute keeps its existing
  layout and connection reaches. Preview and additional settings areas use the same background
  as the output-port column. Info, Warning and Error badges use vector shapes that stay sharp
  when zooming in.

- Shader Graph emits only required built-in HLSL helpers and their dependencies, reducing
  shader preparation for node previews and layer rendering without changing shader math.
  Generated parameter models go directly to the shared ShaderLab builder; Generated HLSL
  retains `@param` declarations. Type-range and source validation remain enabled. User HLSL
  retains the complete enabled helper modules for macros and includes.

- Shader Graph Output uses a horizontal terminal layout with left inputs, a filled Output / Layer result
  title area and rounded end cap, replacing the ordinary colored-header layout.

- Shader Graph node previews compile asynchronously with at most two pending passes, a bounded
  round-robin update queue, and 16–128 pixel targets selected by screen size. Branch fingerprints
  avoid recompiling independent nodes; shared binding preparation and emitted-input uploads reduce
  repeated CPU work. Animated node previews are capped at 30 Hz (10 Hz when the window is unfocused).
  Preview timing scopes are available in the profiler. Final layer resolution and shader math are unchanged.

- User Settings separates existing sections with subtle header backgrounds and dark top divider lines,
  no gaps between blocks and more compact notes, retaining native field styling and control order.
  Sections extend to the window edges, and Reset WhimTex Settings remains a separate bottom button.
  Pressure Curve has a compact reset button on the right of its field, matching other setting rows.
  Guides & Snapping has its reset icon on the right of the section header.
  All setting fields share native Inspector label alignment, including rows with browse/reset buttons.
  Row buttons retain a native-sized gap from the field and align with the other fields' right edge.
  Canvas background, transparency checkerboard and numeric-error highlight settings share one Canvas View section.

- Custom gradient curves use weighted cubic Bezier handles evaluated by Unity AnimationCurve.
  Handle angles and lengths, joined/broken sides, Clamped Auto, Flat and per-side tangent modes
  are editable. Key insertion subdivides the existing curve; weights survive Undo and saving.
  The curve window also exposes Wrap (Clamp/Repeat/Mirror) beside Output, with Undo support.
  Custom curve storage now requires format 1 and per-side metadata; older Custom records are
  rejected without migration. Automatic gradients and GPU palette formats are unchanged.

- Shader Graph generates a WhimTex FX script and compiles it through the shared FX source
  builder. Generated HLSL displays that intermediate script with `@param` declarations and
  `ApplyFX`; layer and node previews retain their parameter and resource bindings.

- Random nodes now use current-pixel UV for unconnected Coordinates by default. The input
  supports UV/Custom selection; explicit saved coordinates and connections retain their values.

- Removed the duplicate Shader Graph Add submenu and toolbar Add Node button. Create Node,
  Space, connection-drop creation and the separate note, group and reroute actions remain.

- Mask FX removes its separate Transform and samples the current pixel through PinnedUV, enabling pixel-local rendering. Channel selection, Profile, Invert, Apply To, Opacity and the independent grayscale inspector preview remain available.

- Built-in FX inspectors disable inactive lighting and spill settings without discarding values. Bevel Emboss uses three open parameter groups; Digital Glitch keeps its shared grid and line jitter editable at zero corruption density. Chroma Key, Halftone, Pixelate and Threshold use RGB-only color fields where alpha was unused, retaining existing RGB values on recompilation. Color Filter's tooltip now describes its active alpha strength. FX calculations and rendered output are unchanged.

- FX section menus offer Copy All. The shared paste action shows the copied effect count, appends to the stack or inserts after an effect, preserves order, parameters and enabled state, and undoes the whole insertion in one step.

- FX entries share the native inspector-section foldout and menu styling, with an enabled checkbox after the icon and a darker header. Click the header to collapse; dragging still reorders effects.

- Color Balance labels its per-channel Offset fields R/G/B for Shadows, Midtones and Highlights; correction values and calculations are unchanged.

- Layer Select cycles through overlapping hits on repeated clicks, retaining group drill-down and Shift selection. Layers visibility supports left-button sweeps with a consistent show/hide state, unchanged selection and one Undo for the whole gesture.

- The Layers folder button creates an empty group before the active layer, or at the top without a selection. Dropping layers onto it groups those layers while retaining their canvas placement. Ordinary Group creation is removed from the type/context menus; Boolean Group remains a separate type.

- Mesh gradient vertex preparation uses Jobs/Burst with strict floating-point evaluation and a shared reusable native workspace. Moving nodes, handles or edges updates vertex positions without rebuilding unchanged UVs and triangle indices. Tessellation density, surface shading and overlap reconstruction are unchanged; the profiler exposes `render.mesh.prepare` and retained workspace memory.

- Noise and Normal Map encoding choices use Linear/Gamma consistently in UI, native documents, JSON and the agent API. Normal Lighting replaces Packed Color with Input Encoding; Normalize uses Encoding, both Linear/Gamma enums defaulting to Gamma. Color calculations and defaults are unchanged. Former enum names and FX parameter names have no aliases or migration; sRGB settings, SDF and Blend Range are unchanged.

- Layer FX use a wider, taller **Add FX** button below the effect stack and a compact **+** beside the section header menu, also available while collapsed. Both open the same searchable hierarchical picker. **Custom Shader FX** creates an inline effect; preset categories, user presets and library actions share the same picker in layer settings and the separate FX window. Opening the picker uses cached preset headers without compiling effects.

- Layer Settings adds compact header menus to FX and Transform, available by right-click or the vertical ellipsis even while collapsed. FX offers Apply All, Paste FX As New at the end of the stack, and undoable Remove All; the separate Apply All button is removed. Transform offers Reset and Original Aspect while retaining both buttons in its expanded body.

- Canvas View replaces drawer arrows with a permanent tool-style icon rail to the right of the scrollbar, between the header and footer. Brushes, Comments, Post FX and UV open flush to its left over the scrollbar. Inactive Brush settings offer Select Brush at the right of the header; Post FX and UV use checkboxes before their titles instead of footer buttons, and their settings stay editable while off; the comments list and discussions remain usable with any tool. The Comments panel icon shows empty, filled and awaiting-review states; the Comment tool icon stays filled without a status badge.
- The Comment tool appears directly above Crop in the canvas toolbar.
- Gradient markers no longer show colored channel badges. Custom gradient handles in Canvas View show only color keys directly on the line or arc, matching ordinary handles and sharing the two-color angular seam. Alpha remains editable in the gradient editor and curve window.
- Alpha-only markers on the curve-window gradient strip display white over a centered 2×2 checkerboard according to key opacity, independently of RGB. Darker cells improve contrast; square cells continue into the triangular tip at the same scale, clipped to the marker outline.

- Brush-shaped tool icons use smooth filled vector contours for the handle, curved ferrule and bristles, separated by two curved transparent gaps.
- Quick Selection pairs a brush clipped at the right edge with a short vertical capsule-shaped selection outline at the lower-left edge. Its bristle tip sits near the bottom with a small inset.
- Transform uses a pixel-aligned frame with filled square corner handles, smaller round side handles and a filled cursor instead of the hand icon.
- Pencil uses one compound vector fill for the separated cap and body, with a flat-ended hollow tip, a roughly one-pixel outline and graphite integrated into the cutout contour. No filled shapes overlap and no stroke outlines are layered over the silhouette. The SVG keeps its 24-unit viewport and renders at the matching toolbar scale, with small corner bevels and physical-pixel alignment; the Painter2D fallback uses the same shape and scale.

- Quick Selection uses contrast-sensitive graph cuts with persistent weighted Add/Subtract hints. Coarse-to-fine boundary refinement retains native-resolution output and HDR features; worker-side mask processing publishes only changed tiles.
- Quick Selection shows a bounded provisional contour while brushing, then refines native boundaries after a short pause or release. New input interrupts obsolete refinement; Copy and tool switching wait asynchronously for the refined selection. Stop discards the provisional contour and keeps committed coverage.
- Area selections support up to 67,108,864 canvas pixels, including 8192 × 8192 canvases.

- Gradient data separates Color Mode (Linear/Gamma/Perceptual/Hue) from Interpolation
  (Blend/Balanced/Smooth/Adaptive/Fixed/Custom), with Smoothness, Hue Path and Chroma Correction.
  Serialization, live API snapshots, clipboard/presets and tool preferences carry the settings;
  Alpha uses the selected interpolation with its own keys and midpoints. The editor exposes the
  separate controls; ColorSpace remains the technical key encoding. GPU palette storage is unchanged.
- Gradient RGB overshoot is bounded per segment by a shared 0–1 range expanded to include
  all RGB components of both neighboring keys. Signed HDR keys remain unchanged; crossing
  0 or 1 expands the bounds continuously instead of disabling clipping for the whole segment.
- Gradient storage changes are included in document format v1. Standalone gradient
  clipboard/presets and binary brush presets use version 2.
  Unsupported earlier formats are rejected explicitly. GRD imports map color models to Blend and report
  possible curve differences; PSD rasterizes interpolation settings it cannot represent.

- Existing regression scenarios and their catalog now match current rendering, tool and FX contracts. Test windows isolate tool preferences and clean up owned resources; Gradient creation checks use an explicit palette. The runner supports compact issue-only reports at an explicit path outside the project.

- Unified gradient types across layers, figure fills/strokes, creation tools and agent contracts: Linear replaces separate horizontal/vertical types; Square remains and Diamond is removed. Retired gradient names are rejected without migration; portable JSON always writes an explicit gradient type. The canvas cursor distinguishes all five creation subtypes.

- HLSL FX reuse parameter matching and shader property IDs, fingerprint mutable render data without routine JSON serialization, and reuse bounded texture-input binding storage. Direct edits, applied-value fallbacks, Undo/Redo, texture dimensions and FX rendering order are preserved.

- Layer FX use only document-owned HLSL `ShaderFX` instances with independent values and enabled state (`Layer.fx` is now `List<ShaderFX>`). Versioned project/package and user-library `.hlsl` presets can stay linked by `@preset`; unmarked presets and inline HLSL use embedded snapshots. Reference FX, external Material/Shader/ShaderFX `.asset` fields, shared-asset editing and the external ShaderFX asset card's Embed Copy action, the Material render branch, `.asset` catalog entries and ShaderFX asset creation are removed. **Code → Embed Copy** for a linked `.hlsl` remains: detach the source and edit code in the document while keeping values. Internal Unity Materials and Shader compilation remain execution resources.

- Canvas View adapts rendering to zoom and the visible area, retaining source-pixel detail when zoomed in. Panning, rotation and painting share the same region calculations. Brush and Pencil combine source pixels, the pending stroke and soft selection before filtering, including at tile borders. FX chains choose regional or complete inputs per layer. Full-frame preview modes, save, export, thumbnails and Live Update still use the complete image.

- Paint-history transfers overlap the next GPU read with FIFO CPU processing. Raw row capture/patch uses Burst, and supported devices pack transfer pages vertically so full tiles feed the codec directly. Dense-stroke pauses are reduced while preserving Half/HDR pixels, masks and Undo order; bounded queues can still cause waits. One extra ready native page uses up to 24 MiB, with existing GPU staging and writer limits retained.

- Paint-history background writers can use a shared, demand-allocated allowance of up to 256 MiB on larger CPUs, reducing writer backpressure during repeated dense strokes. GPU staging and readback limits remain unchanged; exact pixels and Undo order are preserved. Sustained input can still wait for GPU transfers and CPU patching.

- Paint Undo uses portable C#/Burst LZ4 blocks without byte shuffling or a native-library dependency. Compression remains in background Tasks with reusable buffers, exact Half/storage bytes and raw fallback for incompressible blocks.

- Paint history hands native readback pages directly to background writers and reuses bounded page/codec buffers. This removes per-block managed payload arrays while preserving exact Half/storage Undo, masks and HDR. Sustained heavy strokes can still pause when the bounded queue fills.

- Paint Undo uses faster lossless block packing and decoding when Burst is enabled, reducing compression waits without changing Half, HDR or stored pixel values. A shared, demand-allocated snapshot queue can temporarily retain up to 1.5 GiB (less on smaller devices) to defer dense 8K readback. Sustained overload still waits at the cap; background transfer and writer budgets remain bounded. Faster packing can use more disk space under the existing Undo quota.

- Brush and Pencil store pending strokes in 256×256 Half tiles on shared GPU pages. Sparse strokes allocate space only for touched tiles. Sequential blend modes preserve the order of overlapping stamps.

- Vector figures use Layer Select for geometry-aware picking and the ordinary Transform for movement, scaling and rotation. Selected contours remain visible in both tools. The separate figure-selection tool, its transform handlers and cursor asset are removed; node, pen and mask editing remain available.
- Fill uses a cleaned white vector bucket icon with a loop handle, transparent paint separation and a solid droplet. The toolbar loads the SVG on supported Editors and aligns its placement to display pixels; the drawn fallback follows the same geometry. The canvas cursor pairs the bucket with a miniature right-angle arrowhead, both white with black outlines; its horizontal/vertical edges are pixel-aligned, diagonals remain antialiased and the hotspot is the arrow tip. The native-size cursor has no texture compression or mipmaps. Editor validation is pending.
- Gradient creation uses a matching arrow-and-gradient cursor, with the active point on the arrow tip and pixel-aligned framing. Navigation and Gradient Handles retain their existing cursors. Editor validation is pending.
- Alt sampling uses a white SVG-derived eyedropper based on the previous cursor's silhouette, with a thin black outline and no separate arrow. Its visible shape is 23×23 pixels, with a detached cap, transparent upper glass and a horizontal liquid level. The lower-left tip has pixel-aligned straight edges and remains the hotspot. History swatches share this cursor; session copies preserve the imported asset without runtime readback or outline dilation. Native-size pixel checks passed; sampling at the visible tip was manually confirmed in the Editor.
- Shape, area/UV selection, lasso, comments, text creation, Vector Pen and Crop/Scale use matching arrow-and-icon cursors. Symbols follow the selected shape/selection mode; rectangular and circular selection symbols have symmetric, longer dashes with flat ends. Vector Nodes uses the hollow pointer shape from its tool button, with the hotspot on the tip. Layer Select keeps the OS cursor; brush outlines, text editing and native navigation/transform cursors retain their existing behavior. Secondary symbols sit closer to the arrow based on their visible contours, without changing the hotspot. Cursor assets share one reproducible generator, without compression or mipmaps; generation checks visible tip coverage, contour clearance, clipping and isolated pixels. Editor validation is pending.
- Brush/Pencil Undo uses a shared per-user disk store with separate process sessions, a configurable global disk limit and a per-document limit of 50 pixel operations by default, independent of parameter edits in Unity Undo. Settings add usage reporting and confirmed Clear Paint Undo; cleanup protects other live Editors and reclaims abandoned sessions. Exact Half checkpoints preserve current-image precision when older steps are removed. Checkpoint processing runs in background pages with incremental disk accounting. Retired pixel records are removed individually from native Undo, preserving parameter changes and avoiding empty steps.
- Empty-layer detection can use GPU alpha summaries on ordinary Drawing surfaces and refresh individual blocks during Undo/Redo. Exact finished FX renders can supply detection directly. Reduced or transformed previews retain the intrinsic-content fallback. Background detection avoids timed GPU waits and preserves mask and Half precision.
- Broad brush strokes and pixel Undo use reusable buffers and direct native readback. History uses single-pass restoration with integrity checks and skips costly compression for detailed pages; those pages use more disk space while preserving exact Half and stored pixels.
- Brush/Pencil completion queues immutable GPU snapshots while CPU synchronization and journal writes finish. Editor updates process small portions in revision order; bounded staging applies backpressure when full, and Undo/save still synchronize pending work. Synthetic completion timings improved, but real 8K drawing has a reported severe responsiveness regression with angular strokes. This remains unresolved; the measurements do not establish an interactive performance improvement.

- Standard Drawing storage now uses an 8-bit GPU conversion target before readback, reducing transfer cost and temporary texture memory while retaining Half-precision brush accumulation and the existing HDR path.
- Vector Brush clips new paint and erase contributions to the document canvas through the layer's render transform, without clamping the pointer or deleting existing off-canvas mask content. Buffer growth and raster work exclude outside contributions; empty masks start small, redundant initial allocation is removed, and completed masks retain no zero-only border. Existing samples are not resampled. Editor validation is pending; no tests were run for this prototype change.
- Opt-in vector-brush hang diagnostics retain flushed phase-entry breadcrumbs independently of profiler recording. A separate Windows helper captures only the explicitly selected project's Editor process, retaining local dumps, journals and matching package symbols without restarting Unity. Runtime capture validation is pending.
- Vector mask rebuilding now runs on a cancellable background snapshot, with guarded main-thread application. Curve preparation and topology searches reuse invariant data and spatial bounds without relaxing fitting tolerances. Mask insertion/replacement/removal uses complete Undo snapshots instead of per-element mask-array diffing; snapshot and Undo finalization have separate profiler stages. Editor validation is pending; the reported post-stroke stall has not yet been confirmed resolved.
- Brush and Pencil commit only affected tiles. Compatible GPUs can use compute for large updates, with raster assembly available for small updates and other devices. Both preserve soft selection, blending, channel protection and HDR.
- Vector rendering separates geometry/coverage from paint. Fill and stroke coloring runs on the GPU, so gradient edits reuse prepared coverage, including Boolean Group geometry, instead of repeating Boolean operations and mask construction.
- Cold vector builds use Jobs/Burst for contour preparation, coverage masks and geometry-budget checks. The wrapper avoids redundant normalization only where geometry is unchanged, reuses Clipper2 engines within one build and passes prepared Boolean contours directly to rasterization. Clipper2's Boolean algorithm is unchanged; Shape Feather and the distinct Shape/Vector stroke-scaling behavior are retained.
- SDF uses Jobs/Burst for contour extraction and distance evaluation, with less repeated work in contour preparation and search. Changes to Max Distance or Outline width reuse the prepared field when it covers the requested range. Increasing the range beyond a local Round AA update rebuilds the field before display. See the [distance-mode contract](Documentation~/AgentAPI.md#layer-settings) for details.
- Sharp AA and MTSDF fit corner sides over multiple support scales. Confirmed corners retain sharp extensions. Uncertain joins use finite distances and preserve subpixel edges during rounding. Guarded Sharp adds ownership checks and MTSDF interpolation correction. Very acute low-resolution corners can still round or vary with threshold.
- Shape corners support independent Round/Bevel styles, proportional linking and overlap fitting, with separate outer/inner controls where applicable. Arc and Sector use explicit start/sweep angles; Arc body thickness and its outline are independent.
- Brush spacing follows pressure-adjusted diameter; pressure is interpolated per stamp, and pressure Opacity limits local stroke coverage without fading paint already applied. Brush previews simulate pressure without advancing the painting sequence. Directional first stamps use recent pointer motion and adjust once when the stroke starts.
- Layer rows support double-click name editing, drag/type opacity controls, width-dependent columns, clearer nested-group drop targets and footer drop actions. File-layer links can open their source document; thumbnails distinguish confirmed fully transparent content.
- Horizontally expanded text rasterizes glyphs at higher density before layout scaling, reducing stretched edge blur without increasing the output mask dimensions.
- Noise shaders use less compiled code through specialized periodic lattice reductions and a shared fractal loop. This optimization does not change the generated noise values or control behavior.
- FX errors and warnings use one reporter across the editor, Console and agent API, with duplicate Console messages suppressed. Failed Apply skips the effect rather than rendering an older compiled version; JSON retains broken code and parameters for repair.
- PSD export preserves supported gradient interpolation, midpoints and smoothness. Unsupported active blending or stack processing exports a visible Processed Result with exported source layers in a hidden Source Layers folder. Those layers retain only the supported PSD representations; unsupported content rasterizes, so keep the WhimTex document for full editability.
- Layer Settings renames Color & Blending to Rendering and Swizzle to Mapping. Channel routing uses `LayerChannelMapping`, `ChannelMappingSource` and `channelMapping`; document/window C# names are `WhimTexDocument` and `WhimTexWindow`. White/Blue Noise uses `grainColor`/`grainSize` across code, JSON and agent APIs.
- Agent APIs, JSON schemas and authoring references cover the new layer/tool settings, comments and profiling. Shared FX parameter edits validate declared values and source dependencies; render probes support TIFF/JSON and return explicit image paths and linear-channel diagnostics.

### Fixed

- Sharp AA uses both sides of a fitted corner when sampling a shifted SDF,
  shading gradients and antialiasing Outline. This reduces rounded-off tips and
  halos near bevels. The distance field stays single-channel.

- MTSDF keeps narrow tips connected more reliably when the RGB channels are
  filtered before taking their median. Both corner modes retain the opposite
  edge at subpixel joins without changing the true-distance alpha channel.

- Sharp AA and MTSDF preserve the source silhouette at threshold pixels and
  retain small tips when fitting corners. This fixes stray pixels far from
  MTSDF contours. Guarded Sharp limits long spikes from very acute tips and
  rechecks both sides of a corner after Contour Merge.

- Round mixed brushes now follow pressure and remaining paint at each dab.
  Turning Blur or Smudge off with the pen no longer weakens the remaining
  paint. Raising Refill from zero on an empty brush changes the stroke gradually.

- Adding a trace of another brush action now blends smoothly away from round
  Blur and Smudge on both the canvas and the stroke preview. Smudge also
  avoids applying soft coverage twice near full Mixing with a sampled canvas.

- Brush previews keep the same background brightness across Blur, Smudge
  and mixed brushes regardless of the previous render pass.
- Painting with a preset no longer marks it as edited. Erase now works at
  full palette transparency, including when used on its own. Missing custom
  tips block painting and saving until the tip is restored or reset.
- Brush Library updates Recent immediately and keeps the current button active
  if a preset cannot load. Unsupported presets show their file version.
  Refresh retries failed previews without repeatedly decoding unchanged imports.
  Reopening the library picks up missed changes in personal folders.
- Brush folder deletion stops if the contents change during confirmation.
  Moves and saves reject paths through linked user folders. Renames keep
  favorites and recent choices free of duplicates.

- In Tiled view, round brush strokes crossing an edge no longer leave faint
  marks halfway across the canvas or gaps in wide strokes.

- If GPU readback fails while detaching a non-tiled Drawing layer, WhimTex keeps the working texture for another save attempt, including signed HDR values.

- SDF and Outline keep fine contours when zooming out and share the document-resolution
  distance field with layer previews. Edits to the output gradient reuse the field.
  Round AA supports 8192 × 8192 sources, including distances across a repeating edge.

- Saving an unchanged document no longer rewrites its TIFF after switching to
  Float32 or Auto HDR output. The stored model and image now agree on linear/sRGB
  encoding before the file is committed; cancelling a save retains the pending
  setting and the previous file.

- Test catalog category and feature indexes include all matching scenarios again.
  A check/update command keeps generated indexes and folder groups synchronized
  while preserving curated workflow order and explicit run permissions.

- Experimental streaming storage validates malformed UTF-8 and decimal flags in
  unknown binary fields, checks byte budgets before allocating known payloads,
  and enforces type-ID/base64 string limits while writing. Retained unknown data
  is revalidated when saved under stricter limits or moved deeper; newly written
  JSON fields replace retained values with the same name. Invalid schemas fail
  explicitly. Failed JSON writes no longer auto-complete partial documents or
  continue writing closing tokens after the original exception.

- Reopening embedded FX from JSON restores the saved Working program without applying pending Code edits. Independent FX copies preserve the source's authored fields, and preset refresh retains remapped parameter references in graph groups and headers.

- A new paint stroke can reclaim Undo space only from its own document. A stroke larger than the journal's entire budget is rejected before any history is retired.
- If GPU data for a committed stroke is lost before readback, other documents can still finish strokes and use Undo/Redo. The affected Drawing layer reports the loss when exact pixels are required.
- Smudge follows the canvas selection on translated Drawing layers across the full Mixing range, including soft selection edges.
- Smudge cancels the current stroke if the GPU loses the snapshot used to protect locked channels. Previously committed pixels and their Undo history remain available.
- Blur Brush measures stamp spacing in canvas pixels so a fast drag across a stretched layer covers the entire stroke.
- Healing Brush restores the full stroke mask from its input points if its GPU texture is lost during a gesture.
- Standard Drawing layers preserve working Half precision when GPU tiles are rebuilt, including when Undo or Redo crosses the transition to tiled painting.
- Drawing rebuilds dense and tiled GPU surfaces from the latest committed pixels after texture loss. A dense Drawing layer also recovers on the next frame if Unity destroys its working RenderTexture. An interrupted stroke is cancelled without adding an Undo step.
- Smudge updates the live canvas for Drawing layers using Repeat, Mirror or Clamp. A stroke still marks the document as changed if the pointer leaves and reenters before release.
- Blur Brush samples Below Layers and All Layers at the matching canvas position when the Drawing layer is transformed.

- New Brush and Pencil strokes appear immediately after undoing a Drawing layer back to empty.

- Dragging numeric labels in **Edit Morph** stops at the field limits and commits on release. Dragging back from a limit responds immediately.

- Paint Undo retains failed background-write pages across script reloads, preserving
  exact HDR, masked pixels and Undo/Redo. Failed pages are serialized only for their
  live history owner and released when the history is removed; ordinary stroke
  rendering and successful disk writes are unchanged.

- Brush dynamics and HLSL regression tests read the composed sparse source and
  follow the current stroke lifecycle and parameter contracts. Temporary first-stamp
  textures and isolated test journals now release their native Undo resources during
  cleanup. Brush rendering and user history behavior are unchanged.

- Painting shares stroke cleanup across completion, cancellation and resource release.
  Canvas input uses one segment-dispatch path for continuation, clipping and restart,
  without separate forwarding methods for stroke begin, update or commit.
  New-stroke preparation completes the previous operation before allocating storage
  or assigning its Undo label; beginning a stroke no longer finalizes the new resources.
  Failed history reservations and GPU page-limit failures leave no active canvas gesture;
  native Undo cancels pending paint before restoring pixels. Layer/document changes and
  shutdown finish a stroke once, and assembly reload commits pending strokes before
  draining readback and history writers. Exact masked HDR and Undo/Redo were checked
  inside and outside Transform, including 2048/4096 px brushes on 8K canvases.

- Sparse Raster Undo retirement no longer recompresses unused duplicate tile
  checkpoints when the history quota fills, removing the reproduced stalls lasting
  tens of seconds while retaining exact HDR/masked history and the dense checkpoint path.
- Committed Raster tiles fill existing partial GPU pages before consuming empty
  pages. This preserves whole pages for pending ink and fixes the reproduced
  memory-limit failure during long 4096 px strokes outside Transform with protected
  channels, without raising the GPU budget or changing painted pixels.

- Recycled node-catalog rows repaint when their atlas region changes, preventing
  a newly named row from showing the previous node's thumbnail after searching.

- **Nodes** and **Create Node** now calculate the full height of mixed thumbnail
  and compact rows before scrolling. Offscreen thumbnails no longer shrink the
  scrollbar's range or cause the content extent to jump. Both catalogs retain
  recycled visible rows, with exact height updates for search, category folding,
  resizing and Compact/Thumbnails changes.

- **Create Node** no longer silently drops an opening request when another node menu
  is open or was just closed. Creation, connection-drop and replacement menus now
  replace the previous popup and reopen immediately, without a shared cooldown.
- Switching an open **Nodes** or **Create Node** catalog between Compact and Thumbnails
  now resets the actual row heights, preventing missing categories, oversized spacing
  and clipped rows while preserving search and selection.
- Brush preview/commit shaders no longer emit the false `CompositePendingBrush`
  uninitialized-value warning on Direct3D12. Drawing pixels, HDR, masks and exact
  Undo/Redo remain unchanged.
- Undo/Redo of Drawing HDR-to-8-bit conversion now restores the GPU image together
  with the exact stored pixels, including sparse tiles outside Transform. Converting
  a source with a clean preview no longer rewrites its untouched HDR pixels before
  recording Undo. Ordinary paint and unrelated edits avoid full-source reuploads.
- Paint Undo reduces repeated filesystem checks and releases completed reservations
  using exact writer byte counts. Failed quota metadata updates no longer fault
  successfully published pixel pages or block later strokes; retry preserves exact
  HDR/masked Undo/Redo. 8K checks pass inside and beyond the Transform. Ordinary
  commit overhead is lower; large-stroke queue stalls remain and measurements
  include regressions.
- Test-runner connection preflight now retries transient read-only status failures
  and reports compilation/import, connection, authentication, project mismatch,
  Play Mode and dialog blocks separately. It does not retry tests or mutations.
- Shader Graph preview compilation recovers from cancelled, unowned native passes after shader imports. Idle orphan jobs release their queue slots instead of blocking node and final previews indefinitely; live consumers and active native work remain protected.

- Switching **Source: Texture / Value** in Height to Normal, Height to Distortion,
  Parallax Mapping and Parallax Occlusion Mapping retains each source's connections
  and assigned values. Connected inactive ports remain visible and dimmed; switching
  back restores the source. Both variants are preserved by saving and Undo/Redo.

- Parallax/POM share source-independent guards for nonfinite inputs, overflowing
  displacement and degenerate secant denominators. Connected POM Steps now generate
  upstream statements before the trace call instead of corrupting the HLSL expression.
  Shared noise and palette helpers have explicit initialized return paths in SVM
  replay loops; Cellular cubature uses unsigned modulo for its nonnegative indices.

- Gabor's Phasor output avoids division-by-zero warnings when Filtering is off,
  including procedural height inputs in Parallax Mapping and Parallax Occlusion Mapping.
  Zero and nonzero filter footprints retain their existing results. Gabor's 1D/2D SVM
  variants also avoid the redundant one-iteration loop warning.

- SVM operation and image-sampling helpers initialize their return paths explicitly,
  avoiding potentially-uninitialized-result warnings in preview shader variants.

- Open Shader Graph windows recover after script recompilation. Transient debug and
  graph-view caches are rebuilt from the document, preventing an empty graph and
  stalled previews in both Shader layers and FX.

- SVM uses the unwrapped pixel footprint for resampled branches, matching HLSL
  across tiled layer boundaries.

- Shader Graph **Value** nodes size their editors for the selected type, keeping
  component labels and inputs readable. Vectors and matrices omit the left row
  labels and use compact X, Y, Z and W component fields.

- Layer name editing commits and closes on outside clicks, including controls that
  suppress focus changes. Hiding or detaching the name field cancels the draft.
- Shader Graph diagnostics expire with the branch/output that produced them, including
  collapsed previews, superseded preparation, function-operation failures and Undo.
  Restoring a working Shader layer/FX no longer marks a different draft as compiled;
  genuine current-draft errors remain visible without repeated automatic retries.
- Periodic OpenSimplex Caustics no longer emits division-by-zero or uninitialized-return
  compiler warnings. Native pixel comparisons preserve the result within float precision.

- Connected Shader Graph ports show a thicker outer outline on hover,
  limited to the connection-drag area rather than the label, preserving the inner
  opening and connector/wire positions.

- Shader diagnostics show identical messages once. Expand Pass details in the graph,
  Shader layer editor or FX inspector to see which main/buffer passes reported them;
  structured agent diagnostics retain the pass names and source locations.

- Unconnected Shader Graph input fields share the vector field's plaque height,
  with shared scalar-style horizontal padding and compact, consistently spaced vector components.

- Curve shader helpers and Sample Curve nodes sample the full key-time range instead
  of clamping inputs to 0–1, and honor pre/post Wrap. Signed and HDR outputs remain
  unrestricted, with matching native and SVM sampling.

- Shader Graph generation bounds repeated node emission and checks source size while
  building loop, sampled and buffer branches. Cancelled preparation stops within the
  generator, allowing subsequent previews to proceed; ordinary generated code is unchanged.
- Code parameters reject duplicate stored identities in Draft and Working. Direct
  preparation repairs conflicting identities before binding, preserving separate values.
- Layer/result previews stop retrying unchanged render or preparation failures on
  every update. Input changes and explicit refresh allow Image/Height previews to recover.

- SVM previews rebuild their instructions when parameter Pixel Units change, while
  ordinary numeric edits retain value-only updates and native HLSL remains reusable.
- HLSL preset export and reading preserve the GUID/local ID of unavailable texture
  defaults, including repeated exports; assigning or clearing a texture replaces it.
- Parameter-group paste validates texture sources against the destination before
  applying any values. Shader layers reject FX-only Self inputs and cyclic layer
  sources; valid groups remain editable and serializable in Code and Graph modes.

- Shader layer Input Texture clears the previous unresolved asset reference when
  assigning or removing a texture, including native Undo/Redo and document saving.
- Reloading an unchanged HLSL preset compares programs after restoring Working
  parameters, avoiding a false unsaved-document state while retaining change detection.

- Shader texture parameters retain unresolved asset identities when copying nodes,
  Sub Graphs and FX, moving nodes into Sub Graphs, and saving/restoring Draft and
  Working programs. Identities travel with each parameter through native Undo/Redo
  and TIFF storage; explicitly assigning or clearing a texture replaces the previous
  missing reference instead of allowing it to return during JSON export.

- Missing texture references in Shader Graph follow stable node, Sub Graph, input-port
  and parameter identities across reordering/deletion and managed-state restoration,
  preventing a missing asset from moving to a neighboring node during saving.
- Preset refresh remaps matching parameter identities in both Draft and Working,
  including Parameter nodes inside Sub Graphs and Code parameters, so restored
  programs retain local bindings when preset parameter IDs change.
- Buffer cache invalidation includes inline Transform2D matrices as well as exposed
  parameters; changing a transform immediately refreshes the buffered result.
- SVM and HLSL node previews report current render failures once and stop the loading
  state. Changes to inputs, output, size or backend allow recovery without repeatedly
  retrying the same failure; obsolete native preparation errors remain ignored.

- Sub Graph inputs preserve stored value types before conversion, including scalar-to-Color
  alpha defaults and rejection of invalid Boolean conversions.
- Shader Graph input bindings distinguish node IDs and port names containing underscores,
  preventing unrelated values from sharing a uniform, including across Buffer passes.
- Input-branch highlighting and selection work through Buffer/Caustics boundaries.
  Fractal also detects buffered sources reached through For Begin inputs and enforces
  the existing Seed Step restriction.

- When painting on tiled Drawing layers, Canvas View and the inspector read the same pending stroke without replacing each other’s previews. Clip and Unbounded views can render their own regions directly.

- Hiding or collapsing a ready hybrid node preview retains its SVM executor and native
  producer programs. Only unfinished hybrid preparation/compilation is cancelled.

- Graph previews reuse identical Buffer, Caustics and lighting results within the
  document. Each pass invalidates from its own inputs; downstream-only edits retain
  unchanged producers. Unleased textures are recycled for animation, with bounded
  cache retention and conservative handling of external GPU textures/user code.
  Hybrid SVM binding carriers omit downstream VM parameters and no longer request
  GPU compilation for a pass that never renders; producer validation is unchanged.

- SVM reuses registers for Float4/Color conversions instead of emitting identity
  instructions. Complex color branches can stay within the existing instruction
  budget and avoid native preview compilation; float1–3 padding and alpha are unchanged.

- Queued Shader-layer, FX and node-preview compilation prepares the document's
  active lighting variant. Executable cache entries and their materials retain that
  variant, avoiding an additional default-to-Cookie/Area compilation on first draw.

- Reroute connectors start and accept connection drags independently of their hidden labels.
  Open Reroute chains act as disconnected inputs without errors: each consumer uses its saved or default value in HLSL and SVM. Nodes and wires remain editable, and reconnecting restores the source signal.
- Layer and group names finish editing and commit their draft when the WhimTex window loses focus.
- Opening the Lights panel immediately enables canvas light editing; the separate Edit on Canvas button is removed.
  Closing the panel or switching to another drawer restores the previous base tool.
- Directional light controls now show emitted rays from the sun icon toward the handle, matching Spot.
  The Direction field uses the same convention; dragging preserves its Z hemisphere. Existing lighting and
  stored shader directions are unchanged, and the drag remains one Undo step.
- Light tool contours use joined paths instead of overlapping capped segments. Spot cone and range boundaries share exact
  intersections, including the soft boundary, and refine with canvas zoom. Light icons use simpler separated details;
  guides stay behind markers and stop before handle centers. Edge-on Area emitters draw one projected line.

- Lights Position and Direction fields keep native component-label widths, so X/Y/Z
  no longer push their numeric inputs outside the Canvas drawer on narrow panels.

- Custom Function inputs without an explicit node value now follow their declared defaults
  when those defaults change, including the retained working graph.

- Multiple value-based Height to Normal / Height to Distortion nodes no longer produce
  a loop-counter shadowing warning in one generated function. Height derivative diagnostics
  point to their own node rather than the previously emitted input node.

- Color and gradient editors stay connected after the first inline graph edit and
  shader recompilation with unchanged parameter layouts, including nested graphs.
  Temporarily reattached gradient fields retain their open editing session.

- Shader Graph input labels select their source branch on mouse release without movement.
  Dragging from a label moves the node normally without selecting the branch on release;
  Ctrl/Command-click preserves additive branch selection.

- Buffered Shader Graph and Caustics previews no longer flood the console when optional
  coordinate uniforms are unset; later transform bindings still invalidate the buffer cache.

- Document JSON now defines explicit defaults for the light list and individual light
  properties, keeping omitted fields and Compact roundtrips consistent with the schema.

- Light manipulators repaint with Canvas View pan, zoom, rotation, layout changes
  and tool switches instead of retaining stale screen positions or visibility.

- Shader Graph resource inputs preserve null through Unity serialization, clipboard and
  domain reload instead of creating dummy resources and rejecting numeric inputs at Output.
- Generated inline Gradient/Curve resource IDs avoid consecutive underscores in helper
  identifiers, removing reserved-name compiler warnings from node previews and rendering.

- Shader Graph input value controls retain their intrinsic width instead of shrinking
  against a fixed row cap. Buffer's Custom Size uses native component-label widths
  and row height, with fields contained within a narrow node.

- Edge Detection and the sampled Value paths of Height to Normal/Height to Distortion
  index paired samples without signed integer division, removing the shader warning
  while retaining the same sample positions and weights.

- WT noise uses exact unsigned-magnitude integer modulo and division while preserving
  negative-coordinate results. Amplitude normalization and the two-grid warp loop use
  explicit bounded unrolling without redundant loop warnings.
  Shader diagnostics suppress only the single-iteration loop notice from built-in WT
  includes; other warnings, including those from user shaders, remain visible.

- WT ValueCubic 2D/3D now uses the intended `+2` lattice neighbors where overflowing
  signed constant products were saturated by the shader compiler. Those WT images can
  change; the non-WT FNL path keeps its existing arithmetic.

- Removed obsolete graph-view transform reads and unused font-reader locals without
  changing pan/zoom or font parsing. Unverified pixel locality remains conservative
  and is shown as information instead of a Console warning; compilation errors and
  shader warnings retain their severity.

- Linked shader presets validate the retained Code executable even when Graph is active;
  failed updates preserve both modes and the pending draft. Graph FX Reset matches preset
  defaults by parameter name, consistently with preset refresh.
- FX mode Undo/Redo restores the GPU shader together with the saved Code state.
- Code include backups and dependency tracking recognize angle brackets, adjacent quoted
  paths and continued directives. Relative user-library includes remain valid through compilation.

- Node preview output selectors reuse compact node-field styling, avoiding excess width
  from the standard label reservation on Canvas Position and other multi-output nodes.

- Shader layers display cached image thumbnails in the layer list in both Graph and Code modes,
  including deferred refresh after interactive edits.
- Animated Rings no longer develop stripes inside filled regions at large Phase values.
  Periodic coordinates and coverage calculations also stabilize Stripes, Grid, Checkerboard,
  Wave and Ripple, including negative phases and sampled filter branches. Stripes' Sine profile
  retains accurate brightness at zero and near-zero frequency. Preview time is unchanged.

- Sampled procedural shapes and patterns use explicit pixel footprints for antialiasing,
  avoiding undefined derivatives when filter Radius varies across the image. Zero-radius
  Blur, Sharpen, Dilate and Erode preserve their unfiltered input. Voronoi Edge no longer reports loop-variable
  shadowing warnings; Polygon/Star edge iteration avoids signed-modulus warnings.

- Texture inputs retain their sampler binding inside dynamic HLSL loops, fixing
  compilation of textured Blur, Sharpen, Dilate and Erode branches in Shader Graph.

- Shader Graph Blur, Sharpen and Edge Detection process every numeric/RGBA component,
  including alpha, without implicit premultiplication. Blur, Sharpen, Dilate and
  Erode increase sampling density with Radius instead of leaving gaps between sparse samples;
  the automatic density starts at 3 × 3. Large radii and nested filters cost more.
- Shader Graph filters, Value-based height derivatives, Image Size and Dither use document pixel
  dimensions consistently in node previews and layer renders. Polygon/Star Distance measures the
  actual stretched edges, preserving uniform Feather under nonuniform Size.

- Shader Graph API updates retain missing texture identities through native save/reopen.
  Deleting a shared parameter also removes its nodes from groups in every Sub Graph;
  deleting an output removes its saved local value from the definition's Output node.
- Custom Function source and drafts use the shared compressed source table in native TIFF,
  allowing valid full-source functions larger than 1 MiB to save without raising the general
  document string limit. Identical source, applied code and draft text share one block.
- Shader Graph compilation and node-preview caches now account for embedded HLSL text and
  include bindings when source IDs stay unchanged. Text fingerprints are reused until the
  corresponding string changes.
- Undo refreshes Shader parameter Limits fields. Pasting only notes/groups inside a Sub Graph
  preserves sidebar bindings, so the first subsequent rename or port edit updates the document.

- Collapsed Shader Graph previews no longer impose the 200-pixel node minimum width.
  Nodes size to their contents while collapsed and restore the minimum when expanded,
  including after the node view is rebuilt.

- Shader Graph Paste and Duplicate center the copied selection's full bounding rectangle
  in the current viewport, including node/note sizes and group frames, at any pan and zoom.
  Repeated paste no longer adds a cumulative offset.

- Shader Graph handles Copy/Paste/Cut/Duplicate keyboard shortcuts directly through its native
  command callbacks, keeping new clipboard operations available after script recompilation.
  Text fields retain their own shortcuts, and handled keys are consumed once. The clipboard
  marker remains stable for the Editor session; another Editor session's object references are rejected.

- Custom Function port settings no longer disappear after script reload or copying. An absent
  port draft stays distinct from an intentionally empty one; recompiling unchanged code preserves
  the applied port declarations and input values.
- Custom Function code fills the node width without a bottom gap; its resize handle overlays
  the lower-right corner of the editor. The custom size applies only while Code is expanded;
  collapsing restores normal node width, and reopening restores the saved size. Code expansion
  and size are retained in the document.

- Shader graph numeric input fields already existed but were hidden by Node's built-in inline
  clipping; unconnected fields are now visible and editable to the left of their ports.
- Del deletes selected Shader graph nodes and Reroutes, retaining Reroute reconnection and
  the required Output node. In a text or numeric field, Del edits the value without deleting the node.

- Omitted shared FX numeric fields now restore constructor defaults when reading JSON, including four zero integer components instead of null. Control defaults and an omitted external image path are explicit; the schema generator records the numeric defaults.

- FX parameter foldouts expose the shared Group Copy/Paste/Reset menu across the entire header, including the arrow and collapsed state; value actions preserve expansion.

- Nested Code foldouts and boolean controls no longer desynchronize the parent FX arrow from its actual expanded state.

- Layer visibility controls fill their column to the row edges and header divider. The entire area excludes layer drag initiation while still accepting drops.

- Pasted layer copies use the same Copy N naming and document counter as Duplicate, including group children and cross-window copies. Undo/Redo preserves names; clipboard capture and JSON import retain source names.

- SVG FX icons use explicit offscreen rendering and supersampling instead of MSAA readback, fixing transparent cached icons in Add FX and effect headers, including Gradient Map.

- Bevel Emboss reads its height map through `SampleTexture`, retaining automatic mip selection and filtered relief while reporting verified spatial locality without a bypass warning.

- Collapsed FX parameter foldouts remove the header-to-content gap and divider, leaving only the header; expanded spacing is preserved, including restored foldout state.

- The FX locality warning now explains complete-input rendering instead of treating every PinnedUV entry as a pixel-local declaration. Explicit-LOD neighborhood reads in Edge Outline remain supported; compilation, classification and rendering are unchanged.

- FX parameter foldout headers share group header sizing, spacing, backgrounds and full-width separators, with no extra native side margins. Their nested content no longer adds duplicate spacing; wrapped titles and linked controls retain their natural height.

- Mesh gradient overlap correction reconstructs a smooth transition across the whole overlap using surrounding colors and boundary variation, reducing visible bands after moving a central node. Accelerated reconstruction improves convergence, and a narrow smoothly fading band softens the join around the overlap. Pixels outside the overlap and its band remain unchanged; HDR, negative RGB, coverage and constant opacity are preserved. Certified single-surface grids skip reconstruction. The correction appears in profiler statistics as `render.mesh.overlap_reconstruction`.
- Mesh gradient shading uses precise per-sample positions and refined UV. Fragments that do not reach the shaded sample are rejected; overlap weights are normalized before resolving MSAA, preserving edge coverage and avoiding patch-index seams. Actual folds can remain visible, but their colors transition without hard winner changes or accumulated alpha.
- Unreadable tool preference sections now save current defaults immediately after a reset, preventing repeated restore warnings and stale-format merges on later window opens or focus refreshes. Other tool settings remain intact.
- The ordinary gradient editor edits Custom opacity markers independently of coincident color keys. Moving, changing Location or deleting a marker affects only its own track. Canvas View color handles also preserve alpha when moved or deleted; combined markers in the curve window retain their behavior.
- Canvas View, layer settings and Profiler panes share an in-flow flex divider, replacing split-view offset corrections. Resizing leaves no gap beside the separator; temporarily narrowing a pane preserves its chosen size for later expansion. Escape cancels a divider drag.
- Gradient fields use the standard Unity GradientField sizing and spacing, aligning their preview edges and row height with adjacent controls.

- Dense Quick Selection outlines no longer lose disconnected segments. Display simplification uses one coherent grid across tiles and seams, preserving connected contours without changing native selection coverage.

- The Custom curve editor uses the same cached texture preview as the gradient editor, removing seams between separately antialiased color strips.
- Custom curve grid lines and numeric labels use decimal 1–2–5 steps anchored to curve coordinates. Grid lines retain a maximum main step of 0.5, fade smoothly with zoom and draw overlapping divisions only once. Labels use a separate uncapped step, wider spacing, fixed light transparency and no unnecessary trailing zeros; scrollbar thumbs are more translucent, with stronger hover/drag feedback.
- Clicking an authored Custom curve activates its channel. Double-clicking near it adds a key on the nearest visible channel at that time, preferring the active channel when curves coincide. Holding the second click immediately drags the new key on either the curve or its gradient strip, with creation and movement in one Undo step. Empty graph space and Wrap continuations do not create keys; Output remains a result preview.
- Custom curve-strip markers can be deleted by dragging above or below the strip and releasing. Pending deletion uses a faded marker and red outline; dragging back cancels deletion and Escape cancels the gesture. Deletion uses the keys selected at drag start, retains at least one key per channel and stays in the same Undo step.
- Custom curve wheel and scrollbar zoom no longer use preset minimum/maximum magnification. Numerically unrepresentable view changes are rejected; extreme-value labels remain readable and subpixel Wrap repetitions use a bounded value-range preview instead of iterating every repeat.
- The curve background outside 0–1 on either axis is slightly darker, without double shading at the corners. Translucent curve continuations follow Clamp/Repeat/Mirror, sample only visible intervals and keep Repeat seams disconnected. With Output enabled, continuations show only the final curve to avoid brightening from overlapping lines.

- Unreadable gradient preset files are silently omitted from the preset library.
- Derived FX locality diagnostics are excluded from document serialization and JSON schemas.

- The FX preset menu uses a prepared header snapshot instead of scanning all project HLSL files on its first click after script reload. Header reads run in the background, retained session entries stay available, and stale scans cannot overwrite newer imports or library changes. Presets still compile only when selected.

- FX rebuild outdated generated coordinate contracts after reload without applying pending drafts. Compact JSON restores the current color-only default source instead of the retired float2 entry point.

- Duplicating Drawing layers and applying FX flush pending paint without replacing untouched source pixels with a lower-precision preview readback.
- Healing Brush Redo restores the first stroke on an initially empty Drawing layer instead of recreating blank pixel storage.
- Full-image FX sampling uses the actual bound input texture size; viewport inputs keep their explicit coordinate and size metadata.
- Document JSON defaults include FX layout containers and enable conditions.
- Ordinary and cyclic FX Range preview tracks align with scalar sliders without widening numeric inputs.
- Escape releases channel-drag pointer capture before window-level shortcuts consume the event.
- Procedural sample recipes retain their original warp seeds after independent noise and warp seed controls were introduced.
- Sharp AA and MTSDF favor longer agreeing corner supports, distinguish detached AA islands from holes during fitting, and preserve tiny contours instead of rounding away their original boundary crossings.

- Large profiler captures no longer rebuild all per-event JSON aggregates in one automatic window refresh. Typed aggregation and direct editor responses reduce allocations; automatic reads run in short slices and back off for expensive captures. Filters, Clear, capture replacement and closing the window cancel unfinished reads without losing recorded events.

- Open FX previews preserve pending canvas updates, HDR, masks and blend settings while painting.

- A physical Enter followed by a separate translated CR/LF character no longer inserts a second unindented newline in FX code. Key repeats and standalone newline input keep working.

- Shader Inputs double-click actions use Unity's ClickEvent detector rather than unreliable mouse-up click counts, preserving insertion and signature replacement with ordinary pointer events.

- The Gradient creation tool gives every type a square transform in canvas pixels. Switching a newly created Linear gradient to Radial now produces a circle instead of inheriting the canvas height.
- Bounded MinMax preview sliders keep both half-triangle handles visible and pickable at their limits, including full and empty ranges. Preview-only containers no longer clip the handles; small endpoint gutters prevent overlap with the unchanged numeric fields.

- Profiler GPU collection rejects zero/negative native timestamps and multiple populated recorder samples instead of accepting a zero-cost or first-frame duration. Unavailable results retain a diagnostic and retire their marker identity; rendering behavior is unchanged.
- Profiler GPU collection continues with Graphics Jobs, but returned durations and derived GPU comparisons are explicitly unconfirmed. Yellow numeric backgrounds and tooltips distinguish them without repeating labels; the window shows the actual Graphics Jobs state and recommends restarting with it disabled for supported comparisons. Capture, baseline, reload and agent/export data retain the recorded mode and confidence; project settings are not changed by the profiler.
- Synchronous WhimTex pixel readbacks invalidate pending GPU intervals rather than admitting truncated positive timestamps. Open scopes retain balanced marker ends; completed GPU values and CPU wall timings remain available. Rendering/readback behavior is unchanged.

- Cyclic Range handles stop at zero width when narrowing and at a full circle when widening, retaining their meeting angle instead of resetting to the track limits. Full-cycle anchors survive refresh, preset export and Undo/Redo. Reversing after either stop responds immediately; both half-markers remain visible at the edges and when endpoints coincide.

- FX Slider and ordinary/cyclic Range numeric inputs use the standard fixed 50-pixel width and native spacing, rather than wider or content-sized fields.

- Canvas View now selects regional/full-input rendering per layer and FX chain. HSV keeps native zoom detail alongside text; spatial FX preserve complete branch input without reducing the entire canvas to 512 px. View-aware caches, live-stroke cache bypass and generated-wrapper refresh preserve detail after script reload. Masks/HDR and render consumers are covered by regression tests and automatic 8K brush traces.

- FX preview sliders align their track endpoints and numeric inputs across hard and soft ranges. Hue no longer has a longer track than neighboring Saturation/Value controls; long numeric values and inspector resizing retain column alignment.

- Completed paint-history writes release their worst-case disk reservation immediately. Rapid heavy strokes no longer keep charging already compressed pages as raw data and trigger premature synchronous history retirement. Background GPU transfers continue while Canvas View is idle.

- Brush and Pencil inputs that produce no new paint still advance spacing and pressure without requesting a redundant canvas composition.
- Selecting a gradient-filled Shape or Vector no longer automatically activates Gradient Handles. An explicitly active handles tool stays available across supported figures; Gradient layers keep automatic activation except during Gradient creation, Crop or Comment.
- Vector Brush cursor overlays remain visible without raster brush settings, including after canvas refresh and during mask drawing/erasing.
- Soft selections retain their edge coverage across repeated Brush/Pencil stamps within one stroke. All strokes now accumulate separately from the immutable paint source and apply selection during assembly, sharing the same live and committed result across blend modes, opacity and HDR.
- Closed dashed contours no longer split dots at the seam. Inside/Outside strokes offset their trajectory before adding dashes and caps, keeping round ends whole instead of clipping them into semicircles. Tight inward offsets can still split or disappear, and complete caps can cross the original boundary at tight corners.
- Sharp/Bevel/MTSDF contour reconstruction and endpoint handling address false distant rays, stray patches, internal seams and unstable corner transitions found in raster cases. Guarded correction remains available; experimental or ambiguous inputs are not guaranteed artifact-free.
- System-font previews use the selected font with a fallback for unavailable preview characters. Large text uses appropriately sized, multi-page atlases; Text-tool layout movement avoids extra post-raster filtering from changing the layer transform.
- Procedural round brush tips retain a pixel-sized antialiased edge at full hardness. Pressure smoothing and tail completion retain final input pressure, including zero.
- FX catalog discovery reconciles imported files after script reload so newly added presets are not hidden by a stale session snapshot.
- JSON saving distinguishes omitted Drawing pixels from unrelated warnings such as a missing font. Headless create completion rechecks that another writer has not created the destination or its metadata before saving.
- Removed nullable-annotation and obsolete UI-event warnings in the Clipper2 helper, layer-name field and slider controls.

### Upgrade notes

- This unreleased version intentionally stops reading earlier tagged, WTDocument JSON
  and transitional WTRW document layouts. Keep a matching older checkout for those
  files; opening them here fails without modifying the originals. Future migrations
  remain supported by StreamingStorage. Its current binary encoding is WTRW 2;
  encoding 1 is deliberately rejected, including standalone serializer inputs.

- New TIFF saves use WTRW model encoding v2 inside the existing container. Builds
  without that decoder cannot reopen the editable model; keep a separate copy
  when returning to an older build. WTDocument, pre-v1 and .asset document inputs
  are unsupported.

- Public authoring JSON uses format **v1**. Pre-v1 TIFF payloads and JSON documents
  with the root `version` field are rejected explicitly; converting those files
  is a separate task. Existing files are not rewritten automatically. The new
  migration API applies to the versioned contracts introduced by this format.

- Reauthor affected Shader Graph angles in the [documented units](Documentation~/ShaderLayer.md#angle-unit-contract).
  Existing numeric values are not rescaled. Replace Degrees To Radians/Radians To Degrees
  with Convert Angle and replace Hue's Degrees input with Offset in turns; no automatic
  node, port or value migration is provided.

- **Directional Blur** and **Radial Blur** no longer accept the **Samples** input.
  Stored graphs that still include it receive an unknown-input diagnostic; remove
  that input and use **Quality**. No automatic migration is provided.

- Existing Refract Eta/Out and Rotate About Axis Angle/2D layouts must be recreated;
  no migration is provided. Modulo results change for negative operands.

- Existing nonzero **Phase Offset** inputs on **Gabor Noise** now also affect **Value**,
  **Phase**, **Gradient** and **Curl**. **Intensity** continues to measure amplitude.
- Saved **Chromatic Aberration** graph nodes open as **RGB Shift**. The renamed FX
  retains the preset identity and existing parameter settings.

- Replace separate Voronoi Edge and Voronoise nodes with Cellular Noise using Distance to Edge
  and Cell Value respectively. Replace Smooth F1 with F1 and an explicit Smoothness value.
  HLSL uses `WTNoiseCellular` and `WTNoiseCellularSettings` for all these outputs; removed node IDs,
  selectors and API names are unsupported, with no automatic document or code conversion.

- Recreate former buffered Caustics Noise nodes with the new procedural inputs, or use
  Caustics for height projection. Removed inputs are diagnosed; there is no automatic conversion.
  The unified procedural node includes its full output profile and defaults new Strength
  inputs to 1. Existing stored values, connected expressions and embedded Custom Functions
  are not rewritten or migrated.
- Existing procedural **Caustics Noise** nodes without a saved or connected **Spectrum**
  now use **CIE/D65** for **Color**. Nodes with a saved or connected gradient keep using it.

- Noise-node Offset values/connections are evaluated only with Periodic enabled.
  For nonperiodic translation use Add before Position. White/Blue Offset inputs remain
  unsupported; there is no automatic graph conversion.

- Shader programs use `draftGraph`, `draftCode`, `draftCodeParameters`, `workingGraph`,
  `workingCode` and `workingCodeParameters` in documents and Graph presets. Agent edits use
  the same names. Previous `graph`/`code`/`compiled…` program fields and FX-prefixed shared
  C# types are unsupported; bundled recipes and schemas have been updated without migrations.

- Shader layer and FX document JSON now stores mode, graph, code, parameters and preset
  identity inside `program`. Former flat program fields are rejected without migration;
  bundled examples, schemas and API descriptions use the new layout.

- The retired None blend mode is unsupported in TIFF/JSON/API. Existing documents using it
  require a matching older editor; no automatic conversion is performed. Its numeric ID 3 is not reused.

- FX/brush metadata uses `toggle(type)`, `color(type)`, `enum(type)` and `seed(type)`. Former `@param bool` and `seed float` declarations are rejected; no automatic rewrite of user HLSL is performed. Seed values and explicit range endpoints must now be integers.

- Mesh gradient rendering requires Shader Model 4.5, two color targets and floating-point blending. Stored priority slopes retain subdivision intervals; effective priorities are reconstructed continuously instead of using independent cell offsets.
- Mesh payloads require `nodeModes`: one Smooth/Corner entry per node, or explicit `null` for all Smooth. Finite positions are no longer limited to 0–1 or an unfolded grid. Optional `patchPriorities` retains overlap order after subdivision and must be preserved by raw API/document roundtrips. Missing node modes are diagnosed; no automatic file migration is performed.
- Hue Mesh payloads require a finite `hueChroma` coefficient for every color control. These coefficients are stored and subdivided independently to preserve the image when adding rows or columns; raw document/API roundtrips must retain them. Other color models use `null`.
- Breaking: old external Material, Shader or ShaderFX `.asset` FX references in JSON/TIFF are explicitly rejected, including unresolved references. There is no migration, silent omission or document rewrite. Keep originals and use a matching older checkout; marked HLSL source links and texture parameter references remain supported.
- This is unreleased development after 0.13.0, without a backward-compatibility guarantee for that release's documents, presets, public APIs or user settings. Keep originals and use a matching older checkout for unsupported files; do not overwrite them assuming an automatic migration.
- Retired names such as `swizzle` and `modifiers` remain unsupported; use `channelMapping` and `fx`. Update integrations for the renamed document/window types and `grainColor`/`grainSize` settings; see the [current JSON contract](Documentation~/JSON_FORMAT.md).
- Before upgrading, open documents that use experimental SDF or Outline algorithms (IDs 10–15) in the previous build, choose a supported algorithm and save a copy.
- Sharp AA and MTSDF default to Unrestricted. Choose Guarded Sharp for additional artifact checks. MTSDF Multi Channel Data stores distance in alpha. Use Overwrite blending and linear RGBA export to preserve all channels. See the [output and encoding rules](Documentation~/en/effects.md#outline-and-sdf).
- Shape-to-Vector conversion is not pixel-identical for every style: active Feather, certain transformed strokes and overlapping geometry can be rejected before conversion. Dash patterns are width multipliers, not pixel lengths; Vector strokes scale with the layer, while Shape strokes keep their document-pixel width.

## [0.13.0] - 2026-10-08

### Added

- Smudge Brush carries existing pixels along a stroke. Mixing couples deformation and accumulated color mixing during painting: 0 preserves transported detail, 100 uses color mixing, and the default is 25. Controls include Size, Hardness, Strength, Flow, Pressure and Current Layer/Below/All Layers sampling. It supports selections, Tiled painting, native Drawing resolution, HDR and Undo/Redo without adding a brush color.
- Edge Outline FX detects Color, Luminance or Hue boundaries with Boundary and Scharr methods. Round, Square and Diamond contours share Thickness and Softness; Overlay and Outline Only share line color and FX Opacity. Method-specific controls appear only when applicable.
- UV Transform and distortion FX offer Clamp, Repeat, Mirror and Clip input tiling. Displacement map tiling is independent from source-image tiling. UV Transform defaults to Clip; distortion presets default to Clamp.
- Distortion presets expose their primary strength, amount or angle control in the FX header. Polar Coordinates has separate Input and Output transforms for source and destination frames.
- Swizzle adds Luminance and Luminance × Alpha channels, plus built-in presets: Default, Default without Alpha, luminance packed into R/G/B, Luminance to Alpha and Alpha to Grayscale.
- 3D noise slices have an independent Scale Z. Proportional scale linking includes X/Y/Z, and agent controls expose the same axis.
- A previous-tool action switches between the current and last persistent Canvas tool. Pencil now sits directly below Brush in the tool list.

### Changed

- Canvas View headers use shared label typography, measured label widths and automatic horizontal layout. Sliders have a common minimum width; narrow rows hide slider tracks while retaining labeled numeric inputs. Dynamic dropdowns retain their contextual widths.
- Layer FX use consistent names in source, public/agent APIs and new JSON/TIFF output. The canonical layer list is `fx`; file readers convert the previous `modifiers` name without changing FX order or shared references. Canvas rendering names and related controls follow the Canvas/Canvas View glossary.
- Removed obsolete public API aliases, old settings migrations, manual FX-parameter editing and compositor `.asset` support. File compatibility is explicitly limited to TIFF/JSON documents and presets from 0.12.5; saved manual FX values are converted into `@param` declarations by the file reader.
- FX Transform blocks start collapsed, with inline Edit on Canvas and Reset icon buttons. Point and Normal controls use matching inline editing buttons; Vector2 inputs use the full row instead of reserving space for Z.
- Tests share a runner, result contract and fixture helpers, with subsystem/category profiles and exact scenario selection. The retired Legacy suite, migration tooling and generated reports are removed; frozen file/render references remain. Context documentation is consolidated around current contracts and clearly separated deferred designs.

### Fixed

- Incomplete documents show a warning immediately after opening. Interactive Save offers Save a Copy, Cancel or Save Anyway, so edited work can be retained with an explicit data-loss decision. Default C#/agent saves still refuse to discard unread data.
- Restored lossless Vector2 → Vector3/Vector4 and Vector3 → Vector4 expansion when reading documents, filling new components with zero. Binary files also accept exactly representable integer-to-float vector conversion; narrowing and incompatible data remain protected.
- Smudge preserves the initial carried patch at full Strength, avoids repeated resampling of fine details in its transport path and uses bounded positive mixing weights to prevent dark contours or invented colors during repeated circular strokes. Interactive rendering caches refresh affected FX without invalidating the entire stack for every stroke update.
- Canvas View slider visibility no longer oscillates around the width threshold, and labels/fields do not overlap as rows wrap.
- Guides have the lowest hit-test and drawing priority beneath tool handles, including temporary Transform/Point/Normal tools. Edit on Canvas can drag guides; points can move beyond the canvas while snapping to edges and guides, with Ctrl bypassing snapping.
- Updated documentation build instructions to the current test paths and entry points, without requiring the removed Legacy archive.

### Upgrade notes

- Back up editable artwork before upgrading. TIFF/JSON documents and presets saved by 0.12.5 are supported; resave files from older versions in 0.12.5 first. New saves use current field names and explicit values rather than restoring old runtime compatibility modes.
- Compositor `.asset` documents and the old `whimtex.layers` clipboard format are unsupported. Use 0.12.5 to convert them to TIFF or `whimtex.document` JSON first. TIFF texture import settings and sprite slicing remain supported through Unity's native Texture Importer.
- Public C# and agent APIs are not backward compatible with 0.12.5. Update integrations to the current API references. User preferences/window state may reset; existing preset-library files are not deleted or moved.
- Save Anyway and saving a copy of an incomplete document retain readable data and current edits, but can discard unread fields, layer types or asset references. Keep the original for recovery. JSON still omits Drawing pixels; use TIFF for painted artwork.

## [0.12.5] - 2026-10-03

### Added

- TIFF output has an sRGB/Linear encoding switch. Switching preserves apparent colors and alpha; saving applies the chosen encoding. The Texture Importer's sRGB setting stays synchronized, and Float32 output remains Linear.
- Drag selected layers between WhimTex windows to copy them with their settings, FX and original Drawing pixels, without removing the source layers.
- Noise supports 3D slices for all six lattice types, with a Z Offset and seamless X/Y repetition through Fractal and Domain Warp. Noise Scale has independent, proportionally linkable X/Y axes; paired edge controls select seamless axes without blending the borders.
- Noise offers Linear Data (default), Color Values and Gradient output; SDF offers Gradient (default) and Linear Data. Gradient output includes palette alpha and HDR colors, with Perceptual defaults for Noise and SDF palettes. Switching output preserves the palette; Inverted works before palette sampling.
- Noise Warp Scale has independent, proportionally linkable X/Y multipliers of Noise Scale, including in 1D and 3D. Random All preserves linked proportions and chooses multipliers from 0.25 to 4; seamless warp fits whole cells to selected axes.
- A unified Export window with format-specific settings and a separate final path selection. JSON defaults to Full Optimized and warns before omitting Drawing pixels; JPEG exposes quality, and EXR exposes precision and lossless compression. Canceling path selection retains settings; errors leave the window open. Save As remains separate.
- Failed or uncompiled Shader FX have warning markers in Layers and both FX headers. JSON retains broken source and parameters while skipping the effect; repeated identical failures are not logged again for the same effect instance. Successful Apply restores the effect. Optional JSON write mode survives reopening and ordinary saves without changing on one-off export.

- Editable `.json` documents share one format with layer clipboard and agent serialization. Full, Full Optimized (default), and Compact writing modes; JSON Export, reopening, versioned defaults, explicit Drawing omission warnings, and GUID/Path asset recovery.

- Agent API `resize` operation for Batch, Headless Live and Assistant, preserving normalized layer placement without flattening sources. Pixel-valued effect settings remain explicit.
- Gradient Map has a Source Channel selector: Luminance (default), R, G, B or Alpha. The selected input drives the full RGBA gradient; source-alpha preservation is unchanged.
- Shape layers have SDF-based Feather in canvas pixels, with Inside, Outside and Centered placement for fill and stroke. Zero preserves existing rendering; softened ellipses use contour distance for even falloff.
- Hue, Saturation, Color and Luminosity blend modes for layers, groups and brushes, with matching PSD blend keys. Blend menus now separate basic, lightening, darkening, contrast, other and color modes with horizontal lines.
- Noise 1D has a Seamless checkbox for repetition along its axis, including Fractal and Domain Warp, for all six lattice noise types. Its state is independent of 2D/3D edge selection; angled stripes need not tile at canvas edges. White/Blue Noise are unchanged.

- Color picker Preview EV footer, matching the gradient editor: −10..10 display-only exposure for inspecting HDR values in the SDR preview, without changing color values or History.
- The gradient editor has a History palette above gradient presets, without an add button. Choose a color key and apply a document-history color directly, including HDR; opacity keys remain unchanged. The palette shares swatches, channel display, reordering and drag-out removal with the color picker.

- Color-picker Channels mode follows the originating main preview's RGBA mask for document colors. Color fields and swatches compare original and channel-adapted colors diagonally with one actual-alpha bar; ring, square and slider gradients adapt without changing numeric values or stored colors. Interface colors and the screen eyedropper magnifier remain unchanged.

- The color picker's eyedropper displays a magnified pixel grid in place of the hue ring while sampling. Selection or cancellation restores the ring; ordinary sampling remains available when magnification is unsupported.
- WhimTex Color Picker provides a hue ring with a central saturation/value square, gradient channel sliders, RGB/HSV, Hex, alpha, HDR switching and exposure. Original/new samples sit at the upper right; the compact History grid stores confirmed document colors with drag reordering and drag-out removal with a red warning outline. Range-restricted inputs lock HDR. Gradient keys no longer open Unity's internal picker through reflection.
- Targeted effects (Outline, SDF, Normal Map, Blur, Sharpen and Make Seamless) offer All Below alongside Previous and Specific. It processes the visible lower stack in the current group, including opacity, blending and effects, with stack-aware caching and matching standalone previews. Existing defaults remain unchanged.
- Hold the left mouse button on a preview channel and drag across R/G/B/A to apply the first button's new state to the others. Available independently in the main and mini previews; other controls are unaffected.
- Agent discovery includes Make Seamless's Quilting quality and channel-matching enums. The API reference and clipboard schema cover all four methods, defaults, units and independent edge passes, with a complete procedural recipe.
- Layer Settings has a bottom-docked, draggable layer preview, initially collapsed. Properties uses the same resizable preview with RGBA/RGB/Alpha viewing and a checkerboard, without mip selection or image overlays. Drag down to collapse; collapsed previews do not render. The redundant Properties Close button is removed.
- Mirror's Poisson Correction has Automatic Radius, enabled by default: one quarter of Blend Width, minimum 0.5%. Disabling it restores the stored manual radius.
- Make Seamless offers Offset Blend, Mirror, Screened Poisson and Patch Quilting. All methods update from their source without baking and share R/G/B/A processing switches; unchecked channels retain the input before layer FX and blending.
- Offset Blend mixes shifted copies; Mirror mixes reflections selected with the square edge control. Both expose Blend Width, Transition Start (-100–95%), optional Contrast Compensation and independent global Poisson Correction. Negative Transition Start broadens the fade but can expose a seam without correction.
- Screened Poisson and every Poisson Correction pass support All Edges, Top & Bottom and Left & Right through paired square selectors. Both pairs can be cleared to bypass the corresponding pass. Correction is global, can alter the interior/unselected edges and can exceed the color range.
- Patch Quilting searches boundary strips and joins them along low-error cuts. Controls include paired edges, Patch Width, Feather (%), Draft/Normal/High Search Quality, Seed/Random, Linked/Independent channel matching, optional Contrast Compensation and independent Poisson Correction.
- Along-Seam Search (0–25%, default 0) optionally displaces donor strips along the seam, tapering to zero at their ends without wrapping. It can stretch details and costs more to evaluate; zero preserves the original search.

### Changed

- Canvas now names the editable image area; Canvas View names the panel that displays it; Layer Preview names the separate layer result. Matching UI/source names and EN/RU/ZH guides are aligned while existing guide URLs, saved preferences and compatibility aliases remain available.
- Artist guides are organized around practical results and controls, with Shader FX authoring details in a separate technical reference. JSON workflows and warnings are consistent across the localized guides and AI contracts.
- Gradients use Rounded smoothing for both new and existing artwork, with smoother transitions into held colors and reduced opposing-chroma saturation in Perceptual mode. Key positions and midpoints are retained; Fixed remains stepped and ignores smoothing.
- History and gradient Presets share foldout behavior and remember their expanded state between sessions.
- Seamless 2D OpenSimplex2/2S fractals fit a separate period for each octave, allowing coarser detail below Scale 1 while retaining whole-cell steps.
- JSON paste now preserves FX with compilation failures, matching document opening: warnings identify skipped effects, while source, parameter values and enabled state remain available for repair. Invalid document structure and dependencies still block insertion.
- Layers now labels its shared-format clipboard export Copy as JSON. Browser-AI instructions and nine procedural recipes use the unified document contract; legacy input syntax and URL-image support are documented separately without removing compatibility.
- JSON Export uses the plain `.json` extension; existing `.whimtex.json` files remain readable. Save As saves TIFF directly, without a format submenu; Ctrl+S still saves an opened JSON document in place.
- JSON reading validates scalar/component types, declared enum names and finite numeric representation with field paths, while preserving native storage sentinels and stepped curve tangents. The generated schema matches these constraints. Agent status identifies JSON storage, failed opens report errors without a modal dialog, and regular validation returns JSON load warnings.
- JSON document settings are optional. Opening uses versioned defaults; pasting inherits unspecified canvas axes without an unnecessary size prompt. Every export mode retains explicit source dimensions for predictable reuse.
- JSON no longer writes a document/fragment discriminator: whole-document and selected-layer exports can both be opened or pasted. The operation determines how content is applied; an earlier export's string `kind` is ignored.
- Replaced the internal agent texture library with 38 curated procedural JSON recipes and individual losslessly optimized PNG previews. A searchable manifest includes descriptions, tags, output color encoding and per-sample dimensions; data-map PNGs retain raw linear channels. Redundant TIFFs and the overview atlas are no longer bundled.
- Noise Random All preserves the 1D Direction setting as well as Offset and Seamless.

- Gradient Map FX now applies gradient alpha, multiplied by source alpha and blended by FX strength. Opaque gradients retain the previous appearance.
- New brush-tip gradients now default to Perceptual, matching brush tint, agent settings/strokes and brush clipboard import without an explicit mode. Existing gradients and explicit modes are preserved; Pattern defaults remain Linear.

- History hides HDR colors while HDR is disabled in the color picker or selected gradient key, without removing saved colors. Re-enabling HDR restores them.
- New general-purpose gradients default to Perceptual, including FX, API input and clipboard gradients without an explicit mode. Saved and explicitly assigned modes remain unchanged; Pattern Linear defaults are preserved.
- The color picker remembers the last RGB 0–255, RGB 0–1 or HSV entry mode across openings and Unity restarts, without modifying the selected color.
- Confirming a color already in History moves that exact RGBA color to the front without duplicating it, even when it was entered manually in the picker. Intermediate edits and canceled selections do not reorder history.

- Hexadecimal has a separate right-aligned # prefix and accepts pasted RGB/RGBA in either case, with or without #. RGBA applies editable alpha while the field displays RGB only; RGB input preserves alpha.
- Alt sampling synchronizes the open primary brush color picker in the same WhimTex window, including channels, Hex and markers. Other color pickers are unaffected; Escape and close-to-confirm retain their usual behavior.
- Alt sampling and History share the eyedropper cursor, with a thin dark outline for visibility on light backgrounds and a preserved sampling hotspot.
- History inserts new colors at the beginning and has a leading gray plus swatch to remember the current color without closing the picker. Selecting a stored color moves it to the first slot after the plus. Color swatches show an eyedropper cursor on hover; the plus keeps the arrow. Duplicate suppression and drag reordering/removal are preserved.
- The color picker confirms the selection on closing, without OK/Cancel buttons. Escape still restores the opening color.
- The color picker's hue ring and selection marker use direct shader rendering with antialiased edges, without an intermediate render texture.
- Layer Settings and Properties mini previews use compact neutral R/G/B/A buttons instead of a channel dropdown, with independent combinations and the same channel display rules as the main preview. Mini-preview selection does not affect painting or the main preview.
- Mini Preview reuses valid main-preview effect-cache results or captures a layer before compositing, including uncached procedural layers. A reduced independent render remains the fallback; groups retain their own color. The resizable block is capped at 256 px including its divider and keeps its chosen height across layer/resolution changes, scaling images proportionally in either direction.
- Make Seamless settings distinguish main-pass edges from Poisson Edges, group patch search before blending/correction, and use contextual Strength (%) and Radius (%) labels. Inactive-pass controls and zero-Feather compensation are disabled without clearing their settings; edge selectors remain interactive.
- New Make Seamless layers default to Offset Blend. Offset Blend and Mirror start with 20% Blend Width, -25% Transition Start and Poisson Correction on All Edges. All Offset copy edges and both Mirror reflection axes start enabled. Switching methods retains their independent settings.
- Seam processing reuses bounded native workspaces, histogram tables, FFT plans and cached pre-correction results. Patch Quilting batches donor searches with Burst/NativeArray, reuses duplicate calculations and commits slider drags on release.
- Ordinary preview is limited to 512 pixels and may choose different Quilting patches than export. Full-resolution Tiled preview is available with Pencil selected. Save and export use full resolution.

### Fixed

- A constant white brush Tint remains exactly neutral in every interpolation mode and color space; near-white tints still apply normally.
- HLSL preset export and reimport preserve explicitly declared two-color Classic gradients. Shared SoftRange values are initialized through a compatible control instead of producing an out-of-range default; unrepresentable defaults report an export error.
- Canvas View's footer adapts to the measured width of its controls instead of a fixed threshold, preventing overlap at intermediate and narrow window widths.
- Fixed gradients with Mirror wrapping retain exact key-boundary behavior on the GPU, matching CPU evaluation without changing color tolerances.
- Opening Properties without editing no longer falsely marks the document changed when normalizing supported field values.
- JSON-backed document revisions now include current Drawing pixels. Agent JSON `write` honors `save:false` without creating or overwriting files. Shared-format clipboard paste preserves the destination output filter, including when adopting source canvas dimensions.

- Documentation publishing no longer fails on the build guide's validation-report link; source checks reject relative links to unpublished repository files.

- Detached agent edits restore embedded FX before copying a TIFF; rebuilding FX compilation caches no longer causes false document revision conflicts.

- Noise Random All now samples the linked main Scale's X/Y average instead of X, preserving proportions without pushing asymmetric scales upward. The gentle preference near 8 is unchanged.
- Document vector fields now accept smaller vectors with zero-filled remaining components, including older Noise Offset values. Integer vectors can also become floating-point vectors when every component remains exact. Saving uses the current field type and retains all components; narrowing and incompatible values still block saving to protect data.
- Brush preview-header labels align vertically across ordinary fields, edge mode and Pressure; the gradient swatch matches the ordinary field height without overflowing the toolbar. Other gradient fields retain their existing sizing.

- Channel-aware HDR color fields retain their intensity gradients in both diagonal halves instead of showing only a flat swatch and HDR label.

- Closing or canceling a gradient key's color picker returns focus to the gradient editor instead of dismissing both windows.

- Make Seamless API validation accepts exact documented decimal endpoints, including Blend Width 0.001, Patch Width 0.45 and Transition Start 0.95, without float-boundary rounding rejecting valid requests.
- Layer Settings and Properties use the full settings viewport down to the Preview divider, without the extra bottom inset.
- Make Seamless aligns field labels, channel switches and edge headings on a common grid; compensation strength no longer shifts sideways.
- Deferred layer-thumbnail refresh safely skips a closed window or released document.
- Paired edge selectors remain interactive and correctly highlighted when one pair is disabled; all pairs can be cleared.
- Patch Quilting's Seed input fills the available width beside its label and Random button. Redundant Mirror direction dropdowns are removed; directions remain available on the square.
- Narrow Quilting analysis bands retain percentage Feather through centered cuts. A one-pixel output band still has no room for feathering.

### Upgrade notes

- JSON does not store Drawing pixels. Keep TIFF originals for painted work; confirm JSON omission warnings only when empty Drawing placeholders are acceptable.
- Rounded smoothing applies to existing gradients without a migration or automatic file rewrite and can change their appearance, especially around interior held colors. Review saved artwork before resaving or exporting.
- Existing seamless 2D OpenSimplex2/2S fractal patterns can change after the per-octave period correction, including at Scale above 1. Other noise types and 3D are unchanged by that correction.
- Existing asset GUIDs, serialized-name migration markers, saved preferences and deprecated public/protected aliases are retained during the Canvas rename. Custom integrations using renamed internal file paths or `Hidden/TextureCompositor/PreviewChannels` must use the current paths and `Hidden/TextureCompositor/DisplayChannels`; that hidden shader name has no compatibility alias.
- Mirror layers without an Automatic Radius setting use automatic sizing; disable it to use their stored manual radius. No migration is performed.
- No document migration or automatic rewrite is performed. Existing saved fields are retained; new-layer defaults do not reset existing layers.
- Feather retains its stored field but now means 0–100% of each cut's available transition width, not pixels: an old value of 16 means 16%. Existing appearance can change.
- The retired restricted Poisson edge solver/settings are not converted. Check previously authored Make Seamless layers, selected edge pairs and their exported results.

## [0.12.0] - 2026-09-25

### Added

- Shared agent operations for FX value edits, preset discovery/insertion, ordering, copying and cascade baking; layer duplication/deletion/merge/conversion; Blur and Healing strokes. Open-window batches use revision checks and Undo without autosaving. Diagnostic probes render FX input/output and individual channels for TIFF, headless sessions and open documents.

- FX stack Apply All and per-effect Apply bake an inclusive prefix into Drawing pixels, with conversion confirmation, editable transforms and Undo/Redo. Shader Processor captures its current backdrop without merging lower layers; Normal becomes Overwrite while retaining its opacity blending.
- `// @control(_Parameter)` exposes one existing FX parameter in the block header, with shared values, Undo/Redo, preset export and VS Code support; duplicate directives warn and the last wins.
- Pattern cell coloring with seeded Random or regular Pattern layouts, a separate palette, variation and Multiply/Replace RGB blending; Seamless also fits color repeats.
- Color Fill Pattern mode with analytic distance fields for triangles, squares, hexagons and circles (square/dense packing), independent X/Y sizes with proportional linking, rounded corners, gap, bulge, profile and gradient controls. Seamless fits the grid and combined transform to the canvas with quarter-turn rotations.

- Healing Brush stroke preview color and opacity in User Settings.
- Color/Brightness Contrast FX with tonal brightness and contrast controls, neutral defaults and soft bounds on both sliders.
- Healing Brush reconstructs small defects after each stroke, with a raster mask preview, adjustable hardness, seamless Tiled painting, current-layer or current-and-below sampling, transparent-only filling, background cancellation and Undo/Redo.
- Contextual Gradient Handles and UV Island Select tools, plus a single temporary FX canvas-editing tool with return-to-previous-tool behavior and gesture-first Escape cancellation.
- VS Code block snippets for `@if` and `@group`, with matching closing directives and Tab placeholders.

### Changed

- Two-choice dropdowns toggle on a quick click and open their menu on hold or downward drag, including FX parameter controls.
- Combined the two polar-coordinate presets into Distortion/Polar Coordinates with To Polar and From Polar modes. No automatic migration of existing FX.
- Healing Brush and Content-Aware Fill softly discourage overusing the same source region, preferring less-used samples only when their appearance match is close enough.
- Healing Brush and Content-Aware Fill reuse target-patch calculations during source search without reducing quality or iteration counts.
- Healing Brush and Content-Aware Fill match texture variation as well as color, and select a best-matching detail at the final step to reduce texture washout. Reconstruction takes more time and working memory.
- Healing Brush and Content-Aware Fill initialize missing areas from the boundary inward before iterative refinement, improving continuation of thin structures in tested cases.
- Healing Brush and Content-Aware Fill selectively blend compatible smooth details to reduce patch-like seams, while retaining best-donor reconstruction for sharp details and fine texture.
- Healing Brush and Content-Aware Fill retain more contrast when refining across resolutions by taking fresh source detail instead of upscaling an averaged repair. Smooth-noise repairs can still lose contrast.
- External FX working files are disposable cache: inactive copies expire after 24 hours without use; active sessions and the VS Code profile are preserved.
- VS Code highlights FX parameter types, modifiers, names, values, ranges and enum options alongside directives, and validates defaults, linked controls, groups, conditions and rename aliases.

### Fixed

- Blur Brush's gradient icon renders through Unity 6.0-compatible UI Toolkit APIs.
- Corrected parameter migration directives in Color Filter and Negative presets.
- Agent inspection reports bound TIFF paths, group transforms and original versus imported File dimensions. Failed batches release temporary documents, self-referencing TIFF inputs are rejected, and malformed headless operation lists no longer pass silently. Documentation now distinguishes saved files, headless candidates and unsaved Assistant edits, including save-failure recovery limits.
- Healing strokes are no longer discarded by unrelated document notifications or released-button movement arriving before PointerUp.
- Full-perimeter Tiled healing moves the working-region cut away from heavily painted seams, keeping opposing edges together during reconstruction.
- The tool settings bar always reserves one row, including for tools without settings; additional rows wrap over the preview without shifting or resizing it. The guide creation strip follows the settings below the extra rows.
- VS Code no longer reports valid tooltips, defaultless parameters, catalog markers or compatible repeated declarations as errors. Updated bundled extensions are detected by their content, not only their version.

### Upgrade notes

- Existing polar-coordinate FX are not automatically migrated to the combined preset. Add Distortion/Polar Coordinates from the catalog and select the matching mode to use the new controls.
- External FX working files are temporary, not backups. Save code to apply it, then save the WhimTex document; inactive working files are removed after 24 hours.

## [0.11.3] - 2026-09-24

### Added

- FX stack context-menu actions to copy a block and paste it as an independent Shader FX or a reused Material reference.
- Drag FX by their full header to reorder them or move them onto another layer, with Undo/Redo support.
- Stepped parallax occlusion mode for Displacement Map, with configurable view direction and sampling quality.
- Color/Mask FX with selectable mask channels, a profile curve, inversion, positioning and channel or color-weighted application.
- Step FX can threshold each color channel independently or use RGBA color components as per-channel effect strengths.
- Outline layers can detect their contour from Alpha, Red, Green, Blue or Luminance; Alpha remains the default.
- Shader FX color defaults accept `#RRGGBB`/`#RRGGBBAA`, and gradient parameters can define two endpoint colors in HLSL.
- FX parameter help boxes, groups with optional header controls, hidden parameters and custom inline labels.
- `@formerlyserializedas` parameter aliases preserve compatible values when shader uniforms are renamed; float, bool and enum values share scalar storage.
- Open document-owned FX code in Unity's selected script editor or VS Code. The VS Code integration installs bundled directive highlighting, completion and validation in an isolated profile, supports Restricted Mode and requests Apply when the working file is saved.
- A Random button beside the Noise layer's Seed field.

### Changed

- Digital Glitch's gradient blend options use Overlay instead of Override.
- Built-in FX controls use compact groups, conditional rows and shorter labels; Pixelate exposes Quantization and One Bit through its Color group.
- Simplified arithmetic channel masks and toggle calculations in built-in FX without adding extra rendering passes.
- Refined FX header menus, spacing and parameter refresh scheduling; refactored external-code synchronization without changing its workflow.
- Updated EN/RU/ZH guides and authoring references for FX controls, external editing, gradient wrapping and preset export.

### Fixed

- FX dragging no longer remains attached to the cursor or keeps autoscrolling after release or cancellation.
- Randomizing a Noise seed always produces a value different from the current seed.
- Corrected the overloaded catalog-method lookup in the color-preset regression test.
- Updated FX clipboard regression checks for context-menu pasting without the removed toolbar button.

### Upgrade notes

- Saving the external FX working file applies code but does not save the TIFF document. Save the document in WhimTex separately, and reopen its code after a Unity script reload to reconnect external editing.
- To update an independent embedded preset to the new controls and shader code, add it again from the catalog. Project-linked HLSL presets update from their source files.

## [0.11.2] - 2026-09-23

### Added

- Sharpen layer and Blur brush, including tablet-pressure controls and sampling from the current layer, layers below or the full result.
- Shader FX presets for Step, Halftone, CRT, VHS, Chromatic Aberration, Digital Glitch, displacement-map distortion and Negative, plus an additional Spherize mode.
- Conditional FX parameters, canvas point controls, draggable/foldable effect stacks and an agent command for compiling FX and returning diagnostics.
- Clamp, Repeat and Mirror gradient wrapping, with expanded CMYK/RGB plate controls for Halftone.

### Changed

- Deterministic settled FX and processor results are reused during interactive previews; Sharpen uses its fast approximation only when a valid high-quality cached result is unavailable.
- Supported File-layer sources can reuse cached original-resolution pixel data instead of repeatedly decoding the source during rendering.

## [0.11.1] - 2026-09-22

### Added

- Source-resolution Drawing conversion for PNG, JPG/JPEG, EXR and TGA files, including a built-in cross-platform TGA decoder with RLE and common pixel formats.

### Fixed

- File-layer conversion and layer merges now read supported source files directly instead of using Unity's potentially compressed/import-limited texture.
- Opening supported ordinary image files as Drawing layers preserves the original dimensions.

## [0.11.0] - 2026-09-21

### Added

- Editable TIFF documents: one file stores the saved composite, layer model and Drawing pixels, while Unity imports it as a normal texture.
- Native Texture Importer settings for mipmaps, texture compression, platform overrides and sprite slicing.
- Auto, 8-bit and Float32 output precision.
- Lazy Drawing loading, reusable compressed blocks and portable Burst SHA-256 hashing to reduce document loading and saving work.
- Staged saves, integrity checks, interrupted-save recovery and safeguards against overwriting externally modified documents.
- TIFF authoring APIs for batch creation, headless live editing and Assistant editing in an open window, with inspection, comparison, validation and recovery commands.
- Package-owned reference TIFF fixtures and regression coverage for persistence, migration, Live Update and agent workflows.

### Changed

- TIFF is now the main document format. Legacy WhimTex `.asset` documents can be opened and migrated, but cannot be created or saved in place.
- TIFF output settings use Unity's standard Inspector instead of the legacy output-settings window.
- Live Update temporarily uses an uncompressed texture, enables Read/Write when needed and restores the imported texture when the session ends.
- Updated EN/RU/ZH documentation and READMEs for the TIFF workflow, migration, sprite import and Live Update; moved the VFX example into the layer guide.
- Development-only diagnostic logs are gated behind `WHIMTEX_DEBUG`.

### Fixed

- Linked Shader FX presets survive save/reopen, with embedded source retained as a fallback if the preset is unavailable.
- Live Update recovery and reload handling, test asset cleanup and document-path validation.
- Unity 6.0 compatibility for object identifiers, assembly discovery and package dependencies.
- Broken localized TIFF reference links in GitHub Pages.

### Upgrade notes

- To migrate an old document, use **Save As** in WhimTex or **Assets → WhimTex → Migrate Legacy .asset to TIFF…**. The original asset is preserved; existing material and File-layer references must be reassigned to the new TIFF where needed.
- Keep TIFF files together with their `.meta` files. Resaving a WhimTex TIFF in an external image editor may discard its editable layers.
- One TIFF Live Update session can run at a time. Default and Sprite imports are supported; Crunch and other texture types update on Save.
- Agent integrations should use the current TIFF command names documented in the [Agent API](https://dcfapixels.github.io/WhimTex/reference/agentapi/).

## [0.10.25] - 2026-09-18

### Added

- Linked Output images: document saves update an assigned PNG, TGA, JPG or EXR at canvas resolution while preserving its GUID, import settings, platform overrides and sprite references. Save As of an existing document disconnects the new copy's output link.
- Texture-only output, sRGB and Alpha Is Transparency controls, maximum output size, resize algorithms, advanced mipmap settings and manual/automatic BC compression.
- Resizable and collapsible output preview with checkerboard, channel and mip selection, dimensions and memory/file-size information.
- Output-settings validation, Revert with Undo, pending-change highlighting and regression tests.

### Changed

- Refined Output Settings layout, aligned fields, sprite pivot choices and explicit border controls.
- Output now sits beside canvas dimensions; Tiled is a compact text-sized footer toggle beside UV and Guides.
- Updated EN/RU/ZH saving, preview and tiling documentation.

## [0.10.24] - 2026-09-18

### Added

- Shared Output Settings window accessible from WhimTex and the saved asset Inspector: texture storage, sampling, mipmaps and sprite settings including pivot and 9-slice borders.
- Optional Unity 2D Sprite integration for Single/Multiple sprite editing. Slice data and generated sprites remain usable without the package; existing sprite references survive renaming, reordering and mode changes.
- Regression coverage for output formats, Live Update restoration, sprite slicing and settings-window lifecycle.

### Changed

- UV mesh fields also accept model assets and resolve the first available mesh in their hierarchy.
- Updated EN/RU/ZH saving and UV documentation.

## [0.10.23] - 2026-09-17

### Added

- `// @header(Name)` parameter headings for FX and HLSL brushes, preserved in preset and portable exports.
- Logical parameter sections in seven built-in FX presets.

### Changed

- Compact FX headers with an actions menu, fewer persistent help boxes and Shader Inputs nested under Code.
- Unified Normal Lighting and Bevel Emboss shading. Base Color alpha blends transparent lighting into a filled surface and defaults to zero in both presets.
- Updated EN/RU/ZH guides, AI authoring contracts and regression coverage.

## [0.10.22] - 2026-09-17

### Added

- SDF source offset with Transparent, Clamp, Repeat and Mirror boundaries, contour offset, independent Signed inside/outside distances and a cached Profile curve.
- Clipboard/API support, localized documentation and CPU/GPU regression tests for the new SDF controls.

### Changed

- Bevel Emboss now uses an ordinary height-map input on any layer and outputs Both, Highlight Only or Shadow Only on transparency for layer-based blending.
- Removed the special raw-distance channel between SDF layers and FX; effects remain independent plugins over the shared image/parameter contract.
- Older embedded Bevel Emboss effects must be replaced by adding the updated Lighting/Bevel Emboss preset.
- Extended SDF calculation domains above 64 million pixels report an error instead of silently cropping.

## [0.10.21] - 2026-09-17

### Added

- Copy as Portable clipboard JSON with hierarchy, transforms, FX values and internal layer references; unchanged URL-backed Drawing layers retain their source links.
- Empty Drawing/File placeholders with warnings for omitted image content, and File texture restoration by asset GUID and local ID.
- Bounded expansion of custom HLSL includes for portable sharing, preserving separate function definitions.
- Curve FX parameters with cached GPU lookup textures and linear, easeInOut, easeIn, easeOut and one defaults.
- Self/None defaults for texture parameters, Normal Lighting and SDF Bevel FX presets, and per-effect activity toggles.
- Canvas-pixel keyboard nudging with gradual repeat acceleration and separate canvas/layer-list keyboard context.

### Changed

- Updated built-in FX parameter controls, curve defaults and soft ranges.
- Layer settings sections retain their expanded state when switching layers.
- Updated EN/RU/ZH guides, clipboard schema and regression tests.

## [0.10.20] - 2026-09-17

### Added

- Hierarchical group transforms and multi-layer transforms with shared TRS, skew and perspective editing.
- Projective Transform2D FX parameters and layer-local coordinates for procedural shader shapes.
- Layer-backed texture parameters, including disabled Drawing/procedural sources and full-color groups, with dependency validation and cache integration.
- Float2, float3 and normal FX parameters, including an on-canvas normal direction handle with hemisphere switching.
- Regression coverage for group transforms, multi-layer editing, shader coordinates, texture sources and vector parameters.

### Changed

- Updated EN/RU/ZH guides and authoring contracts; removed the standalone gradient test window.
- Updated the heart clipboard example to the current gradient format.

## [0.10.19] - 2026-09-16

### Added

- Pixel Art/Pixelate FX preset with block pixelation, optional 4x4 block averaging, level count, gamma, one-bit two-color output and eight dither patterns evaluated on the block grid.
- Dither pattern and amount controls in Color/Posterize, replacing the on/off toggle, backed by a shared `Dither.cginc` include for every preset that exposes dithering.
- GPU regression coverage for all dither patterns of both presets, one-bit output and the halftone threshold edge case.

### Changed

- Halftone dithering clamps its level step, so white pixels no longer exceed the output range or produce a third color in one-bit mode; FX metadata rejects an explicit float default outside a hard range boundary.
- Posterize documents that had dithering enabled now use Bayer2 instead of hash noise; Hash moved to the end of the shared pattern list.
- Pixelation and dithering sections in the English, Russian and Chinese guides, with Russian guide ordering fixes for the brush panel and the gradient sections.

## [0.10.18] - 2026-09-16

### Added

- Color Balance, Color Filter, Levels, Posterize and Threshold FX presets with parameter tooltips and preserved source alpha.
- GPU regression coverage for the five color presets, including zero-width thresholds, dithering, black-point lift and finite output.

### Changed

- Color correction presets handle degenerate ranges and near-zero luminance safely. Posterize uses an integer count of output levels and stable per-pixel dithering; Levels supports luminance-preserving or independent RGB adjustment.

## [0.10.17] - 2026-09-16

### Added

- Double-precision TRS/projective layer transforms with corner distortion, skew and perspective gestures, matrix clipboard/API input, and canvas-space brush footprints.
- Perspective-aware procedural rendering, gradient handles and fill sampling; distorted gradients are baked for layered export.

## [0.10.16] - 2026-09-16

### Added

- Groups now support FX with automatic isolation, a read-only Compositing status in Properties, clipboard/live authoring and baked FX results in layered export.
- Independent soft HLSL float boundaries (`[min .. ~max]`, `[~min .. max]`, `[~min .. ~max]`) allow numeric entry and label dragging past selected slider limits in FX and brush controls; preset export preserves each boundary flag.
- Color/HSV FX preset with hue shift, saturation/value multipliers and amount, preserving source alpha and supporting HDR colors.

### Changed

- Streamlined agent instructions and organized architectural context and feature decisions in Context~/.

## [0.10.15] - 2026-09-16

### Added

- Color/Gradient Map FX preset with editable gradient, amount and reverse controls, preserving source alpha.
- FX gradient parameters with defaultless declarations, editable black-to-white initial gradients, cached HDR LUT sampling and independent serialized values.
- Inline `// tooltip` comments on HLSL parameter declarations supply per-control hover descriptions in FX and brush editors, preserved by preset export.

### Changed

- FX preset menus discover headers without loading ShaderFX assets, parsing parameters or hashing shader dependencies. Project headers survive script reloads; unchanged user presets reuse cached entries. Full loading and validation happen when an effect is selected.

## [0.10.14] - 2026-09-15

### Added

- Enum FX dropdowns, optional parameter defaults and linked controls sharing one shader variable; preset export preserves their current value.
- Normal Map/Normalize HLSL effect preset for RGB-encoded normal directions, preserving alpha.
- Bool FX parameters use editor toggles backed by float uniforms, including HLSL preset defaults and live API values.
- Chinese README with navigation matching the English and Russian versions.

### Changed

- Polished Russian user guides and synchronized the English and Chinese documentation.

## [0.10.13] - 2026-09-15

### Added

- Drag project HLSL effect presets onto a layer to append FX, or onto the preview/layer-list background to create a Shader Processor.

## [0.10.12] - 2026-09-15

### Added

- Project brush presets import as brush assets with square, dark-background stroke thumbnails and an Inspector preview, without changing the portable `.sebrush` format. Drag a preset into WhimTex to choose the brush.

## [0.10.11] - 2026-09-15

### Fixed

- Layer footer grouping and deletion accept dragged layers even when no layer is selected.

### Changed

- New Color Fill layers default to Unbounded tiling; existing layers keep their settings.

## [0.10.10] - 2026-09-15

### Added

- User gradient presets in the gradient editor, saved without names in the configured presets folder. Presets can be applied, copied and removed.
- Gradient Copy/Paste uses JSON, including HDR colors, alpha keys, interpolation and midpoints; pasted values have independent storage.

## [0.10.9] - 2026-09-15

### Fixed

- Corrected the FastNoiseLite source link in AI documentation so GitHub Pages validation and deployment succeed.

### Changed

- Clipboard paste failures, including layer/brush JSON validation, HLSL compilation and image downloads, now report full exceptions to Unity Console as well as showing a short notification.

## [0.10.8] - 2026-09-15

### Added

- FastNoiseLite is available automatically in HLSL effects and brush scripts, without a user include.

## [0.10.7] - 2026-09-15

### Added

- Standard (with an optional texture) and cached HLSL brush tip sources, with shared textured-tip controls.
- HLSL brush presets from project files and the user Brushes/HLSL folder; an inline code editor and preset export.
- Clipboard brush JSON for browser AI, including URL texture tips, a schema and example recipes.

## [0.10.6] - 2026-09-15

### Changed

- Dragged guides no longer snap to other parallel guides.
- Guides snap to intersections only when no parallel guide passes through the intersection.
- Canvas edge/center and selected-layer snapping remain available.

## [0.10.5] - 2026-09-15

### Added

- On-canvas gradient controls: transform handles, color keys, midpoint diamonds and direct color picking.
- Delete selected color keys with Delete or by dragging away from the gradient line.

### Changed

- Gradient position, size and rotation use the layer transform; separate Center and Radius settings and JSON options have been removed without migration.
- New Gradient and Noise layers default to Unbounded tiling.
- Selected gradient controls draw above other keys with a blue highlight.
- Updated EN/RU/ZH guides and clipboard schema/examples.

### Known Issues

- GPU regression testing detects a color mismatch at a Fixed gradient key boundary.

## [0.10.4] - 2026-09-15

### Added

- Custom HDR gradient editor with Classic, Linear, Perceptual and Fixed interpolation, smoothness, independent color/opacity keys, midpoints and independent copy/paste.
- Chinese user documentation and reciprocal EN/RU/ZH language navigation.
- Optional canvas filtering in clipboard JSON and expanded gradient authoring settings and schema.

### Changed

- Layers and brushes now use WhimTex gradients. SDF defaults to Linear interpolation and uses GPU gradient coloring.
- PSD export rasterizes unsupported gradient interpolation to preserve its appearance.
- Existing serialized Unity gradients are not automatically migrated to the new type; keep originals before resaving older documents or brush presets.

### Fixed

- SDF shader input binding when applying the new gradient lookup texture.
- Gradient field preview refresh and independent editing/copying behavior.

## [0.10.3] - 2026-09-14

### Added

- Linked-image clipboard example with a stone wall source and editable pixelation, posterization and Bayer dithering.

### Changed

- Clearer AI authoring entry points, direct paths to example recipes, and a common-mistakes checklist before the full JSON/HLSL specification.

### Fixed

- Centered pixel-block sampling and unbiased Bayer thresholds in the stone wall example; its Drawing layer uses Point filtering.
- Corrected rename compatibility notes and the minimum version for linked Drawing images; removed machine-specific paths from test guidance and preview outputs.

## [0.10.2] - 2026-09-14

### Fixed

- Corrected the agent-facing documentation, which still told an AI assistant that clipboard JSON cannot include an image. The README comment for AI assistants no longer asks for `self-contained` JSON, the schema is titled `clipboard layer JSON` instead of `procedural clipboard layers`, and the authoring contract states the linked Drawing layer (`"type": "drawing"` with `url`) next to procedural layers instead of presenting procedural layers as the only option.

## [0.10.1] - 2026-09-14

### Added

- Clipboard JSON can add a Drawing layer that downloads its image from a direct HTTP(S) link: `{"type": "drawing", "url": "https://…"}`. WhimTex confirms the hosts first, fetches every linked image before inserting anything, keeps each image at its source resolution and fits the layer transform to the canvas. The whole tree, images included, lands as a single Undo step, and nothing is pasted if a download fails.

## [0.10.0] - 2026-09-14

### Added

- Drop shadow around the canvas in the preview, offset slightly downward so the canvas reads as lifted. It is hidden in Tiled preview, where the canvas already fills the whole area.

### Changed

- Changed the package ID from `com.dcfa_pixels.sprite-editor` to `com.dcfapixels.whimtex`. Embedded installations keep working; update the dependency entry wherever the package is referenced by ID.
- Renamed the code identity from `DCFApixels.SpriteEditor` to `DCFApixels.WhimTex`: the namespace, the `DCFApixels.WhimTex`, `.Pipeline` and `.URP` assembly definitions with their `WHIMTEX_*` defines, and the `SpriteEditor*` types and files (`WhimTexApi`, `WhimTexBranding`, `WhimTexColorInputs`, `WhimTexCommands`, `WhimTexMaterials`, `WhimTexPsdExporter`, `WhimTexUI`, `WhimTexUserSettings`, `WhimTexUserSettingsWindow`).
- Renamed the UI Toolkit surface for the same reason: `sprite-editor-*` CSS classes and the workspace element names became `whimtex-*`, `SpriteEditorSplitView.uss` became `WhimTexSplitView.uss`, and the `SpriteEditorNormalizeOutput` shader pass tag became `WhimTexNormalizeOutput`. The USS cascade baseline was regenerated for the renamed selectors; that also absorbs the drift which had already been failing that check.
- Renamed the agent-facing surface to match: the `sprite_editor_*` commands became `whimtex_*`, the `sprite-editor-live` skill ID and its `Skills~/whimtex-live/` folder became `whimtex-live`, the preview output folder moved to `Temp/WhimTex/`, and the persisted preference keys moved from `DCFApixels.SpriteEditor.*` to `DCFApixels.WhimTex.*`. Existing preference values are not migrated, so those settings fall back to their defaults.
- Every document-persisted type carries `MovedFrom` markers for the old namespace and assembly, so documents and effects saved under `DCFApixels.SpriteEditor` keep their layers and effects without re-saving.
- Moved the default preset folder from `%LocalAppData%/DCFApixels/SpriteEditor/Presets` to `%LocalAppData%/DCFApixels/WhimTex/Presets`. While the new folder does not exist the old one stays in use, so brushes and effects saved before the rename remain in the selector; move those files to the new folder to complete the switch.

## [0.9.6] - 2026-09-14

### Added

- Paste procedural layers, groups and embedded HLSL effects from browser-generated JSON with Ctrl+V. Local targets are remapped; paste and optional canvas resizing share one Undo. Existing documents can accept or decline the supplied size.
- Discoverable AI authoring guide, clipboard JSON Schema and complete examples, linked visibly and in raw README comments.
- Paste PNG/JPEG images from direct HTTP(S) links as independent Drawing layers, preserving source resolution and fitting their transform to the canvas.
- Original Size button in the Transform toolbar for restoring one source pixel per canvas pixel.
- Clamp and Unbounded tiling modes, with procedural continuation for Noise, Gradient, Color Fill and Shape; existing serialized tiling values are preserved.

### Fixed

- Preview guides are preserved when the window rebuilds after a script reload, even when its runtime document reference needs rebinding.
- Drawing layers retain source resolution until their transform is applied, preventing premature loss of detail.

## [0.9.5] - 2026-09-13

### Added

- Mesh UV outlines and UV-island selection for painting textures on models.
- Content-Aware Fill with sampling controls, inner-border filling and selection inversion.
- Editable shape layers, per-corner rectangle rounding and elliptical selections.
- Canvas rotation, exact zoom and angle controls, guides, intersection snapping and a Guides visibility button in the preview footer.
- Automatic HLSL effect catalogs, editable Transform 2D shader parameters and distortion presets.
- Shader presets saved from the code editor, shared user/project preset libraries and project brush presets.
- White and blue noise in monochrome or color, directional 1D noise and a Make Seamless effect.
- Windows clipboard image paste, cross-window layer copying with Drawing content, and alpha-aware layer picking.
- Document-named tabs, new documents in adjacent tabs and live updates between linked compositors.
- Documentation screenshots covering brushes, Shader Processor, VFX, UV, agent generation and Live Update.

### Changed

- Unified Gaussian and Motion Blur under a Blur layer with a mode selector.
- Added outline offset and center fill, improved antialiased contours, and exposed canvas output filtering.
- Refined brush controls, the preview footer, user settings and the empty-document workflow; Live Quality now defaults to 100%.
- Added WhimTex manta branding, optional preview decoration and cached layer thumbnails.
- Separated persistent layer identity from its behaviour, with missing-behaviour replacement and matching-parameter recovery.

### Fixed

- Desktop eyedropper positioning and sampled-color consistency, and Drawing content preservation across script reloads.
- Render-target restoration, gradient performance and gradient-mode persistence.
- Disabled Shader Processor visibility, layer dragging and dropping into empty list space.
- Documentation screenshot URLs and GitHub Pages publication.

### Compatibility

- Documents created before the Layer/Behaviour redesign are incompatible with the current layer format. No automatic migration is provided; keep a backup and export important results before updating.

## [0.9.0] - 2026-09-11

### Changed

- Renamed the product to WhimTex across the editor window, menus, settings, messages, package display name, PSD application metadata and EN/RU documentation.
- Focused the introduction on quick texture touch-ups, VFX masks and small sprite workflows inside Unity.
- Added descriptive search metadata, language links and a sitemap to the documentation website.
- Preserved package, API, command, shader and preference identifiers and document compatibility.
- Renamed the GitHub repository to `DCFApixels/WhimTex` and updated installation, documentation and badge links. The documentation website now uses `/WhimTex/`.

## [0.8.0] - 2026-09-11

### Added

- Live agent editing of open compositor documents, including unsaved work, with named placeholder layers and preserved user changes to their names, visibility and placement.
- Generated Drawing layers, parameter-based layers, selected-region edits, trial previews and shared-context reservations for multiple results.
- Inline Shader FX and Shader Processor authoring through the live API, with editable parameters and shader diagnostics, without separate shader files.
- Temporary content locks for agent edits to existing layers, with manual cancellation and conflict protection.
- A compact layer GUID copy button with tooltip and confirmation, a portable live-editing skill, bilingual guides and regression checks.

### Changed

- Generated images retain their source resolution and fit the requested region through Transform.
- Selection-based generation supports strict masks or placement guides that allow details beyond the selection.
- Automatic document targeting falls back to the most recently focused WhimTex window when no window currently has focus.

## [0.7.11] - 2026-09-11

### Added

- Live texture output updates for saved compositor assets, with a compact record-style toggle and stable material references.
- A Brushes drawer with texture tips, opacity, flow, spacing, scatter distribution, size and angle variation, direction-based rotation, random tint, Random/Sobol sampling and probabilistic texture flips.
- Procedural Hardness/SDF Gradient modes and gradient-mapped textured SDF brushes, with a live stroke preview and manual preview scale.
- Per Stroke and Per Stamp blend application, including interaction between overlapping stamps within one stroke.
- Portable brush presets with embedded tip textures, a shared configurable preset folder and a Brushes subfolder.
- Agent API support, bilingual guides and opt-in regression checks for the new brush controls.

### Fixed

- Layer-list auto-scroll while dragging layers.
- Brush tip references now survive editor reloads, including texture subassets and preset-loaded tips.
- Textured brush stamps use explicit mesh attributes for reliable GPU vertex transport.

## [0.7.10] - 2026-09-10

### Changed

- Unified layer settings into Transform, Color & Blending, Properties and FX sections with compact headers and icons. Only Properties starts expanded; unavailable sections are greyed out.
- Assigning an HDR texture to a File layer automatically enables HDR color and blend ranges, while preserving subsequent manual changes and explicit API overrides.
- Layers and groups can be dragged by their name, opacity field or visibility icon. Vertical field gestures move layers, horizontal gestures select text, and focused text fields stay in editing mode.
- Name and opacity edits commit on Enter or focus loss; starting a layer drag discards unconfirmed input without toggling visibility.

## [0.7.9] - 2026-09-10

### Changed

- Post FX settings now open over the canvas without shifting or resizing the preview.
- The settings panel fits its contents and scrolls when the window is too small to show all controls.

## [0.7.8] - 2026-09-10

### Changed

- Reworked the English and Russian guides around artists' tasks, visual results and practical examples.
- Simplified both READMEs and removed implementation details from the user guides.
- Separated shader authoring instructions from effect usage and kept developer references out of guide search results.

## [0.7.7] - 2026-09-10

### Added

- A Just the Docs website with English and Russian workflow guides, cross-language page links, keyboard-accessible search, technical references and troubleshooting.
- GitHub Pages deployment with pinned theme dependencies and automated checks for navigation, generated links, fragment targets and English/Cyrillic search.
- A documentation URL in Package Manager and the theme's source acknowledgement and MIT license.

### Changed

- Shortened both READMEs to installation, quick start and a guide map; detailed controls and caveats now live in the documentation.
- Preserved existing API and rendering reference paths, and documented the current alpha-product Swizzle options in the HDR reference.

## [0.7.6] - 2026-09-10

### Added

- Motion Blur effect layer with Linear and Circular modes, distance/angle or arc/center controls, centered or directional trails, and Transparent/Clamp/Repeat/Mirror edges.
- Motion Blur Strength (0–400%): alpha-correct original/blur mixing below 100% and denser translucent trails above 100%, preserving trail length and RGB brightness; exposed in Properties and the agent API.
- Alpha-correct linear HDR GPU filtering, reduced interactive previews, shared effect/group caching, Properties controls, and complete Motion Blur agent API settings and discovery.

## [0.7.5] - 2026-09-10

### Added

- A page-plus Layers footer button creates an empty Drawing layer on click or a merged Drawing copy of dropped layers/groups, keeping the originals and using existing merge Undo behavior.
- Procedural Noise layers powered by FastNoiseLite HLSL v1.1.1: six algorithms, seeded fractals, cellular controls, domain warp, and color/data output. Parameters update GPU previews during numeric dragging without rebuilding controls; generation uses the requested resolution directly, with no new refinement stage.
- Noise layer creation, partial settings, inspection and enum/default discovery through the agent API.

### Changed

- Shortened creation-menu labels by removing the Layer suffix, except for Drawing Layer.

## [0.7.4] - 2026-09-10

### Added

- Up/Down arrow keys navigate visible layer rows with automatic scrolling, without intercepting field editing.
- Swizzle offers R * A, G * A and B * A on every layer and group, using original input alpha with agent API support and compatible serialized channel IDs.
- A single Assign Channels context command routes each layer's R * A into successive output channels: RGB for one to three selected layers (opaque alpha and upper-layer Add) or RGBA for four (Swizzle only), in top-to-bottom order with one Undo step; disabled above four selections.

## [0.7.3] - 2026-09-10

### Added

- Shader Processor layers apply embedded Shader FX, transforms and Swizzle to the lower composite, with alpha-correct effect opacity, group scope and agent layer-type support.
- Optional URP 17.x Post FX preview with Scene View, Game Camera and Volume Profile sources, a collapsible drawer, synthetic Solid/Alpha Height/Alpha Mask depth and optional zoom-linked distance.
- Shared background color in User Settings and the Post FX drawer, applied as an opaque bottom fill before processing while retaining original alpha for depth. Post FX does not alter source cameras, profiles, document pixels or exports.
- Post FX background mode selects Solid Color or a shader-generated Checkerboard using shared user colors and cell size, stable across Live Quality changes and independent of the original alpha-derived depth.
- Post FX uses an isolated opaque game-camera surface for Renderer Features, including Full Screen Pass and SSAO, with demand-driven Depth/Depth Normals/Color passes and alpha-relief world normals. Renderer Feature/material changes invalidate the preview; temporal AO filtering is disabled on the owned stack.

### Changed

- PSDs containing stack processors show a baked composite and preserve the original hierarchy in a hidden Source Layers folder.

### Fixed

- Scene View Post FX no longer inherits an editor-stage culling mask that excludes the isolated preview surface.

## [0.7.2] - 2026-09-10

### Added

- Transform move and resize gestures lightly snap to canvas edges at a zoom-independent screen distance; hold Ctrl to bypass snapping while preserving Shift constraints.
- Gaussian Blur effect layer with Previous/Specific layer or isolated group sources, a pixel radius, Transparent/Clamp/Repeat/Mirror edges, alpha-correct linear HDR filtering, Properties and agent API support.
- Adaptive reduced-resolution Gaussian preview while editing, followed by full-quality preview refinement; saving, rasterization and exports use the full-quality algorithm.
- Window-local, budgeted effect/source caching with alpha-only group storage, shared RGBA promotion, dependency invalidation and cached numeric-error masks. Derived textures never enter document serialization or Undo.

### Changed

- Preview cursors now match the active tool: outline-only Brush/Pencil, standard arrows for Fill/selection, a zoom cursor for Zoom and a hand for Transform or middle-button panning. Cursor changes remain local to the preview.
- Transform handles show scale, rotation or pivot-move cursors in their existing hit areas and retain the action cursor throughout a drag; the rest of the preview keeps the hand cursor.
- Pending preview requests are throttled rather than postponed by every settings change, allowing continuous slider previews.
- Normal Map settings now offer Simple/Advanced views, semantic sections, generation guidance and an indication of modified hidden settings, without changing render parameters or Undo.

### Fixed

- Layer table headers stay above the scrolling list and remain aligned when the scrollbar appears.
- Clipping-mask indicators now point downward toward the base layer.
- Replaced obsolete UI Toolkit event cancellation calls with propagation and focus handling for consumed editor gestures, commands and shortcuts.

## [0.7.1] - 2026-09-10

### Fixed

- Effect layers can process hidden layers and groups in Previous and Specific modes, including hidden effect chains. Group child visibility, opacity, clipping and cycle guards remain unchanged.

### Changed

- Refined the Polygonal Lasso icon with a wider solid contour and a compact loop and tail.

## [0.7.0] - 2026-09-10

### Added

- Normal Map targeted layer with GPU height/texture generation, multiscale detail controls, transparent-aware smoothing, derivative/edge modes, export-aware encoding and complete agent API settings.
- Rectangle Select and Polygonal Lasso tools with canvas-space coverage, add/subtract/intersect operations, alpha selection from layer thumbnails and tiled-canvas support.
- Selection-masked brush, pencil, eraser and fill; an internal HDR clipboard with active-layer/merged copy and undoable paste to a new Drawing layer.

## [0.6.5] - 2026-09-09

### Added

- Non-destructive clipping masks for all layer types and groups, with shared-base chains that preserve soft alpha and base opacity.
- Selection-wide Clipping Mask command, row markers and Alt-click toggling at sibling boundaries; participating groups are automatically isolated.
- Clipping support in effect inputs, Drawing conversion, merging, native PSD records and the agent API, with documentation and opt-in regression checks.

## [0.6.4] - 2026-09-09

### Fixed

- Close warnings now cover edited saved documents as well as temporary ones. The native Save choice opens Save As; cancellation keeps the window open.
- Disable Save for unchanged saved documents; replace the temporary-document banner with a warning symbol on Save As. Clamp committed Canvas dimensions to the supported range, starting at one pixel.
- Keep brush/pencil cursors visible in Preview margins and allow strokes to start there. Only the overlapping tip paints canvas pixels; preview overlays remain clipped to Preview.

### Added

- User Settings window in the WhimTex window menu, with persistent checkerboard colors and cell size (1–128 UI pixels, default 16), numeric-error highlight color, live preview updates and an appearance reset. These preferences do not affect documents, exports or Undo.
- Selection-wide layer context-menu commands, including ordered movement, group operations, duplication, conversion and separate Properties/FX windows. Batch conversion resolves all source pixels before replacing layers and supports a single Undo step.
- Per-layer and group Swizzle with channel selection, inversion and zero/one constants, available in Layer Settings, Properties and the agent API.
- Automatic isolation for swizzled Pass Through groups; identity restores pass-through rendering. Effect targets, rasterization and exports respect remapped alpha and color; PSD preserves original group children in a hidden folder beside the baked result.

## [0.6.3] - 2026-09-09

### Fixed

- Reset preview exposure to 0 EV when opening the window or reloading scripts; exposure is no longer restored by window serialization or Undo.
- Highlight nonzero preview exposure with an amber label and tinted input background.
- Remember the selected preview tool across window reopening and script reloads, independently of Undo and layer availability. Leaving Transform restores the previous tool instead of forcing Brush or No Tool.

### Added

- Temporary eyedropper with Alt-click/drag in Brush, Pencil and Fill. Samples the full-resolution composition, including HDR and alpha, without preview display effects or changes to tool selection and Undo.
- Pixel-aligned Pencil tool with Circle, Square and Diamond tips, shared paint/erase colors,
  RMB erasing, straight lines, an independent integer size and the `P` shortcut.
- Pencil strokes through the agent API, with the same HDR, symmetry and layer painting path.
- Pencil preview uses Point filtering and full canvas resolution, temporarily bypassing Live Quality without changing its saved preference.
- Cached pixel-boundary cursors for Circle and Diamond tips, with screen-size and complexity LOD; moving the cursor does not rebuild its outline.

## [0.6.2] - 2026-09-09

### Added

- Multi-selection opacity and blend editing from inline fields without clearing the selection; numeric opacity shortcuts also affect selected layers and groups.
- Preview navigation with any tool: middle-button drag pans and the mouse wheel zooms around the cursor without modifying document data.
- Merge selected layers and groups into a Drawing layer with `Ctrl+E`, or keep originals with `Ctrl+Alt+E`; includes full-resolution FX/transform baking and single-step Undo.
- Global HDR / Standard color-picker preference for tools, layer colors/gradients and Shader FX parameters.
- Linear HDR rendering with independent Color Range and Blend Range per layer, HDR color controls,
  and half-float saved Texture2D/EXR output. LDR exports clamp a separate copy.
- Drawing storage promotion, explicit undoable conversion to 8-bit, HDR-aware painting and floating-point fill.
- Group opacity, pass-through before/after interpolation and isolated group blending, including nested groups and PSD metadata.
- Preview-only exposure and cumulative numeric-error diagnostics with a bug toggle and small asynchronous GPU readback.
- Agent API range/group controls, storage inspection and explicit `compact` operation; opt-in HDR/group regression checks.

### Changed

- Align layer rows and column headers in a shared table layout, with a show-all visibility action and refined eye icons.
- Allow layer dragging from non-input row areas, including group foldouts; keep column positions stable during drag feedback.
- Compact the layer menu, polish header spacing and simplify the Layers panel padding.
- Group Color Range and Blend Range controls in a compact foldout with a shared range selector.
- `TextureCompositor.Compose()` returns linear RGBAHalf instead of RGBA32. Raw-pixel consumers must account for its format.
- SDF and Outline keep their bounded mask thresholds while producing floating-point color output.

### Fixed

- Standard picker mode now displays and paints bounded colors without overwriting their stored HDR intensity when switching modes.
- Limited excessive brush/fill intensity to half-float capacity while preserving linear RGB ratios, instead of replacing bright components with black.
- Removed repeated color-space conversion in brush and Shader FX uniforms, including previously applied effects.
- Preserved legacy Color Fill appearance while keeping its picker, API colors and PSD metadata consistent.
- Respected linear versus sRGB destination encoding when writing 8-bit pixels.
- Added opt-in color-pipeline regression checks with non-primary colors and serialization round-trips.

## [0.6.1] - 2026-09-09

### Added

- Layered PSD export with nested pass-through groups, Unicode names, visibility, opacity,
  blend-mode mapping and a merged RGBA image. Uses per-row RLE and bounded raster memory.
- Editable solid fills with masks, compatible gradient fills and Outline stroke effects on target-alpha snapshots.
  SDF, shader effects and incompatible procedural settings use raster fallbacks with conversion notes.
- Editor-side `WhimTexPsdExporter.Export` API, cancellable export and atomic destination replacement.
- Standalone PSD writer checks, an optional independent-reader check and opt-in Editor export smoke tests.

## [0.6.0] - 2026-09-09

### Added

- Tiled Preview fills the viewport with repeated copies of the composition. Brush and eraser
  footprints wrap across canvas edges and corners while preserving editable layer transforms.
- Rotatable Mirror symmetry with Continue/Clip edges, including agent API support.
- Opt-in regression checks for tiled painting, channel previews, painting parity, and targeted UI refreshes.

### Changed

- Display a single RGB channel in grayscale, optionally retaining alpha; display alpha alone as opaque grayscale.
- Keep editor previews on the GPU, reuse a tiled checkerboard texture, and avoid redundant effect-input uploads.
- Share stroke parameter handling and scope preview-header refreshes to the affected controls.
- Support dragging the brush Size label and exclude shared tool settings from Undo/Redo history.
- Reorganize the English and Russian READMEs and add a compact editor screenshot.

### Fixed

- Improve Undo lifecycle, unsaved-document protection, and transient-resource cleanup.
- Preserve the active render target when restoring Drawing surfaces.
- Update agent API and drawing-pattern smoke tests for the current integration.

## [0.5.9] - 2026-09-09

### Added

- Opt-in shared paint settings regression checks in `Tests~/PaintToolSettingsSmoke.cs`.

### Changed

- Open with No Tool selected. Keep unavailable tool icons dimmed but selectable.
- Store interactive brush, color and fill settings separately from layers in window/user preferences;
  preserve per-layer transforms and repeat/symmetry settings, and retain legacy layer/API brush fields.
- Keep tool controls retained across layer selection changes. Show the brush cursor on non-Drawing layers.
- Use native HelpBox styling for the Transform section, stretching its contents and X/Y fields to the right edge.
- Offer cancellable Keep Transform / Apply Transform conversion on brush or fill clicks on non-Drawing
  layers. Consume the triggering click without painting or filling; preserve conversion Undo/Redo.

### Fixed

- Preserve the previous tool settings row as an empty toolbar in No Tool mode, including its wrapped height.
- Keep Fit preview padding at 36 UI units for every tool, reserving room for the default
  rotation handle without changing image scale when selecting Transform. Leave manual zoom unchanged.

## [0.5.8] - 2026-09-09

### Added

- Zoom tool (magnifier, Z) with anchored click steps, Alt-click zoom-out, area framing,
  middle-button panning, scale readout, Fit and 100% controls. Keep view state separate from
  document transforms and preserve it when switching tools/layers.
- Opt-in viewport geometry regression checks in `Tests~/PreviewZoomSmoke.cs`.

### Fixed

- Clip preview images, repeat guides, transform handles and zoom selection to the canvas viewport.
  Avoid painting outside that viewport during captured drags and only draw visible checkerboard cells.

## [0.5.7] - 2026-09-09

### Added

- Fill tool (bucket icon, G) for Drawing layers: sample the current layer's stored pixels or the
  full-resolution visible composition, writing only to the active Drawing layer with one Undo step.
- Per-layer fill settings in the preview header: color tolerance (0–255), antialiasing and edge
  expansion (0–32 source pixels). Share foreground/background colors, X swap and the RGBA paint mask.
- Contiguous toggle (enabled by default): disable to fill all matching pixels, including disconnected
  regions, with either sample source. Preserve per-layer settings and skip the flood queue in global mode.
- Burst/native-buffer connected-region search and approximate distance-based edge coverage;
  opt-in flood-fill regression checks in `Tests~/FloodFillSmoke.cs`.
- Reset button next to Original Aspect in the Transform header, with Undo/Redo support.

### Changed

- Order preview tools as No Tool, Transform, Brush and Fill.
- Use an All Layers checkbox for fill sampling; default it off and Contiguous on for new Drawing layers.
- Align fill option labels consistently and leave enough room for the full Expand label.

## [0.5.6] - 2026-09-08

### Added

- Neutral No Tool mode (cursor icon, V): disable preview painting and tool overlays, including on layer changes.
- Compact left tool strip with vector brush/hand icons, active-tool highlighting and layer-aware availability.
- Brush shortcut B; keep Brush/Eraser together and move Transform activation from the header to the tool strip.
  Show brush or transform options in the header without rebuilding controls on tool changes.

### Changed

- Refine the brush icon with a tapered handle, distinct ferrule and curved teardrop bristles.

## [0.5.5] - 2026-09-08

### Added

- Per-Drawing-layer Radial start angle slider (0–360°), shared by mirrored repeats, Clip and preview guides;
  expose the angle through the agent API and align guides with pixel-space sectors on non-square canvases.
- Versioned agent JSON API and optional Unity Pipeline CLI commands: inspect, image import,
  validated edit batches, transforms, groups, Outline/SDF targets, Drawing strokes and PNG previews.
- Stable layer IDs and local batch aliases, mandatory revision checks for edits, dry-run validation,
  whole-batch Undo and explicit partial-save recovery. Never overwrite existing compositor/image assets.
- Repository agent instructions, API reference, JSON recipes and opt-in CLI smoke tests.

### Changed

- Unify Mirror and Repeat into mutually exclusive drawing pattern modes; prevent extra X/Y reflections
  in Radial and other repeats. Migrate legacy mirror-only settings without changing stored pixels.
- Move per-Drawing-layer symmetry and repeat controls to layer settings and Properties.
- Keep Live Quality always visible on the left of the Preview footer; leave brush controls in the header.
- Brighter pane headers and an 80% default Live Quality.
- Refresh drawing surfaces on Undo/Redo even without a WhimTex window open.
- Declare Unity's Newtonsoft Json dependency for strict JSON request parsing.

## [0.5.4] - 2026-09-08

### Added

- Number-row/numpad opacity shortcuts for the active non-group layer, with 0.6-second two-digit
  input, 0 = 100%, 00 = 0%, and a single Undo step per quick pair. Leave text entry and modified
  shortcuts alone; reset pending digits on focus/selection changes, clicks and other commands.
- Assign SDF/Outline targets by dropping layer handles, using the active layer of a multi-selection.
  Keep inspector selection stable during handle drags, automatically choose Specific input, and reject
  cyclic or cross-document targets. Support both embedded and standalone settings with Undo.
- Independent, persisted name counters for each layer type; preserve existing names and continue after
  matching numbered names. Use Layer for Drawing, and File/Color Fill/Gradient/Outline/SDF/Group for
  the other types, migrating longer name counters. Duplicates append `Copy n` to the full source name,
  using one shared copy counter.
- Fixed Layers and selected-layer settings headers with thin dividers; show Layer Settings when empty.

### Changed

- More saturated RGB channel buttons, matching neutral alpha styling, and recessed off states.

### Fixed

- Preserve pending opacity digits across UI Toolkit's additional character events, so quick
  two-digit input combines correctly instead of replacing the first digit.

## [0.5.3] - 2026-09-08

### Added

- RGBA channel buttons in the Preview footer, with independent channel display and an associated
  brush-color mask: disabled components paint as zero, A off makes painting a no-op, and erasing
  remains unchanged. Inspect alpha alone in grayscale or RGB without transparency. Reuse a GPU
  preview buffer without recomposing layers or CPU readback on toggles; leave Save/Export unfiltered.
- Muted pastel red, green and blue active states for the corresponding channel buttons, with
  subtle hover highlights and neutral off states. Keep the alpha button's existing appearance.

## [0.5.2] - 2026-09-08

### Fixed

- Default and reset layouts reserve 400 UI pixels for the right pane and give Preview the
  remaining width, instead of fixing Preview to a narrow 340-pixel strip. Keep the upper-right
  settings section at 320 pixels and preserve manually adjusted pane sizes across reopening.
- Explicit code-editor Undo/Redo shortcuts and command handling when WhimTex suppresses
  Unity shortcuts. Record draft edits once in Unity's Undo history, group continuous typing,
  separate navigation/paste/cut/replacement/newline actions, and restore caret/selection without
  rebuilding the field or compiling shaders. Keep parameter and Apply operations out of typing groups.

### Added

- Reset WhimTex Settings from Unity's window tab menu, with confirmation. Restore layout,
  selection, scroll/foldout/tool state in open WhimTex windows and remove the saved Live
  Quality preference without replacing documents, changing layer data or clearing Unity preferences.
- Duplicate a layer or nested group from its row menu, or drop selected layers onto the footer
  plus button to duplicate the selection in one Undo step. Select copies above the originals;
  clone drawing pixels and embedded Shader FX independently, remap copied effect targets,
  and retain Previous inputs explicitly when duplication changes their adjacency.
- Inline Shader FX in the selected layer's settings: create, edit code/parameters, reorder and
  remove effects without opening another window or saving a separate asset. Apply works before
  the first document save. Save embeds effects and shaders in the compositor; Save As clones them
  independently, while external reusable FX remain references. Preserve code fields on value edits.
- Shader FX assets with an HLSL `ApplyFX` function, live Float/Color/Vector/Texture2D parameters,
  input-texture sampling and preview/full-canvas dimensions. Apply explicitly compiles the draft,
  reports shader diagnostics and saves a hidden embedded shader; invalid drafts retain the last
  successful program. No shader generation or CPU readback in the per-effect render path.
- Standard `#include` and `#include_with_pragmas` support for Assets, Packages and paths relative
  to the FX asset. Nested includes use Unity's preprocessor; no custom import language.
- Mix Shader FX and existing Materials in one ordered modifier list, create FX from that list,
  and open selected modifiers in the Inspector. Retained UI Toolkit code and parameter fields;
  refresh dependent open compositor previews when FX parameters or applied code change.

## [0.5.1] - 2026-09-08

### Fixed

- Draw saved compositor output in the small root-asset icon in Project list/tree layouts,
  including one-column mode. Keep native grid previews and sub-asset icons unchanged;
  cache document lookups and invalidate them on saves/project changes without composing layers.

### Added

- Save / Save As now stores a full-resolution Texture2D and an Output Sprite inside the
  layer document. Promote the texture to the main asset for texture-field assignment and
  native Project thumbnails without a separate export. Output Sprite uses a centered pivot,
  full-rectangle geometry, and 100 pixels per unit.
- Preserve embedded output object identities on subsequent saves and canvas resizing;
  create independent outputs for Save As and recover output references after Undo.
- Resolve documents from their generated textures/sprites for double-click opening, the
  document field, and Assets/Open in WhimTex. Keep the layer-document Inspector button,
  add Save & Update Output, and render its preview from saved pixels without recompositing.
- Upgrade existing documents on explicit WhimTex Save only. Outputs reflect the last
  save; source texture changes and Undo/Redo require another save to update the baked result.

## [0.5.0] - 2026-09-08

### Added

- Independent layer Filter modes: Source (default), Point, Bilinear, and Trilinear in retained
  Transform settings and the Preview toolbar. Inherit assigned texture filtering without changing
  its importer; preserve the choice through Transform Reset, rasterization, and Undo/Redo.
- Source tiling inherits texture wrap modes per axis, including Clamp and MirrorOnce.
  Keep Clip as the default and distinct from Source Clamp's edge extension. Repeat/Mirror no longer
  force bilinear sampling; all tiling modes honor Filter and existing source mipmaps.

- Drag Texture2D assets from Project into the layer list to create File layers, including
  multi-texture drops, insertion between rows, and drops into groups. Fit original proportions,
  select the created layers, and undo the entire drop in one step without modifying source assets.
- Drop Project textures onto Preview to create File layers at the top of the root stack,
  independently of the active layer/group, and scroll Layers to the newly inserted layers.
- Automatically fit original proportions when assigning a texture to an empty File layer;
  preserve Transform when replacing an existing source.

- Original Aspect in layer Transform settings and the Preview Transform toolbar. Fit source
  proportions by shrinking one axis while preserving image center, pivot, rotation, flips,
  and tiling; account for canvas dimensions and support Undo/Redo without rebuilding fields.

- Layer multi-selection with Ctrl/Cmd-click and Shift ranges, with the last selected layer
  active for inspector/painting/transform tools. Group, delete, and drag selected layers together
  in tree order, treating selected groups and descendants as a single subtree.

- Save button for existing documents and Ctrl+S/Cmd+S, falling back to Save As for temporary
  documents. Commit focused fields, active strokes, and transforms before saving the document
  and its drawing textures, without saving unrelated project assets.

- Split the right pane into a retained selected-layer inspector above the layer list, with a
  draggable horizontal divider, remembered inspector height, and independent vertical scrolling.
  Reuse type-specific Edit controls and Outline/SDF target selection without rebuilding on value edits.

- Export menu with PNG, JPEG (white background), TGA, linear EXR, and native Texture2D assets.
  Texture assets are distinct from layer documents, with guarded replacement preserving references.

- Snap the Preview pivot to nine frame anchors within 10 UI pixels, independent of canvas
  resolution. Holding Ctrl disables snapping immediately, including while the mouse is stationary.

- Drag the gold pivot handle in Preview Transform mode without moving the image: compensate
  Position for the current rotation and nonuniform/negative scale. Supports Shift axis lock,
  Escape cancellation, and a single Undo step; pointer movement repaints only the overlay.

- Convert any layer to Drawing through its context menu: keep the editable Transform or bake
  it (including tiling) into full-resolution pixels and reset it. Preserve layer identity,
  blend/opacity/FX, and existing Drawing brush settings; group conversion warns about isolation
  and descendant targets. Record texture creation/deletion with the replacement for Undo/Redo.

- Per-layer Transform tiling: Clip (default), Repeat, and Mirror, with retained controls in
  the layer settings and Preview Transform toolbar. Shared by Preview and export.

- Preview Transform tool (T): retained move/resize/rotate frame, Shift constraints, Escape
  cancellation, and one Undo step per drag. Available for non-group layers without painting conflicts.

- Hold Shift during a brush/eraser stroke to lock its direction horizontally or vertically on
  the canvas. Shift-click connects the previous painted endpoint to the clicked point, including
  consecutive Shift-clicks, with the existing brush spacing, symmetry, repeat clipping, and Undo.

### Changed

- Move canvas dimensions into a persistent Canvas toolbar above Preview, separate from the
  selected drawing layer controls. Anchor the main divider to the right pane so resizing the
  window preserves the settings/layers width instead of the preview width.

- Restyle the Layers footer as a compact 26-pixel toolbar with contiguous flat icon buttons,
  hover/pressed feedback, and a thin top border.

- Use narrow, borderless vertical-ellipsis layer menus with hover highlighting. Move FX and
  Properties (formerly Edit) into the menu, with Properties last; each invocation creates a new window.

- Simplify the Layers heading and move Add/Group into a pinned footer with square plus/folder
  icon buttons and a selected-layer delete button. Footer actions remain visible while scrolling.

- Remove divider direction tooltips, show the selected layer name as a retained inspector
  heading, and add a noninteractive 3-pixel divider beneath the document header.

- Extend each divider's invisible hit area by 1 pixel on both sides without changing its
  3-pixel appearance or pane spacing.

- Synchronize pane offsets when divider thickness changes during a stylesheet reload, avoiding
  stale gaps that expose the window background beside the drag handle.

- Use the #383838 window background for the right pane in the dark theme and simple 3-pixel
  dark dividers without light outlines. Retain centered grips, blue hover highlights on the full divider,
  resize cursors, light-theme support, and the native split-view resizer.

- Remove duplicate inline controls from the embedded inspector; put Transform controls in a
  retained foldout, collapsed by default, shared with standalone Edit windows.

- Move the document field, New, and Save As into a full-width header above both panes, with
  Export immediately after Save As; remove the old Export PNG button from the settings panel.

- Move implementation files and the editor assembly definition into `src/`, preserving all
  existing Unity asset GUIDs. Keep package metadata and documentation at the repository root.

- Replace the Drawing layer's Paint button with Edit, opening retained numeric Transform
  settings. Selecting a Drawing layer still enables painting in Preview.

- Name new groups `Group n` using a separate serialized counter from `Layer n`, including
  nested groups and grouping an existing layer. Preserve existing names.
- Keep output fields, layer rows, and drawing controls alive during value changes and selection.
  Rebuild only the affected subtree when the document, visible layer structure, or bound layer
  instance changes. Repeat modes, gradient modes, and effect inputs toggle existing controls.
- Synchronize fields through shared value bindings: update only changed values without emitting
  change events, preserve active text/caret and pointer interactions, and reconcile on focus or
  capture release. External notifications are coalesced instead of scheduling full UI rebuilds.
- Refresh modifier items only when their source list or contents change, and handle layer dragging
  with a pointer manipulator that cleans up capture on cancellation and detachment.

### Fixed

- Output width and height commit typed values on Enter or focus loss, so temporarily clearing
  a dimension while typing does not shrink the document and preview to a one-pixel strip.
- Selecting an unselected layer while editing its name or opacity no longer detaches the field.
- Brush Step no longer rewrites and clamps its text during typing; the model remains clamped and
  the field is reconciled when editing ends.
- External changes no longer discard UI refreshes while a field is focused. Effect and modifier
  windows also synchronize directly after Undo/Redo.
- Preview errors reuse one HelpBox, and cancelled layer drops restore the row's original margin.

## [0.4.0] - 2026-09-08

### Changed

- Rebuilt every WhimTex window and its `TextureCompositor` custom inspector with UI Toolkit.
- Replaced the main window with a resizable two-pane layout, retained-mode preview, recursive layer
  tree, drawing toolbar, and UI Toolkit drag-and-drop while preserving the existing editing workflow.
- Preserved direct Preview painting, brush and eraser hotkeys, groups, effect targets, modifiers,
  layer selection, Undo/Redo, and saved-compositor reopening across the migration.
- The Drawing `Step` value can now be scrubbed by dragging its label horizontally.

### Performance

- Settings panels and layer rows now rebuild only when editor state changes instead of every GUI
  event, and the Preview caches its image layout so the checkerboard is not repainted unnecessarily.

### Fixed

- Numeric label scrubbing no longer loses pointer capture after its first value change.
- Text and numeric field editing is no longer interrupted by a delayed external refresh while the
  active UI Toolkit field has keyboard focus.
- Drawing symmetry and repetition guides are hidden immediately after selecting a non-Drawing layer,
  preventing stale guide geometry from appearing offset after the Preview layout changes.

## [0.3.2] - 2026-09-07

### Changed

- Replaced the layer-selection radio button with a color-highlighted selected row.
- A layer or group can now be selected by clicking its free row area without interfering with
  visibility toggles, drag handles, or other row controls.

## [0.3.1] - 2026-09-07

### Changed

- Parallelized exact Euclidean distance-transform rows and columns with Burst jobs.
- Run the two approximate distance fields concurrently and parallelized their initialization and
  signed-output passes.
- SDF two-color gradients and Outline output now write directly into the destination Texture2D
  native buffer, removing intermediate pixel arrays and redundant `SetPixelData` copies.
- Reuse the signed-distance output buffer as the distance-to-object workspace and skip clearing
  temporary arrays that are fully overwritten.

## [0.3.0] - 2026-09-07

### Added

- Added every blend mode exposed by DataMath `DMBlend`: None, Add, Subtract, Multiply, Divide,
  Screen, Overlay, Darken, Lighten, Dodge, Burn, Linear Dodge, Linear Burn, Linear Light,
  Linear Light Add/Sub, Vivid Light, Pin Light, Hard Mix, Hard Light, Soft Light, Difference,
  Exclusion, Negation, and Overwrite.

### Changed

- Standard blend modes now use source-over alpha composition, so their blend
  function affects only overlapping coverage and non-overlapping pixels remain visible.
- RGB blend functions run in an sRGB blend space even when the Unity project uses
  Linear color space.
- Existing serialized Normal, Multiply, and Overwrite mode values remain compatible.

## [0.2.9] - 2026-09-07

### Fixed

- Clip repetition mode now confines an entire continuous stroke to the cell or radial sector where
  it started instead of continuing after the cursor crosses into another repeated shape.

## [0.2.8] - 2026-09-07

### Fixed

- Undo and Redo keyboard shortcuts remain available while WhimTex suppresses other Unity
  shortcuts.

## [0.2.7] - 2026-09-07

### Fixed

- Painting inside an alternately mirrored repeat cell or radial sector now keeps the active brush
  copy under the cursor instead of reflecting the input a second time.

## [0.2.6] - 2026-09-07

### Fixed

- Drawing hotkeys no longer remain disabled after Unity leaves its global text-editing flag set
  while no IMGUI text field actually owns keyboard focus.

## [0.2.5] - 2026-09-07

### Fixed

- Unity global and contextual shortcuts are suspended while the WhimTex window has focus,
  preventing Unity commands such as Local/Global toggle from consuming Drawing hotkeys.

## [0.2.4] - 2026-09-07

### Added

- RMB temporarily erases a Drawing layer without changing the selected Brush/Eraser tool.
- Foreground/background brush colors with an `X` swap shortcut.

## [0.2.3] - 2026-09-07

### Added

- A persistent **Live Quality** slider controls painting-preview resolution from 12.5% to 100%.
- Setting Live Quality to 100% disables painting-preview downscaling.

## [0.2.2] - 2026-09-07

### Added

- Configurable Drawing brush stamp spacing from 1% to 400% of the brush diameter.

### Changed

- Live painting previews are throttled to 30 updates per second and rendered at a lower working
  resolution; the full-resolution preview is restored when the stroke ends.
- Brush stamps for a mouse segment and pattern repetitions are submitted in one GPU batch.
- Repeated-stamp deduplication now uses constant-time lookups instead of a quadratic scan.

## [0.2.1] - 2026-09-07

### Added

- Saved `TextureCompositor` assets can now be opened by double-clicking them in the Project window.
- The `TextureCompositor` Inspector now includes an **Open in WhimTex** button.

## [0.2.0] - 2026-09-07

### Added

- GPU-backed Drawing layers painted directly on the composite Preview.
- Brush color, size, hardness, eraser, and `[` / `]` size shortcuts.
- Live reflection across configurable horizontal and vertical axes.
- Horizontal, vertical, grid, and radial repetition up to 64 copies.
- Regular and alternating-mirror repeat modes.
- Continue and per-cell/per-sector Clip boundary modes.
- Drawing textures stored as sub-assets of saved `TextureCompositor` assets.

### Fixed

- Exact Euclidean EDT now keeps the correct parabola envelope on both sides of a shape, fixing
  missing Outline/SDF pixels next to Drawing layers and other inputs.

## [0.1.0] - 2026-09-07

### Added

- Layered texture composition with file, color fill, gradient, outline, and SDF layers.
- Nested, non-isolated groups with drag-and-drop reordering.
- Outline and SDF inputs targeting either the previous item or a selected layer/group.
- Exact Euclidean, approximate Euclidean, Manhattan, and Chebyshev distance algorithms.
- Normal, Multiply, and true RGBA Overwrite blend modes.
- Per-layer material modifiers and editable layer transforms.
- Resizable side-by-side preview and settings layout.
- Sequential document-local `Layer n` names.
- PNG export and reusable `TextureCompositor` assets.
