using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnuGames;

/// <summary>
/// The music panel, a UIMan dialog with three tabs: Music (moods, playlists, tracks, imported music),
/// Ambient (one slider per layer) and Presets. Prefab: A1UIMan/Resources/Dialogs/UIMusicPlayerDialog, made by
/// ChillLofi/Audio/Build Music Dialogs. Open with UIMan.Instance.ShowDialog&lt;UIMusicPlayerDialog&gt;(tabIndex).
/// The frame comes from the prefab; tab contents are built in code into Content.
/// </summary>
public class UIMusicPlayerDialog : UIManDialog
{
    public const int MusicTab = 0, AmbientTab = 1, PresetsTab = 2;

    [Header("Parts (set by the prefab builder)")]
    public RectTransform Content;
    public Button CloseButton;
    public Button[] TabButtons = new Button[3];
    public Text Title;

    int tab;
    string viewListId;
    string targetPlaylistId;
    bool wired;
    InputField presetName;
    readonly Dictionary<string, Image> trackRows = new Dictionary<string, Image>();
    readonly Dictionary<string, (Slider slider, Text value)> layerRows = new Dictionary<string, (Slider, Text)>();

    static MusicSettings S => SaveSetting.Current?.Music;
    static MusicPlayer Player => MusicPlayer.Instance;

    public override void OnShow(params object[] args)
    {
        base.OnShow(args);
        if (!wired)
        {
            wired = true;
            if (CloseButton != null) CloseButton.onClick.AddListener(() => UIMan.Instance.HideDialog<UIMusicPlayerDialog>());
            for (int i = 0; i < TabButtons.Length; i++)
            {
                int t = i;
                if (TabButtons[i] != null) TabButtons[i].onClick.AddListener(() => ShowTab(t));
            }
        }
        if (Player != null)
        {
            Player.OnTrackStarted += OnTrackStarted;
            Player.OnOptionsChanged += Rebuild;
            Player.OnPlaylistChanged += OnPlaylistChanged;
        }
        PresetService.OnChanged += OnPresetsChanged;
        UserMusicLibrary.Rescan(); // spec: rescan when the dialog opens
        viewListId = Player != null ? Player.PlaylistId : MusicPlayer.AllId;
        int wanted = args != null && args.Length > 0 && args[0] is int i0 ? i0 : tab;
        ShowTab(Mathf.Clamp(wanted, 0, 2));
    }

    public override void OnHide()
    {
        base.OnHide();
        if (Player != null)
        {
            Player.OnTrackStarted -= OnTrackStarted;
            Player.OnOptionsChanged -= Rebuild;
            Player.OnPlaylistChanged -= OnPlaylistChanged;
        }
        PresetService.OnChanged -= OnPresetsChanged;
    }

    void OnPlaylistChanged(string _) { if (tab != AmbientTab) Rebuild(); }
    void OnPresetsChanged() { if (tab == PresetsTab) Rebuild(); }

    void ShowTab(int t)
    {
        tab = t;
        for (int i = 0; i < TabButtons.Length; i++) LofiUI.SetActive(TabButtons[i], i == tab);
        Rebuild();
    }

    void Rebuild()
    {
        if (Content == null) return;
        LofiUI.Clear(Content);
        trackRows.Clear();
        layerRows.Clear();
        presetName = null;
        if (Player == null)
        {
            LofiUI.Heading(Content, "The music system isn't running in this scene.");
            return;
        }
        switch (tab)
        {
            case MusicTab: BuildMusic(); break;
            case AmbientTab: BuildAmbient(); break;
            default: BuildPresets(); break;
        }
    }

    // ============================================================
    // Music tab
    // ============================================================

    static readonly string[] ModeNames = { "Shuffle", "In order", "Repeat one" };
    static readonly float[] CrossfadeSteps = { 0f, 2f, 3f, 5f, 8f };

