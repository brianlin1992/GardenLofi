using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class AudioBGMFadeIn : MonoBehaviour
{
    public float fadeInStartVol;
    public float duration;
    public float delay;
    // Start is called before the first frame update
    void Start()
    {
        
    }
    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Space))
            Run();
    }
    // Update is called once per frame
    public void Run()
    {
        AudioControl.Instance.FadeInBGMFrom(fadeInStartVol, delay, duration);
    }
}
