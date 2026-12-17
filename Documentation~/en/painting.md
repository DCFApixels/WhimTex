---
title: "Brush, Pencil and Fill"
parent: "English"
nav_order: 4
lang: "en"
description: "Paint textures in Unity with WhimTex Brush, Pencil and Fill. Use textured brushes, gradients, scatter and presets for quick touch-ups and VFX masks."
permalink: "/en/painting/"
translations: "en/painting.md,ru/painting.md,zh/painting.md"
previous_page: "en/transform.md"
next_page: "en/selection.md"
---

# Brush, Pencil and Fill

Select a **Drawing** layer and paint directly on the canvas.
Choose **Brush** (`B`) for soft strokes or **Pencil** (`P`) for crisp pixels.
If you try to paint on another layer type, the editor offers to convert it first.

Brush and Pencil can paint beyond the original layer bounds and the canvas edges.
Move the layer to bring off-canvas strokes into view. **Tiling → Source** displays the
unbounded Drawing source. **Clip** hides pixels outside the original UV range.
A selection limits painting. Its mask is empty outside the canvas unless wrapping is enabled.

Select one Drawing layer and activate **Transform** to fit the handles around its painted
pixels, including off-canvas strokes. Drag a handle to edit the layer's Transform.
Erasing the outermost pixels brings the handles inward. An empty Drawing uses the original
frame. Fitting the handles preserves the drawing's UV coordinates and pivot.

A small cross marks the brush center when its outline becomes large relative to Canvas View.

Brush, Pencil, Smudge, Blur, Healing, fill and Clear Drawing Layer share the normal Undo/Redo sequence alongside parameter edits. Their pixel operations share the Paint Undo Steps limit. Their history
survives script recompilation, but is not included in saved TIFF documents or a new Unity session.
On supported devices, you can start the next stroke while the previous stroke's history finishes
in the background. Undo and saving may wait for pending strokes; a long series of heavy strokes can
also pause when the queue fills. Pixel precision and Undo order stay unchanged.
History continues processing when Canvas View is idle; no further stroke is needed to finish it.

If the GPU loses stroke data before Unity can read it, WhimTex reports which stroke was lost. Other documents can continue painting, saving and using Undo/Redo. To resume painting the affected Drawing layer, reopen a saved copy of its document.

The document's [Pixel Scale](preview.md#crop-extend-or-scale-the-canvas) multiplies brush sizes without changing their entered values or presets. Size 3 with Pixel Scale 2 paints at 6 canvas pixels. Changing the multiplier affects new strokes; existing painted pixels remain in their source texture until the image is scaled.

## Two brushes on one mouse

Press **B**. Use **LMB** or **RMB** in the header or **Brushes** to choose which brush to edit.
Drag with either mouse button to use its brush immediately. Left paints and right erases by default.
Each button remembers its color, tip, size, smoothing, pressure settings and preset between sessions.

Choose **Paint**, **Erase**, **Blur** or **Smudge** for a single action.
Choose **Mix** to open **Brushes** with a wet brush. Adjust the four amounts to combine actions.
Try **Paint 35%**, **Smudge 65%**, **Blur 15%** and **Erase 0%** to pull color into a stroke.
Raise **Erase** to let the layer below show through. Above 100% combined, the amounts act as relative weights.
At zero on all four sliders, the brush leaves no mark. **↺** in Mix resets just that button's mix.
The palette color’s alpha affects **Paint** only. **Erase** works even with a fully transparent color.

**Sample** picks the source for Blur, Smudge and Color Pickup. The striped preview shows how a stroke crosses colors.
Mixed brushes blend at each stamp. For a simple round Blur or Smudge, Opacity and Flow both affect each step.

Enable **Pressure** and open **Mix Pressure** in **Brushes**. Paint, Erase, Blur and Smudge each have a curve. The horizontal axis is pressure and the vertical axis is a fraction of the slider amount. To smudge lightly and lay down more paint as you press harder, lower the right endpoint of Smudge and keep Paint rising. Disable **Pressure → Flow** if you want full Flow at light pressure.

