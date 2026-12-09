using System.Collections;
using System.Collections.Generic;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.UI;

public class UpdateAspectRatio : MonoBehaviour {

    Image image;
    AspectRatioFitter fitter;
	// Use this for initialization
	void Start () {
        Run();
    }

    public void Run()
    {
        if (image == null) image = GetComponent<Image>();
        if (fitter == null) fitter = GetComponent<AspectRatioFitter>();
        //Debug.Log($"fitter:{fitter} - image:{image}");
        if (image != null && fitter != null)if(image.sprite != null)
            fitter.aspectRatio = image.sprite.rect.width / image.sprite.rect.height;
    }
}
#if UNITY_EDITOR
[CustomEditor(typeof(UpdateAspectRatio))]
public class UpdateAspectRatioEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        UpdateAspectRatio myScript = (UpdateAspectRatio)target;
        if (GUILayout.Button("Update Aspect Ratio"))
        {
            myScript.Run();
        }

    }
}
#endif