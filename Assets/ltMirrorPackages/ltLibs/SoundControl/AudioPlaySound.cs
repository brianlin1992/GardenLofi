using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class AudioPlaySound : MonoBehaviour
{
    public bool bPlayOnEnable = true;
    public string Codename = "";
    public float Delay = -1;
    // Start is called before the first frame update
    
    void OnEnable()
    {
        if (bPlayOnEnable)
            Run();
    }
    public void Run()
    {
        if (Delay != -1)
            AudioControl.Instance.PlayAudioCodenameWithDelay(Codename, Delay);
        else
            AudioControl.Instance.CheckAndPlayAudioCodename(Codename);
    }
    public void PlaySndByCodename(string val)
    {
        AudioControl.Instance.CheckAndPlayAudioCodename(val);
    }
   
    // Update is called once per frame
    void Update()
    {
        
    }
}
