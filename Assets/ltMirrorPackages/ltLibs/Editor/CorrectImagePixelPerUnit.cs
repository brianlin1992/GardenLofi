using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public class CorrectImagePixelPerUnit : Editor
{
    [MenuItem("ltTools/Correct Image Pixel Per Unit")]
    public static void FindGameObjects4()
    {
        var selection = Selection.activeGameObject as GameObject;
        var img = selection.GetComponent<Image>();
        Sprite sprite = img.sprite;
        int height = sprite.texture.height;
        float rectHeight = img.rectTransform.rect.height;
        var newPixelsPerUnit = height / rectHeight;
        img.pixelsPerUnitMultiplier = newPixelsPerUnit;
    }
}