Enable **Paint Reservoir** in **Mix**. **Initial Load** sets the paint supply at the start of each stroke. **Refill** adds fresh brush color as you travel and **Depletion** uses up paint. Both rates follow distance in brush diameters. Try 100%, 0% and 60% respectively for a dry tail, or 0%, 50% and 0% for gradual buildup. Erase, Blur and Smudge keep working when the brush runs dry.
In round mixes, pressure and the remaining paint adjust the balance at each dab.

Enable **Color Pickup** in **Mix** with **Paint** above zero. The brush picks up the colors present at the start of the stroke. On transparent areas it keeps its loaded color. **Amount** mixes that color into Paint. **Retention** sets how much survives after moving one brush diameter. **Radius** ranges from the center to the full tip. **Detail** ranges from a single average color to a 16×16 sample. **Refill** gradually dilutes picked-up color with fresh paint.

In **Mix Pressure**, enable **Pickup** or **Retention** to control them with the pen. Turn **Auto Clean** off to carry color into the next stroke. **Loaded Color** shows the selected button’s sample. **Clean** clears only that button. Previews always start clean.

## Shape the stroke

| Control | What it changes |
| :--- | :--- |
| Size | Stroke width. You can drag the label or use `[` / `]`. |
| Hardness / Gradient | Next to Size in the Canvas View header. Drag Hardness or type a percentage; click the gradient strip to edit it. The arrow switches procedural brushes between Hardness and Gradient without losing either setting. |
| Opacity | Maximum strength of a whole stroke. Release and paint again to build another coat. |
| Flow | Strength of each brush stamp. Lower values let overlapping stamps build color gradually. |
| Pressure | Enables the Size, Opacity, Flow and mix pressure bindings configured in Brushes. A mouse supplies full input pressure. |

For example, **Opacity 40%** keeps one stroke at no more than 40%, even when you go
over it repeatedly. **Flow 10%** builds up gently as you draw, up to the Opacity limit.
These controls also work when erasing with Brush.

Inside a soft selection, repeated Brush or Pencil stamps preserve the selection's softness
within one stroke. Releasing and starting another stroke can build more coverage at that edge.
Finishing a stroke keeps the visible result, including its soft selection edge and protected channels.
WhimTex automatically accelerates stroke completion on compatible GPUs; other devices keep the same painting behavior.

Hardness keeps the center opaque and controls the soft edge of a procedural round tip.
At 100%, a pixel-sized antialiased edge keeps the circle smooth; Pencil remains pixel-sharp.

In **Brushes**, enable **Pressure → Size**, **Opacity** or **Flow** independently and edit
each response curve. Size changes the diameter; Flow changes stamp strength and accumulates;
Opacity limits coverage locally within the stroke, without fading paint already applied.
Only Flow is pressure-controlled by default. Curve input and output are 0–1; for a mouse,
the right endpoint applies. **WhimTex Settings → Tablet Input → Pressure Curve** adjusts
the global input response before these brush curves; it is not saved in brush presets.
The **↺** button to the right of the field restores the default pressure curve.

For a textured brush, enable **SDF** in **Brushes → Tip** to use the Gradient control.
Without SDF, the texture defines its own edge and this header block is inactive.
The same controls are also available in **Brushes → Tip** as **Mode**, **Hardness** and
**Gradient**. Changes in either place stay in sync.

Pencil has no hardness or spacing controls. Choose **Circle**, **Square** or **Diamond**
for its tip. Zoom in to see its exact pixel outline.

## Steady the path and protect channels

The shared controls in each tool's Canvas View header row apply to **Brush and Pencil**.
**Smoothing → None** follows the pointer directly (default). **Smooth** reduces small deviations;
**Stabilizer** lets the brush follow behind a rope. **Distance (px)** sets the filter distance or rope
length in canvas pixels: larger values steady the path more but add delay. Zoom does not change it.
The image itself is not blurred. Shift lines and snapped points stay exact.

