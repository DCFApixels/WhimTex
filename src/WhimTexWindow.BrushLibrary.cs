using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace DCFApixels.WhimTex
{
    public sealed partial class WhimTexWindow
    {
        [SerializeField] private bool brushLibraryExpanded;
        [NonSerialized] private Button brushLibraryTab;
        [NonSerialized] private BrushLibraryView brushLibrary;
        [NonSerialized] private BrushLibraryHistory brushHistory = new BrushLibraryHistory();

        [Serializable]
        private sealed class BrushLibraryHistory
        {
            public List<string> favorites = new List<string>();
            public List<string> recent = new List<string>();
            public List<string> folders = new List<string>();
            [Serializable] public sealed class Alias { public string id, name; }
            public List<Alias> aliases = new List<Alias>();

            [Serializable] public sealed class Link { public string path, id; }
            public List<Link> links = new();

            internal void Track(string path, string id)
            {
                if (string.IsNullOrEmpty(id)) return;
                links ??= new();
                var link = links.Find(l => l.path == path);
                if (link == null) links.Add(new Link { path = path, id = id });
                else link.id = id;
            }

            internal string Name(string id) => aliases?.Find(a => a.id == id)?.name ?? Path.GetFileNameWithoutExtension(id);

            internal void SetName(string id, string name)
            {
                aliases ??= new List<Alias>();
                aliases.RemoveAll(a => a.id == id);
                if (name != null && name != Path.GetFileNameWithoutExtension(id)) aliases.Add(new Alias { id = id, name = name });
            }
        }

        private void PruneBrushLinks()
        {
            brushHistory.links?.RemoveAll(l => l.path != paintSettings.Preset && l.path != alternateBrush.Preset &&
                !brushHistory.favorites.Contains(l.path) && !brushHistory.recent.Contains(l.path));
        }

        private void ShowBrushLibrary(bool show)
        {
            brushLibraryExpanded = show;
            if (show) brushesExpanded = commentsExpanded = postFxExpanded = uvExpanded = lightsExpanded = false;
            RefreshPostFxPanel();
        }

        private sealed partial class BrushLibraryView : VisualElement
        {
            private sealed class Entry
            {
                internal readonly string id, title, folder;
                internal readonly Func<BrushPresetLibrary.Preset> create;
                internal string recipeName;
                internal volatile string presetId;
                internal volatile bool readFailed;

                internal readonly long created, modified, length;
                internal readonly string diskPath;
                internal int count;
                internal bool IsFolder => id == null;

                // The source picker already exposes the roots. Show their contents directly.
                internal static string Location(string path) =>
                    path.IndexOf('/') < 0 || path == "Project/Assets" ? null : path;

                internal Entry(Entry source, string name)
                {
                    id = source.id;
                    diskPath = source.diskPath;
                    created = source.created;
                    modified = source.modified;
                    length = source.length;
                    folder = source.folder;
                    title = name;
                    recipeName = source.recipeName;
                    presetId = source.presetId;
                    create = source.create;
                }

                internal Entry(string path, string name)
                {
                    folder = path;
                    title = name;
                }

                internal bool Matches(string query) => string.IsNullOrEmpty(query) ||
                    title.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    folder.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;

                internal void ReadRecipe()
                {
                    if (recipeName != null) return;
                    try { recipeName = BrushPresetLibrary.ReadRecipe(id).ToString(); }
                    catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
                    {
                        // Unreadable presets remain accessible in All Types.
                        readFailed = true;
                        recipeName = string.Empty;
                    }
                }

                internal Entry(string path) : this(path, BrushPresetLibrary.LibraryPath(path), false) { }

                internal Entry(string path, string label, bool directory, long created = 0, long modified = 0, long length = 0)
                {
                    diskPath = path;
                    this.created = created;
                    this.modified = modified;
                    this.length = length;
                    id = directory ? null : path;
                    title = directory ? Path.GetFileName(path) : Path.GetFileNameWithoutExtension(path);
                    folder = directory ? label : label.Substring(0, label.LastIndexOf('/'));
                }

                internal Entry(string name, float size, float hardness, BrushRecipe mode = BrushRecipe.Paint,
                    float spacing = .16f, float flow = 1f, float scatter = 0f, float jitter = 0f)
                {
                    id = "Built-in/" + name;
                    title = name;
                    folder = "Built-in";
                    recipeName = mode.ToString();
                    // Applying a preset transfers ownership of its dynamics to that mouse button.
                    create = () => new BrushPresetLibrary.Preset
                    {
                        size = size, hardness = hardness, spacing = spacing, mix = BrushMix.Create(mode),
                        dynamics = new BrushDynamics { flow = flow, scatter = scatter, sizeJitter = jitter }
                    };
                }
            }

            private static readonly Entry[] BuiltIn =
            {
                new Entry("Hard Round", 24, 1),
                new Entry("Soft Round", 56, 0),
                new Entry("Fine Liner", 4, 1, spacing: .1f),
                new Entry("Airbrush", 80, 0, flow: .08f),
                new Entry("Dots", 14, 1, spacing: 1.5f),
                new Entry("Spray", 8, .85f, spacing: .32f, scatter: 1.6f, jitter: .75f),
                new Entry("Wet Paint", 36, .65f, BrushRecipe.Mix),
                new Entry("Blur", 48, .35f, BrushRecipe.Blur),
                new Entry("Smudge", 36, .55f, BrushRecipe.Smudge),
                new Entry("Hard Eraser", 32, 1, BrushRecipe.Erase),
                new Entry("Soft Eraser", 56, .1f, BrushRecipe.Erase)
            };

            private readonly WhimTexWindow owner;
            private readonly Label leftName, rightName;
            private readonly VisualElement frame = new VisualElement { name = "brushLocator", pickingMode = PickingMode.Ignore };
            private readonly ScrollView scroll;
            private Entry destination;
            private double flashStart;
            private readonly List<Entry> entries = new List<Entry>();
            private readonly List<Entry> results = new List<Entry>();
            private readonly List<Row> bound = new List<Row>();
            private readonly ListView list;
            private readonly Label empty;
            private readonly Dictionary<(string folder, string type), float> positions = new();
            private (string folder, string type) positionKey;
            private float? restoreY;
            private string currentFolder, returnFrom;
            private readonly DropdownField category, recipe;
            private readonly Queue<Entry> pendingRecipes = new Queue<Entry>();
            private readonly ToolbarSearchField search;
            private readonly IVisualElementScheduledItem previews;
            private bool open;

            internal BrushLibraryView(WhimTexWindow window)
            {
                owner = window;
                name = "brushLibrary";
                AddToClassList("whimtex-post-fx-drawer");
                AddToClassList("whimtex-post-fx-drawer--hidden");
                var title = new Label("Brush Library") { name = "brushLibraryTitle", pickingMode = PickingMode.Ignore };
                title.AddToClassList("whimtex-canvas-drawer-title");
                AddCanvasDrawerHeader(this).Add(title);
                var links = new VisualElement { name = "brushButtons" };
                links.AddToClassList("whimtex-brush-preset-row");
                Add(links);
                leftName = AddLink(links, false);
                rightName = AddLink(links, true);

                var filters = new VisualElement();
                filters.AddToClassList("whimtex-brush-library-filters");
                category = new DropdownField(new List<string> { "All", "Favorites", "Recent", "Built-in", "User", "Project" }, 0)
                    { name = "brushLibraryFilter" };
                var types = new List<string> { "All Types" };
                types.AddRange(Enum.GetNames(typeof(BrushRecipe)));
                recipe = new DropdownField(types, 0) { name = "brushLibraryType" };
                search = new ToolbarSearchField { name = "brushLibrarySearch" };
                filters.Add(category);
                filters.Add(recipe);
                filters.Add(search);
                Add(filters);
                BuildFolderPath();
                BuildNameEditor();
                empty = new Label();
                empty.AddToClassList("whimtex-brush-library-empty");
                Add(empty);
                previews = schedule.Execute(RenderNext).Every(16);
                previews.Pause();
                list = new ListView
                {
                    name = "brushLibraryList", fixedItemHeight = 48, selectionType = SelectionType.None,
                    virtualizationMethod = CollectionVirtualizationMethod.FixedHeight,
                    makeItem = () => new Row(this),
                    bindItem = (element, index) => ((Row)element).Bind(index, results[index]),
                    unbindItem = (element, _) => ((Row)element).Unbind(),
                    itemsSource = results
                };
                scroll = list.Q<ScrollView>();
                scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
                scroll.verticalScroller.valueChanged += TrackScroll;
                scroll.contentViewport.RegisterCallback<GeometryChangedEvent>(_ => { if (open) previews.Resume(); });
                Add(list);
                list.AddManipulator(new ContextualMenuManipulator(BuildFolderMenu));
                empty.AddManipulator(new ContextualMenuManipulator(BuildFolderMenu));
                category.RegisterValueChangedCallback(_ => OpenFolder(null));
                recipe.RegisterValueChangedCallback(_ => Filter());
                search.RegisterValueChangedCallback(_ => Filter());
                var footer = new VisualElement();
                footer.AddToClassList("whimtex-brush-preset-row");
                footer.Add(new Button(Reload) { name = "refreshBrushLibrary", text = "↻", tooltip = "Refresh brush library" });
                newFolder.Add(new LayerActionIcon(LayerActionIcon.Kind.AddFolder));
                newFolder.clicked += BeginFolder;
                footer.Add(newFolder);
                var save = new Button(owner.SaveBrushPresetAs) { text = "Save As…", name = "saveBrushPreset" };
                save.AddToClassList("whimtex-brush-button");
                footer.Add(save);
                footer.Add(new Button(owner.ShowBrushLibraryMenu) { text = "⋮", name = "brushLibraryMenu" });
                Add(footer);
                BuildFolderDrag();
                monitor = schedule.Execute(PollLibrary).Every(75);
                monitor.Pause();
                RegisterCallback<AttachToPanelEvent>(_ => RestoreLinks());
                RegisterCallback<DetachFromPanelEvent>(_ => ShutdownLibrary());
            }

            private Label AddLink(VisualElement parent, bool right)
            {
                var link = new Button(() => Locate(right)) { name = right ? "brushRMB" : "brushLMB" };
                link.AddToClassList("whimtex-brush-button");
                link.AddToClassList("whimtex-channel-button--enabled");
                var mouse = new BrushMouseIcon();
                mouse.SetButtons(!right, right);
                link.Add(mouse);
                var label = new Label { pickingMode = PickingMode.Ignore, enableRichText = false };
                link.Add(label);
                parent.Add(link);
                return label;
            }

            private void RefreshLink(Label label, int button)
            {
                var brush = owner.BrushForButton(button);
                bool custom = string.IsNullOrEmpty(brush.Preset);
                label.text = custom ? brush.mix.Recipe.ToString() : owner.brushHistory.Name(brush.Preset);
                var side = button == 0 ? "left" : "right";
                label.parent.tooltip = custom ? $"No preset assigned to the {side} mouse button." :
                    $"Find the {side} mouse button preset: {label.text}";
            }

            private void Locate(bool right)
            {
                string id = owner.BrushForButton(right ? 1 : 0).Preset;
                var target = entries.Find(item => !item.IsFolder && item.id == id);
                if (target == null)
                {
                    owner.ShowNotification(new GUIContent(string.IsNullOrEmpty(id) ?
                        "This brush has no assigned preset." : "Preset not found in the library."));
                    return;
                }

                StartLocator(target, right);
                if (!results.Contains(target))
                {
                    if (!InCategory(target)) category.SetValueWithoutNotify(category.choices[0]);
                    if (!target.Matches(search.value?.Trim())) search.SetValueWithoutNotify(string.Empty);
                    if (recipe.index != 0)
                    {
                        target.ReadRecipe();
                        if (target.recipeName != recipe.value) recipe.SetValueWithoutNotify(recipe.choices[0]);
                    }
                    if (!FlatList) currentFolder = Entry.Location(target.folder);
                    RebuildList();
                }
            }

            private void StartLocator(Entry target, bool right = false)
            {
                ClearLocator();
                frame.EnableInClassList("whimtex-brush-locator--right", right);
                frame.EnableInClassList("whimtex-brush-locator--folder", target.IsFolder);
                destination = target;
                flashStart = 0;
                frame.style.opacity = 1;
                previews.Resume();
            }

            private void ClearLocator()
            {
                renameOnReveal = false;
                returnFrom = null;
                destination = null;
                frame.RemoveFromHierarchy();
            }

            private void UpdateLocator()
            {
                if (restoreY.HasValue || destination != null && flashStart == 0)
                {
                    float height = scroll.contentViewport.layout.height;
                    if (!(height > 0)) return;
                    float y = restoreY ?? scroll.scrollOffset.y;
                    if (destination != null)
                    {
                        int index = results.IndexOf(destination);
                        if (index < 0) { ClearLocator(); return; }
                        float top = index * list.fixedItemHeight;
                        // Going back keeps the previous view. Only move enough to reveal the folder.
                        y = destination.IsFolder || renameOnReveal
                            ? Mathf.Clamp(y, Mathf.Min(top, top + list.fixedItemHeight - height), top)
                            : top + (list.fixedItemHeight - height) * .5f;
                    }
                    scroll.scrollOffset = new Vector2(0, Mathf.Clamp(y, 0, Mathf.Max(0, scroll.verticalScroller.highValue)));
                    restoreY = null;
                }
                if (destination == null) return;

                if (renameOnReveal)
                {
                    if (editingRow == null)
                    {
                        foreach (var row in bound)
                            if (row.item == destination) { EditName(row); break; }
                        return;
                    }

                    // ListView can restore its own focus while binding recycled rows.
                    if (itemName.panel == null || !(itemName.layout.width > 0)) return;
                    itemName.Focus();
                    if (itemName.focusController?.focusedElement is VisualElement focused &&
                        (focused == itemName || itemName.Contains(focused)))
                    {
                        itemName.SelectAll();
                        ClearLocator();
                    }
                    return;
                }

                // Virtualization may rebind the row after a filter change. Wait for the frame to be
                // laid out before starting its one-second fade, even on a slow editor update.
                if (frame.parent == null)
                {
                    foreach (var row in bound)
                        if (row.item == destination) { row.Add(frame); break; }
                    if (flashStart == 0) return;
                }
                if (flashStart == 0)
                {
                    if (frame.panel != null && frame.layout.width > 0) flashStart = EditorApplication.timeSinceStartup;
                    return;
                }

                float elapsed = (float)(EditorApplication.timeSinceStartup - flashStart);
                if (elapsed >= 1) ClearLocator();
                else frame.style.opacity = 1 - Mathf.SmoothStep(0, 1, elapsed);
            }

            private void EditBrush(Entry item, bool right)
            {
                if (owner.BrushForButton(right ? 1 : 0).Preset == item.id)
                {
                    if (!owner.SelectBrushSlot(right)) return;
                }
                else if (!owner.LoadBrushPreset(item.id, item.create, right)) return;
                owner.brushesExpanded = true;
                owner.RefreshPostFxPanel();
            }

            internal void SetOpen(bool value)
            {
                if (open == value) return;
                open = value;
                EnableInClassList("whimtex-post-fx-drawer--hidden", !value);
                if (open)
                {
                    RefreshSelection();
                    OpenIndex();
                    int selected = results.FindIndex(item => !item.IsFolder && item.id == owner.selectedBrushPreset);
                    if (selected > 0 && !restoreY.HasValue) list.ScrollToItem(selected);
                }
                else
                {
                    if (!restoringLinks) monitor.Pause();
                    SavePosition();
                    CancelRename();
                    CancelDrag();
                    ClearLocator();
                    previews.Pause();
                    foreach (var row in bound) row.ReleasePreview();
                    ReleasePreviewLayers();
                    resumeAfter = 0;
                    entries.Clear();
                    pendingRecipes.Clear();
                    results.Clear();
                    previousCount = 0;
                    list.RefreshItems();
                }
            }

            private void ShowIndex()
            {
                entries.Clear();
                entries.AddRange(index.sorted);
                entries.AddRange(BuiltIn);
                if (owner.brushHistory.aliases != null)
                    foreach (var alias in owner.brushHistory.aliases)
                    {
                        int index = entries.FindIndex(e => !e.IsFolder && e.id == alias.id);
                        if (index >= 0 && !CanWrite(entries[index].folder)) entries[index] = new Entry(entries[index], alias.name);
                    }
                while (currentFolder != null && !entries.Exists(e => Inside(e.folder, currentFolder)))
                    currentFolder = Parent(currentFolder);
                float y = scroll.scrollOffset.y;
                Filter();
                if (FlatList && y > 0 && results.Count > 0)
                {
                    restoreY = y;
                    previews.Resume();
                }
            }

            private bool FlatList => !string.IsNullOrWhiteSpace(search.value) ||
                category.value == "Favorites" || category.value == "Recent";

            private static bool Inside(string path, string parent) => path == parent ||
                (path.Length > parent.Length && path[parent.Length] == '/' && path.StartsWith(parent, StringComparison.Ordinal));

            private static string Parent(string path) => Entry.Location(path.Substring(0, path.LastIndexOf('/')));

            private void SavePosition()
            {
                if (positionKey.folder != null && !restoreY.HasValue)
                    positions[positionKey] = scroll.scrollOffset.y;
                positionKey = default;
                restoreY = null;
            }

            private void OpenFolder(string path, bool goingBack = false)
            {
                CancelRename();
                ClearLocator();
                if (goingBack) returnFrom = currentFolder;
                currentFolder = path;
                RebuildList();
            }

            private void GoUp()
            {
                if (currentFolder != null && !FlatList) OpenFolder(Parent(currentFolder), true);
            }

            internal string SaveDirectory(bool project)
            {
                if (!open || FlatList || currentFolder == null) return null;
                return project && !ProjectFolder(currentFolder) ? null : DirectoryPath(currentFolder);
            }

            private bool InCategory(Entry entry) => category.value switch
            {
                "All" => true,
                "Favorites" => owner.brushHistory.favorites.Contains(entry.id),
                "Recent" => owner.brushHistory.recent.Contains(entry.id),
                _ => Inside(entry.folder, category.value)
            };

            internal void RefreshRecent()
            {
                if (open && category.value == "Recent") Filter();
            }

            internal void Filter()
            {
                ClearLocator();
                RebuildList();
            }

            private void RebuildList()
            {
                if (!open) return;
                SavePosition();
                string query = search.value?.Trim();
                var history = owner.brushHistory;
                bool browse = !FlatList;
                newFolder.SetEnabled(browse && category.value != "Built-in" && CanWrite(FolderHere));
                if (!newFolder.enabledSelf) CancelRename();
                newFolder.tooltip = category.value == "All" && currentFolder == null ? "New Folder (User)" : "New Folder";
                RefreshFolderPath();
                pendingRecipes.Clear();
                results.Clear();
                var folders = new Dictionary<string, Entry>(StringComparer.Ordinal);
                foreach (var entry in entries)
                {
                    if (entry.IsFolder && (!browse || recipe.index != 0 || currentFolder == entry.folder)) continue;
                    if (!InCategory(entry) || !entry.Matches(query)) continue;
                    if (browse && currentFolder != null && !Inside(entry.folder, currentFolder)) continue;
                    if (recipe.index != 0 && entry.recipeName != recipe.value)
                    {
                        if (entry.recipeName == null) pendingRecipes.Enqueue(entry);
                        continue;
                    }
                    if (!browse || Entry.Location(entry.folder) == currentFolder)
                    {
                        results.Add(entry);
                        continue;
                    }

                    // Count matching brushes in the whole subtree, but only show the immediate child.
                    string path = entry.folder;
                    int start = currentFolder != null ? currentFolder.Length + 1 :
                        path.StartsWith("Project/Assets/", StringComparison.Ordinal) ? "Project/Assets/".Length : path.IndexOf('/') + 1;
                    int end = path.IndexOf('/', start);
                    if (end >= 0) path = path.Substring(0, end);
                    if (!folders.TryGetValue(path, out var folder))
                        folders.Add(path, folder = new Entry(path, path.Substring(start)));
                    if (!entry.IsFolder) folder.count++;
                }
                if (folders.Count > 0)
                {
                    var children = new List<Entry>(folders.Values);
                    children.Sort((a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.title, b.title));
                    results.InsertRange(0, children);
                }
                if (pendingRecipes.Count > 0) previews.Resume();
                if (category.value == "Recent")
                    results.Sort((a, b) => history.recent.IndexOf(a.id).CompareTo(history.recent.IndexOf(b.id)));
                empty.text = pendingRecipes.Count > 0 ? "Reading brush types…" :
                    recipe.index != 0 || !string.IsNullOrEmpty(query) ? "No matching brushes." : category.value switch
                {
                    "Favorites" => "Click the star next to a brush to add it here.",
                    "Recent" => "Choose a brush to see it here.",
                    _ => currentFolder == null ? "No saved brushes in this location." : "This folder is empty."
                };
                empty.EnableInClassList("whimtex-hidden", results.Count != 0);
                RefreshRows();
                if (pendingRecipes.Count > 0) return;
                if (browse)
                {
                    positionKey = (currentFolder ?? category.value, recipe.value);
                    if (positions.TryGetValue(positionKey, out var saved) && results.Count > 0)
                    {
                        restoreY = saved;
                        previews.Resume();
                    }
                    if (returnFrom != null)
                    {
                        var child = results.Find(e => e.IsFolder && Inside(returnFrom, e.folder));
                        returnFrom = null;
                        if (child != null) StartLocator(child);
                    }
                }
                if (destination == null && !restoreY.HasValue && results.Count > 0) list.ScrollToItem(0);
            }

            // The drawer owns completed images. Rows only borrow them while bound.
            // At 192 x 64 RGBA, 128 entries use 6 MiB of pixel data per window.
            private const int PreviewCapacity = 128;
            private readonly LinkedList<(Entry source, RenderTexture image, string label)> thumbnails = new();
            private readonly DrawingLayerBehaviour[] previewLayers = new DrawingLayerBehaviour[3];
            private Material previewDisplay;
            private Row renderingRow;
            private IEnumerator<object> stroke;
            private float scrollAnchor;
            private double scrollStarted, resumeAfter;

            private void TrackScroll(float y)
            {
                if (!open) return;
                double now = EditorApplication.timeSinceStartup;
                // Include small, frequent wheel deltas in the same motion.
                bool fast = Mathf.Abs(y - scrollAnchor) >= list.fixedItemHeight * .5f;
                if (fast) resumeAfter = now + .09;
                if (fast || now - scrollStarted >= .06)
                {
                    scrollAnchor = y;
                    scrollStarted = now;
                }
                previews.Resume();
            }

            private bool Visible(Row row)
            {
                float top = row.index * list.fixedItemHeight - scroll.scrollOffset.y;
                return top < scroll.contentViewport.layout.height && top > -list.fixedItemHeight;
            }

            private void CachePreview(Entry entry, RenderTexture image, string label)
            {
                // Display aliases get a fresh Entry. Track the indexed file itself.
                if (index.files.TryGetValue(entry.id, out var file)) entry = file;
                thumbnails.AddFirst((entry, image, label));
                if (thumbnails.Count > PreviewCapacity) DropPreview(thumbnails.Last);
            }

            private RenderTexture FindPreview(Entry entry, out string label)
            {
                label = null;
                for (var node = thumbnails.First; node != null; node = node.Next)
                {
                    var cached = node.Value;
                    if (cached.source.id != entry.id) continue;
                    if (cached.image == null || !cached.image.IsCreated())
                    {
                        DropPreview(node);
                        break;
                    }
                    thumbnails.Remove(node);
                    thumbnails.AddFirst(node);
                    label = cached.label;
                    return cached.image;
                }
                return null;
            }

            private void DropPreview(LinkedListNode<(Entry source, RenderTexture image, string label)> node)
            {
                thumbnails.Remove(node);
                if (node.Value.image != null) DestroyImmediate(node.Value.image);
            }

            private void MovePreviews(string source, string dest, BrushIndex next)
            {
                string prefix = source + Path.DirectorySeparatorChar;
                for (var node = thumbnails.First; node != null; node = node.Next)
                {
                    var (old, image, label) = node.Value;
                    if (old.create != null || old.id != source && !old.id.StartsWith(prefix, StringComparison.Ordinal)) continue;
                    if (next.files.TryGetValue(dest + old.id.Substring(source.Length), out var moved)
                        && !moved.IsFolder && old.modified == moved.modified && old.length == moved.length)
                    {
                        moved.presetId ??= old.presetId;
                        moved.recipeName ??= old.recipeName;
                        node.Value = (moved, image, label);
                    }
                }
            }

            private void InstallIndex(BrushIndex next)
            {
                // The scanner reuses Entry instances for unchanged files.
                index = next;
                for (var node = thumbnails.First; node != null;)
                {
                    var entry = node.Value.source;
                    var following = node.Next;
                    if (entry.create == null && (!next.files.TryGetValue(entry.id, out var file) || file != entry))
                        DropPreview(node);
                    node = following;
                }
            }

            private void ReleasePreviewLayers()
            {
                for (int i = 0; i < previewLayers.Length; i++)
                {
                    previewLayers[i]?.ReleaseTransientResources();
                    previewLayers[i] = null;
                }
                if (previewDisplay != null) DestroyImmediate(previewDisplay);
                previewDisplay = null;
            }

            private void RefreshRows()
            {
                if (previousCount != results.Count)
                {
                    previousCount = results.Count;
                    list.RefreshItems();
                    return;
                }
                List<int> changed = null;
                foreach (var row in bound)
                {
                    int i = row.index;
                    if ((uint)i >= (uint)results.Count) continue;
                    var next = results[i];
                    if (row.item == next || next.IsFolder && row.item.IsFolder &&
                        row.item.folder == next.folder && row.item.count == next.count)
                    {
                        row.item = next;
                        row.RefreshSelection();
                    }
                    else (changed ??= new List<int>()).Add(i);
                }
                if (changed != null)
                    foreach (int i in changed) list.RefreshItem(i);
            }

            private int previousCount;

            internal void RefreshSelection()
            {
                if (!open) return;
                RefreshLink(leftName, 0);
                RefreshLink(rightName, 1);
                foreach (var row in bound) row.RefreshSelection();
            }

            // One in-flight payload per library bounds memory even with very large tips.
            private Task<(BrushPresetLibrary.Payload data, Exception error)> decoding;
            private CancellationTokenSource cancelDecode;
            private Row decodingRow;

            private void CancelPreview(Row row)
            {
                if (row == decodingRow)
                {
                    decodingRow = null;
                    cancelDecode.Cancel();
                    cancelDecode.Dispose();
                    cancelDecode = null;
                    decoding = null;
                }
                if (row != renderingRow) return;
                var current = stroke;
                stroke = null;
                renderingRow = null;
                var previous = RenderTexture.active;
                bool srgb = GL.sRGBWrite;
                try { current?.Dispose(); }
                finally { RenderTexture.active = previous; GL.sRGBWrite = srgb; }
            }

            private void StartPreview(Row row, string path)
            {
                cancelDecode = new CancellationTokenSource();
                var token = cancelDecode.Token;
                decodingRow = row;
                decoding = Task.Run<(BrushPresetLibrary.Payload, Exception)>(() =>
                {
                    try { return (BrushPresetLibrary.ReadPreviewPayload(path, token), null); }
                    catch (Exception error) { return (null, error); }
                });
            }

            private void RenderNext()
            {
                if (!open || owner.paintingLayer != null || EditorApplication.isUpdating || EditorApplication.isCompiling) return;
                if (pendingRecipes.Count > 0)
                {
                    if (pressed != null || editingRow != null || EditorApplication.timeSinceStartup < resumeAfter) return;
                    double deadline = EditorApplication.timeSinceStartup + .003;
                    do { pendingRecipes.Dequeue().ReadRecipe(); }
                    while (pendingRecipes.Count > 0 && EditorApplication.timeSinceStartup < deadline);
                    if (pendingRecipes.Count == 0) RebuildList();
                    return;
                }
                UpdateLocator();
                if (EditorApplication.timeSinceStartup < resumeAfter || !(scroll.contentViewport.layout.height > 0)) return;
                if (renderingRow != null && !Visible(renderingRow)) CancelPreview(renderingRow);
                if (decodingRow != null && !Visible(decodingRow)) CancelPreview(decodingRow);
                if (decoding != null)
                {
                    if (!decoding.IsCompleted) return;
                    var result = decoding.Result;
                    var ready = decodingRow;
                    CancelPreview(ready);
                    if (result.error != null) { ready.Fail(result.error); return; }
                    renderingRow = ready;
                    stroke = ready.Render(result.data);
                }
                if (renderingRow == null)
                {
                    foreach (var row in bound)
                    {
                        if (!row.pending || !Visible(row)) continue;
                        if (row.item.create == null) { StartPreview(row, row.item.id); return; }
                        renderingRow = row;
                        stroke = row.Render(null);
                        break;
                    }
                    if (renderingRow == null)
                    {
                        if (destination == null && !restoreY.HasValue) previews.Pause();
                        return;
                    }
                }

                // A single input (or a texture upload) is indivisible. Yield between
                // inputs, never expose half a stroke or keep render state across ticks.
                var previous = RenderTexture.active;
                bool srgb = GL.sRGBWrite;
                try
                {
                    GL.sRGBWrite = false;
                    double deadline = EditorApplication.timeSinceStartup + .002;
                    do
                    {
                        if (!stroke.MoveNext())
                        {
                            stroke = null;
                            renderingRow = null;
                            return;
                        }
                    }
                    while (EditorApplication.timeSinceStartup < deadline);
                }
                catch (Exception error)
                {
                    var failed = renderingRow;
                    CancelPreview(failed);
                    failed.Fail(error);
                }
                finally { RenderTexture.active = previous; GL.sRGBWrite = srgb; }
            }

            private void Activate(Entry selected, bool right)
            {
                if (selected.IsFolder) OpenFolder(selected.folder);
                else owner.LoadBrushPreset(selected.id, selected.create, right);
            }

            private sealed class Row : VisualElement
            {
                private readonly BrushLibraryView view;
                private readonly Button star;
                internal readonly Button menu;
                internal readonly Button choose;
                private readonly LayerActionIcon folderIcon = new LayerActionIcon(LayerActionIcon.Kind.Group);
                internal readonly Label title;
                private readonly Label detail;
                private readonly BrushMouseIcon mouse = new BrushMouseIcon { name = "brushAssignment" };
                private readonly Image sample;
                internal Entry item;
                internal int index;
                internal bool pending;

                internal Row(BrushLibraryView view)
                {
                    this.view = view;
                    AddToClassList("whimtex-brush-library-row");
                    choose = new Button { name = "chooseBrush", clickable = new Clickable(Choose) };
                    choose.clickable.activators.Add(new ManipulatorActivationFilter { button = MouseButton.RightMouse });
                    choose.AddToClassList("whimtex-brush-library-choice");
                    sample = new Image { scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                    choose.Add(folderIcon);
                    choose.Add(sample);
                    var labels = new VisualElement { pickingMode = PickingMode.Ignore };
                    labels.AddToClassList("whimtex-brush-library-labels");
                    title = new Label { enableRichText = false, pickingMode = PickingMode.Ignore };
                    detail = new Label { enableRichText = false, pickingMode = PickingMode.Ignore };
                    detail.AddToClassList("whimtex-brush-library-detail");
                    labels.Add(title);
                    labels.Add(detail);
                    choose.Add(labels);
                    choose.Add(mouse);
                    Add(choose);
                    star = new Button(ToggleFavorite) { name = "favoriteBrush" };
                    star.AddToClassList("whimtex-brush-library-star");
                    star.Add(new ShapeToolIcon(ShapeLayerBehaviour.ShapeKind.Star));
                    Add(star);
                    menu = CreateLayerMenuButton(ShowMenu);
                    menu.name = "brushRowMenu";
                    Add(menu);
                }

                private void ShowMenu()
                {
                    if (item != null) view.ItemMenu(item).ShowAsContext();
                }

                private void Choose(EventBase evt)
                {
                    bool right = evt switch
                    {
                        IPointerEvent pointer => pointer.button == 1,
                        IMouseEvent mouse => mouse.button == 1,
                        _ => view.owner.editingRightBrush
                    };
                    if (item != null) view.Activate(item, right);
                }

                internal void Bind(int rowIndex, Entry entry)
                {
                    if (item != null) Unbind();
                    index = rowIndex;
                    item = entry;
                    view.bound.Add(this);
                    title.text = item.title;
                    folderIcon.EnableInClassList("whimtex-hidden", !item.IsFolder);
                    sample.EnableInClassList("whimtex-hidden", item.IsFolder);
                    star.EnableInClassList("whimtex-hidden", item.IsFolder);
                    menu.tooltip = item.IsFolder ? "Folder options" : "Brush options";
                    choose.name = item.IsFolder ? "openBrushFolder" : "chooseBrush";
                    if (item.IsFolder)
                    {
                        choose.tooltip = item.folder;
                        detail.text = item.folder.Substring(0, item.folder.IndexOf('/')) + " · " + item.count + (item.count == 1 ? " brush" : " brushes");
                        EnableInClassList("whimtex-brush-library-row--selected", false);
                        EnableInClassList("whimtex-brush-library-row--right", false);
                        mouse.AddToClassList("whimtex-hidden");
                        return;
                    }
                    detail.text = item.folder;
                    choose.tooltip = item.folder + "/" + item.title + "\nLeft-click for LMB, right-click for RMB.";
                    RefreshSelection();
                    var cached = view.FindPreview(item, out string label);
                    if (cached != null)
                    {
                        sample.image = cached;
                        if (label != null) detail.text = label;
                        return;
                    }
                    pending = true;
                    view.previews.Resume();
                }

                internal void Unbind()
                {
                    if (view.editingRow == this) view.CancelRename();
                    if (view.frame.parent == this) view.frame.RemoveFromHierarchy();
                    view.bound.Remove(this);
                    item = null;
                    ReleasePreview();
                }

                internal void RefreshSelection()
                {
                    if (item.IsFolder) return;
                    bool left = view.owner.BrushForButton(0).Preset == item.id;
                    bool right = view.owner.BrushForButton(1).Preset == item.id;
                    EnableInClassList("whimtex-brush-library-row--selected", left || right);
                    EnableInClassList("whimtex-brush-library-row--right", right && !left);
                    mouse.SetButtons(left, right);
                    mouse.EnableInClassList("whimtex-hidden", !left && !right);
                    star.EnableInClassList("whimtex-brush-library-star--on", view.owner.brushHistory.favorites.Contains(item.id));
                }

                private void ToggleFavorite()
                {
                    if (item == null || item.IsFolder) return;
                    var favorites = view.owner.brushHistory.favorites;
                    if (!favorites.Remove(item.id))
                    {
                        favorites.Add(item.id);
                        if (item.create == null)
                            view.owner.brushHistory.Track(item.id, item.presetId ?? BrushPresetLibrary.TryIdentity(item.id));
                    }
                    else view.owner.PruneBrushLinks();
                    view.owner.SaveToolPreferences();
                    if (view.category.value == "Favorites") view.Filter();
                    else RefreshSelection();
                }

                internal IEnumerator<object> Render(BrushPresetLibrary.Payload data)
                {
                    Texture2D tip = null;
                    RenderTexture output = null;
                    try
                    {
                        var preset = item.create != null ? item.create() : BrushPresetLibrary.Materialize(item.id, data, out tip);
                        item.presetId = preset.presetId;
                        preset.dynamics.tip = tip;
                        var mix = preset.mix ?? new BrushMix();
                        mix.Normalize();
                        item.recipeName = mix.Recipe.ToString();
                        // Browsing a library must not compile a user shader.
                        if (preset.dynamics.source == BrushTipSource.HLSL && (tip == null || BrushTipProgram.ReadDynamic(preset.dynamics.hlslCode)))
                        {
                            pending = false;
                            detail.text = "Dynamic HLSL";
                            yield break;
                        }
                        yield return null;

                        const int width = 192, height = 64;
                        if (view.previewDisplay == null) view.previewDisplay = CreateBrushPreviewMaterial();
                        if (view.previewDisplay == null) throw new InvalidOperationException("Brush preview shader unavailable.");
                        var backdrop = DrawingLayerBehaviour.PreviewBackground(mix);
                        var layer = view.previewLayers[(int)backdrop];
                        if (layer == null)
                        {
                            layer = new DrawingLayerBehaviour();
                            try { layer.InitializePanel(width, height, backdrop, libraryThumbnail: true); }
                            catch { layer.ReleaseTransientResources(); throw; }
                            view.previewLayers[(int)backdrop] = layer;
                            yield return null;
                        }

                        // Neutral ink and a standard pressure ramp keep presets comparable.
                        var recipe = PaintToolSettings.ResolveRecipe(mix, preset.dynamics, preset.spacing);
                        float scale = Mathf.Min(1f, height * .5f / preset.size);
                        var parameters = new PaintStrokeParameters(Color.white, preset.size, preset.hardness, preset.spacing,
                            recipe == BrushRecipe.Erase, dynamics: preset.dynamics, pixelScale: scale).WithMix(mix, recipe);
                        output = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32)
                            { name = "Brush Library Preview", hideFlags = HideFlags.HideAndDontSave };
                        output.Create();
                        using var steps = layer.RenderPanelStroke(output, view.previewDisplay, recipe, mix, parameters, true, null);
                        while (steps.MoveNext()) yield return null;

                        string label = item.create == null ? null : $"{mix.Recipe} · {preset.size:0.#} px";
                        view.CachePreview(item, output, label);
                        sample.image = output;
                        output = null;
                        pending = false;
                        if (label != null) detail.text = label;
                    }
                    finally
                    {
                        if (tip != null) DestroyImmediate(tip);
                        if (output != null) DestroyImmediate(output);
                    }
                }

                internal void Fail(Exception error)
                {
                    pending = false;
                    item.readFailed = true;
                    detail.text = error is BrushPresetLibrary.UnsupportedVersionException unsupported
                        ? $"Unsupported v{unsupported.version}" : "Preview unavailable";
                    choose.tooltip = item.id + "\n" + error.Message;
                }

                internal void ReleasePreview()
                {
                    view.CancelPreview(this);
                    pending = false;
                    sample.image = null;
                }
            }
        }
    }
}
