using UnityEngine;

public class AudioBGMFadeOut : MonoBehaviour
{
    public bool bRunOnStart;
    public float duration;
    // Start is called before the first frame update
    void Start()
    {
        if (bRunOnStart) Run();
    }

    // Update is called once per frame
    public void Run()
    {
        AudioControl.Instance.FadeOutBGMFrom(duration);
    }
}
