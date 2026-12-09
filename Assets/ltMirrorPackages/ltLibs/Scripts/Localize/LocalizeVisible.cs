using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class LocalizeVisible : LocalizeObject
{
    [Header("Language-Specific Objects")]
    public List<LanguageGameObject> LanguageObjects;

    public override void UpdateLocalize()
    {
        if (!LocalizeManager.HasInit) LocalizeManager.Init();
        if (!LocalizeManager.HasInit) return;
        var mgr = LocalizeManager.Current;
        if (mgr == null) return;

        if (!enabled || LanguageObjects.IsNullOrEmpty())
            return;


        ActivateLanguageObjects(mgr.language);
    }

    private void ActivateLanguageObjects(LocalizeManager.Language currentLanguage)
    {
        bool foundMatch = false;

        foreach (var obj in LanguageObjects)
        {
            bool isActive = obj.Languages.Contains(currentLanguage);
            if (isActive)
                foundMatch = true;

            foreach (var go in obj.GameObjects)
            {
                go.SetActive(isActive);
            }
        }

        // If no match was found, activate the default entry
        if (!foundMatch)
        {
            foreach (var obj in LanguageObjects)
            {
                if (obj.bDefault)
                {
                    foreach (var go in obj.GameObjects)
                    {
                        go.SetActive(true);
                    }
                    break;
                }
            }
        }
    }

    [System.Serializable]
    public class LanguageGameObject
    {
        public List<LocalizeManager.Language> Languages;
        public List<GameObject> GameObjects;
        public bool bDefault;
    }
}
