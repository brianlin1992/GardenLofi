using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class EnableToggle : MonoBehaviour
{
    public GameObject Target;
    // Start is called before the first frame update
    public void Run()
    {
        if(Target != null)
        Target.SetActive(!Target.activeSelf);
    }
}
