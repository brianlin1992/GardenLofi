using Sirenix.OdinInspector;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static LocalizeManager;

[DisallowMultipleComponent]
[RequireComponent(typeof(Text))]
public class LocalizeText : LocalizeObject
{
    Text Target;
    public ParagraphStyle Style;
    public bool bDisableLocalizeFont;
    public List<TextFont> Fonts;
    float OriginalFontSize = -1;
    float OriginalFitMin = -1;
    float OriginalLineSpacing = -1;
    FontStyle SaveFontStyle;
    Font OriginalFont;
    //public bool bDisableTextMaximizer;

    // Use this for initialization
    protected override void OnEnable()
    {
        Target = GetComponent<Text>();

        base.OnEnable();
    }
    public void ResetToOriginal()
    {
        Target.fontStyle = SaveFontStyle;
        Target.fontSize = Mathf.CeilToInt(OriginalFontSize);
        Target.resizeTextMinSize = Mathf.CeilToInt(OriginalFitMin);
        Target.lineSpacing = OriginalLineSpacing;
        Target.font = OriginalFont;
    }
    public override void UpdateLocalize()
    {
        // Load on demand instead of skipping when this wakes before the manager
        if (!LocalizeManager.HasInit) LocalizeManager.Init();
        if (!LocalizeManager.HasInit) return;
        if (LocalizeManager.Current == null) return;

        if (!enabled || Target == null)
            return;

        // Disabled: CJK Best Fit is now handled by the patched Text.cs in the embedded
        // Packages/com.unity.ugui package (see ApplyCJKBestFit).
        // var textMaximizer = GetComponent<LegacyTextMaximizer>();
        // if (textMaximizer != null)
        // {
        //     Destroy(textMaximizer);
        // }

        if (OriginalFontSize == -1)
        {
            SaveFontStyle = Target.fontStyle;
            OriginalFontSize = Target.fontSize;
            OriginalFitMin = Target.resizeTextMinSize;
            OriginalLineSpacing = Target.lineSpacing;
            OriginalFont = Target.font;
        }
        // if (tm != null)
        // {
        if (!string.IsNullOrEmpty(ID))
        {
            Target.text = GetText();
        }
        var mgr = LocalizeManager.Current;
        if (Fonts == null || Fonts.Count == 0)
            Fonts = mgr.GetFontSettings(Style);
        var font = Fonts.Find(m => m.language == mgr.language);
        if (font != null)
        {
            if (font.bOverideBold)
            {
                Target.fontStyle = FontStyle.Bold;
            }
            else
            {
                Target.fontStyle = SaveFontStyle;
            }
            if (font.font != null && !bDisableLocalizeFont) Target.font = font.font;
            if (font.fontSizeMultiplier != -1)
            {
                Target.fontSize = Mathf.CeilToInt(font.fontSizeMultiplier * OriginalFontSize);

            }
            else
            {
                Target.fontSize = Mathf.CeilToInt(OriginalFontSize);
                if (Target.resizeTextForBestFit)
                {
                    Target.resizeTextMinSize = Mathf.CeilToInt(OriginalFitMin);
                }

            }
            if (Target.resizeTextForBestFit)
            {
                if (font.fontFitSizeMinMultiplier != -1)
                    Target.resizeTextMinSize = Mathf.CeilToInt(font.fontFitSizeMinMultiplier * OriginalFitMin);
                else
                    Target.resizeTextMinSize = Mathf.CeilToInt(OriginalFitMin);
            }
            if (font.lineSpacingMultiplier != -1) Target.lineSpacing = font.lineSpacingMultiplier * OriginalLineSpacing; else Target.lineSpacing = OriginalLineSpacing;

        }
        else
        {
            ResetToOriginal();
        }
        //}

        Refresh();
        // Disabled: CJK Best Fit is now handled by the patched Text.cs in the embedded
        // Packages/com.unity.ugui package (see ApplyCJKBestFit).
        // var chineseLoc = GetLocalizedText(ID, Language.ZH);
        // if (chineseLoc.Length > 5)
        //     if (!bDisableTextMaximizer)
        //         if (Target.resizeTextForBestFit && LocalizeManager.Instance.CheckNeedMaximizer())
        //         {
        //             this.gameObject.AddComponent<LegacyTextMaximizer>();
        //         }
    }
    [Button]
    void RefreshFontStyle()
    {
        var mgr = LocalizeManager.Current != null ? LocalizeManager.Current : LocalizeManager.Instance;
        Fonts = mgr.GetFontSettings(Style);
        UpdateLocalize();
    }
}
