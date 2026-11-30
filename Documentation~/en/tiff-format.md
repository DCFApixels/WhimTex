---
title: "TIFF document"
parent: "English"
nav_order: 13.1
lang: "en"
permalink: "/en/tiff-format/"
translations: "en/tiff-format.md,ru/tiff-format.md,zh/tiff-format.md"
previous_page: "en/saving.md"
next_page: "en/shortcuts.md"
---

# TIFF document

Save as TIFF when you need both an editable WhimTex document and a texture for Unity.
Double-click the same file to edit its layers; assign it to a material to use the saved image.
You do not need a separate export for either action.

## What the file contains

One `.tiff` contains the last saved composition, editable layers and FX, and Drawing pixels.
File layers still reference their source textures: keep those assets in the project.

**Precision** controls the saved image's 8-bit or Float32 precision. Mipmaps, compression,
sprite slicing and platform overrides are ordinary Unity import settings.
See [saving and texture settings](saving.md) for choosing them.

## Loading and saving

Documents with many layers and FX now open faster and allocate less managed memory.
Settings, links and support for earlier files are retained.

Long Shape dash patterns, Morph guides, brush parameters and document histories
also retain all values when saving and reopening. Existing geometry limits still
apply. Keep a **Save As** copy if you need to return to an older build.

Press **Ctrl+S** to update the document; **Save As** creates another TIFF. Unity normally
displays the last saved image. [Live Update](preview.md#see-your-paint-on-a-model) shows unsaved edits.

Large Drawing layers load as they are needed. Saving prepares and checks a temporary file
before replacing the previous TIFF. If the source changed externally, reopen it or use
**Save As** rather than overwriting a different revision.
For warnings about unread data or an interrupted save, see [document protection and recovery](saving.md#protect-the-editable-document).

## Compatibility

{: .warning }
Do not resave a WhimTex TIFF in another image editor: it may leave only the image and remove
the editable layers. Export a separate image for that workflow, and keep the original TIFF and its `.meta`.

The current v1 reader also opens TIFFs using the previous v1 model encoding. Opening
does not rewrite them; saving switches to the new encoding. Older builds without
that reader cannot reopen the editable model, so use **Save As** to keep a copy
when returning to an older build. Pre-v1 formats and `.asset` documents still
require a matching old WhimTex version and are not converted automatically.

Gradient, Shape, Group, Boolean Group, Morph Group, Blur, Sharpen, Normal Map and
Make Seamless also use the faster save path. Inactive settings, group contents
and processing input links are retained.

Vector, SDF and Outline use the same faster save path. Vector curves and editable
brush masks, distance settings and links to input layers remain intact. Pending
layer reservations are retained without restarting their jobs.

Drawing and File also use the faster save path. Brush settings, HDR pixels,
mipmaps, sparse pixels outside the canvas and links to source textures are retained.
Large Drawing textures still load when needed.

Text also uses the faster save path. Editable text, layout and fills are retained
alongside the saved appearance used when the original font is unavailable.
Restoring the font allows normal text rendering again.

Document settings and discussions also use the faster save path. Lighting, UV mesh
references, color history, comment status and attachments remain intact. Missing
assets retain their identities, and selection attachments retain their saved masks.

Shader layers and FX now save faster while retaining both the editable draft and
the last working version, including parameter values and preset links. Shader Graph
saving also retains node settings, connections, Sub Graphs and the parameter layout.
Each layer owns its FX values independently, even when the effects use the same preset.
Opening an older v1 model separates shared FX while retaining values and parameter links.
Saving uses the oldest supported layout for the chosen representation. Faster typed
layer storage needs the current reader; earlier files remain readable. Keep an
original copy with **Save As** if it must also open in an older build.

Shader layers and FX retain texture references in both Code and Graph, including inactive values and missing assets. Reopening preserves shared textures; a missing resource keeps its identity so it can resolve when available again. Previous files remain readable.

[JSON](saving.md#json-documents) keeps editable settings but no Drawing pixels or Unity texture.
PNG, JPEG, TGA and EXR keep only the exported image. PSD keeps some layers and effects;
keep the original TIFF when you need all WhimTex settings.

For the binary layout, checksums, limits and loading rules, see the
[TIFF document format technical reference]({{ '/reference/tiff-format/' | relative_url }}).

Optional fields from a newer compatible TIFF record are retained through saving, Undo/Redo and copying, together with their resource blocks. This can use extra memory and disk space. Edits to collection items without stable IDs may require a newer editor. Unknown types and incompatible required versions still cannot be opened. Exporting such a document to JSON requires explicit acceptance of losing unknown binary fields.
