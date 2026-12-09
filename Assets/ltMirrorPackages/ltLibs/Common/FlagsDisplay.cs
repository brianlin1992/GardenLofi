using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class FlagsDisplay : MonoBehaviour
{
    // Start is called before the first frame update
    public Color txtColor;
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        
    }

    private void OnGUI()
    {
        int w = Screen.width, h = Screen.height;

        GUIStyle style = new GUIStyle();

        Rect rect = new Rect(10, 10, w, h * 2 / 100);
        style.alignment = TextAnchor.UpperLeft;
        style.fontSize = h * 2 / 100;
        style.normal.textColor = txtColor;
      
        string text ="";
#if CHEAT
        text += "CHEAT" + "\n";
#endif
        GUI.Label(rect, text, style);

    }
}
