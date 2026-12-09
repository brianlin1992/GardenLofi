using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;
[RequireComponent(typeof(TextMeshPro))]
public class LocalizeTMPro : LocalizeObject {

    [System.Serializable]
    public class TMPFont
    {
        public LocalizeManager.Language language;
        public TMP_FontAsset font;
    }
    TextMeshPro tm;
    public List<TMPFont> fonts;

    // Use this for initialization
    protected override void OnEnable()
    {
        tm = GetComponent<TextMeshPro>();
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
