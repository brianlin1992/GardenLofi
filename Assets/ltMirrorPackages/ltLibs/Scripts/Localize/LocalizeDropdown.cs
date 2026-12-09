using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
public class LocalizeDropdown : LocalizeObject
{
    public List<LocalizeManager.Language> LanguageOrderList;
    public List<LocalizeManager.Language> TestingLanguageOrderList;
    public Action OnChangeLanguage;
    public mEvent OnChangeLanguageAct;
    protected override void OnEnable()
    {
        var fileCheatPath = $"{Application.streamingAssetsPath}/DEBUG.txt";
        if (File.Exists(fileCheatPath))
        {
            var dropdown = GetComponent<Dropdown>();
            var options = new List<Dropdown.OptionData>();
            foreach (var item in TestingLanguageOrderList)
            {
                options.Add(new Dropdown.OptionData() { text = $"(TESTING) {item.ToString()}" });
            }
            dropdown.AddOptions(options);
        }
        base.OnEnable();
    }
    public override void UpdateLocalize()
    {
        var mgr = LocalizeManager.Current;
        if (mgr == null)
            return;
        var dropdown = GetComponent<Dropdown>();
        if (dropdown != null)
        {
            var list = LanguageOrderList.ToList();
            list.AddRange(TestingLanguageOrderList);
            dropdown.value = list.IndexOf(mgr.language);
        }
    }
    public void ChangeLanguageByIndex(int langIndex)
    {
        var list = LanguageOrderList.ToList();
        list.AddRange(TestingLanguageOrderList);
        LocalizeManager.ChangeLanguage(list[langIndex]);
        OnChangeLanguage?.Invoke();
        OnChangeLanguageAct?.Invoke();
    }
}
