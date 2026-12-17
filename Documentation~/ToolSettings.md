# Tool preferences

Tool defaults are per-user editor preferences, not document content. Registration lives in
`WhimTexWindow.ToolPreferences.cs`; persistence and lifecycle belong to
`WhimTexUserSettings.ToolPreferenceSession` in `src/WhimTexUserSettings.Tools.cs`.

## Brush buttons

The primary and secondary brushes use the same paint codec in separate sections
(`paint` and `paintRight`). Each button also owns its preset path and snapshot.
The editor selection is local. Resolve the button once at pointer down and keep
its settings through release or cancellation. The mix belongs to the brush preset.
Palette colors and input smoothing belong to the button. Only Paint uses the
palette alpha. Stroke randomness stays on the drawing layer during a stroke,
so using a brush leaves the preset snapshot unchanged. If a referenced tip is
unavailable, restore the source or reset Tip before painting or saving.

Each button stores six optional mix pressure curves, Paint Reservoir and
Color Pickup settings with its mix. The Pressure switch gates all curves. The reservoir
starts at Initial Load for every stroke. Movement in brush diameters drives
refill toward a full brush and depletion in proportion to paint output.
Symmetry copies share one load update per logical stamp. When pressure or
load changes the balance of a round mix, each dab updates the local transition
to the dominant Blur or Smudge result. Fixed mixtures use one weight per stroke.
Remaining paint is transient and never changes the preset or the other button.

Color Pickup samples the same frozen image as Blur and Smudge. Each logical
dab updates a 16×16 premultiplied linear color buffer. Retention applies per
brush diameter. Refill dilutes carried pigment with fresh paint. Detail selects
between the full sample and its average without changing the stored image.
With Auto Clean off, only a committed stroke replaces that button's loaded color.
Clean, turning pickup off, replacing the tip or preset, and closing the editor
release the image. Presets and preferences contain settings and curves only.

On supported GPUs, one compute dispatch advances each point of the 16×16
sample through up to 32 dabs in order. Each step rounds to half precision.
Texture array slices hold the intermediate colors, with one mip generation
per batch when Detail needs it. Paint draws the batch together. Mix, Per Stamp
and pressure-controlled opacity still composite in order. The serial shader
handles devices without compute or half-float array support. The canvas,
settings preview and library use the same selection rule.

The settings panel shares `brushPreviewPressure` and `brushPreviewScale` across
both buttons. A private Drawing layer replays the sample with the canvas brush
commands. Each pass starts with fresh ink and the same background, then cancels
the stroke. A grid provides the sample for every retouch source mode. The panel
checks for changes every 75 ms while visible. Hiding it releases the drawing.
Large tips zoom out together with the path. The raster fits within 768 × 256.

The `brushLibrary` preference stores favorites and up to 12 recent choices across both
buttons. Saved brushes use the preset path and built-ins use `Built-in/<name>`.
Left and right clicks on a stroke assign that button and select it for editing.
Keyboard activation uses the current editing slot. One mouse icon can show both
assignments. Each assignment creates independent settings. Each button remembers the
SHA-256 digest of the selected file. Overwriting compares it with the current
file and offers Save As, Cancel or Overwrite on a conflict. WhimTex verifies
the approved digest again before replacing the file and keeping its backup. The two links above
the filters locate the corresponding preset and preserve the editing slot.
Only filters hiding the preset are cleared. Editing an assigned brush through
its row menu keeps any unsaved adjustments. Dynamic HLSL is compiled only on
selection. The library draws visible presets with the settings panel's stroke
renderer, white ink and a standard pressure ramp. A single job decodes one
tip in the background, then draws the stroke on the editor thread in slices
of about 2 ms. The budget is checked between input events. A single upload,
draw or shader initialization can take longer. Fast scrolling defers new work
for 90 ms. Recycling a row cancels unfinished work.

Each window retains up to 128 completed 192 × 64 RGBA previews (6 MiB of
pixel data) in least-recently-used order. Closing the drawer frees the scratch
layers and material. Closing the window or reloading scripts also frees the
cache. A confirmed move transfers the preview to the new file entry when its
size and modification time match. Changed or removed entries lose their images.

