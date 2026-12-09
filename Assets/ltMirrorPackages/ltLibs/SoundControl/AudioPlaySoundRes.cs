using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class AudioPlaySoundRes : MonoBehaviour
{
    public bool bPlayOnEnable = true;
    public bool bOnlyPlayOnce = false;
    public bool bByPassTimeScale = false;
    bool bHasPlay = false;
    public string path = "";
    public string[] pathList;
    public AudioControl.AudioType type = AudioControl.AudioType.SFX;
    public bool bPreRandomOnEnable;
    public float Delay = -1;
    [Tooltip("0~1")]
    public float ChanceSilence;
    public bool bUseVolumnRange;
    public RangeFloat VolumnRange = new RangeFloat(1,1);
    int randomVal;
    // Start is called before the first frame update
    
    void OnEnable()
    {
        bHasPlay = false;
        if (bPreRandomOnEnable && pathList.Length > 0)
            randomVal = Random.Range(0, pathList.Length);
        if (bPlayOnEnable)
            Run();
    }
    public void Run()
    {
        if(bOnlyPlayOnce)
        {
            if (bHasPlay) return;
            bHasPlay = true;
        }
        if(ChanceSilence > 0) if(Random.value < ChanceSilence)
            return;
        if (pathList.Length == 0)
            CheckTypeAndPlaySndRes(path, type, Delay);
        else
        {
            var index = bPreRandomOnEnable ? randomVal : Random.Range(0, pathList.Length);
            CheckTypeAndPlaySndRes(pathList[index], type, Delay);
        }
    }

    private void CheckTypeAndPlaySndRes(string _path, AudioControl.AudioType _type, float _delay = 0, bool _loop = false)
    {
        float volumn = bUseVolumnRange ? VolumnRange.value : 1; 
        // N6: removed A1.GameManager action-queue branch for delayed SFXBattle; delay is passed through below.
        AudioControl.Instance.PlaySoundRes(_path, _type, _delay, bByPassTimeScale: bByPassTimeScale, volumnScale: volumn);
    }
    public void PlaySFXRes(string _path)
    {
        Debug.Log("PlaySFXRes: " + _path);
        AudioControl.Instance.PlaySoundRes(path + _path, AudioControl.AudioType.SFX, 0);
    }
    public void PlaySFXUniqueRes(string _path)
    {
        Debug.Log("PlaySFXUniqueRes: " + _path);
        AudioControl.Instance.PlaySoundRes(path + _path, AudioControl.AudioType.SFXUnique, 0);
    }
    public void PlaySFXLoopRes(string _path)
    {
        Debug.Log("PlaySFXLoopRes: " + _path);
        AudioControl.Instance.PlaySoundRes(path + _path, AudioControl.AudioType.SFX, 0, bLoop: true);
    }
    public void PlaySFXUniqueLoopRes(string _path)
    {
        Debug.Log("PlaySFXUniqueLoopRes: "+_path);
        AudioControl.Instance.PlaySoundRes(path + _path, AudioControl.AudioType.SFXUnique, 0, bLoop: true);
    }
    public void StopAllSFX()
    {
        AudioControl.Instance.StopAllSFX();
    }
    // Update is called once per frame
    void Update()
    {
        
    }
    public void PlayBGM(string bgm)
    {
        AudioControl.Instance.CheckAndPlayBGM(bgm);
    }
    public void PlayBGMRes(string bgm)
    {
        AudioControl.Instance.CheckAndPlayBGMRes(bgm);
    }
    public void StopBGM(float duration)
    {
        AudioControl.Instance.StopBGM(duration);   
    }
}
