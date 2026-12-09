using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class NavigateScreenSupport : Core.Utilities.Singleton<NavigateScreenSupport>
{
    public float NaviScreenCD;
    public float NaviScreenCDMax = 1;
    // Start is called before the first frame update
    void Start()
    {

    }

    // Update is called once per frame
    void Update()
    {
        if (NaviScreenCD > 0)
        {
            NaviScreenCD -= Time.deltaTime;
        }
    }
    public static bool CanNaviScreen { get { return Instance.NaviScreenCD <= 0; } }
    public static void TriggerNaviScreen() { Instance.NaviScreenCD = Instance.NaviScreenCDMax; }
    public static bool TryNaviScreen
    {
        get { if (CanNaviScreen) { TriggerNaviScreen(); return true; } return false; }
    }
}