using UnityEngine;

public class AudioBGMRun : MonoBehaviour
{
    public bool bRunOnStart;
    public string BGMId;

    // Start is called before the first frame update
    void Start()
    {
        if (bRunOnStart) Run();
    }
    private void Update()
    {

    }
    // Update is called once per frame
    public void Run()
    {
        AudioControl.Instance.CheckAndPlayBGM(BGMId);
    }
}
