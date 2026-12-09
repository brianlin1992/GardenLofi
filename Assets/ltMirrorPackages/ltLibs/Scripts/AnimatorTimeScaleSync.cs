using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Animator))]
public class AnimatorTimeScaleSync : MonoBehaviour
{
    Animator target;
    float storeSpeed = 1;
    // Start is called before the first frame update
    void Start()
    {
        target = GetComponent<Animator>();
    }
    // Update is called once per frame
    void Update()
    {
        if (target != null)
            if (storeSpeed != Time.timeScale)
            {
                storeSpeed = Time.timeScale;
                target.speed = 1 / Time.timeScale;
            }
    }
}
