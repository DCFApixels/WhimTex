using System.Linq;
using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using static DCFApixels.WhimTex.AgentJson;

namespace DCFApixels.WhimTex
{
    public static partial class WhimTexApi
    {

        private static JObject MeshSnapshot(MeshGradient data)
        {
            if (data == null) return null;
            var positions = new JArray();
            var colors = new JArray();
            var modes = new JArray();
            var priorities = new JArray();
            if (data.positions != null) foreach (var position in data.positions) positions.Add(Json(position));
            if (data.colors != null) foreach (var color in data.colors) colors.Add(Json(color));
            if (data.nodeModes != null) foreach (var mode in data.nodeModes) modes.Add(mode.ToString());
            if (data.patchPriorities != null) foreach (var priority in data.patchPriorities)
                priorities.Add(new JArray(priority.x, priority.y, priority.z));
            return new JObject
            {
                ["columns"] = data.columns, ["rows"] = data.rows, ["colorMode"] = data.colorMode.ToString(),
                ["positions"] = positions, ["colors"] = colors,
                ["hueChroma"] = data.hueChroma == null || data.hueChroma.Length == 0 ? JValue.CreateNull() : JArray.FromObject(data.hueChroma),
                ["nodeModes"] = data.nodeModes == null || data.nodeModes.Length == 0 ? JValue.CreateNull() : modes,
                ["patchPriorities"] = data.patchPriorities == null || data.patchPriorities.Length == 0 ? JValue.CreateNull() : priorities
            };
        }

        private static JObject FreeformSnapshot(FreeformGradient data)
        {
            if (data == null) return null;
            var points = new JArray();
            if (data.points != null) foreach (var point in data.points)
                points.Add(new JObject { ["position"] = Json(point.position), ["color"] = Json(point.color), ["influence"] = point.influence });
            return new JObject { ["colorMode"] = data.colorMode.ToString(), ["points"] = points };
        }
        public static string Inspect(string assetPath) => Respond(() =>
        {
            string path = DocumentPath(assetPath);
            WhimTexDocument document = Load(path);
            try
            {
                Require(!WhimTexWindow.IsDocumentBusyForApi(document), "Finish the current paint/transform gesture first.", "document_busy");
                JObject result = Success();
                result["document"] = Snapshot(document, path);
                return result;
            }
            finally { ReleaseTransientDocument(document); }
        });

