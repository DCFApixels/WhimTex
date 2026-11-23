---
title: "Layers and groups"
parent: "English"
has_children: true
nav_order: 2
lang: "en"
permalink: "/en/layers/"
translations: "en/layers.md,ru/layers.md,zh/layers.md"
previous_page: "en/getting-started.md"
next_page: "en/transform.md"
---

# Layers and groups

Build an image from separate layers so you can move or adjust each part independently.
The top of the list is the front of the image.

## Add a layer

Use **+** at the bottom of Layers to choose a type:

| Layer | Use it for |
| :--- | :--- |
| File | A Project texture or a linked image outside the project. |
| Drawing Layer | Painting, erasing and filling. |
| Color Fill | A solid color, UV coordinates or a geometric distance-field pattern. |
| Gradient | A smooth color transition, Freeform color points or an editable [Mesh](color.md#mesh-gradients). |
| Noise | A generated pattern. See [Noise](noise.md). |
| Shader | A procedural image from Shader Graph or WhimTex HLSL Code, with parameters in Properties. Switching modes retains both versions. See [Shader layer](shader-layer.md). |
| Shape | An editable rectangle, ellipse, polygon, star, line, arc or sector. |
| Vector | One editable figure with its own transform, nodes, curves, fill and stroke; compound contours can include holes. See [Vector paths](vector.md). |
| Boolean Group | Union, Subtract, Intersect and Xor use a common fill and stroke. Combine keeps separate figures with group or layer styling. See [Boolean figures](vector.md#combine-figures-without-merging-them). |
| Morph Group | Interpolates successive visible child layers using paired image landmarks or Bézier contours. |
| Text | Editable text using fonts installed in the operating system. |
| Outline | An editable border or filled silhouette. See [Outline and SDF](effects.md#outline-and-sdf). |
| SDF | An edge-distance gradient or numeric distance map. See [Outline and SDF](effects.md#outline-and-sdf). |

Outline and SDF offer experimental **Contour AA** in **Distance Algorithm**. It follows the current
raster threshold boundary with subpixel straight segments; expanded corners round and lost detail
is not restored. Compare it with the default **Round AA** on your source; improvement is not guaranteed.
See [Outline and SDF](effects.md#outline-and-sdf) for the shared controls and algorithm choices.

In **Round AA**, **Sharp AA**, **Bevel AA**, **Diamond AA**, **Square AA** and **MTSDF**,
adjusting SDF **Max Distance** or Outline width reuses the prepared field when available,
making repeated adjustments more responsive without changing the result. Changing the source
or boundary settings still requires a new calculation.

For experimental sharp-corner recovery, try **Corner Fit AA** or **Spring Simulation**.
Both compare proposed corners with the source pixels, limit sharp joins to confirmed corners and
retain the raw contour where the result is ambiguous. Spring first relaxes the contour with springs.
Use **Miter Limit** to bevel long confirmed joins. Neither mode guarantees recovery of lost detail;
SDF supports Gradient or Linear Data, and Round AA remains the default.

**RBF Dual Contouring** is a separate experimental choice in **Distance Algorithm** for SDF and
Outline. Compare it with **RBF Your SDF**: it uses the same fitted field but places contour vertices
using the field's boundary directions, which may preserve corners better. Sharp-corner recovery
is not guaranteed. **Corner Mode** and **Miter Limit** work as in RBF; **Contour Merge** does not apply.

You can also drag a Project texture onto Canvas View to add it at the top,
or drop it between rows to choose its position. A newly assigned image keeps its original proportions.
Assigning an HDR texture to a File layer sets **Color Range** and **Blend Range** to **HDR**.
You can change both afterwards in **Rendering**.

File sources can also come from the system file manager: drop an image onto **Source Texture**,
Canvas View or between layer rows. **Browse…** beside the source field opens the file picker.
External files stay linked by absolute path; they are not copied into Assets or embedded in the document.
PNG, JPEG, TGA, BMP, EXR and supported TIFF variants are decoded directly. TIFF requires little-endian,
straight RGBA, 8-bit or 32-bit float, with no compression or Deflate and no predictor. Other project
textures continue to use Unity importers. EXR and float TIFF retain HDR values. Missing or unsupported
sources show an error; choose a replacement through the same field. Changes to the source image
are picked up automatically, usually within a second.

File layers linked to another WhimTex document have a thin orange line along the left edge of their row.
Double-click its thumbnail or row background to open or focus that document without replacing the current one.

Effect layers also show thumbnails of their results. Animated Shader FX use still thumbnails.
All layer thumbnails use a 4×4 checkerboard behind transparent pixels, including the thumbnail shown while dragging.

A fully transparent layer shows a checkerboard with a bright red diagonal slash from bottom left to top right instead of its thumbnail.
The icon appears only when every pixel is confirmed to have zero alpha; until then, the regular thumbnail stays.
The check uses the layer's own content, including FX; zero Opacity or a hidden layer does not count as empty content.
Animated FX and unavailable inputs retain their regular icon when emptiness cannot be confirmed reliably.
Groups keep their foldout arrow and do not display the empty-content icon.

## Select and arrange

Click a row to select it. Hold `Ctrl` to select several layers or `Shift` to select a range.
The **last selected layer is active**: this is the layer you paint on and edit in Layer Settings.

Hold the left mouse button on an eye icon and sweep across other eyes to show or hide several rows.
The first eye sets the action for the whole gesture; crossing a row again does not reverse it.
Selection stays unchanged, and one Undo restores the whole pass. Groups keep their usual visibility behavior.
The visibility control fills its column to the header divider and the row edges. You cannot start dragging a layer there, but you can still drop layers there.

Drag a row or its name to move the selected layers; hold near the list's top or bottom edge to scroll.
Finish editing a name before dragging it.

During a drag, an outlined, tinted group header means the layer will go inside that group.
A thin line with a small dot at its start marks insertion before or after a row.

For an expanded group with children, use the middle or lower part of its header to drop inside; use the boundary after its last child to insert after the whole group.
For a collapsed or empty group, its centre accepts the layer inside and its bottom edge inserts after the group.
At the bottom of nested groups, move horizontally until the line's indent matches the parent level you want.
Drop into blank space below the list to append at the root level, including in an empty document.
The same indicators place textures from Project and layers copied from another WhimTex window.

Layer and group names appear as plain text. Double-click a name to edit it with the keyboard.
Press `Enter` or `Tab`, or leave the field, to confirm the name; `Escape` discards the edit.
Switching to another window also confirms the name and restores its plain-text display.
For a Shader layer in **Shader Graph** mode, double-click its thumbnail or row background to open the graph. An already open graph is brought to the front; double-clicking the name still edits its name.
**Opacity** controls how much the layer shows;
**Blend** controls how it combines with the image below. Changing either updates all selected layers.
As the list narrows, **Blend** hides first, then **Opacity**; each change applies to all rows and the column header, and widening restores them in reverse order.
A column hides if showing it would leave less than 96 pixels for the **Name** header or a name in any listed row, including rows inside expanded groups.
This depends on available space, not name length.

Drag horizontally across **Opacity** in a layer or group row to adjust it, or double-click to type an exact value.
The filled area is brighter than the empty area, and subtle inner outlines mark their edges. The field's overall brightness changes gently as you adjust it.
Press `Enter` or `Tab`, or leave the field, to confirm the typed value; `Escape` cancels the edit.

Use the eye to hide a layer. The eye in the column header reveals all layers.

Select several layers in **Layers**, then use **Transform (T)** to edit them together. The initial frame is axis-aligned and encloses only the selected layer frames; selected groups contribute their own frame, not their children's bounds. Move, rotate, scale, skew and perspective work relative to this shared frame. Selecting both a group and its child does not apply the transform twice. **Esc** cancels the current drag; Undo restores the entire operation. Per-layer toolbar settings are disabled during multi-transform.

## Edit layer settings

The selected layer's settings are divided into four foldouts:

- **Transform:** position, size, rotation and tiling.
- **Rendering:** Opacity, Blend Mode, color ranges and Mapping. Opacity and Blend Mode are also available in the Layers list. The Standard/HDR selector remains available in the header.
- **Properties (layer type):** settings specific to this layer, such as its source texture, effect target or drawing symmetry.
- **FX:** add and adjust shader effects.

Open the same settings in a separate window through **layer ⋮ → Properties**.
Sections that do not apply to the selected layer are greyed out.

## Add text

Choose the **Text** tool (the **T** icon). Click to create point text, or drag a rectangle
to create framed text. Type directly in Canvas View; `Enter` starts a new paragraph.
Click outside the editor, press `Ctrl+Enter`, or choose **Done** to finish. That click only
finishes editing: it does not create another layer. **Cancel** or `Esc` restores the text
from the start of the edit. Click existing text to edit it again, or use **Edit Text** in
the tool header. Hold `Ctrl` to start a new text layer rather than select existing text.

The Text tool header sets defaults for new text. It does not change existing layers.
Edit a layer's formatting in **Properties (Text)**; these changes do not affect the tool defaults.

You can also choose **+ → Text** and edit **Properties (Text)** in Layer Settings.
Use **Font** in the tool header or Layer Settings to search installed fonts and preview a sample.
The selected name and visible list entries preview their own fonts; unavailable fonts or names
with unsupported characters use the normal UI font. The tool selector has a fixed width.
No font asset needs to be imported into Project. **Refresh** rescans fonts.

The creation gesture determines the layout; the tool header has no Layout selector.
Frame Size, Wrapping, Overflow and Auto Size belong to the layer Properties, not the tool settings.
In Properties, **Layout → Point** has no frame and wraps only at explicit line breaks.
With the Text tool, each line is underlined instead of enclosed in a selection box.
The round handle on the first baseline follows left/center/right alignment; drag it to move
the text layout inside the layer, without changing the layer's Transform. Esc cancels
the move, and a completed drag is one Undo step. **Layout Offset (px)** sets this local
position before rasterization and is retained when switching between Point and Frame.
Empty lines have no underline; an empty first line still has its handle. Moving the layout
requires an available font. The general
Transform tool keeps its usual transform box.
**Layout → Frame** lays out text within **Frame Size (px)**. **Wrapping** can be **Manual** (line
breaks only), **Words**, or **Characters**; words longer than the frame still break to fit.
**Justify** is always available. It expands spacing between words on wrapped lines,
leaving each paragraph's last line left-aligned. Point text and Manual wrapping reset it
to left alignment without changing vertical alignment. The Text tool shows four corner handles,
four side handles and a central move handle. Corners change both frame dimensions; sides change
only width or height. Drag the center to move the frame. Text reflows live, without stretching
the glyphs or changing the layer Transform. Hold Shift for proportional corner resize or
axis-constrained movement; Ctrl during dragging bypasses guide snapping. Esc cancels the gesture.
Creation, movement and resizing place the layout before rasterization, avoiding extra filtering
from moving a finished Hinted AA image. An independently applied layer/group Transform can still soften it.
Enable **Auto Size** to fit the text into the frame. In Properties, **Size** shows **Min**
and **Max** side by side, in canvas pixels. The largest fitting whole-pixel size is used
within that range. **Overflow** controls text that does not fit: **None** (default) leaves it
visible outside the frame, **Clip** cuts it at the frame, and **Ellipsis** shortens the visible
text with «…». Ellipsis respects both width and height, without changing the source text.
If even one line or the ellipsis cannot fit, that part is not shown. Overflow also applies
when Auto Size reaches Min. Finish inline editing to see the final result.

**Style**, **Size**, **Alignment** and **Spacing Options (em)** apply to the whole block.
In the **Style** row, **B** and **I** toggle bold and italic independently;
**aa**, **AA** and small-capital buttons display Lowercase, Uppercase or Small Caps.
The **Alignment** row groups left, center, right and Justify with top, middle and bottom alignment.
Click the active button again to show the original casing. Source text is unchanged;
Small Caps uses uppercase glyphs at 75% size for originally lowercase letters, on the same baseline.
Spacing adds distance between **Character**s, **Word**s, **Line**s and **Paragraph**s.
Zero keeps the font's standard spacing; positive values increase it, negative values reduce it.
One em equals the current font size. Paragraph spacing applies only at explicit line breaks,
not automatic wrapping. All four values participate in wrapping and Auto Size.

**Horizontal Scale** changes character width without changing height: `1` keeps the original
width, `0.5` halves it, and `2` doubles it. Wrapping, Auto Size and Ellipsis use the new widths;
added em spacing remains unchanged. Expanded glyphs are rasterized at higher density so their
edges are not just enlarged from the original font bitmap; output texture limits still apply.

**Fill → Type** uses the same icon row as Shape and Vector: None, Solid, Linear, Radial, Angular and Square. Solid is a filled square; None is an outlined square with a diagonal. The selected icon is highlighted, and hovering shows its name. Colors use the shared gradient editor. **Scope → Text** spans the bounds of all visible letters;
**Character** repeats the same style inside each letter's own rectangle, excluding side spacing.
Choose **Gradient Handles** to edit it on the canvas. In Character scope, click a letter
away from the current handles to move the controls there; edits still affect every letter.
Anchors are relative to the selected scope, not the canvas. Moving/reflowing text moves its fill with it.
The edge modes below still control glyph smoothing; changing the palette does not soften the glyphs.
If the font is missing, the saved Character appearance remains visible, but its fill controls
require an installed font. Text scope can still recolor the saved mask.

Choose **Edge Mode** in **Properties (Text)**:

- **Hinted AA** (default) smooths edges and fits strokes to the pixel grid, helping small text stay readable. The letter shape can shift slightly.
- **Antialiased** smooths edges without grid-fitting the letter shapes.
- **Pixel** removes glyph antialiasing, snaps glyph placement and uses nearest sampling by default for pixel art.

Explicit filtering and FX can still soften Pixel text. For crisp pixel-art output, use integer
placement and scaling, and check the result at its final resolution.

**Color** includes alpha. Use **Transform**, **Rendering**
and **FX** to place and process the result. The inline editor shows plain text; finishing
returns to the rendered result with its wrapping, justification and effects.

TIFF and JSON retain the editable text, font name and a raster backup of its appearance,
not the font itself. If the font is missing, WhimTex shows a warning and keeps the saved
appearance. Choose an installed replacement to edit the text layout; Color, Transform
and FX remain available. Without a matching backup, the text is transparent until a font
is chosen. The backup is limited to 2048 pixels on its longest side and may be reduced
further to fit its storage budget.

Use **Convert to Vector** to edit the letters as curves; duplicate the Text first if
you will need to change the wording later. You can also place Text directly in a
Boolean Group to keep the wording editable while combining or cutting out its shapes.
Both use original font outlines and require an available supported font. See
[Text conversion and Boolean figures](vector.md#convert-text).

This version uses one font and style per layer, up to 8192 characters. Per-character
formatting and advanced text shaping are not provided.

## Morph between layers

Choose **Layers → + → Morph Group** and drag the source layers into it. The top enabled child is the first frame. Each following child is the next frame. Place a group of layers inside as one key to morph its combined image.

Choose **Raster** for images or **Vector** for Shape and Vector paths in **Layer Settings → Properties**. Click **Edit Morph**, select a transition and set **Duration (s)**. Each pair takes one second by default. The motion, blending and matching settings apply to the whole Raster group.

With **Edit Morph** open, select another Morph Group in **Layers** to edit it in the same window. Drag the dividers between A, B and Result to resize the columns. The horizontal divider sets the height of the settings area. Scroll over an image to zoom around the pointer, drag with the middle mouse button to pan, or double-click the middle button to fit the image again.

**Raster** uses Liao to match structures that move or change contrast. It first matches the overall shift and scale on each axis, then compares rotated patches to line up smaller details. When several details look alike, Liao favours motion shared by nearby details. A visible contour weakens the influence of matches on the opposite side. Where aligned details still disagree, Liao uses the local change in area and the image coverage there to decide whether to favour one source. This can reduce double outlines. Contrast in a distant part of the image no longer decides which source shows through. Guides can correct features that still land in different places. For a turning subject, leave the radius on Auto and place pairs on at least three spread-out features, such as both eyes and the nose. Their motion guides the initial turn and nearby details. In **Edit Morph**, compare the interpolated frame in **Result** beside A and B. With the timeline hidden, Result shows the midpoint of the selected transition.

Raster follows local contrast across both images. Distinct details can move in different directions with no control points. If a feature drifts or a repeating pattern matches the wrong copy, place one pair on that feature to correct the motion locally. Vector matches contours and interpolates their Bézier handles. When a pair needs raster rendering, the morph editor shows a notice. Use **Preview Midpoint** to inspect the transition on the canvas.

Enable **User Settings → Experimental → Show Timeline**. Scrub the canvas timeline to inspect the intermediate shape or press **Play**. The last key holds. Hiding a key skips it. Returning two keys to their original order restores their paired controls. Editing a source layer updates the morph.

### Draw a paired guide

Click a feature once in A and once in B for a single point pair. To follow an edge, draw its contour in A. A click places a corner. Drag as you place a knot to set its Bézier tangent. Start drawing in B to finish side A. You can also draw B first. Place as many knots as the outline in B needs, then press **Enter** or click **Finish Guide**. For example, a straight edge in A can use two knots while its curved counterpart in B uses five. **Esc** cancels an unfinished guide.

For a closed guide, click the first knot of A after placing at least three knots. Draw B and click its first knot, press **Enter** or click **Finish Guide**. Finishing closes B to match A. If the outlines run in opposite directions, use **Reverse Direction** on one side. Its first knot stays in place. The marks stay on their features and are renumbered in traversal order so the pairs line up along both contours.

Click either contour to select the whole guide. Both sides share the radius, boundary, foreground and local correction settings. Drag a knot or handle to adjust one side. Right-click a knot and choose **Make Smooth** to add Bézier handles or **Make Corner** to remove them. Double-click a contour to add a knot on that side only. To extend an open contour, choose **Continue Guide** on its endpoint, add knots on that side, then press **Enter** or click **Finish Guide**.

The two contours match by distance along their lengths. To match a detail more precisely, choose **Add Match Mark** there and click the corresponding detail on the other contour. For example, you can match a notch a quarter of the way along A to a notch halfway along B. Drag either mark along its contour to adjust the pair. Older individual segments keep their motion and remain separately editable. Double-clicking one of these segments still inserts a corresponding vertex on both images.

Select a numbered point or click a guide in either image to adjust its influence. Set **Radius (0 = Auto)** to a fraction of the shorter canvas side. For example, enter **0.1** for one tenth of that side. Both previews show the radius as a circle around the point or a band along the curve. Enter **0** to return to automatic sizing. Where two parts move independently, select their shared edge and enable **Boundary** to reduce motion smoothing across it. An orange outline identifies the marked guide.

Select a paired point or curve in **Edit Morph** to apply a local correction. **Local Choice** favors the better-supported source detail. **Match Tone** smooths a brightness or color seam in the blend. Width is measured against the shorter image dimension, Feather controls the falloff and Strength controls the amount. To move an object separately from its background, select its closed guide and enable **Foreground Contour**. You can also select a closed chain of older segments. Corrections apply to non-classic Raster interpolation. At the midpoint, drag the circle on **Result** to change Width or the diamond to change Feather.

### Adjust motion and blending

Expand **Motion** in **Edit Morph**. Under **Trajectory**, **Linear** moves details in a straight line. **Automatic Curve** bends their paths to help preserve size during a turn. Compare the two at the same timeline position, with or without guide pairs.

For a game sprite, select the Raster transition and click **Bake Morph Map…**. Assign frame A as a **Full Rect** sprite, then use a material with **WhimTex/Sprites/Baked Morph**. Assign the matching frame B and the exported EXR, and animate **Progress** from 0 to 1. Use two standalone images with the same canvas and no atlas packing. For opaque images touching the canvas edges, enable **Extend Opaque Frame Edges**. Each bake captures the selected trajectory and guide motion at document resolution. The shader crossfades the two warped images. Visibility masks, separate foreground layers and tone corrections are editor blending features. Details that appear from behind another surface can differ at intermediate times.

For mechanical parts, enable **Preserve Geometry**. Liao looks for nearby details that translate and rotate together, which helps panels keep their shape between keys. Guide pairs help distinguish parts that overlap or move far apart. The option works with either version of Liao.

If a background detail lines up in both keys but drifts in the middle, enable **Preserve Stationary Details** under **Motion**. This option is off by default. It works in Liao and Classic Liao with **Linear** or **Automatic Curve**. Where you draw a point pair or an edge guide, its motion takes priority. For an object sliding across a fixed background, place a point pair on the object and leave its radius on automatic. Where the keys confirm that motion, the outline keeps its thickness and background detail reappears as it is uncovered. For a turning object, select **Automatic Curve** and match two well-separated details on the object. The distance between them should stay the same in both images. The two ends of an edge guide can also define the turn.

Under **Motion → Blending**, **Visibility** is the default. It blends whole pixels and favours one key where a detail is occluded. Where nearby textures disagree about the match, its influence is weaker, which softens outlines on fur and other fine edges. The transition follows detail on both images. A sharp one-sided edge can keep a narrow fade, while matching strands of fur receive less correction. Choose **Crossfade** to blend the two images evenly over time along the same motion paths.

**Separate Tone** lets the lighting change gradually where both keys show similar texture. **Normalize Detail** also transitions the contrast of that texture. Both modes suppress narrow light and dark rims where a contour briefly favours one key. A wider area where that key covers the other can still retain its mask weight.

### Compare matching methods

In **Edit Morph → Experimental**, enable **Classic Liao** to see the earlier matching and blending at the same frame, with the same guides and trajectory. Clear it to return to the group’s chosen **Matching** and **Blending** settings. The section heading shows the active nonstandard mode even when collapsed. An unrecognized mode shows **Unknown** and its numeric value. Opening either section keeps the current selection.

With **Classic Liao** off, choose **Three Hypotheses** under **Matching** to check three candidate motions against finer detail. With **MARCO**, select a transition and click **Analyze Pair**. The local worker finds point pairs in the two displayed keys. Scrubbing and reopening use the saved matches. Run the analysis again after changing the images. Nearby hand-drawn guides take priority.

## Keep related parts in a group

Click **Folder** to create an empty group immediately before the active layer, at the same nesting level.
With no selection, it is added at the top. Selected layers stay where they are.
Drop layers onto **Folder** to create a group containing them, or drag them into an existing group.
Use the **+** menu for **Boolean Group** and **Morph Group**.
Use the group's arrow to expand or collapse it.

Ordinary groups start in **Pass Through**, so their layers can blend with layers outside the group.
Choose another blend mode to blend the group as one image. Group opacity fades the whole group.
Add **FX** to a group to process its combined image. FX automatically isolate a Pass Through group using Normal blending, so they do not affect the image outside it. Removing all FX restores Pass Through unless clipping or Mapping still requires isolation. **Properties → Compositing** shows the effective mode, read-only. Groups also have **Transform**: move, rotate, scale, skew or distort the group with perspective. Children keep local transforms relative to their group. The group frame represents its own transform, not the bounds of its children. Moving layers between groups or ungrouping preserves their canvas placement.

## Duplicate, merge or delete

Right-click a row or open **⋮** for actions on the selection.
**Duplicate** makes a copy you can edit separately. File layers still use the same source texture.

Duplicate, `Ctrl+C` / `Ctrl+V` and copies between windows append **Copy N** using the destination
document's shared counter, including children of copied groups. Each paste gets new numbers;
Undo/Redo restores the same names. JSON imports retain their supplied names.

| Footer icon | Click | Drop selected layers |
| :--- | :--- | :--- |
| **+** (type menu) | Choose a layer type. | Duplicate. |
| **Page +** (page with a plus) | Add a Drawing layer. | Make a merged Drawing copy. |
| **Folder** | Create an empty group at the selection. | Create a group containing the dropped layers. |
| **Trash** | Delete the selection. | Delete. |

See [merging and conversion](transform.md#merge-layers-or-convert-them-to-drawing)
when you want to paint on the combined result.

## Share layers

Drag one or more selected layers into another open WhimTex window to copy them. Drop outside the Layers list to insert at the top; inside the list, use the insertion indicator or drop onto a group to copy into it. Source layers and the clipboard stay unchanged. Groups and Drawing pixels are copied independently, and one Undo removes the transfer. Within the source window, dragging still moves layers.

Select layers and choose **Copy as JSON**. Send the text or a `.json` file; the recipient copies
its contents and presses **Ctrl+V**. Ordinary Ctrl+C is unchanged.

Copy uses FullOptimized: active settings and defaults remain, while inactive settings are omitted.
Disabled layers and FX stay in the tree. For Full or Compact, use the JSON option in **Export**.

Include source layers used by Target, FX textures and clipping masks. Drawing pixels are not
embedded: copying reports empty Drawing placeholders, even if the image originally came from a URL.
Use TIFF or cross-window dragging to preserve painted content. File layers reference project assets;
missing assets produce warnings and empty inputs until restored.

Custom FX source is retained. Includes are expanded where possible; unavailable dependencies may
leave an FX unable to compile on the receiving machine. Check the warnings and preview after importing.
See the [shared JSON format](../JSON_FORMAT.md) for technical details.

## Pattern fill

In **Color Fill**, choose **Mode → Pattern**. **Shape** offers Triangles, Squares,
Hexagons and Circles. Circles use **Square** or **Dense** packing; Dense offsets
alternate rows and reduces their spacing. The field is calculated directly from
the geometry, including distances in gaps, without a separate SDF layer.

- **Size (px)** sets the X/Y grid scale before transforms. The chain button links proportional changes; unlink it to edit each axis independently. Linking preserves the current proportions. **Offset (px)** and **Rotation** move the pattern.
- **Gap** shrinks each figure (0–0.99). **Roundness** rounds polygon corners inward; zero keeps sharp corners. Rounding opens gaps at shared vertices even when Gap is zero.
- **Bulge** rounds the interior distance profile without moving the contour. At zero the field is a geometric distance; nonzero values are an artistic remapping.
- **Distance** selects Signed, Inside, Outside or Center (absolute distance). **Distance Range** is measured in figure inradii. Signed maps the contour to the middle of the gradient.
- **Inverted**, **Profile** and **Gradient** control the final colors and alpha.
- **Cell Color** adds per-figure coloring: **Uniform** keeps the distance gradient, **Random** samples **Palette** using **Seed**, and **Pattern** alternates two colors for squares/triangles or three for hexagons. Circles follow their packing grid.
- **Variation** controls Random's palette range: zero uses the midpoint, one uses the whole gradient. Use a Fixed palette for discrete colors. **Color Blend → Multiply** keeps the distance shading; **Replace RGB** gives flat cell colors. Both preserve the distance gradient's alpha and ignore palette alpha. Gaps use the nearest figure's color.
- Colors follow the figures through offset and rotation. With Seamless, Random repeats across the canvas and Pattern fits cell counts to its color cycle (even counts for checkerboards, multiples of three horizontally for hexagons/dense circles).

**Seamless** fits whole rectangular repeats to the canvas, including complete pairs of
staggered rows. The combined layer/group rotation snaps to quarter turns; scale is fitted
independently on each axis. Shear and perspective are replaced by an axis-aligned fit
at the canvas center. The requested settings remain stored; the inspector shows the fitted
grid after rendering. Switching Seamless off restores free transforms.
Polygons can stretch slightly; circles stay circular and may leave extra space on one axis.
Seamless takes precedence over layer tiling. It guarantees the generated pattern's periodicity,
not arbitrary FX applied afterwards or other layers in the composite.

## Draw a shape

Choose **Shape** (`U`), pick a shape in the Canvas View header, then drag to create it.
New layers are named after the figure, such as **Rectangle 1**, **Line 2**, or **Star 3**, with one shared numbering sequence for all shapes.
Each drag adds a separate Shape layer, including in an empty document.
Hold `Shift` for equal proportions or a line angle in 45° steps; `Ctrl` bypasses guide snapping.
Press `Escape` before releasing to cancel.

Use **Transform** to move, resize or rotate an existing figure. In **Properties (Shape)**,
change its type, colors, polygon sides or star points and inner radius.

Type selectors for Fill and Stroke use the same icon row as Gradient layers. Solid is a filled square; None is an outlined square with a diagonal. The selected type is highlighted, and hovering shows its name.

Enable **Fill**, then choose **Type**: Solid for one color, or Linear, Radial, Angular or Square for a gradient. None leaves the body empty. Click **Gradient**
to edit its colors and transparency; adjust Start/End or Center and the radius/direction
point to place it. Turning Fill off hides these controls and keeps your settings.
See [fill controls](vector.md#fill-and-stroke) for the shapes of each gradient and
Angular's counterclockwise direction and seam.

**Stroke → Type** offers the same solid and gradient choices with its own palette,
points and angular Repetitions. None or turning Stroke off preserves those settings.
With **Gradient Handles**, choose Fill or Stroke when both gradients are active;
dragging the selected gradient's points keeps the figure in place.

- **Corners (%)** shows a shape diagram with amount fields at the corners. Zero keeps a sharp corner.
  The icon beside each field selects **Round** or **Bevel**. For polygons with more than eight vertices, click a vertex on the diagram to edit it.
  Rectangle has four independent corners, each up to 100% of the shorter side when its neighbours leave enough room.
  Polygon has one setting per vertex; Star and Sector have separate Outer and Inner groups.
  For Sector, Inner controls the center corner and Outer controls both joins to the arc.
  The chain button scales rectangle/polygon amounts proportionally, without linking styles.
  Growing an independent corner reduces adjacent sizes when they no longer fit. Reducing it later does not restore them.
  Linked edits and geometry changes reduce sizes proportionally to fit the available edges.
- **Stroke Position** chooses Inside, Center or Outside. Stroke width is in canvas pixels and stays fixed when resizing.
  Inside/Outside offsets the trajectory before adding dashes and caps, keeping dots and round ends whole.
  Narrow insets may split or disappear; dash placement follows the shifted path. See [stroke alignment](vector.md#fill-and-stroke).
- The stroke **Join** icons choose Miter, Round or Bevel; **Miter Limit** cuts off long Miter points.
  The stroke **Cap** icons choose Butt, Round or Square for dash ends. These controls are independent of the body's corners and Line Caps.
- **Line Caps** chooses Butt, Round or Square for Line and Arc. Transform controls Line's length and thickness.
  Round/Square caps extend beyond the endpoints.
- **Thickness (px)** sets Arc's body thickness; Transform controls its centerline ellipse.
  **Fill** colors the body, and **Stroke** adds an independent outline, including around the ends.
  **Stroke Width** and **Stroke Position** control that outline, not the body's thickness.
- **Start Angle** and **Sweep Angle** set Arc/Sector's range: zero degrees points right, increasing angles turn counterclockwise.
  Sweep 0 is empty; 360 produces a full ring or ellipse.

For a dashed outline, use **Dashes** presets or enter alternating dash/gap lengths in
**Pattern (× Width)**: `2 1` means a dash twice the stroke width and a gap once that width.
An empty field gives a solid outline. The live preview reflects width, caps and **Dash Offset**;
press **Enter** or leave the field to apply, or **Escape** to cancel. Expand **Segments** to
edit **Dash**/**Gap** pairs. These are the same [dash controls as Vector](vector.md), including
positive multipliers up to 8192, at most 256 values and odd lists that repeat twice.
**Dash Offset** shifts the pattern in document pixels. Changing **Stroke Width** scales the
pattern; resizing Shape keeps the stroke width and dash lengths fixed. Vector scales both
with its layer. Round dot presets also select round stroke caps; Line Caps stay independent.

**Feather (px)** softens the contour without blurring the whole image. **Feather Position**
selects Inside, Outside or Centered; it also affects both edges of a hollow stroke.
The value is the total transition width in canvas pixels. Zero keeps the original edge.
Wide Inside/Centered feather can fade away thin strokes or small details; Outside expands into gaps.
**Edge Mode → Step** disables antialiasing and Feather for a hard pixel-art silhouette on the canvas grid,
even after moving or rotating the figure. Use opaque Fill/Stroke colors for binary source alpha;
color alpha, layer opacity, FX and later filtering can still soften the final image.
You can also create a centered shape through **+ → Shape**.
New Shape layers use **Tiling → Source**, which selects Unbounded, so Feather and outside strokes can
extend beyond the figure's frame. **Clip** cuts the result at that local frame,
including Feather, stroke ends and joins; it is separate from a layer clipping mask.
**Reset Transform** restores Source for every layer; explicitly selected modes stay selected when saving.

A Shape stays editable: it works with clipping masks, blending and FX, just like other layers.
For example, put a Gradient above it and enable the gradient's clipping mask to color the figure.
Convert it to Drawing only when you want to paint directly on it.

## Create textures for VFX

For sharp algorithms, SDF and Outline expose **Corner Mode**. **Guarded Sharp** checks endpoint ownership and, for MTSDF, texture interpolation. **Unrestricted** omits those checks. **Miter Limit** controls beveling in Guarded Sharp, except MTSDF. The default remains Unrestricted for comparison.

Sharp AA and MTSDF now try several sizes of straight-side support when recovering corners. Confirmed corners stay sharp; uncertain joins receive small smooth caps. Both Corner Modes retain this contour preparation. For the full quality prototype, choose **Guarded Sharp**. Very acute low-resolution tips can still round or change with Threshold; universal recovery is not guaranteed. The other experimental algorithms are unchanged.

Procedural layers are useful for energy rings, bursts and particle masks. In this example,
a bright rim is combined with fine radial streaks.

<a href="{{ '/Images/vfx-energy-ring.png' | relative_url }}"><img src="{{ '/Images/vfx-energy-ring.png' | relative_url }}" alt="A VFX energy-ring texture in WhimTex, with gradient and noise layers, a Shader and a circular gradient preview" width="720"></a>

Use a **Gradient** layer for the main silhouette, [Noise](noise.md) for surface detail and
[Shader FX](shader-fx.md) for distortion or finishing. Keep these in separate layers so that
changing the texture detail does not require rebuilding the shape. Adjust color keys and falloff
in the [gradient editor](color.md#edit-a-gradient), then check the result against the background
used by your particle effect.

## Repair a missing layer

A layer whose type is unavailable keeps its name, position, visibility and common settings.
A group also keeps its children. Select the row to see the warning in Layer Settings.

To recover the original layer, restore its package or script and reopen the original document before replacing it.

Choose **Replace with**, then click **Replace Behaviour**. **Transfer saved settings** copies
compatible settings from the previous layer type. The panel lists anything that cannot
be transferred; check the result before saving. Groups containing children can only be restored as groups.

You can still move, hide or remove the unavailable layer. It does not appear on the canvas until restored.

{: .warning }
**Replace Behaviour** substitutes a different type; settings that cannot be transferred may be lost when you save.
See [document protection](saving.md#protect-the-editable-document). For older unsupported formats, see [TIFF documents](tiff-format.md).
