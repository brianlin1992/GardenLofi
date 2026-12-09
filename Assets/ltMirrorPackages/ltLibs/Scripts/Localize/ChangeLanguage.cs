using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ChangeLanguage : MonoBehaviour
{
    public List<LocalizeManager.Language> LanguageList;
    public Action OnChangeLanguage;
    public mEvent OnChangeLanguageAct;
    public void ChangeLanguageByIndex(int langIndex)
    {
        var convertedLang = LanguageList[langIndex];
        LocalizeManager.ChangeLanguage(convertedLang);
        OnChangeLanguage?.Invoke();
        OnChangeLanguageAct?.Invoke();
    }
}
