using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Dropdown))]
public class ResolutionDropdown : MonoBehaviour
{
    public Dropdown dropdown;

    public List<Vector2Int> resolutionValue;
    // Start is called before the first frame update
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
        dropdown.options.Clear();
        resolutionValue = new List<Vector2Int>();
        List<string> opts = new List<string>();
        var res = Screen.resolutions;
        Vector2Int curRes = new Vector2Int(Screen.width, Screen.height);
        int current = 0;
        
        for (int i = 0; i < res.Length; i++)
        {
            if (res[i].width < 1280 || res[i].height < 720)
            {
                continue;
            }
            bool needAdd = true;
            if (resolutionValue.Count > 0)
            {
                foreach (var resValue in resolutionValue)
                {
                    if (resValue.x == res[i].width && resValue.y == res[i].height)
                    {
                        needAdd = false;
                        break;
                    }
                    Debug.Log("X: " + res[i].width + "Y: " + res[i].height);
                }
            }

            if (!needAdd)
            {
                continue;
            }
            
            resolutionValue.Add(new Vector2Int(res[i].width, res[i].height));
            opts.Add($"{res[i].width} x {res[i].height}");
            
            if (curRes.x == res[i].width && curRes.y == res[i].height)
            {
                current = resolutionValue.Count - 1;
            }
        }
        dropdown.AddOptions(opts);
        dropdown.value = current;
        dropdown.captionText.text = $"{curRes.x} x {curRes.y}";
        UnuLogger.Log($"dropdown count {dropdown.options.Count}: CurIndex{current}");
    }

    void OnDropdownValueChanged(int newValue)
    {
        //var newRes = Screen.resolutions[newValue];
        UnuLogger.Log($"{newValue} -- {resolutionValue[newValue].x}x{resolutionValue[newValue].y}");
#if !UNITY_EDITOR
        Screen.SetResolution(resolutionValue[newValue].x, resolutionValue[newValue].y, Screen.fullScreen);
#endif
    }

    void OnDestroy()
    {
        dropdown?.onValueChanged.RemoveAllListeners();
    }
}
