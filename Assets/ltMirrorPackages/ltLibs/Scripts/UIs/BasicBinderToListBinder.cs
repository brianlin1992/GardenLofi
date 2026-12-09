using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
using UnuGames.MVVM;
public class BasicBinderToListBinder : MonoBehaviour
{
    public ObservableListBinder target;
    public GridLayoutGroup fromBinder;
    // Start is called before the first frame update
    public void Convert()
    {
        if(target != null && fromBinder != null)
        {
            target.contentWidth = fromBinder.cellSize.x;
            target.contentHeight = fromBinder.cellSize.y;
            target.contentSpacing = fromBinder.spacing;
            target.padding = new Vector2(fromBinder.padding.left + target.contentWidth/2, fromBinder.padding.top + target.contentHeight/2);
        }
    }
}

[CustomEditor(typeof(BasicBinderToListBinder))]
public class BasicBinderToListBinderEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        BasicBinderToListBinder myScript = (BasicBinderToListBinder)target;
        if (GUILayout.Button("Convert"))
        {
            myScript.Convert();
        }
    }
}
#endif