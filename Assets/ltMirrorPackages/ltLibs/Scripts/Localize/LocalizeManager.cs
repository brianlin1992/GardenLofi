using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Sirenix.OdinInspector;



#if UNITY_EDITOR
using Sirenix.OdinInspector.Editor;
using UnityEditor;
#endif
public class LocalizeManager : Core.Utilities.Singleton<LocalizeManager>
{
    public enum Language
    {
        EN = 0,
        ZH = 1,
        ZH_TW = 2,
        JP = 3,
        TH = 4,
        RU = 5,
        ES = 6,
        KR = 7,
        VN = 8
    }
    public enum ParagraphStyle
    {
        NormalText = 0,
        Header1,
        Header2,
        Header3,
        Header4,
        SubHeader = 10,
        ButtonText = 15,
        Bubble_Exclamation = 50,
        BNMode_NormalText = 100,
        BNMode_Header1 = 101,
    }

    public static LocalizeTableData LocalizeTableData = new LocalizeTableData();
    public static string[] LocalizeFileList;
    public Language language = Language.EN;
    public static bool HasInit;

    /// <summary>Raised after ChangeLanguage has refreshed every active LocalizeObject.</summary>
    public static event Action OnLanguageChanged;

    // Enabled LocalizeObjects, so ChangeLanguage doesn't have to search the scenes.
    // Disabled ones refresh themselves in OnEnable.
    internal static readonly HashSet<LocalizeObject> Active = new HashSet<LocalizeObject>();

    // Keys already reported missing, so a missing key warns once instead of every frame
    static readonly HashSet<string> warnedKeys = new HashSet<string>();

    // Placeholders such as "{max_reflect_dam}" resolved at lookup time (see RegisterToken)
    static readonly Dictionary<string, Func<string>> tokens = new Dictionary<string, Func<string>>();

    [System.Serializable]
    public class TextFont
    {
        public LocalizeManager.Language language;
        public Font font;
        public float fontSizeMultiplier = -1;
        public float fontFitSizeMinMultiplier = -1;
        public float lineSpacingMultiplier = -1;
        public bool bOverideBold;
    }
    [System.Serializable]
    public class LocParagraphStyle
    {
        public ParagraphStyle Style;
        public List<TextFont> SharedFontSettings;
    }
    public List<TextFont> sharedFontSettings;
    public List<LocParagraphStyle> ParagraphStyleSettings;
    public List<Language> maximizerLangList;

    [Header("TestSwitch")]
    public List<Language> TestLangSwitch;
    [Button]
    public void Switch()
    {
        if (TestLangSwitch == null || TestLangSwitch.Count == 0)
            return;
        int index = TestLangSwitch.IndexOf(language);
        // Not in the list (index -1) -> starts from the first item
        ChangeLanguage(TestLangSwitch[(index + 1) % TestLangSwitch.Count]);
    }

    #region Current manager (never auto-creates)
    // Singleton.Instance creates an empty "[Empty LocalizeManager]" when none is found, and that
    // empty one would then destroy the real A1LocalizeManager in its Awake. Lookups go through
    // Current instead, which only finds an existing manager.
    static LocalizeManager s_Current;
    static float s_NextFindTime;

    public static LocalizeManager Current
    {
        get
        {
            if (s_Current != null) return s_Current;
            // Throttle the scene search while no manager exists (edit mode, tools)
            float now = Time.realtimeSinceStartup;
            if (now < s_NextFindTime) return null;
            s_Current = FindFirstObjectByType<LocalizeManager>();
            if (s_Current == null) s_NextFindTime = now + 1f;
            return s_Current;
        }
    }

    public static Language CurrentLanguage
    {
        get
        {
            var mgr = Current;
            return mgr != null ? mgr.language : Language.EN;
        }
    }
    #endregion

    // Use this for initialization
    protected override void Awake()
    {

        base.Awake();
        if (Instance == this)
        {
            s_Current = this;
        }
        Init();
        //ChangeLanguage(language);
    }

    protected override void OnDestroy()
    {
        if (s_Current == this)
            s_Current = null;
        base.OnDestroy();
    }