        public static string Describe() => Respond(() =>
        {
            JObject result = Success();
            result["operations"] = new JArray("add", "set", "transform", "target", "move", "stroke", "compact",
                "fx", "mesh", "delete", "duplicate", "merge", "convertToDrawing", "convertToVector", "blurStroke", "smudgeStroke", "healStroke", "resize", "light", "lighting", "comment", "commentCreate");
            result["lighting"] = "Document operation lighting: settings.ambientColor RGBA (linear HDR, alpha unused). Default white; multiplies Ambient strength in Global FX/graph lighting. Inspect returns ambientColor. HLSL: WTAmbientColor().";
            result["lights"] = "Document operation light: action add|set|remove; id identifies a source (optional on add, returned as lightId). settings: name, enabled, type Directional|Point|Spot|Area, color RGBA (linear HDR), intensity, position XYZ (canvas pixels, bottom-left, +Z toward viewer), direction XYZ (Directional: toward source; Spot/Area: emitted axis, defaults to [0,0,-1]), range (pixels), falloff, angle (Spot full cone, 1..179 degrees, default 60), softness (Spot edge, 0..1, default 0.25), areaShape Rectangle|Disk, size [width,height] in pixels (Disk diameter uses width), rotation (degrees; Area and Cookie), cookie (Spot Texture2D $asset reference or null; RGB times alpha). Up to 64 sources; disabled sources keep their zero-based shader index. Inspect returns all light settings and Cookie references. Normal Lighting/Bevel _LightingMode: Local=0, Global=1. Shader Graph NormalLighting option: Local=0, Global=1. HLSL: WTLightCount(), WTLightSampleCount(index), WTSampleLight(index,position,sampleIndex), WTGlobalLighting(...); two-argument WTSampleLight is a center sample. Area/Cookie use optional shader variants; absent features have no corresponding sampling or atlas.";
            result["comments"] = "whimtex_comments: list/render/context discussions, export masks/overlays/compact layers with context, or query completed work receipts with op:work and workId, from assetPath/assistantSessionId/headlessSessionId. Threads include full revision and feedbackRevision (colors and intact agent replies excluded), anchors and messages with layer/asset attachments. Shared comment operations check expectedRevision or expectedFeedbackRevision, append reply/author/attachments and/or set status: InProgress, AwaitingReview or Resolved. Any transition is allowed; opening/reading/replying alone preserves status. Do not combine status with resolved. commentCreate takes anchorUv:[x,y] in 0..1 (bottom-left canvas), text, optional author (Assistant by default) and attachments; returns commentId/messageId. Live begin/lock accept frozen commentChecks and optional workId. Assistant Execute workId/requestId enables durable idempotent retries and links messages to work.";
            result["commentMasks"] = "Attachments also support kind:mask, maskId/revision, source width/height, canvasBounds and localToCanvas (bottom-left UV). Read exact coverage PNGs with whimtex_comments op:mask and maskRef:{maskId,expectedRevision}. maskPath is full canvas; sourceMaskPath retains cropped original pixels. RGB bytes are linear coverage, alpha 255. Attach using {selection:true} in Assistant Execute, {maskRef:{maskId,expectedRevision}}, or {maskImagePath:absolutePng,channel:red|alpha,bounds:[x,y,w,h]} in shared comment/commentCreate. JSON live begin area:commentMask uses maskRef directly with strict/guide and padding; it leaves the working selection unchanged and rechecks mask revision before preview/complete/fork. Image completion required.";
            result["commentQueries"] = "whimtex_comments list/render/context accepts filter:{status:Open|All|InProgress|AwaitingReview|Resolved,author:exactParticipantName,search:text,time:Created|Activity,fromUtc:ISO8601,toUtc:ISO8601}, sort:Number|Created|Activity|Author and descending:boolean. Time bounds require a timezone; lower inclusive, upper exclusive. Default order is Number ascending. Activity is latest message creation/edit. Returns totalCount/matchedCount; UI filters and clusters do not affect API results. Snapshots include createdUtc, lastActivityUtc, link and persistentLink. op:open accepts only apiVersion/op/link and navigates to the exact discussion. Asset GUID links survive project renames; unsaved session links expire with the window session. No OS protocol handler is registered.";
            result["resize"] = "Document operation: width/height (1..16384, at most 16,777,216 pixels), preserveLayout=true. Preserves normalized layer transforms, not pixel-valued effects or source raster dimensions. Result layerId/name are null.";
            result["fxOperations"] = new JArray("add", "replace", "set", "remove", "move", "copy", "apply", "applyAll");
            result["meshOperations"] = "Gradient layers only: op:mesh, layer, action:nodeMode, node (zero-based row-major), mode:Smooth|Corner; or action:moveEdge, node, direction (0 left, 1 right, 2 down, 3 up), delta:[x,y] in local coordinates. Moves the edge handles and adjacent tensor controls without moving its nodes. Finite coordinates may lie outside 0..1; folds/overlaps are allowed. Edits preserve the active gradient type. settings.mesh replaces all coefficients and nodeModes; Inspect retains dormant data.";
            result["fxSeedRandomization"] = "FX add/replace/set/copy accepts randomizeSeeds:[uniformName]. Uses the first seed declaration's inclusive integer bounds. Validation does not randomize; execution changes saved values once with ordinary FX Undo/invalidation.";
            result["fxCatalog"] = "whimtex_fx_catalog: query installed presets; pass presetId for parameter details. Use returned id in FX add/replace.";
            result["assistantBatch"] = "whimtex_assistant_execute: sessionId + expectedRevision + operations, same operations as batch/headless; one Undo step, no save. Finish active jobs first.";
            result["renderProbe"] = "whimtex_render_probe: exactly one assetPath/assistantSessionId/headlessSessionId; stage composite/layer/beforeFx/afterFx; channel rgba/r/g/b/a.";
            result["graphProbe"] = "whimtex_graph_probe: use one assetPath/assistantSessionId/headlessSessionId, layer ID, and optional fxId/index. inspect returns a reusable draftGraph. render accepts node ID, port, subGraphId, size, time and channel, and returns a PNG path.";
            result["profiling"] = "whimtex_profile: apiVersion:1, action:start/stop/status/read/clear/export/summary/compare. Bounded main-thread spans, separate worker spans and input/canvas/GPU-completion latency. start: maxEvents 256..262144 (32768), durationSeconds 1..600 (120), optional documentId, gpu and allocations (both true by default). stop/clear/export require captureId. read: offset/limit (max 2000), operationId/layerId/phase/documentId filters. summary includes workerHotspots and inputLatencies separately from CPU hotspots. export: new Temp/WhimTex/*.json. Recording stops on script reload; the stopped capture is retained. No document mutations, forced rendering or cache clearing. GPU completion is not monitor presentation.";
            result["storageFormats"] = new JArray("tiff", "whimtex.document");
            result["documentJson"] = "whimtex_document_json: shared document/fragment schema; Full, FullOptimized (default), Compact. Drawing pixels require explicit omission permission. Assets resolve GUID/localId, then Path if GUID is missing.";
            result["backends"] = new JObject {
                ["tiff"] = "window-independent WhimTexDocumentBuild; transient model with atomic TIFF save",
                ["whimtex.document"] = "editable .json document; shared reader/writer for storage, clipboard and agents; no Drawing pixels"
            };
            result["diagnostics"] = new JObject {
                ["storage"] = "whimtex_storage_inspect / WhimTexApi.InspectStorage(assetPath): metadata-only TIFF block inspection",
                ["validate"] = "whimtex_document_validate / WhimTexApi.Validate(assetPath, render): structure, limits, references and Shader FX",
                ["shaderFxCompile"] = "whimtex_fx_compile / WhimTexApi.CompileFX(presetPath, source, includeBasePath): compile exactly one marked preset or raw WhimTex ApplyFX HLSL in a transient Unity shader; return warnings/errors and locality (pixelLocal/spatial/unverified with reasons, null on failure) without changing a document",
                ["status"] = "whimtex_document_status / WhimTexApi.Status(assetPath): disk revision, importer, dirty, lock and staged recovery state",
                ["compare"] = "whimtex_document_compare / WhimTexApi.Compare(leftPath, rightPath, render, maxSize): model, TIFF block and optional rendered-pixel comparison",
                ["recover"] = "whimtex_document_recover / WhimTexApi.Recover(sourcePath, destinationPath): validate and copy a staged TIFF to a new asset",
                ["export"] = "whimtex_document_export / WhimTexApi.Export(assetPath, outputPath, maxSize, overwrite): flattened PNG/JPEG/TGA/EXR export to Temp/WhimTex"
            };
            result["colorRanges"] = new JArray(System.Enum.GetNames(typeof(LayerColorRange)));
            result["blendRanges"] = new JArray(System.Enum.GetNames(typeof(LayerBlendRange)));
            result["channelMappingSources"] = new JArray(LayerChannelMapping.Labels);
            result["clippingMask"] = "Boolean setting on every layer type. Clips to the first non-clipping sibling below; missing/hidden bases hide the chain. Participating groups are isolated; base alpha and opacity are preserved.";
            result["groupCompositing"] = new JArray(System.Enum.GetNames(typeof(GroupCompositing)));
            var layerTypes = new JArray();
            foreach (var descriptor in LayerTypeRegistry.Entries) layerTypes.Add(descriptor.ApiId);
            result["layerTypes"] = layerTypes;
            result["blurDefaults"] = BlurSnapshot(new BlurLayerBehaviour());
            result["blurModes"] = new JArray(System.Enum.GetNames(typeof(BlurType)));
            result["sharpenDefaults"] = SharpenSnapshot(new SharpenLayerBehaviour());
            result["sharpenAlgorithms"] = new JArray(System.Enum.GetNames(typeof(SharpenLayerBehaviour.Algorithm)));
            result["sharpenChannels"] = new JArray(System.Enum.GetNames(typeof(SharpenLayerBehaviour.ChannelMode)));
            result["noiseDimensions"] = new JArray(System.Enum.GetNames(typeof(NoiseLayerBehaviour.NoiseDimensions)));
            result["noisePeriodicAxes"] = new JArray(System.Enum.GetNames(typeof(NoiseLayerBehaviour.PeriodicAxes)));
            result["noiseDefaults"] = NoiseSnapshot(new NoiseLayerBehaviour());
            result["shaderDefaults"] = ShaderSnapshot(new ShaderLayerBehaviour(), null);
            result["shaderModes"] = new JArray(System.Enum.GetNames(typeof(ShaderProgramMode)));
            result["fxModes"] = new JArray(System.Enum.GetNames(typeof(ShaderProgramMode)));
            result["fxProgramDefaults"] = WhimTexDocumentJson.ShaderProgramSnapshot(ShaderProgram.CreateEffect());
            result["shaderInputModes"] = new JArray(System.Enum.GetNames(typeof(ShaderLayerInputMode)));
            result["shaderNodes"] = ShaderNodeCatalog();
            result["shaderValueTypes"] = new JArray(System.Enum.GetNames(typeof(ShaderGraphValueType)));
            result["shaderWrapModes"] = new JArray(System.Enum.GetNames(typeof(ShaderGraphWrap)));
            result["shaderFilterModes"] = new JArray(System.Enum.GetNames(typeof(ShaderGraphFilter)));
            result["fillModes"] = new JArray(System.Enum.GetNames(typeof(ColorFillLayerBehaviour.FillMode)));
            result["fillPatternDefaults"] = FillPatternSnapshot(new FillPatternSettings());
            result["shapeDefaults"] = ShapeSnapshot(new ShapeLayerBehaviour());
            result["shapeKinds"] = new JArray(System.Enum.GetNames(typeof(ShapeLayerBehaviour.ShapeKind)));
            result["vectorDefaults"] = WhimTexDocumentJson.VectorSnapshot(new VectorLayerBehaviour(), null);
            result["vectorFeatherPositions"] = new JArray(System.Enum.GetNames(typeof(VectorFeatherPosition)));
            result["vectorSettings"] = "settings.vector uses document VectorLayerBehaviour data fields. At most one figure per layer; compound contours remain one figure. Supplied top-level fields replace their values; arrays replace whole arrays. Original brushDraft.coverage is base64; frame maps the mask into local coordinates. convertToVector accepts Shape or Text on the same layer shell and fits its geometry frame while preserving canvas placement; stored local geometry and transform values may change together. Both retain stored transform tiling, including Source and explicit modes. Text produces one NonZero compound figure, or for active Character gradient fill an isolated group with independently styled Vector glyph layers. The original shell retains its transform/ID/FX; within Boolean Group it becomes nested Combine/Layers. All geometry uses original unhinted font outlines with the current layout and overflow; the 1024-layer limit is checked before replacement. Unsupported conversion fails before replacement; Text never traces a raster backup.";
            result["vectorSettings"] = (string)result["vectorSettings"] + " Root feather is finite 0..8192 in vector reference pixels and scales with geometry. featherPosition is Inside, Outside or Centered (default). Feather applies smoothstep signed distance to fill and actual stroked/dashed boundaries, not a blur. Zero keeps the existing renderer; Step ignores Feather while retaining both settings in all write modes. These are Vector-layer fields, not figure or Boolean Group style fields.";
            result["morphGroupDefaults"] = WhimTexDocumentJson.GroupSnapshot(new MorphGroupLayerBehaviour(), null);
            result["morphGroupSettings"] = "settings.morphGroup.transitions replaces the pair list. To edit a guide, inspect the current list and retain its other fields, including anchors, marcoAnchors, segments and nodes. Each guides entry has independent from/to lists of knots with position, inTangent, outTangent and smooth. Its marks pair normalized whole-contour pixel arc lengths in A and B. closed, boundary, foreground, radius and correction apply to the entire guide.";
            result["booleanGroupDefaults"] = WhimTexDocumentJson.GroupSnapshot(new BooleanGroupLayerBehaviour(), null);
            result["booleanOperations"] = new JArray(System.Enum.GetNames(typeof(VectorBooleanOperation)));
            result["booleanGroupSettings"] = "type:booleanGroup uses settings.booleanGroup (style, referenceSize, edgeMode, appearance). Isolated only. Bottom enabled child is the base; higher children apply settings.booleanOperation in order. Combine keeps separate figures; appearance:Group shares styling, appearance:Layers retains child appearance. Boolean operations always use Group. Closed Shape/Vector geometry, editable Text using source-font outlines and nested Boolean Groups are supported; open contours are rejected. Text retains settings.text and recomputes geometry after edits; missing or unsupported font outlines fail explicitly, without tracing a raster backup. Child FX, opacity and blend modes remain ignored.";
            result["textDefaults"] = TextSnapshot(new TextLayerBehaviour());
            result["systemFonts"] = new JArray(SystemFontCatalog.Names);
            result["textFontStyles"] = new JArray(System.Enum.GetNames(typeof(FontStyle)));
            result["textCasingModes"] = new JArray(System.Enum.GetNames(typeof(TextCasing)));
            result["textEdgeModes"] = new JArray(System.Enum.GetNames(typeof(TextEdgeMode)));
            result["textAlignments"] = new JArray(System.Enum.GetNames(typeof(TextAnchor)));
            result["textLayoutModes"] = new JArray(System.Enum.GetNames(typeof(TextLayoutMode)));
            result["textWrappingRules"] = new JArray(System.Enum.GetNames(typeof(TextWrapping)));
            result["textOverflowModes"] = new JArray(System.Enum.GetNames(typeof(TextOverflowMode)));
            result["noiseTypes"] = new JArray(System.Enum.GetNames(typeof(NoiseLayerBehaviour.NoiseType)));
            result["noiseFields"] = new JArray(System.Enum.GetNames(typeof(NoiseLayerBehaviour.Field)));
            result["noiseVectorOutputs"] = new JArray(System.Enum.GetNames(typeof(NoiseLayerBehaviour.VectorOutput)));
            result["noiseFieldTypes"] = new JObject();
            foreach (NoiseLayerBehaviour.Field field in System.Enum.GetValues(typeof(NoiseLayerBehaviour.Field)))
            {
                var types = new JArray();
                foreach (NoiseLayerBehaviour.NoiseType type in System.Enum.GetValues(typeof(NoiseLayerBehaviour.NoiseType)))
                    if (NoiseLayerBehaviour.SupportsNoiseType(field, type)) types.Add(type.ToString());
                result["noiseFieldTypes"][field.ToString()] = types;
            }
            result["noiseGrainColors"] = new JArray(System.Enum.GetNames(typeof(NoiseLayerBehaviour.GrainColor)));
            result["noiseFractals"] = new JArray(System.Enum.GetNames(typeof(NoiseLayerBehaviour.FractalType)));
            result["noiseCellularDistances"] = new JArray(System.Enum.GetNames(typeof(NoiseLayerBehaviour.CellularDistance)));
            result["noiseCellularReturns"] = new JArray(System.Enum.GetNames(typeof(NoiseLayerBehaviour.CellularReturn)));
            result["noiseWarps"] = new JArray(System.Enum.GetNames(typeof(NoiseLayerBehaviour.WarpType)));
            result["noiseEncodings"] = new JArray(System.Enum.GetNames(typeof(NoiseLayerBehaviour.OutputEncoding)));
            result["sdfEncodings"] = new JArray(System.Enum.GetNames(typeof(SDFLayerBehaviour.OutputEncoding)));
            result["sharpDistanceModes"] = new JArray(System.Enum.GetNames(typeof(SharpDistanceMode)));
            result["normalMapDefaults"] = NormalMapSnapshot(new NormalMapLayerBehaviour());
            result["makeSeamlessDefaults"] = MakeSeamlessSnapshot(MakeSeamlessLayerBehaviour.CreateDefault());
            result["makeSeamlessModes"] = new JArray(System.Enum.GetNames(typeof(MakeSeamlessLayerBehaviour.SeamlessMode)));
            result["makeSeamlessPoissonEdges"] = new JArray(System.Enum.GetNames(typeof(MakeSeamlessLayerBehaviour.PoissonEdges)));
            result["makeSeamlessHorizontal"] = new JArray(System.Enum.GetNames(typeof(MakeSeamlessLayerBehaviour.HorizontalDirection)));
            result["makeSeamlessVertical"] = new JArray(System.Enum.GetNames(typeof(MakeSeamlessLayerBehaviour.VerticalDirection)));
            result["makeSeamlessQuiltingQuality"] = new JArray(System.Enum.GetNames(typeof(MakeSeamlessLayerBehaviour.QuiltingQuality)));
            result["makeSeamlessQuiltingChannels"] = new JArray(System.Enum.GetNames(typeof(MakeSeamlessLayerBehaviour.QuiltingChannels)));
            result["blurDirections"] = new JArray(System.Enum.GetNames(typeof(BlurLayerBehaviour.MotionDirection)));
            result["blurEdges"] = new JArray(System.Enum.GetNames(typeof(BlurLayerBehaviour.EdgeMode)));
            result["sharpenEdges"] = new JArray(System.Enum.GetNames(typeof(SharpenLayerBehaviour.EdgeMode)));
            result["blendModes"] = new JArray(System.Enum.GetNames(typeof(BlendMode)));
            result["tilingModes"] = new JArray(System.Enum.GetNames(typeof(TransformTilingMode)));
            result["sourceTiling"] = "Default and Reset store Source for every layer. LayerBehaviour.SourceTiling declares the intrinsic policy: Shape/Vector/Boolean Group/Noise/Gradient/Color Fill use Unbounded; Drawing, Text, groups and image effects use Clip; File uses the bound source texture's U/V wrap modes. Source never reads a preview, intermediate raster or render-cache texture's wrap modes. Explicit modes and stored Source survive JSON, conversion and native storage. Snapshots expose effectiveTiling separately from transform.tiling.";
            result["filterModes"] = new JArray(System.Enum.GetNames(typeof(LayerFilterMode)));
            result["distanceMetrics"] = new JArray(System.Enum.GetNames(typeof(DistanceMetric)));
            result["effectInputModes"] = new JArray(System.Enum.GetNames(typeof(EffectInputMode)));
            result["repeatModes"] = new JArray(System.Enum.GetNames(typeof(PaintRepeatMode)));
            result["repeatElements"] = new JArray(System.Enum.GetNames(typeof(PaintRepeatElementMode)));
            result["repeatBoundaries"] = new JArray(System.Enum.GetNames(typeof(PaintRepeatBoundaryMode)));
            result["pencilShapes"] = new JArray(System.Enum.GetNames(typeof(PencilShape)));
            result["coordinates"] = "Layer index 0 is topmost. Transform position uses canvas pixels, +X right, +Y up; rotation is counterclockwise degrees. Pivot is bottom-left UV. canvasPixels stroke points use top-left origin; layerUv uses bottom-left UV.";
            result["limits"] = new JObject { ["requestBytes"] = 4194304, ["operations"] = 256, ["canvasPixels"] = MaxCanvasPixels,
                ["layers"] = 1024, ["drawingPixels"] = 67108864, ["strokePoints"] = 4096, ["strokeStamps"] = 100000, ["strokeCoveragePixels"] = 250000000,
                ["fxParameters"] = MaxFxParameters, ["fxPerLayer"] = 32, ["headlessSessions"] = 8 };
            result["editing"] = "Inspect before editing; expectedRevision is mandatory on existing TIFF/JSON documents. Use @aliases within a batch. New documents require a TIFF/JSON assetPath and save=true. Save failure may leave partial asset I/O: inspect before retrying.";
            result["storagePolicy"] = new JObject {
                ["newDocuments"] = "TIFF (*.tiff) or unified JSON (*.json)",
                ["readOperations"] = new JArray("whimtex_document_inspect", "whimtex_document_render", "whimtex_document_validate", "whimtex_document_status", "whimtex_document_export")
            };
            result["agentModes"] = new JObject {
                ["batch"] = new JObject {
                    ["command"] = "whimtex_batch_execute",
                    ["windowRequired"] = false,
                    ["persistence"] = "save=true writes TIFF/JSON; save=false discards the temporary model after returning. No user Undo of the file. Does not save unsaved Assistant changes. JSON cannot save Drawing pixels.",
                    ["assetPath"] = "TIFF/JSON for create/edit/save"
                },
                ["headlessLive"] = new JObject {
                    ["command"] = "whimtex_headless_live",
                    ["windowRequired"] = false,
                    ["assetPath"] = "TIFF only",
                    ["operations"] = new JArray("begin", "list", "status", "preview", "render", "complete", "cancel")
                },
                ["assistant"] = new JObject {
                    ["commands"] = new JArray("whimtex_assistant_begin", "whimtex_assistant_lock", "whimtex_assistant_sessions", "whimtex_assistant_live", "whimtex_assistant_execute"),
                    ["windowRequired"] = true,
                    ["assetPath"] = "Uses the currently open document"
                }
            };
            result["reference"] = "Documentation~/AgentAPI.md";
            result["liveEditing"] = new JObject {
                ["fastBegin"] = "whimtex_assistant_begin / WhimTexApi.LiveBegin(requestId, name, source, area, sessionId, sourceLayerId, selectionMode, padding)",
                ["selectionModes"] = new JArray("strict", "guide"),
                ["sessions"] = "whimtex_assistant_sessions / WhimTexApi.LiveSessions()",
                ["execute"] = "whimtex_assistant_live / WhimTexApi.LiveFile(requestPath)",
                ["operations"] = new JArray("inspect", "playback", "begin", "fork", "lock", "unlock", "status", "resume", "render", "preview", "complete", "fail", "cancel"),
                ["playback"] = "op:playback with explicit sessionId reads previewTime (double seconds) and isPlaying. Optional previewTime (finite 0..float.MaxValue) / isPlaying update only session state, without Undo, dirtying, receipts or saving. Open/reload starts at 0, paused. Save/export/default renders and Live Update remain at t=0; Graph editor keeps its independent clock.",
                ["applicationMask"] = "JSON begin: fromGuide:true or maskRef, optional expandPixels/featherPixels 0..512; guide and enforced application coverage are separate.",
                ["review"] = "preview review:true returns before/after checkerboard, visual diff and a changed-area attachment.",
                ["recovery"] = "Sessions list recoverableJobs after script reload. resume with jobId/current sessionId checks the frozen source; cancellation and closing never revive work.",
                ["inlineShaderFX"] = true,
                ["lock"] = "whimtex_assistant_lock / WhimTexApi.LiveLock(requestId, layerId, sessionId, expectedRevision)",
                ["reference"] = "Documentation~/LiveAgentAPI.md" };
            result["independentLiveEditing"] = new JObject {
                ["command"] = "whimtex_headless_live / WhimTexApi.TiffLiveFile(requestPath)",
                ["operations"] = new JArray("begin", "list", "status", "preview", "render", "complete", "cancel"),
                ["windowRequired"] = false,
                ["notes"] = "In-memory TIFF session, lost on domain reload. Nonempty operations replay from the begin snapshot; omitted/empty operations keep the current working model. Complete checks the disk revision before saving. Only the last 32 successful complete/cancel receipts survive reload for bounded retry safety."
            };
            return result;
        });