    void BuildMusic()
    {
        var s = S;
        var bar = LofiUI.FlowRow(Content, "Options", 48);
        var mode = LofiUI.FlowButton(bar, "Mode: " + ModeNames[(int)s.Mode], 210, 44, () =>
            Player.SetMode((MusicPlayMode)(((int)S.Mode + 1) % 3)));
        var cf = LofiUI.FlowButton(bar, "Crossfade: " + s.CrossfadeSeconds.ToString("0") + "s", 200, 44, () =>
        {
            int i = System.Array.FindIndex(CrossfadeSteps, x => x > S.CrossfadeSeconds + 0.01f);
            Player.SetCrossfade(i < 0 ? CrossfadeSteps[0] : CrossfadeSteps[i]);
        });
        var safe = LofiUI.FlowButton(bar, "Streamer-safe", 180, 44, () => Player.SetStreamerSafe(!S.StreamerSafe));
        LofiUI.SetActive(safe, s.StreamerSafe);
        var own = LofiUI.FlowButton(bar, "Use my own music app", 260, 44, () => Player.SetExternalMusicMode(!S.ExternalMusicMode));
        LofiUI.SetActive(own, s.ExternalMusicMode);
        var fav = LofiUI.FlowButton(bar, "Favorites x2", 150, 44, () =>
        {
            S.WeightFavorites = !S.WeightFavorites;
            Player.Queue.WeightFavorites = S.WeightFavorites;
            Player.Queue.ResetBag();
            LofiAudio.MarkSettingsDirty();
            Rebuild();
        });
        LofiUI.SetActive(fav, s.WeightFavorites);

        // Moods
        LofiUI.Heading(Content, "Moods");
        var moods = Player.Library.Moods.Where(m => m != null).ToList();
        for (int start = 0; start < moods.Count; start += 5)
        {
            var row = LofiUI.FlowRow(Content, "Moods" + start, 60);
            foreach (var m in moods.Skip(start).Take(5)) ListButton(row, MusicPlayer.MoodPrefix + m.Id, m.DisplayName, 196);
        }

        // Playlists
        LofiUI.Heading(Content, "Playlists");
        var lists = LofiUI.FlowRow(Content, "Lists", 60);
        ListButton(lists, MusicPlayer.AllId, "All music", 160);
        ListButton(lists, MusicPlayer.FavoritesId, "Favorites", 160);
        ListButton(lists, MusicPlayer.ImportedId, "My music", 160);
        LofiUI.FlowButton(lists, "+ New playlist", 180, 52, () =>
        {
            var p = new PlaylistData { Id = System.Guid.NewGuid().ToString("N"), Name = "Playlist " + (S.Playlists.Count + 1) };
            S.Playlists.Add(p);
            targetPlaylistId = p.Id;
            viewListId = p.Id;
            LofiAudio.MarkSettingsDirty();
            Rebuild();
        });
        for (int start = 0; start < s.Playlists.Count; start += 5)
        {
            var row = LofiUI.FlowRow(Content, "User" + start, 60);
            foreach (var p in s.Playlists.Skip(start).Take(5)) ListButton(row, p.Id, p.Name, 196);
        }

        // The selected list
        bool isUser = s.Playlists.Exists(p => p.Id == viewListId);
        var target = s.Playlists.Find(p => p.Id == targetPlaylistId) ?? s.Playlists.LastOrDefault();
        LofiUI.Heading(Content, Player.PlaylistName(viewListId) + (viewListId == Player.PlaylistId ? "  (playing)" : ""));
        var actions = LofiUI.FlowRow(Content, "ListActions", 48);
        LofiUI.FlowButton(actions, "► Play this list", 210, 44, () => Player.SetPlaylist(viewListId, true));
        if (viewListId != Player.PlaylistId)
            LofiUI.FlowButton(actions, "Play after this song", 230, 44, () => Player.SetPlaylist(viewListId, false));
        if (isUser)
            LofiUI.FlowButton(actions, "Delete playlist", 190, 44, () =>
            {
                S.Playlists.RemoveAll(p => p.Id == viewListId);
                if (S.ActivePlaylistId == viewListId) Player.SetPlaylist(MusicPlayer.AllId, false);
                viewListId = Player.PlaylistId;
                LofiAudio.MarkSettingsDirty();
                Rebuild();
            });
        else if (target != null)
            LofiUI.Label(actions, "Hint", "+ adds to \"" + target.Name + "\"", 18, LofiUI.CreamDim, TextAnchor.MiddleLeft,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300, 44)).gameObject.AddComponent<LayoutElement>().preferredWidth = 300;