    // Statics survive play sessions when domain reload is disabled (Enter Play Mode Options),
    // so a table loaded or half-filled in edit mode would otherwise block the real load.
    // LocalizeFileList and tokens are not reset: subclasses set them in their own
    // SubsystemRegistration hook, and the two hooks run in no fixed order.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        HasInit = false;
        LocalizeTableData = new LocalizeTableData();
        Active.Clear();
        warnedKeys.Clear();
        s_Current = null;
        s_NextFindTime = 0;
        OnLanguageChanged = null;
    }

    public static void Init(bool bForceInit = false)
    {
        if (HasInit && !bForceInit)
            return;
        // File list is set by A1LocalizeManager (before the first scene loads); without it there is nothing to load
        if (LocalizeFileList == null)
            return;
        Debug.Log("Load LocalizedData".AddColor("orange"));
        var mgr = Current;
        List<LocalizeTableData.Row> rows = new List<LocalizeTableData.Row>();
        foreach (var item in LocalizeFileList)
        {
            var rowList = new LocalizeTableData();
            var rawData = LoadFileText(item);
            if (mgr != null)
                rawData = mgr.ModifyRawData(rawData);
            rowList.Load(rawData, item);
            rows.AddRange(rowList.GetRowList());
        }

        tools.ChineseStringUtility.InitCorrection();
        LocalizeTableData.SetRowList(rows);   // builds the key index and reports duplicate keys
        warnedKeys.Clear();
        // Only mark loaded after every file was read, so a failed load is retried on the next lookup
        HasInit = true;
    }

    protected virtual string ModifyRawData(string rawData)
    {
        return rawData;
    }

    #region Tokens
    /// <summary>
    /// Registers a placeholder that is replaced in every localized string at lookup time,
    /// so its value can change (or become available) after the table was loaded.
    /// </summary>
    public static void RegisterToken(string token, Func<string> resolver)
    {
        if (string.IsNullOrEmpty(token) || resolver == null) return;
        tokens[token] = resolver;
    }

    static string ApplyTokens(string text)
    {
        if (tokens.Count == 0 || string.IsNullOrEmpty(text) || text.IndexOf('{') < 0)
            return text;
        foreach (var kv in tokens)
        {
            if (text.Contains(kv.Key))
                text = text.Replace(kv.Key, kv.Value());
        }
        return text;
    }
    #endregion

    #region mData
    public const string CSV_DOWNLOAD_LINK = @"https://docs.google.com/spreadsheets/d/{0}/export?format=csv&id={0}&gid={1}";

    /// <summary>Reads a localize CSV from StreamingAssets (decrypting it when ENCRYPT is set).</summary>
    public static string LoadFileText(string filename)
    {
        var data = ReadStreamingText(filename);
#if ENCRYPT
        data = Assets.USecurity.AES.Decrypt(data, CSV_DOWNLOAD_LINK);
#endif
        ltDebug.Log($"Load File: {filename.AddColor("green")}");
        return data;
    }

    public static TextAsset LoadFile(string filename)
    {
        return new TextAsset(LoadFileText(filename));
    }

    static string ReadStreamingText(string fileName)
    {
        // Same locations ltPathHelper.GetStreamingAssetsPath uses
#if UNITY_ANDROID && !UNITY_EDITOR
        string path = Path.Combine(Application.streamingAssetsPath, fileName);
        // StreamingAssets sits inside the APK, so it can't be opened as a file.
        // Read it straight into memory (no copy to persistentDataPath).
        using (var req = UnityEngine.Networking.UnityWebRequest.Get(path))
        {
            var op = req.SendWebRequest();
            while (!op.isDone) { }   // local read; same blocking wait the old WWW path used
            if (req.result != UnityEngine.Networking.UnityWebRequest.Result.Success)
                throw new IOException($"Load {fileName} failed: {req.error}");
            return req.downloadHandler.text;
        }
#else
        return File.ReadAllText(Path.Combine(Application.streamingAssetsPath + "/db", fileName));
#endif
    }

    #endregion
    /*public static string GetLocalizedTextWithFont(string id)
    {
        var font = Instance.sharedFontSettings.Find(m => m.language == LocalizeManager.Instance.language);
        if (font == null) return GetLocalizedText(id);
        var str = $"<font=\"{font.font.fontNames[0]}\"> {GetLocalizedText(id)}</font>";
        return str;
    }*/
    public static bool CheckLocalizedText(string id)
    {
        return ValidateLocalizedText(id);
    }
    public static bool ValidateLocalizedText(string id)
    {
        if (string.IsNullOrEmpty(id)) return false;
        if (!HasInit)
            Init();
        return LocalizeTableData.Find_Id(id) != null;
    }

    public static string GetLocalizedText(string id)
    {
        return GetLocalizedText(id, CurrentLanguage);
    }

    public static string GetLocalizedText(string id, Language targetLang)
    {
        if (string.IsNullOrEmpty(id)) return "";
        if (!HasInit)
            Init();
        LocalizeTableData.Row row = LocalizeTableData.Find_Id(id);
        if (row == null)
        {
            if (warnedKeys.Add(id))
                Debug.LogWarning("Cannot find Localize Key: " + id);
            return $"N/A[{id}]";
        }
        var text = GetColumn(row, targetLang);
        // Untranslated cell: show English rather than a blank label
        if (string.IsNullOrEmpty(text) && targetLang != Language.EN)
            text = row.EN;
        return ApplyTokens(text ?? "");
    }

    static string GetColumn(LocalizeTableData.Row row, Language lang)
    {
        switch (lang)
        {
            case Language.EN:
                return row.EN;
            case Language.ZH:
                return row.ZH;
            case Language.ZH_TW:
                if (row.ZH_TW_Cache == null)
                    row.ZH_TW_Cache = string.IsNullOrEmpty(row.ZH) ? "" : tools.ChineseStringUtility.SimToTra(row.ZH);
                return row.ZH_TW_Cache;
            case Language.JP:
                return row.JP;
            case Language.TH:
                if (row.TH_Cache == null)
                    row.TH_Cache = string.IsNullOrEmpty(row.TH) ? "" : ThaiFontAdjuster.Adjust(row.TH);
                return row.TH_Cache;
            case Language.RU:
                return row.RU;
            case Language.ES:
                return row.ES;
            case Language.KR:
                return row.KR;
            case Language.VN:
                return row.VN;
            default:
                return "";
        }
    }

    public static string GetLocalizedTextFormatWithNumber(string id)
    {
        string locstr = "";
        int index = 0;
        TransformUtility.SplitNameAndNumber(id, out locstr, out index);
        return string.Format(LocalizeManager.GetLocalizedText(locstr + "_format"), index);
    }
    public void ChangeLanguageByIndex(int langIndex)
    {
        ChangeLanguage((Language)langIndex);
    }
    public static void ChangeLanguage(int langIndex)
    {
        UnuLogger.Log("Change Language Index: " + langIndex);
        ChangeLanguage((Language)langIndex);
    }
    public static void ChangeLanguage(Language lang)
    {
        UnuLogger.Log("ChangeLanguage: ".AddColor("green") + lang);
        Instance.language = lang;

        if (Application.isPlaying)
        {
            // Copy: an update may enable or disable other LocalizeObjects
            foreach (var lo in new List<LocalizeObject>(Active))
            {
                if (lo != null)
                    lo.UpdateLocalize();
            }
        }
        else
        {
            // Edit mode: OnEnable doesn't run, so the registry is empty
            foreach (var lo in FindObjectsByType<LocalizeObject>(FindObjectsSortMode.None))
                lo.UpdateLocalize();
        }
        OnLanguageChanged?.Invoke();
    }
    internal List<TextFont> GetFontSettings(ParagraphStyle style)
    {
        var settings = ParagraphStyleSettings != null ? ParagraphStyleSettings.Find(m => m.Style == style) : null;
        if (settings != null && settings.SharedFontSettings != null)
            return settings.SharedFontSettings;
        return sharedFontSettings ?? new List<TextFont>();
    }
    public bool CheckNeedMaximizer()
    {
        return maximizerLangList != null && maximizerLangList.Contains(language);
    }
}
#if UNITY_EDITOR
[CustomEditor(typeof(LocalizeManager))]
public class LocalizeManagerEditor : OdinEditor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        LocalizeManager myScript = (LocalizeManager)target;
        if (GUILayout.Button("Apply language change"))
        {
            myScript.ChangeLanguageByIndex((int)myScript.language);
        }
    }
}
#endif