The library lists preset subfolders relative to the user Brushes directory and
project Assets. Click an ancestor in the path or drop onto it. The arrow and
mouse Back button go up one level. The window remembers scroll offsets per
folder and brush type, and briefly outlines the folder you left. Holding a drag
over a valid folder for 0.6 seconds opens it. Move again to go deeper. Preset links
navigate to the containing folder. Search, Favorites and Recent list matches
across folders. Folder rows have no preview textures.

Brush Library monitors personal files and empty subfolders with a file system
watcher and receives project preset changes from Unity's asset importer.
It batches notifications for 300 ms and checks the affected paths in the
background. Reopening the drawer shows cached rows immediately and checks
personal files in the background to recover missed notifications. The list keeps
unchanged visible previews and waits for a stroke, drag or rename to finish
before applying external changes. Use ↻ in the footer or Refresh in the menu
to rescan both sources and retry failed reads. Unchanged incremental imports
reuse cached entries. Recent reorders immediately on a successful assignment.
Renames update both mouse assignments, favorites,
recent entries and the open folder. When the file system reports deletion and
creation separately, the library matches only unique pairs in the same batch
using creation time plus size and modification time for files. If the match
is ambiguous, the previous assignments stay unchanged.

New files carry a GUID in the optional v2 settings field `presetId`. An
overwrite keeps the destination ID. The library stores a path and ID for
each assigned, favorite or recent preset. When a path disappears, a unique
matching ID can restore it across sessions or after a delayed move. For v2
files without IDs the library uses the SHA-256 digest of the compressed bytes
until the next save. Reading a library never rewrites the files. Identical
copies with a missing original need a manual selection.

Visible file rows share one background decode slot per library. Recycling a row
cancels the read. For tips over 256 px on either side the worker streams
scanlines and averages four samples per texel into a proportional copy up to
128 px across. The preview keeps the original RGBA32 or RGBAHalf format.
Selecting a brush always loads the full tip. The editor creates and releases
textures and renders the stroke. Round Smudge uses the same pixel transport
as the canvas. Round Blur samples a frozen Gaussian with the same mask and
strength per step. Other mixes use the stamp renderer. Colored stripes stand
in for the sample source, so the thumbnail is independent of the open document.

New Folder immediately creates the first available directory in the sequence
`New Folder`, `New Folder (2)`, `New Folder (3)` and selects its name in the row.
Enter or loss of focus applies a valid new name. Esc or an empty name keeps
the original directory. A collision on Enter leaves the field open for correction.
The brush library preference also tracks
folders created here and folders emptied by a move, so they remain available
as destinations. Creating a folder under All defaults to the user library.
Drops move presets and brush folders within one source, preserving both slots,
tip paths, snapshots, favorites and recent history. Project moves use
`AssetDatabase.MoveAsset`. Built-ins are copied to new presets. Package paths,
collisions, links and folders containing other file types are excluded from moves.

Row menus rename writable folders and presets using the same path checks as
dragging. The preset extension is retained. Built-in and package brush names
are local overrides keyed by the original preset ID. Reset Name clears the override.
Open in Explorer uses the physical folder or selects the preset file.
Delete Folder compares the paths, file sizes and timestamps throughout the
subtree before and after confirmation and cancels on a mismatch. Project
folders go to the system trash. Personal folders move to `Deleted Brushes~`
beside `Brushes`. Both active brushes keep their current settings and tip data.

The type filter uses the preset's saved `BrushMix.Recipe`. Combined actions match
`Mix` only. File types are read from the compressed settings in small batches
when needed and cached until the preset changes. Unreadable presets
remain visible under All Types. The type filter applies together with the source
and text search.

## Ownership and storage

- Each window keeps its own values and owned brush resources. Register each section with
  typed getters/setters, a fresh-default factory and optional normalization/codec.
- Reuse the existing Canvas PaintToolSettings, Tool and TransformReturnTool EditorPrefs
  keys. Other registered sections share the Canvas ToolSettings preference. Do not create
  a second brush, font, gradient or asset-reference preference system.
- Register actual user options only. Document dimensions, selected IDs, UV mesh/channel,
  transform values, crop frames, path vertices, masks, pointer capture, editing sessions,
  temporary FX tools and viewport positions remain outside preferences. Zoom/Transform/
  gradient handles edit document/view state and have no additional persistent defaults.
  Layer Select's threshold, comment author, pressure curve and guide radius/colors already
  belong to user settings and are reused unchanged.