**Finish Stroke** completes the delayed path at the pointer when you release; disable it to leave
the endpoint at the filtered position. **Smooth Pressure** filters pressure separately, even with
Smoothing set to None. It is disabled while the tool's **Pressure** option is off, retaining your
preference for when you turn Pressure back on. **Distance** appears only when path smoothing or
enabled pressure smoothing uses it. Pencil has no pressure dynamics.
Pressure is interpolated between pointer events at each stamp. Smooth Pressure uses recent
samples: distance-weighted smoothing, or a moving average with Stabilizer. A new stroke
starts a new history; completing its tail uses the final input pressure, including zero.

**Write R/G/B/A** allows changes only in enabled channels; disabled channels keep their previous values.
Turn off A to preserve transparency and fully transparent pixels while recoloring a shape;
erasing then cannot change transparency. Turn off G, B and A to edit a packed texture's red channel.
Protection also applies to **Fill and Healing Brush**.
The footer R/G/B/A buttons only change what you see, not what you paint.

Smoothing is remembered as an input preference. Write channels are included in brush presets.

## Customize the brush

Click the brush icon in the panel toolbar at the right edge of Canvas View to show **Brushes**.
If another tool is selected, its settings are disabled; click **Select Brush** at the right of the panel header to activate Brush.
Click the icon again to close the panel; opening another section closes the current one.

<a href="{{ '/Images/brush-settings.png' | relative_url }}"><img src="{{ '/Images/brush-settings.png' | relative_url }}" alt="WhimTex Brushes drawer with a neon red stroke, stamp controls, tint, blend mode and live brush preview" width="720"></a>

Tip and stamp settings are available here: **Size** is in **Tip**, and **Opacity / Flow**
are in **Color**. The Canvas View header provides shortcuts and the shared write-protection controls.

The sample paints on a separate Drawing layer using the same brush engine as the canvas.
Erase works on gray paint. Blur, Smudge and mixtures with either effect use a colored grid
for every sampling mode. Document selection, symmetry and layer FX stay out of the sample.
**Simulate Pressure** tapers the pressure at both ends using the tablet and brush curves.
Turn it off to see constant mouse input. Disabling **Pressure** on the brush disables this switch.
Large tips automatically zoom out. **Preview Scale (%)** adjusts the sample zoom only.

Use **↺** in the **Tip**, **Stamps** or **Color** header to reset that section,
preserving **Size, Hardness, Spacing, Opacity and Flow**. The Hardness/Gradient mode can still change.
Palette colors are not reset.

