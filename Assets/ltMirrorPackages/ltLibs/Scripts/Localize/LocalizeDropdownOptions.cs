using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Dropdown))]
public class LocalizeDropdownOptions : LocalizeObject
{
    // Start is called before the first frame update
    public string[] localizeList;
    void Start()
    {

    }

    public override void UpdateLocalize()
    {
        var dropdown = GetComponent<Dropdown>();
        for (int i = 0; i < localizeList.Length; i++)
        {
            dropdown.options[i].text = LocalizeManager.GetLocalizedText(localizeList[i]);
        }
    }
}
