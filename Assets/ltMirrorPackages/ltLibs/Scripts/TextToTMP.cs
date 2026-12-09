using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

#if UNITY_EDITOR
using UnityEditor;
#endif
public class TextToTMP : MonoBehaviour
{
 public void Run()
    {
        var text = GetComponent<Text>();
        var str = text.text;
        var size = text.fontSize;
        var align = text.alignment;
        var rectsize = GetComponent<RectTransform>().sizeDelta;
        DestroyImmediate(text);
        var tmp = gameObject.AddComponent<TMPro.TextMeshProUGUI>();
        tmp.text = str;
        tmp.fontSize = size;
        GetComponent<RectTransform>().sizeDelta = rectsize;
        DestroyImmediate(this);
        // tmp.alignment = TMPro.TextAlignmentOptions.
        
    }
}

#if UNITY_EDITOR
[CustomEditor(typeof(TextToTMP))]
public class TextToTMPEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        TextToTMP myScript = (TextToTMP)target;
        if (GUILayout.Button("Convert"))
        {
            myScript.Run();
        }

    }
}
#endif