        private static string Revision(WhimTexDocument document)
        {
            using var hash = SHA256.Create();
            foreach (Layer layer in Enumerate(document.layers))
                if (layer?.Behaviour is DrawingLayerBehaviour drawing) drawing.SyncPendingSurfaceToTexture();
            bool json = WhimTexDocumentJson.IsJsonPath(WhimTexDocumentService.PathOf(document));
            var text = new StringBuilder(json ? WhimTexDocumentJson.Write(document,
                new WhimTexJsonWriteOptions { Mode = WhimTexJsonWriteMode.Full, AllowDrawingOmission = true }).Json
                : EditorJsonUtility.ToJson(document));
            foreach (Layer layer in Enumerate(document.layers))
            {
                if (layer?.Behaviour is DrawingLayerBehaviour drawing)
                    AppendDrawingRevision(text, hash, drawing);
                if (!json && layer.fx != null)
                    foreach (UnityEngine.Object fxEntry in layer.fx)
                        if (fxEntry != null) text.Append(DocumentFxRevision(fxEntry));
            }
            return Convert.ToBase64String(hash.ComputeHash(Encoding.UTF8.GetBytes(text.ToString())));
        }

        private static void AppendDrawingRevision(StringBuilder text, SHA256 hash, DrawingLayerBehaviour drawing)
        {
            text.Append("|drawing:").Append(drawing.Owner?.Id).Append(':').Append(drawing.HasTiledSource);
            Append(drawing.StoredTexture);
            if (!drawing.HasTiledPixels) return;
            foreach (var tile in drawing.TiledPixels)
            {
                text.Append("|tile:").Append(tile.key.x).Append(',').Append(tile.key.y);
                Append(tile.texture);
            }

            void Append(Texture2D texture)
            {
                if (texture == null) { text.Append(":empty"); return; }
                Require(texture.isReadable, "Drawing texture is not readable.", "invalid_document");
                text.Append(':').Append(texture.width).Append('x').Append(texture.height).Append(':').Append(texture.format)
                    .Append(':').Append(texture.mipmapCount).Append(':').Append(texture.isDataSRGB).Append(':')
                    .Append(Convert.ToBase64String(hash.ComputeHash(texture.GetRawTextureData())));
            }
        }

