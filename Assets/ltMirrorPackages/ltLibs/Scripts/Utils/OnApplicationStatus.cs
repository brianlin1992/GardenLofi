using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class OnApplicationStatus : MonoBehaviour
{
    public bool isPaused;
    // Start is called before the first frame update
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        
    }

    void OnApplicationQuit()
    {
        ltDebug.Log("Application ending after " + Time.time + " seconds");
        //if(SaveLoad.CanBeSaved() /*&& OutGameGameManager.GameManager.Instance.GetSceneType() != SceneType.START*/)
        //{
        //    //SaveLoad.Save();
        //}
    }
    void OnApplicationFocus(bool hasFocus)
    {
        isPaused = !hasFocus;
    }

    void OnApplicationPause(bool pauseStatus)
    {
        isPaused = pauseStatus;
    }
}
