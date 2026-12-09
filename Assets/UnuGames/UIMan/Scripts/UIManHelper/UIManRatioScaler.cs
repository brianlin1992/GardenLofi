using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasScaler))]
public class UIManRatioScaler : MonoBehaviour
{
    CanvasScaler target;
    float defaultScaler;
    public bool bAdjustByScalerByRatio;
    // Start is called before the first frame update
    void Start()
    {
        target = GetComponent<CanvasScaler>();
        defaultScaler = target.matchWidthOrHeight;
        if (bAdjustByScalerByRatio) AdjustByScalerByRatio();
    }
    public void AdjustByScalerByRatio()
    {
        if((Screen.width + 10)/Screen.height >= 16f/9)
        {
            target.matchWidthOrHeight = 1;
        }
        else
        {
            target.matchWidthOrHeight = 0;
        }
        defaultScaler = target.matchWidthOrHeight;
    }
    // Update is called once per frame
    void Update()
    {
        
    }
    public void TemporarilySetWidthHeightMatch(float val)
    {
        target.matchWidthOrHeight = val;
    }
    public void ResumeSetWidthHeightMatch()
    {
        target.matchWidthOrHeight = defaultScaler;
    }
}
