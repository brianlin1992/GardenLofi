using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnuGames;

/// <summary>
/// The small always-on-screen music strip in the HUD: title and artist, previous / play-pause / next,
/// a heart, buttons that open the music panel and the sound settings (both UIMan dialogs), and a thin
/// progress line. It has its own nested canvas and refreshes 4 times a second, changing text only when
/// it differs. In external music mode it shows "Playing your own music". Created by GardenHUD.
/// </summary>
public class NowPlayingWidget : MonoBehaviour
{
    public const float Width = 380f, Height = 132f;

    Text title, subtitle, time;
    Button prev, play, next, heart, panel, settings;
    RectTransform progressFill;
    int shownSecond = -1;
    string shownTrack;
    bool shownPlaying, shownExternal, shownFav;

    /// <summary>Builds the widget under a HUD root (anchored top left at pos).</summary>
    public static NowPlayingWidget Create(RectTransform parent, Vector2 pos)
    {
        var rt = LofiUI.Rect(parent, "NowPlaying", new Vector2(0, 1), pos, new Vector2(Width, Height));
        rt.gameObject.AddComponent<Canvas>(); // own canvas: its 4 Hz updates don't rebuild the HUD
        rt.gameObject.AddComponent<GraphicRaycaster>();
        rt.gameObject.AddComponent<Image>().color = LofiUI.PanelSoft;
        var w = rt.gameObject.AddComponent<NowPlayingWidget>();
        w.Build(rt);
        return w;
    }

    void Build(RectTransform rt)
    {
        title = LofiUI.Label(rt, "Title", "", 22, LofiUI.Cream, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(16, -8), new Vector2(Width - 32, 30));
        title.horizontalOverflow = HorizontalWrapMode.Wrap;
        subtitle = LofiUI.Label(rt, "Subtitle", "", 16, LofiUI.CreamDim, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(16, -38), new Vector2(Width - 100, 22));
        time = LofiUI.Label(rt, "Time", "", 16, LofiUI.CreamDim, TextAnchor.MiddleRight, new Vector2(1, 1), new Vector2(-16, -38), new Vector2(90, 22));

        const float y = 16f, s = 46f;
        prev = LofiUI.Button(rt, "Prev", "◄◄", new Vector2(0, 0), new Vector2(14, y), new Vector2(s, s), () => MusicPlayer.Instance?.Previous(), 18);
        play = LofiUI.Button(rt, "Play", "►", new Vector2(0, 0), new Vector2(14 + (s + 6), y), new Vector2(s, s), OnPlay, 20);
        next = LofiUI.Button(rt, "Next", "►►", new Vector2(0, 0), new Vector2(14 + 2 * (s + 6), y), new Vector2(s, s), () => MusicPlayer.Instance?.Next(), 18);
        heart = LofiUI.Button(rt, "Heart", "♥", new Vector2(0, 0), new Vector2(14 + 3 * (s + 6), y), new Vector2(s, s), OnHeart, 22);
        settings = LofiUI.Button(rt, "Settings", "Vol", new Vector2(1, 0), new Vector2(-14 - 74 - 6, y), new Vector2(s, s), OpenSettings, 16);
        panel = LofiUI.Button(rt, "Panel", "♫ Music", new Vector2(1, 0), new Vector2(-14, y), new Vector2(74 + 0, s), () => Open(0), 16);
        // pivots are at the anchor corner, so the right-anchored buttons sit inside the right edge
        ((RectTransform)settings.transform).pivot = new Vector2(1, 0);
        ((RectTransform)panel.transform).pivot = new Vector2(1, 0);

        var bar = LofiUI.Rect(rt, "Progress", new Vector2(0, 0), new Vector2(0, 0), new Vector2(Width, 4));
        bar.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.3f);
        progressFill = LofiUI.Rect(bar, "Fill", new Vector2(0, 0), Vector2.zero, Vector2.zero);
        progressFill.anchorMin = Vector2.zero;
        progressFill.anchorMax = new Vector2(0, 1);
        progressFill.offsetMin = progressFill.offsetMax = Vector2.zero;
        progressFill.gameObject.AddComponent<Image>().color = LofiUI.Accent;
    }

    // After Build: OnEnable runs inside AddComponent, before the parts exist.
    void Start() => StartCoroutine(Refresh());
    void OnEnable() { if (title != null) StartCoroutine(Refresh()); }

    IEnumerator Refresh()
    {
        var wait = new WaitForSecondsRealtime(0.25f);
        while (true)
        {
            Show();
            yield return wait;
        }
    }

    void Show()
    {
        var player = MusicPlayer.Instance;
        var settingsData = SaveSetting.Current?.Music;
        bool external = settingsData != null && settingsData.ExternalMusicMode;
        var cur = player != null ? player.Current : null;
        bool playing = player != null && player.IsPlaying;
        string id = player == null ? "<none>" : cur != null ? cur.Id : "<idle>";
        bool fav = cur != null && player.IsFavorite(cur.Id);

        if (id != shownTrack || external != shownExternal || playing != shownPlaying || fav != shownFav)
        {
            shownTrack = id;
            shownExternal = external;
            shownPlaying = playing;
            shownFav = fav;
            if (player == null) { title.text = "Music is off"; subtitle.text = "No music library"; }
            else if (external) { title.text = "Playing your own music"; subtitle.text = "Ambient sounds still play"; }
            else if (cur == null) { title.text = "Lofi radio"; subtitle.text = player.PlaylistName(player.PlaylistId); }
            else
            {
                title.text = cur.Title;
                subtitle.text = string.IsNullOrEmpty(cur.Artist) ? player.PlaylistName(player.PlaylistId) : cur.Artist;
            }
            LofiUI.SetLabel(play, external ? "♫" : playing ? "II" : "►");
            heart.GetComponentInChildren<Text>().color = fav ? LofiUI.Accent : LofiUI.CreamDim;
            prev.interactable = next.interactable = heart.interactable = !external && player != null;
            LofiUI.SetLabel(panel, external ? "Ambient" : "♫ Music");
        }

        float pos = player != null && !external ? player.Position : 0f;
        float len = player != null && !external ? player.Length : 0f;
        int second = Mathf.FloorToInt(pos);
        if (second != shownSecond)
        {
            shownSecond = second;
            time.text = len > 0f ? LofiUI.FormatTime(pos) + " / " + LofiUI.FormatTime(len) : "";
        }
        float k = len > 0f ? Mathf.Clamp01(pos / len) : 0f;
        if (!Mathf.Approximately(progressFill.anchorMax.x, k)) progressFill.anchorMax = new Vector2(k, 1);
    }

    void OnPlay()
    {
        var player = MusicPlayer.Instance;
        if (player == null) return;
        if (SaveSetting.Current?.Music?.ExternalMusicMode == true) player.SetExternalMusicMode(false);
        else player.TogglePlay();
        Show();
    }

    void OnHeart()
    {
        var player = MusicPlayer.Instance;
        if (player?.Current == null) return;
        player.ToggleFavorite(player.Current.Id);
        Show();
    }

    void Open(int tab)
    {
        bool external = SaveSetting.Current?.Music?.ExternalMusicMode == true;
        UIMan.Instance.ShowDialog<UIMusicPlayerDialog>(external ? UIMusicPlayerDialog.AmbientTab : tab);
    }

    static void OpenSettings() => UIMan.Instance.ShowDialog<UIAudioSettingsDialog>();
}
