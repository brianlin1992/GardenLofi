using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class MonoEvent : MonoBehaviour
{
    public mEvent OnStart;
    private void Start()
    {
        OnStart?.Invoke();
    }
}
