using System.Collections.Generic;
using System.IO;
using UnityEngine;

public class ToggleIfEditor : MonoBehaviour
{
    public bool bEnable = true;
    public List<GameObject> EnableIfEditor;
    public List<GameObject> DisableIfEditor;
    public string DebugFile = "DEBUG.txt";
    // Start is called before the first frame update
    private void OnEnable()
    {
#if UNITY_EDITOR
        bEnable = bEnable && CheckFileExist(DebugFile);
        foreach (var item in EnableIfEditor)
        {
            item.SetActive(bEnable);
        }
        foreach (var item in DisableIfEditor)
        {
            item.SetActive(!bEnable);
        }
#else
   foreach (var item in EnableIfEditor)
        {
            item.SetActive(false);
        }
        foreach (var item in DisableIfEditor)
        {
            item.SetActive(true);
        }
#endif
    }
    public bool CheckFileExist(string fileName)
    {
        string fileCheatPath = $"{Application.streamingAssetsPath}/{fileName}";
        return File.Exists(fileCheatPath);
    }
    private void Update()
    {
        //if (!bAllowCheat) return;
        //if (Input.GetKeyDown(KeyCode.Home))
        //{
        //    foreach (var item in EnableIfEditor)
        //    {
        //        item.SetActive(!item.activeSelf);
        //    }
        //    foreach (var item in DisableIfEditor)
        //    {
        //        item.SetActive(!item.activeSelf);
        //    }
        //}
    }
}
