using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class MiscEditorUtils {

    [MenuItem("ltTools/Change Object Name to Sprite")] 
    public static void ChangeObjectNameToSprite() { 
        var SelectedObjects = Selection.objects;
        foreach (var item in SelectedObjects)
        {
            var sprite = (item as GameObject).GetComponent<Image>();
            if(sprite != null)
            {
                sprite.gameObject.name = sprite.sprite.name;
                continue;
            }
            var spriteRen = (item as GameObject).GetComponent<SpriteRenderer>();
            if (spriteRen != null)
            {
                spriteRen.gameObject.name = spriteRen.sprite.name;
            }
        }
    }
    [MenuItem("ltTools/Change Object Name to Text")]
    public static void ChangeObjectNameToText()
    {
        var SelectedObjects = Selection.objects;
        foreach (var item in SelectedObjects)
        {
            var items = (item as GameObject).GetComponentsInChildren<Text>();
            foreach (var item2 in items)
            {
                item2.gameObject.name = item2.text;
            }
        }
    }
}