        var ids = Player.Resolve(viewListId);
        if (ids.Count == 0)
            LofiUI.Heading(Content, viewListId == MusicPlayer.ImportedId ? "No songs yet: put mp3, ogg or wav files in your music folder." : "Nothing here yet.");
        foreach (var id in ids.ToList()) TrackRow(id, isUser, target);

        BuildImported();
    }

    void ListButton(Transform row, string id, string label, float width)
    {
        var b = LofiUI.FlowButton(row, label, width, 52, () =>
        {
            viewListId = id;
            if (S.Playlists.Exists(p => p.Id == id)) targetPlaylistId = id;
            Rebuild();
        }, 19);
        LofiUI.SetActive(b, id == viewListId);
        if (id == Player.PlaylistId) b.GetComponentInChildren<Text>().text = "♫ " + label;
    }

    void TrackRow(string id, bool inUserList, PlaylistData target)
    {
        var tref = LofiTrackRef.From(id, Player.Library);
        if (tref == null) return;
        bool playing = Player.Current != null && Player.Current.Id == id;
        var row = LofiUI.Row(Content, "Track_" + id, 52, playing ? LofiUI.RowPlaying : LofiUI.RowColor);
        trackRows[id] = row.GetComponent<Image>();

        bool locked = tref.Track != null && !MusicUnlocks.IsUnlocked(tref.Track.UnlockId);
        bool hidden = Player.IsHidden(id);
        bool blocked = tref.Track != null && S.StreamerSafe && !tref.Track.StreamerSafe;
        string state = locked ? "  (locked)" : hidden ? "  (never played)" : blocked ? "  (not streamer-safe)" : "";
        LofiUI.Label(row, "Title", tref.Title + state, 20, locked || hidden || blocked ? LofiUI.CreamDim : LofiUI.Cream, TextAnchor.MiddleLeft,
            new Vector2(0, 0.5f), new Vector2(14, 6), new Vector2(560, 26));
        LofiUI.Label(row, "Artist", tref.Artist ?? "", 15, LofiUI.CreamDim, TextAnchor.MiddleLeft,
            new Vector2(0, 0.5f), new Vector2(14, -14), new Vector2(560, 20));

        float x = -8;
        Button Right(string label, float w, UnityEngine.Events.UnityAction a)
        {
            var b = LofiUI.Button(row, label, label, new Vector2(1, 0.5f), new Vector2(x, 0), new Vector2(w, 40), a, 18);
            x -= w + 6;
            return b;
        }
        if (inUserList)
            Right("−", 44, () =>
            {
                S.Playlists.Find(p => p.Id == viewListId)?.TrackIds.Remove(id);
                Player.RefreshSource();
                LofiAudio.MarkSettingsDirty();
                Rebuild();
            });
        else if (target != null)
        {
            var add = Right("+", 44, () =>
            {
                if (!target.TrackIds.Contains(id)) target.TrackIds.Add(id);
                if (Player.PlaylistId == target.Id) Player.RefreshSource();
                LofiAudio.MarkSettingsDirty();
                MusicPlayer.Toast("Added to " + target.Name);
                Rebuild();
            });
            add.interactable = !target.TrackIds.Contains(id);
        }
        Right(hidden ? "Allow" : "Never", 84, () => Player.ToggleHidden(id));
        var heart = Right("♥", 44, () => Player.ToggleFavorite(id));
        heart.GetComponentInChildren<Text>().color = Player.IsFavorite(id) ? LofiUI.Accent : LofiUI.CreamDim;
        var play = Right("►", 44, () => Player.PlayTrack(id));
        play.interactable = Player.IsPlayable(id);
    }

    void OnTrackStarted(LofiTrackRef t)
    {
        foreach (var kv in trackRows)
            if (kv.Value != null) kv.Value.color = t != null && kv.Key == t.Id ? LofiUI.RowPlaying : LofiUI.RowColor;
    }

    void BuildImported()
    {
        LofiUI.Heading(Content, "My music folder");
        var row = LofiUI.FlowRow(Content, "Imported", 48);
        LofiUI.FlowButton(row, "Open music folder", 220, 44, UserMusicLibrary.OpenFolder);
        LofiUI.FlowButton(row, UserMusicLibrary.ChangedOnDisk ? "New songs found, rescan" : "Rescan", 240, 44, () =>
        {
            UserMusicLibrary.Rescan();
            Rebuild();
        });
        string status = UserMusicLibrary.Count + " songs";
        if (UserMusicLibrary.SkippedUnsupported > 0) status += ", " + UserMusicLibrary.SkippedUnsupported + " files skipped (unsupported format)";
        var label = LofiUI.Label(row, "Status", status, 18, LofiUI.CreamDim, TextAnchor.MiddleLeft, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520, 44));
        label.gameObject.AddComponent<LayoutElement>().preferredWidth = 520;

        var folders = UserMusicLibrary.Folders;
        for (int start = 0; start < folders.Count; start += 5)
        {
            var frow = LofiUI.FlowRow(Content, "Folders" + start, 48);
            foreach (var f in folders.Skip(start).Take(5))
            {
                bool on = UserMusicLibrary.IsFolderEnabled(f);
                var b = LofiUI.FlowButton(frow, (on ? "✓ " : "") + f, 196, 44, () =>
                {
                    UserMusicLibrary.SetFolderEnabled(f, !UserMusicLibrary.IsFolderEnabled(f));
                    Player.RefreshSource();
                    Rebuild();
                }, 18);
                LofiUI.SetActive(b, on);
            }
        }
        LofiUI.Label(LofiUI.Row(Content, "FolderPath", 30, new Color(0, 0, 0, 0)), "Path", UserMusicLibrary.MusicFolder, 15, LofiUI.CreamDim,
            TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(6, 0), new Vector2(1000, 28));
    }

    // ============================================================
    // Ambient tab
    // ============================================================

    void BuildAmbient()
    {
        var mixer = AmbientMixer.Instance;
        var bar = LofiUI.FlowRow(Content, "Options", 48);
        LofiUI.FlowButton(bar, "Mute all", 160, 44, () =>
        {
            mixer.MuteAll();
            RefreshLayerRows();
        });
        LofiUI.Label(bar, "Hint", $"Up to {AmbientMixer.MaxLayers} sounds at once. They keep playing with the music off.", 18, LofiUI.CreamDim,
            TextAnchor.MiddleLeft, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760, 44)).gameObject.AddComponent<LayoutElement>().preferredWidth = 760;

        foreach (var layer in mixer.Layers)
        {
            bool available = mixer.IsAvailable(layer);
            string id = layer.Id;
            float level = mixer.GetLevel(id);
            var row = LofiUI.Row(Content, "Layer_" + id, 64, level > 0f ? LofiUI.RowPlaying : LofiUI.RowColor);
            LofiUI.Label(row, "Name", layer.DisplayName + (available ? "" : "  (locked)"), 22, available ? LofiUI.Cream : LofiUI.CreamDim,
                TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(16, 0), new Vector2(300, 40));
            var value = LofiUI.Label(row, "Value", Percent(level), 20, LofiUI.CreamDim, TextAnchor.MiddleRight,
                new Vector2(1, 0.5f), new Vector2(-16, 0), new Vector2(80, 40));
            var img = row.GetComponent<Image>();
            Slider slider = null;
            slider = LofiUI.Slider(row, "Slider", new Vector2(0, 0.5f), new Vector2(330, 0), new Vector2(560, 32), level, v =>
            {
                if (!mixer.SetLevel(id, v, 0.3f)) slider.SetValueWithoutNotify(mixer.GetLevel(id));
                float now = mixer.GetLevel(id);
                value.text = Percent(now);
                img.color = now > 0f ? LofiUI.RowPlaying : LofiUI.RowColor;
            });
            slider.interactable = available;
            layerRows[id] = (slider, value);
        }
    }

    void RefreshLayerRows()
    {
        var mixer = AmbientMixer.Instance;
        foreach (var kv in layerRows)
        {
            float level = mixer.GetLevel(kv.Key);
            kv.Value.slider.SetValueWithoutNotify(level);
            kv.Value.value.text = Percent(level);
            kv.Value.slider.transform.parent.GetComponent<Image>().color = level > 0f ? LofiUI.RowPlaying : LofiUI.RowColor;
        }
    }

    static string Percent(float v) => v > 0f ? Mathf.RoundToInt(v * 100f) + "%" : "off";

    // ============================================================
    // Presets tab
    // ============================================================

    void BuildPresets()
    {
        var bar = LofiUI.FlowRow(Content, "Save", 52);
        presetName = LofiUI.Input(bar, "Name", "Name for a new preset", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(360, 46));
        presetName.gameObject.AddComponent<LayoutElement>().preferredWidth = 360;
        LofiUI.FlowButton(bar, "Save current", 190, 46, () =>
        {
            PresetService.CaptureCurrent(presetName.text);
            MusicPlayer.Toast("Preset saved");
        });

        bool modified = PresetService.IsModified();
        LofiUI.Heading(Content, "Built-in");
        foreach (var p in PresetService.BuiltIn.ToList()) PresetRow(p, false, modified);
        LofiUI.Heading(Content, "Mine");
        var mine = PresetService.User.ToList();
        if (mine.Count == 0) LofiUI.Label(LofiUI.Row(Content, "None", 36, new Color(0, 0, 0, 0)), "Text", "Set up music and sounds you like, then press Save current.",
            18, LofiUI.CreamDim, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(6, 0), new Vector2(900, 30));
        foreach (var p in mine) PresetRow(p, true, modified);
    }

    void PresetRow(PresetData p, bool user, bool modified)
    {
        bool active = PresetService.ActivePresetId == p.Id;
        var row = LofiUI.Row(Content, "Preset_" + p.Id, 70, active ? LofiUI.RowPlaying : LofiUI.RowColor);
        LofiUI.Label(row, "Name", p.Name + (active ? (modified ? " *" : "  ✓") : ""), 22, LofiUI.Cream, TextAnchor.MiddleLeft,
            new Vector2(0, 0.5f), new Vector2(16, 12), new Vector2(560, 30));
        LofiUI.Label(row, "Summary", Summary(p), 16, LofiUI.CreamDim, TextAnchor.MiddleLeft,
            new Vector2(0, 0.5f), new Vector2(16, -16), new Vector2(600, 24));

        float x = -10;
        void Right(string label, float w, UnityEngine.Events.UnityAction a)
        {
            LofiUI.Button(row, label, label, new Vector2(1, 0.5f), new Vector2(x, 0), new Vector2(w, 46), a, 18);
            x -= w + 6;
        }
        if (user)
        {
            Right("Delete", 90, () => PresetService.Delete(p.Id));
            Right("Rename", 96, () =>
            {
                if (presetName != null && !string.IsNullOrWhiteSpace(presetName.text)) PresetService.Rename(p.Id, presetName.text);
                else MusicPlayer.Toast("Type the new name in the box at the top first");
            });
            if (active && modified) Right("Update", 96, () => PresetService.UpdateFromCurrent(p.Id));
        }
        Right("Apply", 96, () => PresetService.Apply(p));
    }

    string Summary(PresetData p)
    {
        string music = p.MusicOn ? Player.PlaylistName(p.PlaylistId) : "Music off";
        var lib = Player.Library;
        var amb = p.Ambient.Select(a => (lib.GetLayer(a.LayerId)?.DisplayName ?? a.LayerId) + " " + Mathf.RoundToInt(a.Volume * 100) + "%");
        string sounds = p.Ambient.Count > 0 ? string.Join(", ", amb) : "no ambient";
        string extra = (string.IsNullOrEmpty(p.Weather) ? "" : ", " + p.Weather) + (string.IsNullOrEmpty(p.TimeOfDay) ? "" : ", " + p.TimeOfDay);
        return music + "  ·  " + sounds + extra;
    }
}