- The Comment tool's status filter is shared; search text, author/date queries, list
  layout and comment drafts remain view/document-local rather than tool defaults.
- Brush parameters use their existing GUID/local-file-ID references. File presets and
  clipboard tips keep their existing path/cache identity. Serialized tool preferences strip
  runtime Unity object references; missing inputs retain identity for later restoration.
  No texture pixels, materials or compiled programs are stored in EditorPrefs.

## Changes and multiple windows

`BindCanvasSettingsRow` installs the common typed ChangeEvent observer in trickle-down.
After control callbacks finish, one deferred Editor callback captures the final values.
Actions outside those rows, subtype pickers and keyboard paths call `SaveToolPreferences`.
No polling, serialization or disk writes run on cursor motion or idle editor frames.
Unchanged values do not write. Dispose, beforeAssemblyReload and quitting flush pending
changes before releasing owned brush resources.

Snapshots use JSON field diffs against each window's last local baseline. A stale window
changes only the fields it edited, preserving newer unrelated fields from another window.
Arrays such as gradient stops/curves are single values rather than index-merged sequences.
The same-field conflict policy is last committed edit wins. On focus an idle window first
flushes its local edits, then imports newer shared values and refreshes its controls.
Active creation/painting gestures defer that refresh. Merely closing an unchanged stale
window never rewrites shared settings. Existing window values without a stored preference
seed the registry, so installing this path does not discard in-memory tool choices.
The remembered basic tool/Transform return choice is startup-only: another window's tool
choice does not switch an existing window or terminate its editing context on focus.

Reset clears the shared tool store and existing tool keys, cancels pending writes and
restores fresh defaults in open sessions. It never deletes presets or edits documents.
Malformed or unsupported sections fall back independently; valid other sections remain intact.
On load or focus refresh, the rejected section is immediately replaced with normalized defaults
in the current encoding. One warning describes that reset; later reads and unchanged closes
do not warn or rewrite it again. The replacement becomes the shared merge baseline.

## Verification

On supported hardware, `brush-color-pickup` compares the batched renderer
against the serial shader byte for byte. It covers the loaded color, canvas,
settings preview and catalog thumbnail. The test also times brush input and
uncached previews, with a separate measurement that waits for GPU completion.

`tool-preferences-v1` uses GUID-isolated EditorPrefs and unshown owned windows to check
close/recreate with exact snapshots of all 26 registered sections, cold session reads,
typed values, gradients/HDR/alpha, asset identity and missing external preset/cache inputs,
coalescing, nested multi-window merging, stale-close behavior, keyboard size changes,
session reset, malformed sections and exclusion of document/gesture state.
`user-settings-cleanup-v2` guards central registration and the common control observer.
The case does not restart the Editor. A real user-performed restart was separately
confirmed for [F26](../Context~/Backlog/TOOL_SETTINGS_PERSISTENCE.md#выполнено), with
restored windows checked against durable settings before running the cases again.
Physical pointer/tablet input, the Reset dialog and reload during active gestures
remain in [D02](../Context~/Backlog/VERIFICATION.md#настройки-инструментов-f26);
recreating a window is not presented as a real process restart.

Gradient settings retain colorMode, interpolation, huePath, chromaCorrection, smoothness,
wrapMode and technical colorSpace along with both automatic key tracks. Optional `customKeys`
and `customColorMode` retain all manual channel IDs and tangents independently
of the active interpolation. Invalid active or dormant curves are rejected before applying
the saved settings. Numeric enum values here belong
to Unity's settings encoding, not the public JSON gradient contract. Saved settings containing
retired gradient `mode` or Custom-key `link` fields are diagnosed before JsonUtility can
ignore them; that tool uses defaults and saves them in the current format immediately.
No migration or persistent marker groups are stored.

The `gradient` section also retains the creation tool's Mesh cell counts,
`meshRows` and `meshColumns` (default 2, normalized to 1–16), and its selected type.
These defaults affect the next created layer. The layer's Mesh control lattice,
node selection, handles and render caches are document or transient state and do
not enter tool preferences. Mesh payload validation belongs to the document/API
boundary, not the F26 preferences codec.