        private static string DocumentFxRevision(UnityEngine.Object fxEntry)
        {
            string json = EditorJsonUtility.ToJson(fxEntry);
            if (fxEntry is not ShaderFX) return json;
            // Opening/rendering an embedded FX rebuilds these derived fields. They are not
            // document edits and must not make Inspect disagree with a detached TIFF load.
            var model = JObject.Parse(json);
            var fields = model["MonoBehaviour"] as JObject ?? model;
            foreach (var field in fields.Properties().ToArray())
                if (ShaderProgramStorage.IsTransientField(field.Name)) field.Remove();
            // Newly discovered declarations receive UI identity IDs on load. API edits
            // address parameters by name; regenerated IDs do not change their meaning.
            if (fields["program"]?["draftCodeParameters"] is JArray parameters)
                foreach (JObject parameter in parameters) parameter.Remove("id");
            return model.ToString(Newtonsoft.Json.Formatting.None);
        }

        private static string DocumentAssetPath(WhimTexDocument document) =>
            WhimTexDocumentService.PathOf(document);

        private static JObject Snapshot(WhimTexDocument document, string path)
        {
            var layers = new JArray();
            Collect(document.layers, null);
            return new JObject
            {
                ["assetPath"] = path, ["guid"] = string.IsNullOrEmpty(path) ? "" : AssetDatabase.AssetPathToGUID(path),
                ["profilerDocumentId"] = WhimTexProfiler.DocumentId(document),
                ["revision"] = Revision(document), ["width"] = document.width, ["height"] = document.height,
                ["dirty"] = EditorUtility.IsDirty(document) || document.documentBinding?.dirty == true, ["hasOutputTexture"] = document.OutputTexture != null,
                ["layers"] = layers, ["comments"] = CommentSnapshots(document), ["lights"] = LightSnapshots(document),
                ["ambientColor"] = new JArray(document.ambientColor.r, document.ambientColor.g, document.ambientColor.b, 1)
            };

            void Collect(List<Layer> source, string parent)
            {
                for (int i = 0; i < source.Count; i++)
                {
                    Layer layer = source[i];
                    if (layer == null) continue;
                    JObject settings = new JObject { ["name"] = layer.layerName, ["enabled"] = layer.enabled };
                    var entry = new JObject { ["id"] = layer.Id, ["type"] = TypeName(layer), ["parent"] = parent, ["index"] = i, ["settings"] = settings };
                    entry["behaviourMissing"] = layer.Behaviour == null;
                    entry["fx"] = LiveFxSnapshot(layer, document);
                    entry["contentRevision"] = LiveLayerRevision(layer);
                    entry["contentLocked"] = IsLayerContentLocked(document, layer);
                    if (layer?.Behaviour is PendingLayerBehaviour pending)
                    {
                        entry["jobId"] = pending.jobId;
                        entry["contentLocked"] = true;
                        entry["status"] = LiveReservationStatus(pending);
                    }
                    settings["opacity"] = layer.opacity;
                    settings["clippingMask"] = layer.clippingMask;
                    settings["booleanOperation"] = layer.booleanOperation.ToString();
                    entry["clippingBaseId"] = document.GetClippingBase(layer)?.Id;
                    if (layer?.AsGroup() is Layer clippingGroup)
                        entry["isolatedByClipping"] = document.IsGroupIsolatedByClipping(clippingGroup);
                    settings["blend"] = layer.blendMode.ToString();
                    settings["colorRange"] = layer.colorRange.ToString();
                    settings["blendRange"] = layer.blendRange.ToString();
                    settings["channelMapping"] = new JArray(LayerChannelMapping.Labels[(int)layer.channelMapping[0]],
                        LayerChannelMapping.Labels[(int)layer.channelMapping[1]], LayerChannelMapping.Labels[(int)layer.channelMapping[2]],
                        LayerChannelMapping.Labels[(int)layer.channelMapping[3]]);
                    if (layer?.AsGroup() is Layer folder) settings["compositing"] = folder.compositing.ToString();
                    if (layer?.Behaviour is DrawingLayerBehaviour stored) entry["storageFormat"] = stored.StoredTexture != null ? stored.StoredTexture.format.ToString() : "Unallocated";
                    if (!layer.IsGroup || layer.GeneratesGroupContent)
                        settings["filter"] = layer.filterMode.ToString();
                    entry["transform"] = new JObject
                    {
                        ["pivot"] = new JArray(layer.transform.pivot.x, layer.transform.pivot.y), ["tiling"] = layer.transform.tiling.ToString()
                    };
                    entry["effectiveTiling"] = layer.EffectiveTiling.ToString();
                    if (layer.Behaviour is FileLayerBehaviour sourceFile && sourceFile.ResolveSourceTexture(document) is Texture2D sourceImage)
                        entry["sourceWrap"] = new JObject { ["u"] = sourceImage.wrapModeU.ToString(), ["v"] = sourceImage.wrapModeV.ToString() };
                    var transformJson = (JObject)entry["transform"];
                    var t = layer.transform;
                    if (t.storage == TransformStorage.Projective)
                    {
                        var m = t.matrix;
                        transformJson["matrix"] = new JArray(m.m00, m.m01, m.m02, m.m10, m.m11, m.m12, m.m20, m.m21, m.m22);
                    }
                    else
                    {
                        transformJson["position"] = new JArray(t.position.x, t.position.y);
                        transformJson["scale"] = new JArray(t.scale.x, t.scale.y);
                        transformJson["rotation"] = t.rotation;
                    }
                    entry["fxCount"] = layer.fx?.Count ?? 0;
                    if (layer?.Behaviour is FileLayerBehaviour file)
                    {
                        settings["source"] = file.HasExternalSource ? file.externalSourcePath : file.sourceTexture != null ? AssetDatabase.GetAssetPath(file.sourceTexture) : "";
                        var input = file.ResolveSourceTexture(document);
                        if (input != null)
                        {
                            var renderedSource = document.ResolveOriginalFileTexture(input) ?? input;
                            entry["sourceSize"] = new JArray(renderedSource.width, renderedSource.height);
                            if (!file.HasExternalSource) entry["importedSourceSize"] = new JArray(input.width, input.height);
                        }
                        if (file.HasExternalSource && document.ExternalFileError(file.externalSourcePath) is string sourceError)
                            entry["sourceError"] = sourceError;
                    }
                    if (layer?.Behaviour is ColorFillLayerBehaviour fill)
                    {
                        settings["color"] = Json(fill.color);
                        settings["fillMode"] = fill.mode.ToString();
                        settings["fillPattern"] = FillPatternSnapshot(fill.pattern ?? new FillPatternSettings());
                    }
                    if (layer?.Behaviour is DrawingLayerBehaviour drawing) settings["brush"] = BrushSnapshot(drawing);
                    if (layer?.Behaviour is TargetedLayerBehaviour targeted)
                    {
                        entry["input"] = targeted.inputMode.ToString();
                        entry["target"] = targeted.TargetLayerId;
                        entry["inputValid"] = document.HasUsableEffectInput(targeted, source, i);
                    }
                    if (layer?.Behaviour is OutlineLayerBehaviour outline)
                    {
                        settings["color"] = Json(outline.outlineColor);
                        settings["metric"] = outline.metric.ToString();
                        settings["miterLimit"] = outline.miterLimit;
                        settings["sharpMode"] = outline.sharpMode.ToString();
                        settings["sourceChannel"] = outline.sourceChannel.ToString();
                        settings["outlineWidth"] = outline.outlineWidth;
                        settings["outlineSoftness"] = outline.outlineSoftness;
                        settings["outlinePosition"] = outline.outlinePosition.ToString();
                        settings["outlineOffset"] = outline.outlineOffset;
                        settings["fillCenter"] = outline.fillCenter;
                        settings["fillColor"] = Json(outline.fillColor);
                    }
                    if (layer?.Behaviour is SDFLayerBehaviour sdf)
                    {
                        settings["metric"] = sdf.metric.ToString();
                        settings["miterLimit"] = sdf.miterLimit;
                        settings["sharpMode"] = sdf.sharpMode.ToString();
                        settings["contourMergeDistance"] = sdf.contourMergeDistance;
                        settings["sourceChannel"] = sdf.sourceChannel.ToString();
                        settings["threshold"] = sdf.threshold;
                        settings["distancePosition"] = sdf.distancePosition.ToString();
                        settings["inverted"] = sdf.inverted;
                        settings["maxDistance"] = sdf.maxDistanceNormalization;
                        settings["sourceOffset"] = new JArray(sdf.sourceOffset.x, sdf.sourceOffset.y);
                        settings["sourceEdges"] = sdf.sourceEdges.ToString();
                        settings["contourOffset"] = sdf.contourOffset;
                        settings["insideDistance"] = sdf.insideDistance;
                        settings["outsideDistance"] = sdf.outsideDistance;
                        settings["profile"] = WhimTexCurveTexture.Format(sdf.profile);
                        settings["encoding"] = sdf.encoding.ToString();
                        entry["gradientKeys"] = GradientSnapshot(sdf.gradient);
                    }
                    if (layer?.Behaviour is NormalMapLayerBehaviour normal) settings["normalMap"] = NormalMapSnapshot(normal);
                    if (layer?.Behaviour is BlurLayerBehaviour blur) settings["blur"] = BlurSnapshot(blur);
                    if (layer?.Behaviour is SharpenLayerBehaviour sharpen) settings["sharpen"] = SharpenSnapshot(sharpen);
                    if (layer?.Behaviour is MakeSeamlessLayerBehaviour seamless) settings["makeSeamless"] = MakeSeamlessSnapshot(seamless);
                    if (layer?.Behaviour is NoiseLayerBehaviour noise) settings["noise"] = NoiseSnapshot(noise);
                    if (layer?.Behaviour is ShaderLayerBehaviour shader) settings["shader"] = ShaderSnapshot(shader, document);
                    if (layer?.Behaviour is ShapeLayerBehaviour shape) settings["shape"] = ShapeSnapshot(shape);
                    if (layer?.Behaviour is VectorLayerBehaviour vector) settings["vector"] = WhimTexDocumentJson.VectorSnapshot(vector, document);
                    if (layer?.Behaviour is MorphGroupLayerBehaviour morph) settings["morphGroup"] = WhimTexDocumentJson.GroupSnapshot(morph, document);
                    if (layer?.Behaviour is BooleanGroupLayerBehaviour booleanGroup) settings["booleanGroup"] = WhimTexDocumentJson.GroupSnapshot(booleanGroup, document);
                    if (layer?.Behaviour is TextLayerBehaviour text)
                    {
                        settings["text"] = TextSnapshot(text);
                        entry["fontAvailable"] = text.FontAvailable;
                        entry["resolvedFont"] = text.ResolvedFont;
                        if (text.Notice != null) entry["warnings"] = new JArray(text.Notice);
                    }
                    if (layer?.Behaviour is GradientLayerBehaviour gradient)
                    {
                        entry["gradientType"] = gradient.gradientType.ToString();
                        entry["gradientKeys"] = GradientSnapshot(gradient.gradient);
                        entry["freeform"] = FreeformSnapshot(gradient.freeform);
                        entry["mesh"] = MeshSnapshot(gradient.mesh);
                    }
                    layers.Add(entry);
                    if (layer?.AsGroup() is Layer group) Collect(group.layers, layer.Id);
                }
            }
        }

