using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace DCFApixels.WhimTex
{
    internal sealed class BrushLibraryPostprocessor : AssetPostprocessor
    {
        internal static event Action<string[], string[], string[], string[]> Changes;

        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] from)
            => Changes?.Invoke(imported, deleted, moved, from);
    }

    public sealed partial class WhimTexWindow
    {
        private sealed partial class BrushLibraryView
        {
            private static bool IsBrush(string path) => path.EndsWith("." + BrushPresetLibrary.Extension, StringComparison.OrdinalIgnoreCase);

            // File system callbacks only enqueue paths. Unity objects are accessed on the editor thread.
            private sealed class Changes
            {
                internal bool full, probe, overflow;
                internal string[] projectPaths;
                internal Dictionary<string, string> links;
                internal readonly List<(string path, string id)> learned = new();
                internal int cursor;
                internal readonly HashSet<string> paths = new(StringComparer.Ordinal);
                internal readonly List<(string from, string to)> moves = new();
                internal readonly Dictionary<string, string> assets = new();
            }

            private sealed class Watch : IDisposable
            {
                internal readonly string root;
                private readonly object gate = new();
                private FileSystemWatcher watcher;
                private Changes pending = new() { full = true };
                private int last;
                private volatile bool disposed;
                private bool restart;
                internal bool Stopped => disposed;

                internal Watch(string root) => this.root = root;

                internal void Push(string path, string old = null)
                {
                    lock (gate)
                    {
                        if (disposed) return;
                        pending ??= new Changes();
                        if (old != null && pending.moves.Count < 2048) pending.moves.Add((old, path));
                        // Refresh must not discard pending delete/create pairs used for rename detection.
                        if (path == null) pending.full = true;
                        else if (pending.paths.Count >= 2048)
                        {
                            pending.full = true;
                            pending.paths.Clear();
                            pending.overflow = true;
                        }
                        else if (!pending.overflow)
                        {
                            pending.paths.Add(path);
                            if (old != null) pending.paths.Add(old);
                        }
                        last = path == null ? 0 : Environment.TickCount;
                    }
                }

                internal Changes Take()
                {
                    lock (gate)
                    {
                        if (pending == null || last != 0 && unchecked(Environment.TickCount - last) < 300) return null;
                        var result = pending;
                        pending = null;
                        return result;
                    }
                }

                // A library may not exist yet, or the volume may not support notifications.
                internal bool Connect()
                {
                    bool exists = Directory.Exists(root);
                    FileSystemWatcher old;
                    lock (gate)
                    {
                        if (disposed || watcher != null && !restart && exists) return false;
                        old = watcher;
                        watcher = null;
                        restart = false;
                    }
                    old?.Dispose();
                    if (!exists) return old != null;
                    FileSystemWatcher created = null;
                    try
                    {
                        created = new FileSystemWatcher(root)
                        {
                            IncludeSubdirectories = true,
                            NotifyFilter = NotifyFilters.DirectoryName | NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size
                        };
                        created.Created += (_, e) => Push(e.FullPath);
                        created.Deleted += (_, e) => Push(e.FullPath);
                        created.Changed += (_, e) => { if (IsBrush(e.Name)) Push(e.FullPath); };
                        created.Renamed += (_, e) => Push(e.FullPath, e.OldFullPath);
                        created.Error += (_, _) => { lock (gate) restart = true; Push(null); };
                        created.EnableRaisingEvents = true;
                        lock (gate)
                        {
                            if (!disposed) { watcher = created; created = null; }
                        }
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException) { }
                    finally { created?.Dispose(); }
                    return true;
                }

                public void Dispose()
                {
                    lock (gate) disposed = true;
                    watcher?.Dispose();
                }
            }

            // A scan owns its new snapshot. The editor can keep using the previous one until publication.
            private sealed class BrushIndex
            {
                internal readonly Dictionary<string, Entry> files;
                internal readonly List<Entry> sorted = new();
                internal readonly HashSet<string> projectFolders = new(StringComparer.Ordinal);

                internal BrushIndex(BrushIndex source = null)
                {
                    files = source == null ? new(StringComparer.Ordinal) : new(source.files, StringComparer.Ordinal);
                }

                internal BrushIndex Finish()
                {
                    sorted.AddRange(files.Values);
                    sorted.Sort((a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.diskPath, b.diskPath));
                    foreach (var entry in sorted)
                    {
                        string path = entry.folder;
                        if (!path.StartsWith("Project/", StringComparison.Ordinal)) continue;
                        while (path.Length > "Project/Assets".Length && projectFolders.Add(path.Substring(8)))
                            path = path.Substring(0, path.LastIndexOf('/'));
                    }
                    return this;
                }

                internal void Forget(string path)
                {
                    files.Remove(path);
                    string prefix = path + Path.DirectorySeparatorChar;
                    var removed = new List<string>();
                    foreach (string key in files.Keys)
                        if (key.StartsWith(prefix, StringComparison.Ordinal)) removed.Add(key);
                    foreach (string key in removed) files.Remove(key);
                }

                internal void Put(string path, string label, bool folder, BrushIndex previous = null, FileSystemInfo info = null, bool retryFailed = false)
                {
                    info ??= folder ? new DirectoryInfo(path) : new FileInfo(path);
                    if (!info.Exists) { files.Remove(path); return; }
                    long created = info.CreationTimeUtc.Ticks;
                    long modified = folder ? 0 : info.LastWriteTimeUtc.Ticks;
                    long length = folder ? 0 : ((FileInfo)info).Length;
                    if (previous != null && previous.files.TryGetValue(path, out var entry) &&
                        (!retryFailed || !entry.readFailed) && entry.IsFolder == folder && entry.created == created && entry.modified == modified && entry.length == length)
                        files[path] = entry;
                    else files[path] = new Entry(path, label, folder, created, modified, length);
                }

                // Some Unity runtimes report a rename as delete + create. Only use
                // unique pairs within one notification batch, never a name-only guess.
                private void MatchMoves(BrushIndex prior, Changes batch)
                {
                    var removed = new Dictionary<(bool, long, long, long), string>();
                    var added = new Dictionary<(bool, long, long, long), string>();
                    foreach (string path in batch.paths)
                    {
                        if (!Path.IsPathRooted(path)) continue;
                        prior.files.TryGetValue(path, out var old);
                        files.TryGetValue(path, out var current);
                        if ((old == null) == (current == null)) continue;
                        var entry = old ?? current;
                        var stamp = (entry.IsFolder, entry.created, entry.modified, entry.length);
                        var items = old == null ? added : removed;
                        if (!items.TryAdd(stamp, path)) items[stamp] = null;
                    }
                    foreach (var pair in removed)
                    {
                        if (pair.Value == null || !added.TryGetValue(pair.Key, out var dest) || dest == null) continue;
                        batch.moves.Add((pair.Value, dest));
                    }
                }

                // A move while the editor was closed has no filesystem event. Inspect
                // other headers only when a tracked path disappeared. Copies can have the
                // same ID, so a non-unique match must never choose a destination.
                private void ResolveLinks(Watch watch, Changes batch, BrushIndex prior)
                {
                    if (batch.links == null) return;
                    var missing = new Dictionary<string, string>();
                    foreach (var pair in batch.links)
                    {
                        if (watch.Stopped) return;
                        if (files.ContainsKey(pair.Key))
                        {
                            if (batch.full && pair.Value == null && BrushPresetLibrary.TryIdentity(pair.Key) is string id)
                                batch.learned.Add((pair.Key, id));
                        }
                        else if (pair.Value != null && !missing.TryAdd(pair.Value, pair.Key)) missing[pair.Value] = null;
                    }
                    if (missing.Count == 0) return;
                    var matches = new Dictionary<string, string>();
                    foreach (var file in files.Values)
                    {
                        if (watch.Stopped) return;
                        // During live edits only new paths can complete a split delete/create.
                        if (file.IsFolder || prior != null && prior.files.ContainsKey(file.id)) continue;
                        string id = file.presetId ?? BrushPresetLibrary.TryIdentity(file.id);
                        if (id != null && missing.ContainsKey(id) && !matches.TryAdd(id, file.id)) matches[id] = null;
                    }
                    foreach (var pair in matches)
                        if (pair.Value != null && missing[pair.Key] is string from &&
                            (!batch.links.TryGetValue(pair.Value, out var known) || known == null))
                            batch.moves.Add((from, pair.Value));
                }

                internal static BrushIndex Scan(Watch watch, Changes batch, BrushIndex prior)
                {
                    bool reconnect = watch.Connect();
                    if (batch.probe && !reconnect) return prior;
                    var next = new BrushIndex(batch.full ? null : prior);
                    string root = watch.root;
                    void Visit(string path)
                    {
                        if (watch.Stopped) return;
                        var info = new DirectoryInfo(path);
                        if (!info.Exists || (info.Attributes & FileAttributes.ReparsePoint) != 0) return;
                        if (path != root) next.Put(path, Label(path), true, prior, info);
                        try
                        {
                            foreach (var child in info.EnumerateFileSystemInfos())
                            {
                                if (watch.Stopped) return;
                                if ((child.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                                if ((child.Attributes & FileAttributes.Directory) != 0) Visit(child.FullName);
                                else if (IsBrush(child.Name)) next.Put(child.FullName, Label(child.FullName), false, prior, child, batch.full);
                            }
                        }
                        catch (DirectoryNotFoundException) { } // Moved during enumeration.
                        catch (UnauthorizedAccessException) { }
                    }
                    string Label(string path) => "User/" + path.Substring(root.Length + 1).Replace('\\', '/');

                    string prefix = root + Path.DirectorySeparatorChar;
                    bool rescanUser = reconnect || batch.paths.Contains(root);
                    if (rescanUser && !batch.full) next.Forget(root);
                    if (batch.full || rescanUser) Visit(root);
                    else foreach (string path in batch.paths)
                    {
                        if (watch.Stopped) return prior;
                        if (!path.StartsWith(prefix, StringComparison.Ordinal)) continue;
                        // A directory event already scans all of its descendants.
                        string parent = Path.GetDirectoryName(path);
                        if (batch.paths.Contains(parent)) continue;
                        if (prior.files.TryGetValue(path, out var existing) && existing.IsFolder) next.Forget(path);
                        else next.files.Remove(path);
                        if (BrushPresetLibrary.ThroughLink(parent, root)) continue;
                        if (Directory.Exists(path)) Visit(path);
                        else if (IsBrush(path))
                        {
                            var file = new FileInfo(path);
                            if (file.Exists && (file.Attributes & FileAttributes.ReparsePoint) == 0)
                                next.Put(path, Label(path), false, prior, file);
                        }
                    }
                    foreach (var pair in batch.assets)
                    {
                        if (watch.Stopped) return prior;
                        if (pair.Value == null) next.files.Remove(pair.Key);
                        else if (!pair.Key.StartsWith(prefix, StringComparison.Ordinal))
                            next.Put(pair.Key, "Project/" + pair.Value, Directory.Exists(pair.Key), prior, retryFailed: batch.full);
                    }
                    next.ResolveLinks(watch, batch, batch.full || rescanUser ? null : prior);
                    if (next.files.Count == prior.files.Count)
                    {
                        bool equal = true;
                        foreach (var pair in next.files)
                            if (!prior.files.TryGetValue(pair.Key, out var existing) || existing != pair.Value) { equal = false; break; }
                        if (equal) return prior;
                    }
                    if (batch.paths.Count > 1) next.MatchMoves(prior, batch);
                    return next.Finish();
                }
            }

            private readonly IVisualElementScheduledItem monitor;
            private BrushIndex index = new();
            private Watch watch;
            private Task<BrushIndex> scan;
            private BrushIndex scanBase;
            private Changes scanning;
            private double nextProbe;
            private bool retry;
            private bool Busy => pressed != null || editingRow != null || renameOnReveal || owner.paintingLayer != null;

            private bool restoringLinks;

            private Dictionary<string, string> TrackedPaths()
            {
                var history = owner.brushHistory;
                var paths = new Dictionary<string, string>();
                void Add(string path)
                {
                    if (!string.IsNullOrEmpty(path) && Path.IsPathRooted(path))
                        paths[path] = index.files.TryGetValue(path, out var entry) ? entry.presetId : null;
                }
                Add(owner.paintSettings.Preset);
                Add(owner.alternateBrush.Preset);
                foreach (string path in history.favorites) Add(path);
                foreach (string path in history.recent) Add(path);
                if (history.links != null)
                    foreach (var link in history.links)
                        if (link != null && !string.IsNullOrEmpty(link.path) && paths.ContainsKey(link.path))
                            paths[link.path] = link.id;
                return paths;
            }

            private void RestoreLinks()
            {
                if (watch != null) return;
                foreach (var pair in TrackedPaths())
                {
                    if (pair.Value != null && File.Exists(pair.Key)) continue;
                    restoringLinks = true;
                    OpenIndex();
                    break;
                }
            }

            private void OpenIndex()
            {
                if (watch == null)
                {
                    BrushLibraryPostprocessor.Changes += ProjectChanged;
                    WhimTexUserSettings.Changed += CheckLibraryRoot;
                    AssemblyReloadEvents.beforeAssemblyReload += ShutdownLibrary;
                    CheckLibraryRoot();
                }
                else
                {
                    ShowIndex();
                    // A directory rename can lose subsequent notifications. Reconcile personal
                    // files in the background without rescanning project assets on each open.
                    watch.Push(watch.root);
                }
                monitor.Resume();
            }

            private void CheckLibraryRoot()
            {
                string root = BrushPresetLibrary.Folder;
                if (watch?.root == root) return;
                watch?.Dispose();
                watch = new Watch(root);
                InstallIndex(new BrushIndex());
                scan = null;
                scanBase = null;
                scanning = null;
                positions.Clear();
                if (open) ShowIndex();
            }

            internal void ShutdownLibrary()
            {
                restoringLinks = false;
                monitor.Pause();
                SetOpen(false);
                while (thumbnails.Count > 0) DropPreview(thumbnails.Last);
                BrushLibraryPostprocessor.Changes -= ProjectChanged;
                WhimTexUserSettings.Changed -= CheckLibraryRoot;
                AssemblyReloadEvents.beforeAssemblyReload -= ShutdownLibrary;
                watch?.Dispose();
                watch = null;
                scan = null;
                scanBase = null;
                scanning = null;
                index = new BrushIndex();
            }

            internal void Reload()
            {
                if (!open) return;
                CheckLibraryRoot();
                PresetLibraryPaths.InvalidateProjectFiles();
                watch.Push(null);
            }

            private void ProjectChanged(string[] imported, string[] deleted, string[] moved, string[] from)
            {
                foreach (string path in imported) if (IsBrush(path)) watch.Push(path);
                foreach (string path in deleted)
                {
                    if (IsBrush(path)) watch.Push(path);
                    else if (index.projectFolders.Contains(path)) watch.Push(null);
                }
                for (int i = 0; i < moved.Length; i++)
                {
                    if (IsBrush(moved[i]) || IsBrush(from[i])) watch.Push(moved[i], from[i]);
                    else if (index.projectFolders.Contains(from[i]))
                    {
                        watch.Push(moved[i], from[i]);
                        watch.Push(null);
                    }
                }
            }

            private void PollLibrary()
            {
                if ((!open && !restoringLinks) || watch == null || Busy || EditorApplication.isUpdating || EditorApplication.isCompiling) return;
                if (scan != null)
                {
                    if (!scan.IsCompleted) return;
                    var task = scan;
                    var finished = scanning;
                    var error = task.Exception?.GetBaseException();
                    bool unchanged = error == null && task.Result == scanBase;
                    bool stale = !unchanged && index != scanBase;
                    scan = null;
                    scanning = null;
                    scanBase = null;
                    if (error != null || stale)
                    {
                        // Local edits may have won the race. Never replace a newer snapshot.
                        if (error == null || !retry)
                        {
                            foreach (var move in finished.moves) watch.Push(move.to, move.from);
                            watch.Push(null);
                        }
                        else
                        {
                            restoringLinks = false;
                            if (!open) monitor.Pause();
                            Debug.LogWarning("WhimTex brush library: " + error.Message);
                        }
                        retry = error != null;
                        return;
                    }
                    retry = false;
                    restoringLinks = false;
                    foreach (var link in finished.learned) owner.brushHistory.Track(link.path, link.id);
                    if (finished.learned.Count > 0)
                    {
                        owner.PruneBrushLinks();
                        owner.SaveToolPreferences();
                    }
                    if (!unchanged || finished.links != null && finished.moves.Count > 0)
                    {
                        FollowMoves(finished, task.Result);
                        InstallIndex(task.Result);
                        if (open) ShowIndex();
                    }
                    if (!open) { monitor.Pause(); return; }
                }
                if (scanning == null)
                {
                    var batch = watch.Take();
                    if (batch == null)
                    {
                        if (EditorApplication.timeSinceStartup < nextProbe) return;
                        batch = new Changes { probe = true };
                    }
                    nextProbe = EditorApplication.timeSinceStartup + 3;
                    if (!batch.probe) batch.links = TrackedPaths();
                    if (batch.full)
                    {
                        batch.projectPaths = PresetLibraryPaths.ProjectPaths;
                        foreach (string folder in owner.brushHistory.folders)
                        {
                            if (string.IsNullOrEmpty(folder)) continue;
                            string asset = PresetLibraryPaths.AssetPath(folder);
                            if (asset != null) batch.assets[folder] = asset;
                        }
                    }
                    else foreach (string path in batch.paths)
                    {
                        if (Path.IsPathRooted(path)) continue;
                        string disk = PresetLibraryPaths.PhysicalPath(path);
                        batch.assets[disk] = IsBrush(path) ? path : null;
                    }
                    scanning = batch;
                }
                // AssetDatabase and package resolution belong to the editor thread.
                // Only the initial load and explicit rescans need this path list.
                var work = scanning;
                if (work.projectPaths != null)
                {
                    double deadline = EditorApplication.timeSinceStartup + .002;
                    while (work.cursor < work.projectPaths.Length)
                    {
                        string asset = work.projectPaths[work.cursor++];
                        if (IsBrush(asset)) work.assets[PresetLibraryPaths.PhysicalPath(asset)] = asset;
                        if ((work.cursor & 127) == 0 && EditorApplication.timeSinceStartup >= deadline) return;
                    }
                    work.projectPaths = null;
                }
                var target = watch;
                var source = scanBase = index;
                scan = Task.Run(() => BrushIndex.Scan(target, work, source));
            }

            // A command made here already knows exactly what changed. Publish it immediately
            // so a newly created folder can receive keyboard focus without waiting for a scan.
            internal void PublishEdit(string path, string source = null, bool folder = false)
            {
                if (watch == null) return;
                var next = new BrushIndex(index);
                if (source != null)
                {
                    if (folder)
                    {
                        next.Forget(source);
                        if (path != null)
                        {
                            string prefix = source + Path.DirectorySeparatorChar;
                            string label = BrushPresetLibrary.LibraryPath(path);
                            foreach (var old in index.sorted)
                            {
                                if (!old.diskPath.StartsWith(prefix, StringComparison.Ordinal)) continue;
                                string tail = old.diskPath.Substring(source.Length);
                                next.files[path + tail] = new Entry(path + tail, label + tail.Replace('\\', '/'),
                                    old.IsFolder, old.created, old.modified, old.length);
                            }
                        }
                    }
                    else next.files.Remove(source);
                    string parent = Path.GetDirectoryName(source);
                    if (PresetLibraryPaths.IsInside(parent, Application.dataPath))
                        next.Put(parent, BrushPresetLibrary.LibraryPath(parent), true);
                }
                if (path != null) next.Put(path, BrushPresetLibrary.LibraryPath(path), folder);
                if (source != null && path != null && source != path) MovePreviews(source, path, next);
                InstallIndex(next.Finish());
                if (open) ShowIndex();
            }

            private void FollowMoves(Changes batch, BrushIndex next)
            {
                if (batch.moves.Count == 0) return;
                // One rename in Explorer may be delivered as several consecutive moves.
                var destinations = new Dictionary<string, string>();
                for (int i = batch.moves.Count - 1; i >= 0; i--)
                {
                    var (from, to) = batch.moves[i];
                    destinations[from] = destinations.TryGetValue(to, out string last) ? last : to;
                }
                bool changed = false, restoreTip = false;
                foreach (var (from, to) in destinations)
                {
                    string source = Path.IsPathRooted(from) ? from : PresetLibraryPaths.PhysicalPath(from);
                    string dest = Path.IsPathRooted(to) ? to : PresetLibraryPaths.PhysicalPath(to);
                    bool recovered = batch.links != null && batch.links.TryGetValue(source, out string key) &&
                        key != null && owner.brushHistory.links?.Exists(l => l.path == source && l.id == key) == true;
                    if (!index.files.TryGetValue(source, out var old) && !index.projectFolders.Contains(from) && !recovered) continue;
                    if (!next.files.TryGetValue(dest, out var item) && !next.projectFolders.Contains(to)) continue;
                    string parent = Path.GetDirectoryName(from);
                    if (parent != null && destinations.ContainsKey(parent)) continue;
                    MovePreviews(source, dest, next);
                    UpdatePaths(source, dest);
                    restoreTip |= recovered && old == null;
                    changed = true;
                    if (recovered || old != null && !old.IsFolder) continue;
                    string previous = old?.folder ?? "Project/" + from;
                    string current = item?.folder ?? "Project/" + to;
                    if (currentFolder != null && Inside(currentFolder, previous))
                    {
                        currentFolder = current + currentFolder.Substring(previous.Length);
                        if (positionKey.folder != null) positionKey.folder = currentFolder;
                    }
                }
                if (!changed) return;
                if (restoreTip) owner.RestoreBrushTipAfterReload();
                owner.SaveToolPreferences();
                owner.RefreshBrushPresetButton();
            }
        }
    }
}
