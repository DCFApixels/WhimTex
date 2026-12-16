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
            private readonly TextField itemName = new TextField { name = "brushItemName" };
            private Row editingRow;
            private bool renameOnReveal;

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

            private void BuildNameEditor()
            {
                itemName.RegisterCallback<KeyDownEvent>(evt =>
                {
                    if (evt.keyCode == KeyCode.Escape) CancelRename(true);
                    else if (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter) CommitRename(true);
                    else return;
                    evt.StopImmediatePropagation();
                }, TrickleDown.TrickleDown);
                itemName.RegisterCallback<FocusOutEvent>(evt =>
                {
                    if (evt.relatedTarget is VisualElement target && (target == itemName || itemName.Contains(target))) return;
                    CommitRename(false);
                }, TrickleDown.TrickleDown);
                itemName.RegisterCallback<PointerDownEvent>(evt => evt.StopPropagation());
            }

            private static string ExplorerAction => Application.platform == RuntimePlatform.WindowsEditor ? "Open in Explorer" :
                Application.platform == RuntimePlatform.OSXEditor ? "Open in Finder" : "Open in File Manager";

            private static string FolderOnDisk(string folder)
            {
                if (CanWrite(folder)) return DirectoryPath(folder);
                return folder.StartsWith("Project/Packages/", StringComparison.Ordinal)
                    ? PresetLibraryPaths.PhysicalPath(folder.Substring("Project/".Length)) : null;
            }

            private static string ItemPath(Entry entry) => entry.IsFolder ? FolderOnDisk(entry.folder) :
                entry.create == null ? entry.id : null;

            private void OpenInExplorer(string path, bool folder)
            {
                try
                {
                    if (folder && Directory.Exists(path)) EditorUtility.OpenWithDefaultApp(path);
                    else if (!folder && File.Exists(path)) EditorUtility.RevealInFinder(path);
                    else throw new IOException("The item no longer exists.");
                }
                catch (Exception error) { owner.ShowNotification(new GUIContent(error.Message)); }
            }

            private GenericMenu ItemMenu(Entry entry)
            {
                var menu = new GenericMenu();
                if (!entry.IsFolder)
                {
                    bool left = owner.BrushForButton(0).Preset == entry.id;
                    bool right = owner.BrushForButton(1).Preset == entry.id;
                    if (left || !right)
                        menu.AddItem(new GUIContent(left ? "Edit Brush (Left)" : "Assign to Left and Edit"), false,
                            () => EditBrush(entry, false));
                    if (right || !left)
                        menu.AddItem(new GUIContent(right ? "Edit Brush (Right)" : "Assign to Right and Edit"), false,
                            () => EditBrush(entry, true));
                    menu.AddSeparator("");
                }

                bool writable = CanWrite(entry.folder);
                if (!entry.IsFolder || writable)
                    menu.AddItem(new GUIContent("Rename"), false, () => BeginRename(entry));
                else menu.AddDisabledItem(new GUIContent("Rename"));
                if (!writable && !entry.IsFolder && entry.title != Path.GetFileNameWithoutExtension(entry.id))
                    menu.AddItem(new GUIContent("Reset Name"), false, () => SetAlias(entry, null));

                string path = ItemPath(entry);
                if (entry.IsFolder ? Directory.Exists(path) : File.Exists(path))
                    menu.AddItem(new GUIContent(ExplorerAction), false, () => OpenInExplorer(path, entry.IsFolder));
                if (entry.IsFolder)
                {
                    menu.AddSeparator("");
                    if (writable) menu.AddItem(new GUIContent("Delete Folder…"), false, () => AskDeleteFolder(entry));
                    else menu.AddDisabledItem(new GUIContent("Delete Folder…"));
                }
                return menu;
            }

            private void BuildFolderMenu(ContextualMenuPopulateEvent evt)
            {
                var hit = panel.Pick(evt.mousePosition);
                if (hit == null || hit is Row || hit.GetFirstAncestorOfType<Row>() != null ||
                    hit is Scroller || hit.GetFirstAncestorOfType<Scroller>() != null) return;
                evt.menu.AppendAction("New Folder", _ => BeginFolder(),
                    newFolder.enabledSelf ? DropdownMenuAction.Status.Normal : DropdownMenuAction.Status.Disabled);
                if (!FlatList && (currentFolder != null || category.value is "User" or "Project"))
                {
                    string path = FolderOnDisk(FolderHere);
                    if (Directory.Exists(path)) evt.menu.AppendAction(ExplorerAction, _ => OpenInExplorer(path, true));
                }
            }

            private void BeginFolder()
            {
                if (!newFolder.enabledSelf) return;
                CommitRename(false);
                try
                {
                    string root = FolderHere;
                    string parent = DirectoryPath(root);
                    string path = Path.Combine(parent, "New Folder");
                    for (int i = 2; NameTaken(path); i++) path = Path.Combine(parent, $"New Folder ({i})");
                    CheckPath(path, root);
                    string assetPath = PresetLibraryPaths.AssetPath(path);
                    if (assetPath == null) Directory.CreateDirectory(path);
                    else
                    {
                        string parentAsset = assetPath.Substring(0, assetPath.LastIndexOf('/'));
                        if (!AssetDatabase.IsValidFolder(parentAsset) ||
                            string.IsNullOrEmpty(AssetDatabase.CreateFolder(parentAsset, Path.GetFileName(path))))
                            throw new IOException("Could not create this folder in Assets.");
                    }

                    RememberFolder(path);
                    owner.SaveToolPreferences();
                    recipe.SetValueWithoutNotify(recipe.choices[0]);
                    PublishEdit(path, folder: true);
                    BeginRename(FindFolder(path));
                }
                catch (Exception error) { owner.ShowNotification(new GUIContent(error.Message)); }
            }

            private Entry FindFolder(string path)
            {
                string folder = BrushPresetLibrary.LibraryPath(path);
                return results.Find(e => e.IsFolder && e.folder == folder);
            }

            private void BeginRename(Entry entry)
            {
                if (entry == null || !results.Contains(entry) || entry.IsFolder && !CanWrite(entry.folder)) return;
                StartLocator(entry);
                renameOnReveal = true;
            }

            private void SetAlias(Entry entry, string name)
            {
                owner.brushHistory.SetName(entry.id, name);
                RefreshAfterEdit(entry, entry.id);
            }

            private void RefreshAfterEdit(Entry entry, string path)
            {
                owner.SaveToolPreferences();
                owner.RefreshBrushPresetButton();
                if (CanWrite(entry.folder)) PublishEdit(path, ItemPath(entry), entry.IsFolder);
                else ShowIndex();
                var renamed = entry.IsFolder ? FindFolder(path) : entries.Find(e => e.id == path);
                if (renamed != null && results.Contains(renamed)) StartLocator(renamed);
            }

            private void EditName(Row row)
            {
                editingRow = row;
                itemName.SetValueWithoutNotify(row.item.title);
                row.menu.SetEnabled(false);
                row.title.AddToClassList("whimtex-hidden");
                row.title.parent.Insert(0, itemName);
            }

            private void CancelRename(bool releaseFocus = false)
            {
                if (editingRow == null) return;
                editingRow.title.RemoveFromClassList("whimtex-hidden");
                editingRow.menu.SetEnabled(true);
                editingRow = null;
                if (renameOnReveal) ClearLocator();
                if (releaseFocus) list.Focus();
                itemName.RemoveFromHierarchy();
            }

            private void CommitRename(bool retryOnError)
            {
                if (editingRow == null) return;
                var entry = editingRow.item;
                string name = itemName.value.Trim();
                if (name.Length == 0 || name == entry.title) { CancelRename(retryOnError); return; }
                try
                {
                    if (name.StartsWith(".") || name.EndsWith(".") || name.EndsWith("~") ||
                        name.EndsWith(".meta", StringComparison.OrdinalIgnoreCase) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                        name.IndexOfAny("/\\:".ToCharArray()) >= 0)
                        throw new IOException("Enter a valid name without a path.");

                    if (!CanWrite(entry.folder))
                    {
                        if (entry.IsFolder) throw new IOException("This folder is read-only.");
                        if (entries.Exists(e => e != entry && e.folder == entry.folder &&
                            string.Equals(e.title, name, StringComparison.OrdinalIgnoreCase)))
                            throw new IOException("A brush with this name already exists.");
                        CancelRename(retryOnError);
                        SetAlias(entry, name);
                        return;
                    }

                    string source = ItemPath(entry);
                    if (!entry.IsFolder) name += Path.GetExtension(source);
                    string path = Path.Combine(Path.GetDirectoryName(source), name);
                    CheckPath(path, entry.folder);
                    CheckAvailable(path);
                    MoveItem(entry, source, path);
                    CancelRename(retryOnError);
                    RefreshAfterEdit(entry, path);
                }
                catch (Exception error)
                {
                    owner.ShowNotification(new GUIContent(error.Message));
                    if (retryOnError) itemName.SelectAll();
                    else CancelRename();
                }
            }

            private void RememberFolder(string path)
            {
                if (string.IsNullOrEmpty(path) || (!PresetLibraryPaths.IsInside(path, BrushPresetLibrary.Folder) &&
                    !PresetLibraryPaths.IsInside(path, Application.dataPath))) return;
                var folders = owner.brushHistory.folders;
                if (!folders.Contains(path)) folders.Add(path);
            }

            private static bool NameTaken(string path) => Directory.Exists(path) || File.Exists(path) || File.Exists(path + ".meta");

            private static void CheckAvailable(string path)
            {
                if (NameTaken(path)) throw new IOException("An item with this name already exists.");
            }

            private static void CheckPath(string path, string folder)
            {
                string root = ProjectFolder(folder) ? Application.dataPath : BrushPresetLibrary.Folder;
                if (!CanWrite(folder) || !PresetLibraryPaths.IsInside(path, root))
                    throw new IOException("This location is read-only.");
                if (BrushPresetLibrary.ThroughLink(path, root)) throw new IOException("Cannot move brushes through a link.");
            }

            // Project folders may contain unrelated assets. Never move those with a brush.
            private static (int brushes, int folders, int backups) CheckBrushFolder(string path,
                Dictionary<string, (long created, long modified, long size)> inventory = null, bool verify = false)
            {
                int brushes = 0, folders = 0, backups = 0;
                foreach (var item in new DirectoryInfo(path).EnumerateFileSystemInfos())
                {
                    string child = item.FullName;
                    var attributes = item.Attributes;
                    if ((attributes & FileAttributes.ReparsePoint) != 0)
                        throw new IOException("This folder contains a link.");
                    if (inventory != null)
                    {
                        var stamp = (item.CreationTimeUtc.Ticks, item.LastWriteTimeUtc.Ticks, item is FileInfo file ? file.Length : -1L);
                        if (!verify) inventory.Add(child, stamp);
                        else if (!inventory.Remove(child, out var original) || original != stamp)
                            throw new IOException("The folder changed. Review its contents and try again.");
                    }
                    if ((attributes & FileAttributes.Directory) != 0)
                    {
                        var sub = CheckBrushFolder(child, inventory, verify);
                        brushes += sub.brushes;
                        folders += 1 + sub.folders;
                        backups += sub.backups;
                    }
                    else if (child.EndsWith(".sebrush", StringComparison.OrdinalIgnoreCase)) brushes++;
                    else if (child.EndsWith(".sebrush.bak", StringComparison.OrdinalIgnoreCase)) backups++;
                    else if (!(child.EndsWith(".meta", StringComparison.OrdinalIgnoreCase) && PresetLibraryPaths.AssetPath(child) != null &&
                        (File.Exists(child[..^5]) || Directory.Exists(child[..^5]))))
                        throw new IOException("This folder contains files other than brush presets.");
                }
                return (brushes, folders, backups);
            }

            private void AskDeleteFolder(Entry entry)
            {
                try
                {
                    DeleteFolder(entry, message => EditorUtility.DisplayDialog("Delete Brush Folder", message, "Delete", "Cancel"));
                }
                catch (Exception error) { owner.ShowNotification(new GUIContent(error.Message)); }
            }

            private void DeleteFolder(Entry entry, Func<string, bool> confirm)
            {
                if (!entry.IsFolder || !CanWrite(entry.folder) || !results.Contains(entry)) return;
                string source = ItemPath(entry);
                CheckPath(source, entry.folder);
                var inventory = new Dictionary<string, (long, long, long)>(StringComparer.Ordinal);
                var created = Directory.GetCreationTimeUtc(source);
                var count = CheckBrushFolder(source, inventory);
                string asset = PresetLibraryPaths.AssetPath(source);
                string recovery = Path.Combine(WhimTexUserSettings.PresetsFolder, "Deleted Brushes~");
                string action = asset != null ? "Move to the system trash?" : "Move to " + recovery + "?";
                if (!confirm($"{source}\n\nBrushes: {count.brushes}   Subfolders: {count.folders}   Backups: {count.backups}\n\n{action}")) return;

                CheckPath(source, entry.folder);
                if (source != ItemPath(entry) || created != Directory.GetCreationTimeUtc(source) ||
                    count != CheckBrushFolder(source, inventory, true) || inventory.Count != 0)
                    throw new IOException("The folder changed. Review its contents and try again.");

                string[] tips = new string[2];
                if (asset != null)
                {
                    // Active texture tips must remain restorable after their project preset goes to trash.
                    for (int i = 0; i < tips.Length; i++)
                    {
                        string tip = owner.BrushForButton(i).brushTipPresetPath;
                        if (string.IsNullOrEmpty(tip) || !PresetLibraryPaths.IsInside(tip, source)) continue;
                        string cache = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                            "WhimTex", "BrushTips");
                        Directory.CreateDirectory(cache);
                        tips[i] = Path.Combine(cache, Guid.NewGuid().ToString("N") + ".sebrush");
                        File.Copy(tip, tips[i]);
                    }
                    if (!AssetDatabase.MoveAssetToTrash(asset)) throw new IOException("Unity could not move this folder to the trash.");
                    PresetLibraryPaths.InvalidateProjectFiles();
                }
                else
                {
                    string destination = Path.Combine(recovery, entry.title + " " + Guid.NewGuid().ToString("N"));
                    Directory.CreateDirectory(recovery);
                    Directory.Move(source, destination);
                    for (int i = 0; i < tips.Length; i++)
                    {
                        string tip = owner.BrushForButton(i).brushTipPresetPath;
                        if (!string.IsNullOrEmpty(tip) && PresetLibraryPaths.IsInside(tip, source))
                            tips[i] = Path.Combine(destination, Path.GetRelativePath(source, tip));
                    }
                }
                bool Removed(string path) => !string.IsNullOrEmpty(path) && Path.IsPathRooted(path) &&
                    (path == source || PresetLibraryPaths.IsInside(path, source));
                var history = owner.brushHistory;
                history.folders.RemoveAll(Removed);
                history.favorites.RemoveAll(Removed);
                history.recent.RemoveAll(Removed);
                history.links?.RemoveAll(link => Removed(link.path));
                for (int i = 0; i < tips.Length; i++)
                {
                    var brush = owner.BrushForButton(i);
                    if (Removed(brush.Preset)) brush.Preset = brush.PresetSnapshot = brush.PresetRevision = null;
                    if (tips[i] != null) brush.brushTipPresetPath = tips[i];
                }
                RememberFolder(Path.GetDirectoryName(source));
                owner.SaveToolPreferences();
                owner.RefreshBrushPresetButton();
                PublishEdit(null, source, true);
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
                string source = ItemPath(item);
                string path = Path.Combine(directory, item.create != null ? item.title + ".sebrush" : Path.GetFileName(source));
                CheckPath(path, target);
                CheckAvailable(path);
                if (item.create != null)
                {
                    var settings = new PaintToolSettings();
                    settings.ApplyPreset(item.create(), null, item.id);
                    BrushPresetLibrary.Save(path, settings, false);
                }
                else MoveItem(item, source, path);
                owner.SaveToolPreferences();
                owner.RefreshBrushPresetButton();
                PublishEdit(path, source, item.IsFolder);
            }

            private void MoveItem(Entry item, string source, string path)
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
                    if (element == itemName || element != null && itemName.Contains(element)) return;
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
                    for (int i = 0; i < paths.Count; i++)
                    {
                        string moved = Remap(paths[i]);
                        if (moved == paths[i]) continue;
                        // A deleted preset may still have its destination in Favorites or Recent.
                        int existing = paths.IndexOf(moved);
                        paths[i] = moved;
                        if (existing >= 0) paths.RemoveAt(Math.Max(i, existing));
                        if (existing >= 0 && existing < i) i--;
                    }
                }
                RemapList(owner.brushHistory.recent);
                RemapList(owner.brushHistory.favorites);
                RemapList(owner.brushHistory.folders);
                if (owner.brushHistory.links != null)
                {
                    var links = owner.brushHistory.links;
                    foreach (var link in links) link.path = Remap(link.path);
                    var used = new HashSet<string>();
                    links.RemoveAll(link => !used.Add(link.path));
                }
                if (owner.brushHistory.aliases != null)
                    foreach (var alias in owner.brushHistory.aliases) alias.id = Remap(alias.id);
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