        private static JObject GradientSnapshot(WhimTexGradient gradient)
        {
            var result = WriteGradient(gradient ?? new WhimTexGradient());
            if (gradient == null) { result["colors"] = new JArray(); result["alphas"] = new JArray(); }
            return result;
        }

        private static JObject BrushSnapshot(DrawingLayerBehaviour layer)
        {
            BrushDynamics dynamics = layer.brushDynamics ?? new BrushDynamics();
            return new JObject
            {
                ["opacity"] = dynamics.opacity, ["flow"] = dynamics.flow, ["pressure"] = dynamics.pressure, ["scatter"] = dynamics.scatter,
                ["pressureSize"] = PressureSnapshot(dynamics.pressureSize),
                ["pressureOpacity"] = PressureSnapshot(dynamics.pressureOpacity),
                ["pressureFlow"] = PressureSnapshot(dynamics.pressureFlow),
                ["writeChannels"] = dynamics.writeChannels,
                ["scatterBias"] = dynamics.scatterBias,
                ["sizeJitter"] = dynamics.sizeJitter,
                ["angleJitter"] = dynamics.angleJitter,
                ["flipX"] = dynamics.flipX, ["flipY"] = dynamics.flipY,
                ["angleOffset"] = dynamics.angleOffset,
                ["rotationMode"] = dynamics.rotationMode.ToString(),
                ["randomAlgorithm"] = dynamics.randomAlgorithm.ToString(),
                ["tintGradientKeys"] = GradientSnapshot(dynamics.tintGradient),
                ["tip"] = dynamics.tip != null ? AssetDatabase.GetAssetPath(dynamics.tip) : null,
                ["tipChannel"] = dynamics.tipChannel.ToString(), ["blend"] = dynamics.blend.ToString(), ["seed"] = dynamics.seed,
                ["tipSdf"] = dynamics.tipSdf, ["tipGradientKeys"] = GradientSnapshot(dynamics.tipGradient),
                ["proceduralMode"] = dynamics.proceduralMode.ToString(),
                ["blendApplication"] = dynamics.blendApplication.ToString(),
                ["color"] = Json(layer.brushColor), ["size"] = layer.brushSize, ["hardness"] = layer.brushHardness,
                ["spacing"] = layer.brushSpacing, ["mirrorX"] = layer.mirrorAcrossVerticalAxis, ["mirrorY"] = layer.mirrorAcrossHorizontalAxis,
                ["center"] = Json(layer.patternCenter), ["repeat"] = layer.repeatMode.ToString(), ["repeatCount"] = layer.repeatCount,
                ["radialStartAngle"] = layer.radialStartAngle,
                ["mirrorAngle"] = layer.mirrorAngle,
                ["repeatSecondaryCount"] = layer.repeatSecondaryCount, ["elements"] = layer.repeatElementMode.ToString(), ["boundary"] = layer.repeatBoundaryMode.ToString()
            };
        }

        private static JObject PressureSnapshot(BrushPressureBinding binding) => new JObject
            { ["enabled"] = binding?.enabled ?? false, ["curve"] = WhimTexCurveTexture.Format(binding?.curve) };

        private static string TypeName(Layer layer) =>
            layer?.Behaviour is PendingLayerBehaviour ? "pending" :
            LayerTypeRegistry.Find(layer?.Behaviour?.GetType())?.ApiId ??
            (layer?.IsGroup == true ? "group" : layer?.Behaviour?.GetType().Name ?? "missing");
    }
}