| Setting | What it changes |
| :--- | :--- |
| Spacing (%) | Distance between stamps relative to the current diameter after Pressure Size, at least 0.5 canvas pixels. 100% is one diameter; lower values make a continuous stroke, higher values leave separate marks. Size Jitter does not change the step. |
| Scatter | Random displacement around the stroke. 100% spreads centers by up to one brush diameter. |
| Scatter Bias | Negative values concentrate stamps near the stroke; positive values move them toward the outer edge of the scatter disk. **0** keeps the distribution uniform across its area. Available when Scatter is above zero; works with Random and Sobol. |
| Randomization | **Random** (default) gives ordinary random variation. **Sobol** distributes variation more evenly across stamps. Applies to Scatter, Size Jitter, Angle Jitter, Flip X/Y and Tint. |
| Size Jitter | Random variation around Size. 50% gives stamps from half to one-and-a-half times the chosen size. |
| Rotation | **Fixed** keeps the tip's original orientation. **Stroke Direction** turns it along the stroke, with its right-facing axis following movement. The first click uses your recent movement in Canvas View, lightly smoothed to reduce pointer jitter, then adjusts once as the stroke begins. A click without movement keeps its initial orientation. |
| Angle Offset (°) | Constant turn from −180° to 180°, added after Rotation. For example, 90° in Stroke Direction turns the tip across the stroke. Requires a texture tip. |
| Angle Jitter (°) | Random turn added after Rotation and Angle Offset. 0° adds no variation, 180° covers every direction. Requires a texture tip; a procedural brush is unchanged by rotation. |
| Flip X / Flip Y | Chance to mirror each texture stamp horizontally or vertically: **0** never, **0.5** roughly half, **1** always. Axes follow the tip's rotation. Requires a texture tip; each axis is sampled separately. |
| Texture | Drag in a texture to use its shape as a brush. Clear the field to return to the procedural brush. Size measures its longest side. |
| Tip Channel | Alpha uses transparency; Luminance uses white as ink; Inverted Luminance uses black as ink. Color keeps the tip's color, multiplied by the painting color. All modes respect the tip's alpha. |
| SDF | Treat the texture as a distance field and map it through Gradient. Use Alpha for a field in transparency, Luminance for a grayscale field, or Inverted Luminance when dark areas are inside. Color uses the alpha field while keeping the tip's RGB color. |
| Gradient (Canvas View header) | Left is the interior (**0**), right is the outer edge (**1**). Alpha keys control the edge and coverage; color keys multiply the brush color and Tint. Move alpha keys closer for a sharp edge or apart for softness. Shift the transition right to expand the shape, left to shrink it. |
| Tint | Different gradient color or alpha keys produce a random tint per stamp, multiplied by the palette color. Identical keys give a constant tint. The small ↺ button on the right resets to opaque white, which leaves the palette color unchanged. |
| Blend | How paint combines with existing pixels on the active layer. Independent of the layer's Blend setting; ignored when erasing. |
| Apply Blend | **Per Stroke** (default) applies Blend to the complete stroke. **Per Stamp** applies it to every stamp, including where stamps overlap within the same stroke. Opacity controls the whole result; Flow controls each stamp. With dense Spacing, Per Stamp can be slower. |

For scattered colored marks, increase Spacing and Scatter, add a little Size Jitter,
then add different colors to the Tint gradient. Start with white in the palette to see
the gradient's colors without an additional color tint.

These advanced settings belong to **Brush**, not Pencil or Fill.

For a procedural brush, the gradient runs from **0 at the circular tip's center** to **1 at its outer edge**.
Assigning a texture preserves the selected procedural brush mode.

For a textured SDF brush, enable **SDF** in Tip, choose the channel containing the distance field,
then edit **Gradient** in the Canvas View header while watching the sample. Start with white color keys to keep
the brush color, and use the alpha keys to shape the edge. You can add transparent bands
for hollow shapes or color bands for a multicolored tip. The field should use the 0–1 range,
with higher values inside (or choose Inverted Luminance). Keep SDF off for ordinary image
tips. Gradient is included when saving a brush preset.

### Scripted tips and brush JSON

