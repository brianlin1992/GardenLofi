using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SetTrigger : MonoBehaviour
{
    public string triggerName;
    // Start is called before the first frame update
    void Start()
    {
        GetComponent<Animator>().SetTrigger(triggerName);
    }

    // Update is called once per frame
    void Update()
    {
        
    }
}
