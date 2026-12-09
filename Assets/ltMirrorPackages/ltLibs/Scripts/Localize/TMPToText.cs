using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

#if UNITY_EDITOR
using UnityEditor;
#endif
public class TMPToText : MonoBehaviour
{
 public void Run()
    {
        var tmp = GetComponent<TMPro.TextMeshProUGUI>();
        var str = tmp.text;
        var size = tmp.fontSize;
        var align = tmp.alignment;
        var color = tmp.color;
        DestroyImmediate(tmp);
        var text = gameObject.AddComponent<Text>();
        text.text = str;
        text.fontSize = Mathf.CeilToInt(size);
        text.color = color;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        DestroyImmediate(this);
        
    }
}

#if UNITY_EDITOR
[CustomEditor(typeof(TMPToText))]
public class TMPToTextEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        TMPToText myScript = (TMPToText)target;
        if (GUILayout.Button("Convert"))
        {
            myScript.Run();
        }

    }
}
#endif