using System.Collections;
using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif
public class ScaleWithResolution : MonoBehaviour
{
    public enum Direction
    {
        Horizontal,
        Vertical
    }
    public Vector2 DefaultScale = new Vector2(1920, 1080);
    public Direction ScaleByDirection;
    public float EffectStrength = 1;
    Vector2 StartResolution = new Vector2(0, 0);
    Vector2 curScreenSize;
    // Start is called before the first frame update
    void Update()
    {
        Run();
    }
    public void Run()
    {
        if (Camera.main == null)
            return;
        curScreenSize = new Vector2(Camera.main.pixelRect.width, Camera.main.pixelRect.height);
        if (StartResolution != curScreenSize)
        {
            StartResolution = curScreenSize;
            float ratio = 1.0f;
            switch (ScaleByDirection)
            {
                case Direction.Horizontal:
                    ratio = curScreenSize.x / DefaultScale.x;
                    transform.localScale = Vector3.one * Mathf.Lerp(1, ratio, EffectStrength);
                    break;
                case Direction.Vertical:
                    ratio = curScreenSize.y / DefaultScale.y;
                    transform.localScale = Vector3.one * Mathf.Lerp(1, ratio, EffectStrength);
                    break;
                default:
                    break;
            }
        }
    }
}
#if UNITY_EDITOR
[CustomEditor(typeof(ScaleWithResolution))]
public class ScaleWithResolutionEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        ScaleWithResolution myScript = (ScaleWithResolution)target;
        if (GUILayout.Button("Update Scale"))
        {
            myScript.Run();
        }

    }
}
#endif
