using System;
using System.Collections.Generic;
using System.IO;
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
        }

        private void ShowBrushLibrary(bool show)
        {
            brushLibraryExpanded = show;
            if (show) brushesExpanded = commentsExpanded = postFxExpanded = uvExpanded = lightsExpanded = false;
            RefreshPostFxPanel();
        }

        private sealed class BrushLibraryView : VisualElement
        {
            private sealed class Entry
            {
                internal readonly string id, title, folder;
                internal readonly Func<BrushPresetLibrary.Preset> create;

                internal Entry(string path)
                {
                    id = path;
                    title = Path.GetFileNameWithoutExtension(path);
                    string label = BrushPresetLibrary.MenuLabel(path);
                    folder = label.Substring(0, label.LastIndexOf('/'));
                }

                internal Entry(string name, float size, float hardness, BrushRecipe mode = BrushRecipe.Paint,
                    float spacing = .16f, float flow = 1f, float scatter = 0f, float jitter = 0f)
                {
                    id = "Built-in/" + name;
                    title = name;
                    folder = "Built-in";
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
            private readonly WhimTexUI.ValueBindings slots = new WhimTexUI.ValueBindings();
            private readonly List<Entry> entries = new List<Entry>();
            private readonly List<Entry> results = new List<Entry>();
            private readonly List<Row> bound = new List<Row>();
            private readonly ListView list;
            private readonly Label empty;
            private readonly DropdownField category;
            private readonly ToolbarSearchField search;
            private readonly IVisualElementScheduledItem previews;
            private bool open;

            internal BrushLibraryView(WhimTexWindow window)
            {
                owner = window;
                name = "brushLibrary";
                AddToClassList("whimtex-post-fx-drawer");
                AddToClassList("whimtex-post-fx-drawer--hidden");
                AddCanvasDrawerActivationHeader(this, "Brush Library", "brushLibraryTitle",
                    "editBrush", "Edit Brush", () =>
                    {
                        if (owner.canvasTool != CanvasTool.Brush) owner.SetCanvasTool(CanvasTool.Brush);
                        owner.brushesExpanded = true;
                        owner.RefreshPostFxPanel();
                    });
                owner.BuildBrushButtons(this, slots, true);

                var filters = new VisualElement();
                filters.AddToClassList("whimtex-brush-library-filters");
                category = new DropdownField(new List<string> { "All", "Favorites", "Recent", "Built-in", "User", "Project" }, 0)
                    { name = "brushLibraryFilter" };
                search = new ToolbarSearchField { name = "brushLibrarySearch" };
                filters.Add(category);
                filters.Add(search);
                Add(filters);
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
                    bindItem = (element, index) => ((Row)element).Bind(results[index]),
                    unbindItem = (element, _) => ((Row)element).Unbind(),
                    itemsSource = results
                };
                list.Q<ScrollView>().horizontalScrollerVisibility = ScrollerVisibility.Hidden;
                Add(list);
                category.RegisterValueChangedCallback(_ => Filter());
                search.RegisterValueChangedCallback(_ => Filter());
                var footer = new VisualElement();
                footer.AddToClassList("whimtex-brush-preset-row");
                var save = new Button(owner.SaveBrushPresetAs) { text = "Save As…", name = "saveBrushPreset" };
                save.AddToClassList("whimtex-brush-button");
                footer.Add(save);
                footer.Add(new Button(owner.ShowBrushLibraryMenu) { text = "⋮", name = "brushLibraryMenu" });
                Add(footer);
                RegisterCallback<DetachFromPanelEvent>(_ => SetOpen(false));
            }

            internal void SetOpen(bool value)
            {
                if (open == value) return;
                open = value;
                EnableInClassList("whimtex-post-fx-drawer--hidden", !value);
                if (open)
                {
                    slots.Refresh();
                    Reload();
                    int selected = results.FindIndex(item => item.id == owner.selectedBrushPreset);
                    if (selected > 0) list.ScrollToItem(selected);
                }
                else
                {
                    previews.Pause();
                    foreach (var row in bound) row.ReleasePreview();
                    entries.Clear();
                    results.Clear();
                    list.RefreshItems();
                }
            }

            internal void Reload()
            {
                if (!open) return;
                entries.Clear();
                try
                {
                    foreach (string path in BrushPresetLibrary.List()) entries.Add(new Entry(path));
                }
                catch (Exception error) { Debug.LogWarning("WhimTex brush library: " + error.Message); }
                entries.AddRange(BuiltIn);
                Filter();
            }

            internal void Filter()
            {
                if (!open) return;
                string query = search.value?.Trim();
                var history = owner.brushHistory;
                results.Clear();
                foreach (var entry in entries)
                {
                    bool include = category.value switch
                    {
                        "All" => true,
                        "Favorites" => history.favorites.Contains(entry.id),
                        "Recent" => history.recent.Contains(entry.id),
                        _ => entry.folder == category.value || entry.folder.StartsWith(category.value + "/", StringComparison.Ordinal)
                    };
                    if (include && (string.IsNullOrEmpty(query) ||
                        entry.title.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                        entry.folder.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0))
                        results.Add(entry);
                }
                if (category.value == "Recent")
                    results.Sort((a, b) => history.recent.IndexOf(a.id).CompareTo(history.recent.IndexOf(b.id)));
                empty.text = !string.IsNullOrEmpty(query) ? "No matching brushes." : category.value switch
                {
                    "Favorites" => "Click the star next to a brush to add it here.",
                    "Recent" => "Choose a brush to see it here.",
                    _ => "No saved brushes in this location."
                };
                empty.EnableInClassList("whimtex-hidden", results.Count != 0);
                list.RefreshItems();
                if (results.Count > 0) list.ScrollToItem(0);
            }

            internal void RefreshSelection()
            {
                if (!open) return;
                slots.Refresh();
                foreach (var row in bound) row.RefreshSelection();
            }

            private void RenderNext()
            {
                if (!open || EditorApplication.isUpdating || EditorApplication.isCompiling) return;
                foreach (var row in bound)
                    if (row.pending)
                    {
                        row.Render();
                        return;
                    }
                previews.Pause();
            }

            private sealed class Row : VisualElement
            {
                private readonly BrushLibraryView view;
                private readonly Button choose, star;
                private readonly Label title, detail, leftBadge, rightBadge;
                private readonly Image sample;
                private Entry entry;
                private RenderTexture preview;
                internal bool pending;

                internal Row(BrushLibraryView view)
                {
                    this.view = view;
                    AddToClassList("whimtex-brush-library-row");
                    choose = new Button { name = "chooseBrush", clickable = new Clickable(Choose) };
                    choose.clickable.activators.Add(new ManipulatorActivationFilter { button = MouseButton.RightMouse });
                    choose.AddToClassList("whimtex-brush-library-choice");
                    sample = new Image { scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                    choose.Add(sample);
                    var labels = new VisualElement { pickingMode = PickingMode.Ignore };
                    labels.AddToClassList("whimtex-brush-library-labels");
                    title = new Label { enableRichText = false, pickingMode = PickingMode.Ignore };
                    detail = new Label { enableRichText = false, pickingMode = PickingMode.Ignore };
                    detail.AddToClassList("whimtex-brush-library-detail");
                    labels.Add(title);
                    var info = new VisualElement { pickingMode = PickingMode.Ignore };
                    info.AddToClassList("whimtex-brush-library-info");
                    info.Add(leftBadge = Badge("LMB"));
                    info.Add(rightBadge = Badge("RMB"));
                    info.Add(detail);
                    labels.Add(info);
                    choose.Add(labels);
                    Add(choose);
                    star = new Button(ToggleFavorite) { name = "favoriteBrush" };
                    star.AddToClassList("whimtex-brush-library-star");
                    star.Add(new ShapeToolIcon(ShapeLayerBehaviour.ShapeKind.Star));
                    Add(star);
                }

                private static Label Badge(string text)
                {
                    var label = new Label(text) { name = "assigned" + text, pickingMode = PickingMode.Ignore };
                    label.AddToClassList("whimtex-brush-library-badge");
                    return label;
                }

                private void Choose(EventBase evt)
                {
                    var selected = entry;
                    bool right = evt switch
                    {
                        IPointerEvent pointer => pointer.button == 1,
                        IMouseEvent mouse => mouse.button == 1,
                        _ => view.owner.editingRightBrush
                    };
                    if (selected != null && view.owner.SelectBrushSlot(right))
                        view.owner.LoadBrushPreset(selected.id, selected.create);
                }

                internal void Bind(Entry item)
                {
                    if (entry != null) Unbind();
                    entry = item;
                    title.text = item.title;
                    detail.text = item.folder;
                    choose.tooltip = item.folder + "/" + item.title + "\nLeft-click for LMB, right-click for RMB.";
                    view.bound.Add(this);
                    RefreshSelection();
                    pending = true;
                    view.previews.Resume();
                }

                internal void Unbind()
                {
                    view.bound.Remove(this);
                    entry = null;
                    ReleasePreview();
                }

                internal void RefreshSelection()
                {
                    bool left = view.owner.BrushForButton(0).Preset == entry.id;
                    bool right = view.owner.BrushForButton(1).Preset == entry.id;
                    EnableInClassList("whimtex-brush-library-row--selected", left || right);
                    EnableInClassList("whimtex-brush-library-row--right", right && !left);
                    leftBadge.EnableInClassList("whimtex-hidden", !left);
                    rightBadge.EnableInClassList("whimtex-hidden", !right);
                    detail.EnableInClassList("whimtex-hidden", left && right);
                    star.EnableInClassList("whimtex-brush-library-star--on", view.owner.brushHistory.favorites.Contains(entry.id));
                }

                private void ToggleFavorite()
                {
                    var favorites = view.owner.brushHistory.favorites;
                    if (!favorites.Remove(entry.id)) favorites.Add(entry.id);
                    view.owner.SaveToolPreferences();
                    if (view.category.value == "Favorites") view.Filter();
                    else RefreshSelection();
                }

                internal void Render()
                {
                    pending = false;
                    Texture2D tip = null;
                    try
                    {
                        var preset = entry.create != null ? entry.create() : BrushPresetLibrary.Load(entry.id, out tip);
                        preset.dynamics.tip = tip;
                        // Browsing a library must not compile a user shader.
                        if (preset.dynamics.source == BrushTipSource.HLSL && (tip == null || BrushTipProgram.ReadDynamic(preset.dynamics.hlslCode)))
                        {
                            detail.text = "Dynamic HLSL";
                            return;
                        }
                        preview = new RenderTexture(192, 64, 0, RenderTextureFormat.ARGB32)
                            { name = "Brush Library Preview", hideFlags = HideFlags.HideAndDontSave };
                        if (BrushPresetAssetEditor.RenderStroke(preset, preview)) sample.image = preview;
                        else ReleasePreview();
                        if (entry.create != null) detail.text = $"{preset.mix.Recipe} · {preset.size:0.#} px";
                    }
                    catch (Exception error)
                    {
                        ReleasePreview();
                        detail.text = "Preview unavailable";
                        choose.tooltip = entry.id + "\n" + error.Message;
                    }
                    finally
                    {
                        if (tip != null) DestroyImmediate(tip);
                    }
                }

                internal void ReleasePreview()
                {
                    pending = false;
                    sample.image = null;
                    if (preview != null) DestroyImmediate(preview);
                    preview = null;
                }
            }
        }
    }
}
