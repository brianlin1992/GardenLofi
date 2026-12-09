using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;

[RequireComponent(typeof(TextMeshProUGUI))]
public class LocalizeTMP : LocalizeObject
{
    [System.Serializable]
    public class TMPFont
    {
        public LocalizeManager.Language language;
        public TMP_FontAsset font;
    }

    TextMeshProUGUI tm;
    public List<TMPFont> fonts;

    // Use this for initialization
    protected override void OnEnable()
    {
        tm = GetComponent<TextMeshProUGUI>();
        base.OnEnable();
    }

    public override void UpdateLocalize()
    {
        if (tm != null)
        {
            tm.text = GetText();
            var lang = LocalizeManager.CurrentLanguage;
            var font = fonts != null ? fonts.Find(m => m.language == lang) : null;
            if (font != null) tm.font = font.font;
        }
    }
}
