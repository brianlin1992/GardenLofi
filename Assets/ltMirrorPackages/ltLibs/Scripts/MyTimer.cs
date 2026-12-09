using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class MyTimer : MonoBehaviour{

    private bool bRunning;
    private float timer;
    private float timerMax;
    private GameObject targetObject;
    private string messageName;
    private Object valueObj;
    private Object[] valueObjList;
    private bool bLoop;
	public string funcName {get{return messageName; }} 
	// Use this for initialization
	void Start () {
	}
	
	// Update is called once per frame
	void Update () {
        if (bRunning)
        {
            timer += Time.deltaTime;
            if (timer >= timerMax)
            {
                if (targetObject)
                {
                    if(valueObj != null)
                        targetObject.SendMessage(messageName, valueObj);
                    else     
                    if (valueObjList != null)
                    {
                        foreach (Object value in valueObjList)
                        {
                            targetObject.SendMessage(messageName, value);
                        }
                    } else
                        targetObject.SendMessage(messageName);
                    timer = 0;
                    if (!bLoop)
                    {
                        Destroy(this);
                        bRunning = false;
                    }
                }
            }
        }
	}
    public void setTimer(float interval, bool repeat, GameObject target, string func)
    {
        timerMax = interval;
        targetObject = target;
        messageName = func;
        bRunning = true;
        bLoop = repeat;
    }
    public void setTimer(float interval, bool repeat, GameObject target, string func, Object[] valueList)
    {
        setTimer(interval, repeat, target, func);
        valueObjList = valueList;
    }
    public void setTimer(float interval, bool repeat, GameObject target, string func, Object value)
    {
        setTimer(interval, repeat, target, func);
        valueObj = value;
    }

    public static MyTimer getTimer(GameObject AddComponentTo)
    {
        return AddComponentTo.AddComponent<MyTimer>();
    }
	public static void killTimer(GameObject target, string func)
	{
		foreach (MyTimer timer in target.GetComponents<MyTimer>()) {
			if (timer.funcName == func) {
				Destroy (timer);
				return;
			}
		}
	}
}
