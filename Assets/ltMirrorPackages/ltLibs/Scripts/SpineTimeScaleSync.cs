using Spine.Unity;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SpineTimeScaleSync : MonoBehaviour
{
    public SkeletonAnimation target;
    public SkeletonGraphic graphicTarget;
    float storeSpeed = 1;
    float spineSpeed;
    // Start is called before the first frame update
    void Start()
    {
        target = GetComponent<SkeletonAnimation>();
        if(target != null)
            spineSpeed = target.timeScale;
        graphicTarget = GetComponent<SkeletonGraphic>();
        if (graphicTarget != null)
            spineSpeed = graphicTarget.timeScale;
    }

    // Update is called once per frame
    void Update()
    {
        if (Time.timeScale != 0)
        if (target != null)
        if (storeSpeed != Time.timeScale) 
            {
                storeSpeed = Time.timeScale;
                target.timeScale = spineSpeed / Time.timeScale;
            }
        if (graphicTarget != null)
            if (storeSpeed != Time.timeScale)
            {
                storeSpeed = Time.timeScale;
                graphicTarget.timeScale = spineSpeed / Time.timeScale;
            }
    }
}