In **Brushes → Tip → Source**, choose **Standard** or **HLSL**.
Standard is a round procedural brush when **Texture** is empty; assign an image to use a textured tip.
HLSL generates its tip with a script and uses the same Tip Channel, SDF/Gradient, rotation and flip controls as a textured Standard brush.
Choose **HLSL Presets** or open **Edit Code…**, edit the script and press **Apply**.
Declared settings use the same fields, groups and conditional visibility as FX, including gradients and curves.
The entry point selects **Static** (baked on Apply) or **Dynamic** (evaluated while painting).
**Tip Resolution** controls Static tip detail; **Size** controls the stamp size in both modes.
Dynamic tips can vary by stroke, stamp, accumulated path length or movement direction. **Seed** sets a stable
sequence, and **Reset Sequence** restarts it; the sample preview does not advance your strokes.
The code window can save an HLSL preset to the project or the user preset folder.
Files in the project and in the user folder's **Brushes/HLSL** subfolder appear in the menu.
The regular brush **Save As…** also keeps the HLSL code and settings. See the
[HLSL contract](../AI/BRUSHES.md#full-hlsl-specification) for signatures and context fields.

A browser AI can provide brush JSON: paste it with **Ctrl+V** outside a text field to
replace the current brush without changing layers. See the [brush contract and examples](../AI/BRUSHES.md).

### Brush presets

Project `.sebrush` files appear as brush assets with stroke thumbnails in the Project window.
Select one to see a larger preview in the Inspector. Drag the asset anywhere into WhimTex to choose the brush, or open **Brush Library**. Dropping a brush does not create a layer or switch tools.

Click the three strokes on the right edge of Canvas View or the preset name in **Brushes**.
In **Brush Library**, left-click a stroke or name to assign it to the left mouse button.
Right-click to assign it to the right button. Try left-clicking **Wet Paint** and right-clicking
**Soft Eraser**. The mouse icon beside the star shows the left button in blue and the right
button in orange. Both light up when you assign the same preset to both buttons.

Click a preset name above the filters to scroll to its row and briefly highlight it.
Only filters hiding that preset are cleared. Your editing selection stays the same.
Use **⋮** on the row to edit either assignment or assign a new preset and edit it.

- Choose **Built-in** for 11 starter brushes, **User** for your own library or **Project**
  for shared brushes. **All** shows all three sources.
- Open a folder to see its brushes and subfolders. Counts include matching brushes in all subfolders.
  Click a folder in the path above the list to jump to it. **…** reveals hidden levels.
  The arrow and the mouse Back button go up one level.
  The window remembers the scroll position for each folder and brush type.
  On return, the folder you left is briefly outlined.
- Click the folder with a plus sign to the left of **Save As…**, or right-click empty space
  in the list and select **New Folder**. The folder appears immediately with its name
  selected in the list. Type a name and press **Enter** or click elsewhere to apply it.
  Press **Esc** to keep the suggested name (**New Folder**, **New Folder (2)** and so on).
  At the root, **All** creates a user folder and **Project** creates one in **Assets**.
  Folders created here stay visible when empty. **Save As…** starts in the open subfolder.
- Choose **⋮ → Rename** on a brush or folder to edit its name in the list.
  Built-in and package brushes keep their original files and get a local display name.
  Choose **Reset Name** to restore the original. **Open in Explorer** opens the folder
  or selects the preset file on Windows.
- The library picks up external changes to personal brushes and folders, including empty
  folders. Project presets update after Unity imports them. Click **↻** at the bottom
  to rescan manually. Updates wait until you finish painting, dragging or renaming.
- If a preview fails, click **↻** to retry. **Unsupported v1** indicates an older preset format.
  If a custom tip is missing, restore it or reset **Tip** before painting or saving.
- **⋮ → Delete Folder…** shows the path and contents before you confirm.
  Personal folders move to `Deleted Brushes~` beside `Brushes`. Project folders go to
  the system trash. Folders containing unrelated files are protected.
- Drag a brush or folder onto a folder in the list or path. Hold it there for 0.6 seconds
  to open the folder, then move to a subfolder to go deeper. Release to drop.
  Moves stay within the same source. Dragging a built-in brush creates a copy.
  Package presets are read-only. Folders containing unrelated files cannot be moved.
- Search by brush or folder name across the selected source. Clear the search to return
  to the open folder. Favorites and recent brushes each use a flat list.
- Use **All Types** to filter by **Paint**, **Erase**, **Blur**, **Smudge** or **Mix**.
  A brush with several actions appears under **Mix**. Combine this filter with search,
  a source, **Favorites** or **Recent**.
- Click a star to add a brush to **Favorites**. **Recent** keeps the last 12 brushes you
  selected or saved. The latest choice moves to the top when you reopen the list.
- **Dynamic HLSL** brushes show a stroke in **Brushes** after selection.

**Save As…** saves a new preset. Open **⋮** to rescan the list (**Refresh**), open the
folder (**Open Brushes Folder**) or replace a file (**Overwrite Selected…**).
An asterisk next to the name in **Brushes** marks unsaved adjustments. Changes are not saved automatically.
If another editor or window changes the file, **Save As…** keeps both versions.
Choose **Cancel** to review the changes or **Overwrite** to replace the file.

Moving a preset while WhimTex is closed preserves both button assignments,
favorites and history when the library finds a unique match. A new file made
with **Save As…** gets its own ID. If several copies match, select the one you want.
The library unpacks brush tips in the background and draws visible strokes with the
same engine as the canvas. Blur, Smudge and their mixtures use wide color bands
and two faint horizontal lines to show how the brush changes edges.
Large tips use a smaller copy for the library thumbnail. Selecting a brush loads the full tip.
Fast scrolling pauses new previews. The window keeps up to 128 recent thumbnails
when you close the drawer. Moving or renaming an unchanged preset keeps its thumbnail.

Presets include Size, Hardness, procedural Mode, Gradient, Spacing, Opacity, Flow, texture tip, Stamps and Color
settings, including the mix and sample source. Your palette colors, Pencil/Fill settings and layer symmetry
stay unchanged. The preview updates when you select a preset.

In **Window tab ⋮ → User Settings… → Presets**, choose **Presets Folder** with **…**
or enter an absolute path. The folder setting is shared across projects on this computer
for your user account. **↺** restores the default location without deleting files.
The folder icon between **…** and **↺** opens this folder in your file manager.
If presets are missing after an update, select their existing folder here; the files are not
moved or deleted. Tool and Canvas View preferences may reset after updates.

Brushes are stored in its **Brushes** subfolder. A `.sebrush` contains settings and any
image/Static tip; a Dynamic tip keeps its code instead. Copy the preset to another computer's
Brushes folder without importing the original texture. Overwriting keeps the previous file as `.sebrush.bak`; to restore it, rename that
backup to a different name ending in `.sebrush`.

The library also finds `.sebrush` files anywhere in the project's **Assets** or installed
packages. Choose **⋮ → Save to Project…** in the library, or copy a preset into an Assets
folder to share it with the project. **User** and **Project** keep the two sources distinct;
subfolders are supported. Presets supplied by packages can be used, but save your changes
as a new user or project preset.

## Color and erasing


The first color swatch is the painting color; `X` swaps the two swatches.
Hold `Alt` in WhimTex to use the screen eyedropper; the outlined center pixel in its magnifier is the color you'll pick.
Click or drag with the left mouse button to pick, then release `Alt` to return to your tool.
You can sample across the screen, including other Unity windows and other applications. The eyedropper picks the visible color,
including Post FX, EV and the transparency checkerboard, rather than the original HDR value. Brush alpha stays unchanged.
Set **Erase** on either Brush button. With Pencil, the right mouse button always erases.

Brush and fill settings follow you between layers. [Symmetry](symmetry.md) is set separately for each Drawing layer.

## Draw straight lines

Click and begin dragging, then hold `Shift` to draw horizontally or vertically.
These directions follow the screen, even when the canvas view is rotated.
If the stroke starts snapped to a [guide](preview.md#guides), `Shift` follows that guide instead, at any angle and regardless of the pointer's distance from it.
To connect points, click the first point, then hold `Shift` and click the next one.
Repeat to draw a chain of straight segments.

## Blur Brush

Blur softens existing pixels, including pixels painted beyond the Drawing layer's Transform frame. **Current Layer** samples the image as it was at the start of the stroke; **Below Layers** and **All Layers** sample the selected composition at the corresponding canvas position, including when the Drawing layer is transformed. A selection limits the affected area, including soft selection edges. Disabled write channels retain their values. One stroke is one Undo step.

## Smudge Brush

Choose **Smudge** in Brush and drag to pull pixels along the stroke. A click alone leaves no mark. With a plain round tip, these controls shape the result.

- **Size / Hardness** set the diameter and edge softness; `[` / `]` change Size.
- **Mixing** balances stretching and color mixing. At 0%, details stretch without cumulative color blur. Higher values mix colors more; 100% uses only color mixing. The default is 25%.
- **Smudge** controls the amount of stretching and, when Mixing is enabled, how long the picked-up image is retained. At 100%, the carried patch stays unchanged; lower values gradually pick up the painted result.
- **Flow** controls the amount applied at each step. **Pressure** scales Flow with tablet pressure.
- **Current Layer** samples raw Drawing pixels. **Below Layers** includes the active layer and the visible layers below it in its group; **All Layers** samples the visible composition.

Only the active Drawing layer is changed, and the area selection limits deposits.
Other layer types offer conversion on click. Use an empty Drawing above the image
with Below Layers to keep the original intact. Sampled FX become pixels in the
stroke; painting back onto a layer with those FX can apply them again.

Each drag is one Undo step. **Tiled** wraps strokes across canvas edges.

## Healing Brush

Choose the bandage icon, paint over a scratch, small hole or seam, then release the
mouse button. The colored stroke marks the repair area; reconstruction runs after release.
Cover the entire defect with a little surrounding texture. The result is one Undo step.

The repair borrows similar colors and texture from the surrounding image, including fine detail.
It softens joins between smooth patches and tries alternative patches to reduce repetition.
It cannot recreate unique missing features: large shapes and interrupted lines may need touch-ups.
Wide repairs in smooth noise can lose contrast and leave a flatter-looking band; repeated details are still possible.
**Hardness** controls the blend at the stroke edge, not the sharpness of the recovered detail.

- **Size** sets the stroke diameter in canvas pixels; `[` / `]` also change it.
- **Hardness** sets the mask edge: low values blend the repair softly; high values give a firm edge.
- **Search** sets how far around the stroke to look for replacement details.
- **Current Layer** samples raw Drawing pixels before its FX. **Current & Below**
  samples the visible stack from the active layer down, within its group. This can
  paint onto an empty Drawing layer above the source. Sampled FX are baked into the
  repair, so an empty retouching layer is preferable to reapplying the same FX.
- **Fast / Balanced / High** trade calculation time for more matching iterations.
- **Transparent Only** fills empty pixels in the sampled image, leaving visible ones alone.

Only the active Drawing layer is changed. Other layer types offer conversion on click.
The canvas selection limits the repair; the search can use pixels outside the selection.
Press **Escape** or **Cancel** to discard the stroke or pending calculation. Changing
the document, selection or tool cancels pending work; wait for completion before saving.

Choose its color and opacity in **User Settings → Healing Brush → Stroke Color**.
This changes only the overlay, not mask strength or the repaired image. **Reset Canvas View Appearance** restores the default blue at 40% opacity.

The colored preview shows the painted mask, including its soft edge and selection. Painting
over it again does not increase coverage. In **Tiled** preview, draw on any copy: the mask
wraps across edges and corners, and the repair searches across those seams too.
For a stroke around all four sides, the search keeps opposing edges together. Some
patch transitions can still remain in ambiguous textures.
The round tip does not use brush presets, symmetry, pressure or Flow. Processing uses canvas
resolution but retains the Drawing texture's native dimensions. A stroke plus its search
area may cover at most 1 million pixels. Smaller strokes are more responsive; large
missing areas and unique details may need several attempts or manual touch-ups.

## Fill an area

Choose **Fill** (`G`) and click the area you want to color.
The bucket cursor's small arrowhead marks the exact click point; the bucket itself is offset to the lower right.

| Option | When to use it |
| :--- | :--- |
| All Layers | Follow outlines in the whole visible image while filling only the active Drawing layer. Leave off to use that layer alone. |
| Contiguous | Leave on to fill just the connected area you clicked. Turn off to replace matching colors throughout the layer. |
| Tolerance | Increase it to include more similar colors; reduce it if the fill spreads too far. |
| Antialias | Soften the filled edge. |
| Expand (px) | Extend the fill slightly under an outline to close thin gaps. |

Fill does not repeat through brush symmetry. To fill transformed copies outside the layer's
original area, first use **Convert to Drawing → Apply Transform**.

Use an [area selection](selection.md) to keep painting or filling inside a chosen shape.
