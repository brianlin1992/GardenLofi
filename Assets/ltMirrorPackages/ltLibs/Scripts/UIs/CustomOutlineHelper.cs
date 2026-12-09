using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using System;

#if UNITY_EDITOR
using UnityEditor;
#endif

public class CustomOutlineHelper : MonoBehaviour
{
    public Color MasterColor;
    public float MasterStrength = 1.2f;
    public void Convert()
    {
        var tmps = new List<Outline>(GetComponentsInChildren<Outline>());
        while(tmps.Count > 0)
        {
            var tmp = tmps[0];
            tmps.RemoveAt(0);
            var strength = tmp.effectDistance.x;
            var color = tmp.effectColor;
            var go = tmp.gameObject;
            bool bActive = tmp.enabled;
            if(bActive)
            {
                DestroyImmediate(tmp);
                var outline = go.AddComponent<CustomOutline>();
                outline.m_size = strength;
                outline.effectColor = color;
            }

        }
    }

    internal void ApplyMaster()
    {
        var tmps = GetComponentsInChildren<CustomOutline>();
        foreach (var outline in tmps)
        {
            outline.m_size = MasterStrength;
            outline.effectColor = MasterColor;
        }
    }
}

#if UNITY_EDITOR
[CustomEditor(typeof(CustomOutlineHelper))]
public class ConvertToCustomOutlineEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        CustomOutlineHelper myScript = (CustomOutlineHelper)target;
        if (GUILayout.Button("Apply Master Setting"))
        {
            myScript.ApplyMaster();
        }
        if (GUILayout.Button("Convert Outline to CustomOutline"))
        {
            myScript.Convert();
        }
    }
}
#endif