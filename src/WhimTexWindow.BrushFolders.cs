using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace DCFApixels.WhimTex
{
    public sealed partial class WhimTexWindow
    {
        private sealed partial class BrushLibraryView
        {
            private readonly Button newFolder = new Button { name = "newBrushFolder" };
            private readonly VisualElement folderEditor = new VisualElement { name = "brushFolderEditor" };
            private readonly TextField folderName = new TextField { name = "brushFolderName" };

            private string FolderHere => currentFolder ?? (category.value == "Project" ? "Project/Assets" : "User");
            private static bool ProjectFolder(string path) => Inside(path, "Project/Assets");
            private static bool CanWrite(string path) => Inside(path, "User") || ProjectFolder(path);

            private static string DirectoryPath(string folder)
            {
                if (!CanWrite(folder)) return null;
                bool project = ProjectFolder(folder);
                string root = project ? Application.dataPath : BrushPresetLibrary.Folder;
                string relative = folder.Substring(project ? "Project/Assets".Length : "User".Length).TrimStart('/');
                return Path.GetFullPath(Path.Combine(root, relative));
            }

            private readonly VisualElement folderPath = new VisualElement { name = "brushFolderPath" };
            private readonly Button parentFolder = new Button { name = "brushFolderUp", text = "←" };
            private string displayedPath;
            private int displayedCapacity;

            private void BuildFolderPath()
            {
                Add(folderPath);
                parentFolder.clicked += GoUp;
                folderPath.Add(parentFolder);
                folderPath.RegisterCallback<GeometryChangedEvent>(_ => RefreshFolderPath());
                RegisterCallback<PointerDownEvent>(evt =>
                {
                    if (evt.button != 3 || pressed != null || currentFolder == null || FlatList) return;
                    GoUp();
                    evt.StopImmediatePropagation();
                }, TrickleDown.TrickleDown);
            }

            private void RefreshFolderPath()
            {
                folderPath.EnableInClassList("whimtex-hidden", FlatList || currentFolder == null);
                if (FlatList || currentFolder == null) return;
                int capacity = Mathf.Max(3, Mathf.FloorToInt((folderPath.contentRect.width - parentFolder.layout.width) / 50f));
                if (displayedPath == currentFolder && displayedCapacity == capacity) return;
                displayedPath = currentFolder;
                displayedCapacity = capacity;
                while (folderPath.childCount > 1) folderPath.RemoveAt(folderPath.childCount - 1);

                var paths = new List<string>();
                for (string path = currentFolder; path != null; path = Parent(path)) paths.Add(path);
                paths.Add(paths[paths.Count - 1].Substring(0, paths[paths.Count - 1].LastIndexOf('/')));
                paths.Reverse();
                parentFolder.userData = paths[paths.Count - 2];
                for (int i = 0; i < paths.Count; i++)
                {
                    if (i > 0)
                    {
                        var separator = new Label("›") { pickingMode = PickingMode.Ignore };
                        separator.AddToClassList("whimtex-brush-path-separator");
                        folderPath.Add(separator);
                    }
                    if (i == 1 && paths.Count > capacity)
                    {
                        int last = paths.Count - capacity + 1;
                        var more = new Button(() =>
                        {
                            var menu = new GenericMenu();
                            for (int j = 1; j <= last; j++)
                            {
                                string ancestor = paths[j];
                                menu.AddItem(new GUIContent(Path.GetFileName(ancestor)), false, () => VisitAncestor(ancestor));
                            }
                            menu.ShowAsContext();
                        }) { name = "brushFolderMore", text = "…" };
                        folderPath.Add(more);
                        i = last;
                        continue;
                    }

                    string part = paths[i];
                    string title = part == "Project/Assets" ? "Project" : Path.GetFileName(part);
                    TextElement crumb = i == paths.Count - 1
                        ? new Label { name = "brushCurrentFolder" }
                        : new Button(() => VisitAncestor(part)) { name = "brushFolderLink" };
                    crumb.userData = part;
                    crumb.text = title;
                    crumb.enableRichText = false;
                    crumb.tooltip = part;
                    crumb.AddToClassList("whimtex-brush-path-part");
                    folderPath.Add(crumb);
                }
            }

            private void VisitAncestor(string path)
            {
                if (Entry.Location(path) == null && category.value == "All")
                    category.SetValueWithoutNotify(path == "User" ? "User" : "Project");
                OpenFolder(Entry.Location(path), true);
            }

            private void BuildFolderEditor()
            {
                folderEditor.Add(folderName);
                folderEditor.Add(new Button(CreateFolder) { name = "createBrushFolder", text = "Create" });
                folderEditor.Add(new Button(CancelFolder) { name = "cancelBrushFolder", text = "Cancel" });
                folderEditor.RegisterCallback<KeyDownEvent>(evt =>
                {
                    if (evt.keyCode == KeyCode.Escape) CancelFolder();
                    else if (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter) CreateFolder();
                    else return;
                    evt.StopPropagation();
                }, TrickleDown.TrickleDown);
                Add(folderEditor);
                CancelFolder();
            }

            private void BuildFolderMenu(ContextualMenuPopulateEvent evt)
            {
                var hit = panel.Pick(evt.mousePosition);
                if (hit == null || hit is Row || hit.GetFirstAncestorOfType<Row>() != null ||
                    hit is Scroller || hit.GetFirstAncestorOfType<Scroller>() != null) return;
                evt.menu.AppendAction("New Folder", _ => BeginFolder(),
                    newFolder.enabledSelf ? DropdownMenuAction.Status.Normal : DropdownMenuAction.Status.Disabled);
            }

            private void BeginFolder()
            {
                folderName.value = "New Folder";
                folderEditor.RemoveFromClassList("whimtex-hidden");
                folderName.schedule.Execute(() =>
                {
                    if (folderEditor.ClassListContains("whimtex-hidden")) return;
                    folderName.Focus();
                    folderName.SelectAll();
                });
            }

            private void CancelFolder() => folderEditor.AddToClassList("whimtex-hidden");

            private void CreateFolder()
            {
                if (!newFolder.enabledSelf) return;
                string name = folderName.value.Trim();
                try
                {
                    if (name.Length == 0 || name.StartsWith(".") || name.EndsWith(".") || name.EndsWith("~") ||
                        name.EndsWith(".meta", StringComparison.OrdinalIgnoreCase) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                        name.IndexOfAny("/\\:".ToCharArray()) >= 0)
                        throw new IOException("Enter a valid folder name without a path.");

                    string root = FolderHere;
                    string parent = DirectoryPath(root);
                    string path = Path.Combine(parent, name);
                    CheckPath(path, root);
                    CheckAvailable(path);
                    string assetPath = PresetLibraryPaths.AssetPath(path);
                    if (assetPath == null) Directory.CreateDirectory(path);
                    else
                    {
                        string parentAsset = assetPath.Substring(0, assetPath.LastIndexOf('/'));
                        if (!AssetDatabase.IsValidFolder(parentAsset) ||
                            string.IsNullOrEmpty(AssetDatabase.CreateFolder(parentAsset, name)))
                            throw new IOException("Could not create this folder in Assets.");
                    }

                    RememberFolder(path);
                    owner.SaveToolPreferences();
                    CancelFolder();
                    recipe.SetValueWithoutNotify(recipe.choices[0]);
                    Reload();
                    int index = results.FindIndex(e => e.IsFolder && e.folder == root + "/" + name);
                    if (index >= 0)
                    {
                        restoreY = null;
                        list.ScrollToItem(index);
                    }
                }
                catch (Exception error) { owner.ShowNotification(new GUIContent(error.Message)); }
            }

            private void RememberFolder(string path)
            {
                if (string.IsNullOrEmpty(path) || (!PresetLibraryPaths.IsInside(path, BrushPresetLibrary.Folder) &&
                    !PresetLibraryPaths.IsInside(path, Application.dataPath))) return;
                var folders = owner.brushHistory.folders;
                if (!folders.Contains(path)) folders.Add(path);
            }

            private static void CheckAvailable(string path)
            {
                if (Directory.Exists(path) || File.Exists(path) || File.Exists(path + ".meta"))
                    throw new IOException("An item with this name already exists.");
            }

            private static void CheckPath(string path, string folder)
            {
                string root = ProjectFolder(folder) ? Application.dataPath : BrushPresetLibrary.Folder;
                if (!CanWrite(folder) || !PresetLibraryPaths.IsInside(path, root))
                    throw new IOException("This location is read-only.");
                for (string part = path; PresetLibraryPaths.IsInside(part, root); part = Path.GetDirectoryName(part))
                    if ((Directory.Exists(part) || File.Exists(part)) && (File.GetAttributes(part) & FileAttributes.ReparsePoint) != 0)
                        throw new IOException("Cannot move brushes through a link.");
            }

            // Project folders may contain unrelated assets. Never move those with a brush.
            private static void CheckBrushFolder(string path)
            {
                foreach (string child in Directory.EnumerateFileSystemEntries(path))
                {
                    var attributes = File.GetAttributes(child);
                    if ((attributes & FileAttributes.ReparsePoint) != 0)
                        throw new IOException("This folder contains a link.");
                    if ((attributes & FileAttributes.Directory) != 0) CheckBrushFolder(child);
                    else if (!child.EndsWith(".sebrush", StringComparison.OrdinalIgnoreCase) &&
                             !child.EndsWith(".sebrush.bak", StringComparison.OrdinalIgnoreCase) &&
                             !(child.EndsWith(".meta", StringComparison.OrdinalIgnoreCase) && PresetLibraryPaths.AssetPath(child) != null))
                        throw new IOException("Only folders containing exclusively brushes can be moved.");
                }
            }

            private static bool CanDrop(Entry item, string target)
            {
                if (item == null || target == null || !CanWrite(target)) return false;
                if (item.create != null) return true;
                if (!CanWrite(item.folder) || ProjectFolder(item.folder) != ProjectFolder(target)) return false;
                if (!item.IsFolder) return target != item.folder;
                return !Inside(target, item.folder) && target != item.folder.Substring(0, item.folder.LastIndexOf('/'));
            }

            private void Drop(Entry item, string target)
            {
                if (!CanDrop(item, target)) return;
                string directory = DirectoryPath(target);
                if (!Directory.Exists(directory)) throw new IOException("Destination folder no longer exists.");
                string source = item.IsFolder ? DirectoryPath(item.folder) : item.id;
                string path = Path.Combine(directory, item.create != null ? item.title + ".sebrush" : Path.GetFileName(source));
                CheckPath(path, target);
                CheckAvailable(path);
                if (item.create != null)
                {
                    var settings = new PaintToolSettings();
                    settings.ApplyPreset(item.create(), null, item.id);
                    BrushPresetLibrary.Save(path, settings, false);
                }
                else
                {
                    CheckPath(source, item.folder);
                    if (item.IsFolder) CheckBrushFolder(source);
                    else if (!source.EndsWith(".sebrush", StringComparison.OrdinalIgnoreCase))
                        throw new IOException("Only brush presets can be moved.");
                    string asset = PresetLibraryPaths.AssetPath(source);
                    if (asset != null)
                    {
                        string error = AssetDatabase.MoveAsset(asset, PresetLibraryPaths.AssetPath(path));
                        if (!string.IsNullOrEmpty(error)) throw new IOException(error);
                        PresetLibraryPaths.InvalidateProjectFiles();
                    }
                    else if (item.IsFolder) Directory.Move(source, path);
                    else File.Move(source, path);
                    UpdatePaths(source, path);
                    RememberFolder(Path.GetDirectoryName(source));
                    if (item.IsFolder) RememberFolder(path);
                }
                owner.SaveToolPreferences();
                owner.RefreshBrushPresetButton();
                Reload();
            }

            private readonly Label dragLabel = new Label { name = "brushDragLabel", pickingMode = PickingMode.Ignore, enableRichText = false };
            private Entry pressed;
            private int pointer = -1;
            private Vector2 down, point;
            private VisualElement dropHighlight;
            private IVisualElementScheduledItem dragScroll;
            private string dropFolder, hoverFolder, openedForDrag;
            private double hoverStart;
            private Vector2 openedAt;
            private bool dragging, waitingForMove;

            private void BuildFolderDrag()
            {
                dragLabel.AddToClassList("whimtex-hidden");
                Add(dragLabel);
                RegisterCallback<PointerDownEvent>(evt =>
                {
                    if (evt.button != 0 || pressed != null || FlatList) return;
                    var element = evt.target as VisualElement;
                    var row = element?.GetFirstAncestorOfType<Row>();
                    if (row?.item == null || (element != row.choose && !row.choose.Contains(element))) return;
                    if (row.item.create == null && !CanWrite(row.item.folder)) return;
                    pressed = row.item;
                    pointer = evt.pointerId;
                    down = evt.position;
                    row.choose.Focus();
                    this.CapturePointer(pointer);
                    evt.StopImmediatePropagation();
                }, TrickleDown.TrickleDown);
                RegisterCallback<PointerMoveEvent>(evt =>
                {
                    if (pointer != evt.pointerId) return;
                    point = evt.position;
                    if (!dragging)
                    {
                        if ((point - down).sqrMagnitude < 25) return;
                        dragging = true;
                        dragLabel.text = (pressed.create != null ? "Copy  " : "Move  ") + pressed.title;
                        dragLabel.RemoveFromClassList("whimtex-hidden");
                        dragScroll ??= schedule.Execute(ScrollDrag).Every(30);
                        dragScroll.Resume();
                    }
                    var local = this.WorldToLocal(point);
                    float width = dragLabel.layout.width;
                    dragLabel.style.left = Mathf.Clamp(local.x + 10, 0, width > 0 ? Mathf.Max(0, layout.width - width) : layout.width);
                    dragLabel.style.top = local.y + 12;
                    UpdateDropTarget();
                    evt.StopImmediatePropagation();
                }, TrickleDown.TrickleDown);
                RegisterCallback<PointerUpEvent>(evt =>
                {
                    if (pointer != evt.pointerId || evt.button != 0) return;
                    evt.StopImmediatePropagation();
                    point = evt.position;
                    var entry = pressed;
                    if (dragging) UpdateDropTarget();
                    var folder = dropFolder;
                    var hit = dragging ? null : panel.Pick(point);
                    var row = hit?.GetFirstAncestorOfType<Row>();
                    bool click = row != null && row.item == entry && (hit == row.choose || row.choose.Contains(hit));
                    CancelDrag();
                    if (click) Activate(entry, false);
                    else if (folder != null)
                    {
                        try { Drop(entry, folder); }
                        catch (Exception error) { owner.ShowNotification(new GUIContent(error.Message)); }
                    }
                }, TrickleDown.TrickleDown);
                RegisterCallback<PointerCaptureOutEvent>(evt => { if (evt.pointerId == pointer && evt.target == this) CancelDrag(); });
                RegisterCallback<PointerCancelEvent>(evt => { if (evt.pointerId == pointer) CancelDrag(); });
                RegisterCallback<KeyDownEvent>(evt =>
                {
                    if (pressed == null || evt.keyCode != KeyCode.Escape) return;
                    CancelDrag();
                    evt.StopImmediatePropagation();
                }, TrickleDown.TrickleDown);
            }

            private void ScrollDrag()
            {
                if (!dragging || panel == null || waitingForMove) return;
                float speed = LayerDragAutoScrollManipulator.EdgeSpeed(scroll.contentViewport.worldBound, point);
                if (speed != 0)
                {
                    var bar = scroll.verticalScroller;
                    bar.value = LayerDragAutoScrollManipulator.ClampOffset(bar.value + speed * .03f, bar.lowValue, bar.highValue);
                }
                UpdateDropTarget();
                if (hoverFolder == null || EditorApplication.timeSinceStartup - hoverStart < .6) return;

                // The list changes underneath the pointer. Keep the opened folder as the drop
                // target until the user moves, even if a different child now occupies this spot.
                openedForDrag = hoverFolder;
                openedAt = point;
                waitingForMove = true;
                hoverFolder = null;
                SetDropHighlight(null);
                OpenFolder(Entry.Location(openedForDrag));
                SetDropHighlight(folderPath);
            }

            private void UpdateDropTarget()
            {
                if (waitingForMove && (point - openedAt).sqrMagnitude < 25) return;
                waitingForMove = false;
                var hit = panel.Pick(point);
                var row = hit?.GetFirstAncestorOfType<Row>();
                var link = hit as Button ?? hit?.GetFirstAncestorOfType<Button>();
                bool crumb = link != null && link.parent == folderPath;
                string target = crumb ? link.userData as string :
                    row?.item?.IsFolder == true ? row.item.folder : null;
                dropFolder = CanDrop(pressed, target) ? target : null;
                if (hoverFolder != dropFolder)
                {
                    hoverFolder = dropFolder;
                    hoverStart = EditorApplication.timeSinceStartup;
                }
                if (target == null && openedForDrag != null && hit != null &&
                    (list == hit || list.Contains(hit) || hit == empty || folderPath.Contains(hit)))
                {
                    dropFolder = openedForDrag;
                    SetDropHighlight(folderPath);
                }
                else SetDropHighlight(dropFolder == null ? null : crumb ? link : row);
            }

            private void SetDropHighlight(VisualElement element)
            {
                if (dropHighlight == element) return;
                dropHighlight?.RemoveFromClassList("whimtex-brush-drop");
                dropHighlight = element;
                dropHighlight?.AddToClassList("whimtex-brush-drop");
            }

            private void CancelDrag()
            {
                int id = pointer;
                pointer = -1;
                pressed = null;
                dragging = false;
                dropFolder = hoverFolder = openedForDrag = null;
                waitingForMove = false;
                SetDropHighlight(null);
                dragScroll?.Pause();
                dragLabel.AddToClassList("whimtex-hidden");
                if (id >= 0 && this.HasPointerCapture(id)) this.ReleasePointer(id);
            }

            private void UpdatePaths(string source, string path)
            {
                string prefix = source + Path.DirectorySeparatorChar;
                string Remap(string value) => value == source ? path :
                    value != null && value.StartsWith(prefix, StringComparison.Ordinal) ? path + value.Substring(source.Length) : value;
                void RemapList(List<string> paths)
                {
                    for (int i = 0; i < paths.Count; i++) paths[i] = Remap(paths[i]);
                }
                RemapList(owner.brushHistory.recent);
                RemapList(owner.brushHistory.favorites);
                RemapList(owner.brushHistory.folders);
                for (int i = 0; i < 2; i++)
                {
                    var brush = owner.BrushForButton(i);
                    brush.Preset = Remap(brush.Preset);
                    brush.brushTipPresetPath = Remap(brush.brushTipPresetPath);
                    // Replace only the stored tip path. Re-capturing would mark unsaved edits as saved.
                    string snapshot = brush.PresetSnapshot;
                    int start = (snapshot?.LastIndexOf('\n') ?? -1) + 1;
                    if (start > 0) brush.PresetSnapshot = snapshot.Substring(0, start) + Remap(snapshot.Substring(start));
                }
            }
        }
    }
}
