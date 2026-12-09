using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Dropdown))]
public class FullScreenDropdown : LocalizeObject
{
    public Dropdown dropdown;
    private string[] keys = new[] {"window", "fullscreen"};
    void Start()
    {
        if (dropdown == null)
        {
            dropdown = GetComponent<Dropdown>();
        }
        
        UpdateDropdown();
        dropdown.onValueChanged.AddListener(OnDropdownValueChanged);
    }

    void UpdateDropdown()
    {
        UpdateLocalize();
#if UNITY_EDITOR
        Debug.Log($"Full Screen: [{Screen.fullScreen}]");
        dropdown.value = 0;
#else
        int fc = Screen.fullScreen ? 1 : 0;
        dropdown.value = fc;
#endif
    }

    void OnDropdownValueChanged(int newValue)
    {
        bool full = newValue > 0;
        
        if (full)
        {
            var allRes = Screen.resolutions;
            var length = allRes.Length;
            if ( length > 1)
            {
                if (allRes[0].width < allRes[1].width || allRes[0].height < allRes[1].height)
                {
                    SetFullScreen(allRes[length - 1].width, allRes[length - 1].height);
                    return;
                }
                else
                {
                    SetFullScreen(allRes[0].width, allRes[0].height);
                    return;
                }
            }
        }
        
        Debug.Log($"Full Screen: {full}");
        SetFullScreen(full);
    }

    void SetFullScreen(bool fc)
    {
#if  !UNITY_EDITOR
        Screen.fullScreen = fc;
#endif
    }

    void SetFullScreen(int width, int height)
    {
        Debug.Log($"Set Full Screen: True {width} x {height}");
#if  !UNITY_EDITOR
        Screen.SetResolution(width, height, true);
#endif
    }
    
    void OnDestroy()
    {
        dropdown?.onValueChanged.RemoveAllListeners();
    }

    public override void UpdateLocalize()
    {
        List<string> opts = new List<string>(2);
        foreach (var key in keys)
        {
            opts.Add(LocalizeManager.GetLocalizedText(key));
        }
        dropdown.options.Clear();
        dropdown.AddOptions(opts);
    }
}
