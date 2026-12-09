using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ToggleFullScreen : MonoBehaviour
{
    public KeyCode ToggleKeyCode;
    private void Start()
    {
        DontDestroyOnLoad(gameObject);
    }
    private void Update()
    {
        if(Input.GetKeyDown(ToggleKeyCode))
        {
            Screen.fullScreen = !Screen.fullScreen;
        }
    }
}
