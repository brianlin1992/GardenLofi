using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// The player's own songs, from a managed folder: Documents/GardenLofi/Music. Each subfolder is a
/// "folder" that can be switched off; files directly in Music/ go into "Unsorted". Ids are
/// "user:" + the first 16 hex characters of SHA-1 of the path relative to the Music folder.
/// Only the current and the next song are ever loaded.
/// </summary>
public static class UserMusicLibrary
{
    public const string IdPrefix = "user:";
    public const string Unsorted = "Unsorted";
    static readonly string[] Supported = { ".mp3", ".ogg", ".wav", ".aif", ".aiff" };

    public class Entry
    {
        public string Id, Title, Folder, FullPath;
    }

    static readonly Dictionary<string, Entry> entries = new Dictionary<string, Entry>();
    static readonly List<string> folders = new List<string>();
    static readonly HashSet<string> broken = new HashSet<string>();
    static readonly List<string> enabledIds = new List<string>();
    static FileSystemWatcher watcher;
    static volatile bool changedOnDisk;

    public static event Action OnScanned;

    public static string MusicFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "GardenLofi", "Music");
    public static IReadOnlyList<string> Folders => folders;
    public static int Count => entries.Count;
    public static int SkippedUnsupported { get; private set; }
    /// <summary>Set by a file watcher when files change; the UI can offer a rescan. Never reloads by itself.</summary>
    public static bool ChangedOnDisk => changedOnDisk;
    public static bool Scanned { get; private set; }

    public static bool IsUserId(string id) => id != null && id.StartsWith(IdPrefix, StringComparison.Ordinal);
    public static Entry Get(string id) => id != null && entries.TryGetValue(id, out var e) ? e : null;
    public static bool IsBroken(string id) => broken.Contains(id);
    public static void MarkBroken(string id) => broken.Add(id);

    public static bool IsFolderEnabled(string folder)
    {
        var s = SaveSetting.Current?.Music;
        return s == null || !s.DisabledUserFolders.Contains(folder);
    }

    public static void SetFolderEnabled(string folder, bool on)
    {
        var s = SaveSetting.Current?.Music;
        if (s == null) return;
        s.DisabledUserFolders.Remove(folder);
        if (!on) s.DisabledUserFolders.Add(folder);
        RebuildEnabled();
        LofiAudio.MarkSettingsDirty();
    }

    /// <summary>Ids of every imported song in an enabled folder, sorted by folder then title.</summary>
    public static IReadOnlyList<string> EnabledIds => enabledIds;

    public static IEnumerable<Entry> All => entries.Values;

    /// <summary>Scans the folder again (creates it on first use). Cheap: only lists files, loads nothing.</summary>
    public static void Rescan()
    {
        entries.Clear();
        folders.Clear();
        SkippedUnsupported = 0;
        changedOnDisk = false;
        string root = MusicFolder;
        try
        {
            Directory.CreateDirectory(root);
            foreach (var path in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
            {
                string ext = Path.GetExtension(path).ToLowerInvariant();
                if (Array.IndexOf(Supported, ext) < 0)
                {
                    if (ext == ".flac" || ext == ".m4a" || ext == ".aac" || ext == ".wma" || ext == ".opus") SkippedUnsupported++;
                    continue;
                }
                string rel = path.Substring(root.Length).TrimStart('\\', '/').Replace('\\', '/');
                int slash = rel.IndexOf('/');
                string folder = slash > 0 ? rel.Substring(0, slash) : Unsorted;
                var e = new Entry
                {
                    Id = IdPrefix + Hash(rel),
                    Title = Path.GetFileNameWithoutExtension(path).Replace('_', ' ').Replace('-', ' ').Trim(),
                    Folder = folder,
                    FullPath = path,
                };
                entries[e.Id] = e;
                if (!folders.Contains(folder)) folders.Add(folder);
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[Music] Couldn't scan " + root + ": " + ex.Message);
        }
        folders.Sort(StringComparer.OrdinalIgnoreCase);
        RebuildEnabled();
        Scanned = true;
        StartWatcher(root);
        OnScanned?.Invoke();
    }

    static void RebuildEnabled()
    {
        enabledIds.Clear();
        var list = new List<Entry>(entries.Values);
        list.Sort((a, b) =>
        {
            int c = string.Compare(a.Folder, b.Folder, StringComparison.OrdinalIgnoreCase);
            return c != 0 ? c : string.Compare(a.Title, b.Title, StringComparison.OrdinalIgnoreCase);
        });
        foreach (var e in list)
            if (IsFolderEnabled(e.Folder)) enabledIds.Add(e.Id);
    }

    public static void OpenFolder()
    {
        Directory.CreateDirectory(MusicFolder);
        Application.OpenURL("file:///" + MusicFolder.Replace('\\', '/'));
    }

    static string Hash(string rel)
    {
        using (var sha = SHA1.Create())
        {
            var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(rel.ToLowerInvariant()));
            var sb = new StringBuilder(16);
            for (int i = 0; i < 8; i++) sb.Append(bytes[i].ToString("x2"));
            return sb.ToString();
        }
    }

    static void StartWatcher(string root)
    {
        if (watcher != null) return;
        try
        {
            watcher = new FileSystemWatcher(root) { IncludeSubdirectories = true, EnableRaisingEvents = true };
            // Events arrive on another thread: only raise a flag.
            FileSystemEventHandler flag = (_, __) => changedOnDisk = true;
            watcher.Created += flag;
            watcher.Deleted += flag;
            watcher.Renamed += (_, __) => changedOnDisk = true;
        }
        catch (Exception)
        {
            watcher = null; // not essential
        }
    }

    public static AudioType TypeFor(string path)
    {
        switch (Path.GetExtension(path).ToLowerInvariant())
        {
            case ".mp3": return AudioType.MPEG;
            case ".ogg": return AudioType.OGGVORBIS;
            case ".wav": return AudioType.WAV;
            case ".aif":
            case ".aiff": return AudioType.AIFF;
            default: return AudioType.UNKNOWN;
        }
    }

    /// <summary>Loads one imported song as a streamed clip. Calls done(null) on failure. Destroy the clip when done with it.</summary>
    public static IEnumerator LoadClip(string id, Action<AudioClip> done)
    {
        var e = Get(id);
        if (e == null || !File.Exists(e.FullPath)) { done(null); yield break; }
        string uri = new Uri(e.FullPath).AbsoluteUri; // handles spaces and non-ASCII names
        using (var req = UnityWebRequestMultimedia.GetAudioClip(uri, TypeFor(e.FullPath)))
        {
            var dh = (DownloadHandlerAudioClip)req.downloadHandler;
            dh.streamAudio = true; // don't decode the whole file into memory
            dh.compressed = true;
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success) { done(null); yield break; }
            AudioClip clip = null;
            try { clip = DownloadHandlerAudioClip.GetContent(req); }
            catch (Exception) { clip = null; }
            if (clip == null) { done(null); yield break; }
            clip.name = e.Title;
            done(clip);
        }
    }
}
