using UnityEngine;
using System.Collections;

public class SimpleTap : MonoBehaviour {

    public GameObject targetObject;
    public string messageName;
	public bool bOn_TouchStart;
	// Use this for initialization
	void Start () {
	
	}
	
	// Update is called once per frame
	void Update () {
	
	}
    void OnEnable()
    {
		if (bOn_TouchStart)
			EasyTouch.On_TouchStart += On_SimpleTap;
		else
			EasyTouch.On_SimpleTap += On_SimpleTap;

    }
    void OnDisable()
    {
        UnsubscribeEvent();
    }

    void OnDestroy()
    {
        UnsubscribeEvent();
    }

    void UnsubscribeEvent()
    {
		if (bOn_TouchStart)
			EasyTouch.On_TouchStart -= On_SimpleTap;
		else
        	EasyTouch.On_SimpleTap -= On_SimpleTap;
    }
	public virtual void On_SimpleTap(Gesture gesture)
    {
        if (targetObject != null)
        if (gesture.pickedObject == gameObject)
        {
            targetObject.SendMessage(messageName);
        }
    }
}
