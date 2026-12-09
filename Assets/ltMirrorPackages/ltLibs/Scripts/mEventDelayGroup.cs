using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class mEventDelayGroup : MonoBehaviour
{
    public List<mEventDelay> RegisterEventDelays;
    public void Register(mEventDelay target)
    {
        if (!RegisterEventDelays.Contains(target))
            RegisterEventDelays.Add(target);
    }
    public void Unregister(mEventDelay target)
    {
        if (RegisterEventDelays.Contains(target))
            RegisterEventDelays.Remove(target);
    }
    public void DisableAction(mEventDelay mEventDelay)
    {
        foreach (var item in RegisterEventDelays)
        {
            if (item != mEventDelay)
                item.DisableAction();
        }
    }
}
