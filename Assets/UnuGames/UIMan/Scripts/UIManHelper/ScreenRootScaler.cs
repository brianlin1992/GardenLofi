using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ScreenRootScaler : MonoBehaviour
{
    // Start is called before the first frame update
    void Start()
    {
        (this.transform as RectTransform).SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Min(Screen.width, 1920));
    }

    // Update is called once per frame
    void Update()
    {
        
    }
}
