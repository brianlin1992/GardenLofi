using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class mEventDelay : MonoBehaviour
{
    public float Delay;
    public mEvent ActionDel;
    float timer = -1;
    public float RetriggerDelayTime = 0.3f;
    float retriggerTimer = -1;
    public mEventDelayGroup Group;
    // Update is called once per frame

    private void OnEnable()
    {
        Group?.Register(this);
    }
    private void OnDisable()
    {
        Group?.Unregister(this);
    }
    void Update()
    {
        if(timer >= 0)
        {
            timer -= Time.deltaTime;
            if(timer < 0)
            {
                timer = -1;
                ActionDel.Invoke();
            }
        }
        if(retriggerTimer > 0)
        {
            retriggerTimer -= Time.deltaTime;
        }
    }
    public void StartDelay()
    {
        if(retriggerTimer > 0)
        {
            ActionDel.Invoke();
            return;
        }
        timer = Delay;
    }
    public void DisableAction()
    {
        timer = -1;
        retriggerTimer = RetriggerDelayTime;
        Group?.DisableAction(this);
    }
}
