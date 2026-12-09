using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(TextMesh))]
public class LocalizeTextMesh : LocalizeObject
{
    TextMesh tm;
    public List<LocalizeManager.TextFont> fonts;
    float originalFontSize = -1;
    float originalLineSpacing = -1;
    // Use this for initialization
    protected override void OnEnable()
    {
        tm = GetComponent<TextMesh>();
        base.OnEnable();
    }
    /*
    public override void UpdateLocalize()
    {
        if (tm != null && originalFontSize == -1)
        {
            originalFontSize = tm.fontSize;
        }
        if (tm != null && originalLineSpacing == -1)
        {
            originalLineSpacing = tm.lineSpacing;
        }
        
        if (tm != null && !string.IsNullOrEmpty(ID))
        {
            tm.text = "";
            if (fonts.Count == 0)
                fonts = LocalizeManager.Instance.sharedFontSettings;
            var font = fonts.Find(m => m.language == LocalizeManager.Instance.language);
            if (font != null)
            {
                if (font.font != null)
                {
                    tm.font = font.font;
                    MeshRenderer rend = GetComponentInChildren<MeshRenderer>();
                    rend.material = tm.font.material; 
                }
                if (font.fontSizeMultiplier != -1) tm.fontSize = Mathf.CeilToInt(font.fontSizeMultiplier * originalFontSize); else tm.fontSize = Mathf.CeilToInt(originalFontSize);
                if (font.lineSpacingMultiplier != -1) tm.lineSpacing = font.lineSpacingMultiplier * originalLineSpacing; else tm.lineSpacing = originalLineSpacing;
            }

            tm.text = GetText();
        }

    }*/
}