using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;
using UnityEngine.AddressableAssets;
using UnityEngine.Audio;
using System.IO;
using Sirenix.OdinInspector;

#if UNITY_EDITOR
using UnityEditor;
using Sirenix.OdinInspector.Editor;
#endif
public class AudioControl : Core.Utilities.Singleton<AudioControl>
{
    public enum AudioType
    {
        BGM,
        SFX,
        Voice,
        SFXUnique,
        SFXBattle,
        VoiceBG,
    }

    [System.Serializable]
    public class AudioData
    {
        public string Codename;
        public AudioClip Clip;
        public string ResPath;
    }

    [System.Serializable]
    public class AudioGroup
    {
        public string Codename;
        public AudioSource Source;
        public float InitVolume;
        public float Delay;
        public AudioMixerGroup MixerGroup;
        public List<AudioData> Data;
        [Button]
        public void LogAllId()
        {
            var str = "";
            foreach (var item in Data)
            {
                str += item.Codename + "\n";
            }
            Debug.Log(str);
        }
    }

    [System.Serializable]
    public class SFXUniqueSource
    {
        public string clipPath;
        public AudioSource source;
    }

    public bool bDebugging;
    public List<AudioGroup> Groups;
    public List<SFXUniqueSource> SfxUniqueSources = new List<SFXUniqueSource>();
    public int MaxSfxUniqueSources = 15;
    public int UniqueSourcePerPath = 2;

    // Start is called before the first frame update
    void Start()
    {
        foreach (var group in Groups)
        {
            group.InitVolume = group.Source.volume;
        }
    }

    public void GetDataByDataCodename(string codename, out AudioGroup group, out AudioData data)
    {
        foreach (var g in Groups)
        {
            foreach (var d in g.Data)
            {
                if (d.Codename == codename)
                {
                    group = g;
                    data = d;
                    return;
                }
            }
        }

        group = null;
        data = null;
    }

    public void GetOrAddDataByDataCodename(string path, AudioGroup group, out AudioData data)
    {
        foreach (var d in group.Data)
        {
            if (d.Codename == path)
            {
                data = d;
                return;
            }
        }

        var audioClip = ResourceFactory.Load<AudioClip>(path);
        if (audioClip != null)
        {
            var newData = new AudioData() { Codename = path, Clip = audioClip };
            group.Data.Add(newData);
            data = newData;
            return;
        }

        data = null;
    }

    public AudioGroup GetGroupByCodename(string codename)
    {
        return Groups.Find(m => m.Codename == codename);
    }

    public bool GroupIsPlaying(AudioType audioType)
    {
        return GetGroupByCodename(audioType.ToString()).Source.isPlaying;
    }

    public void StopBGM(float fade = 0f)
    {
        CurrentBGM = "";
        if (fade == 0)
            StopGroup("BGM");
        else
            FadeOutBGMFrom(fade);
    }
    public void StopAllSFX()
    {
        //Debug.Log("[AudioControl] StopAllSFX ".AddColor("blue"));
        StopGroup("SFX");
        StopAllAudioUnique();
    }
    public void FadeInBGMFrom(float val, float delay, float duration)
    {
        var bgmGroup = GetGroupByCodename("BGM");
        float curVolume = bgmGroup.Source.volume;
        bgmGroup.Source.volume = val;
        bgmGroup.Source.DOFade(curVolume, duration).SetDelay(delay);
    }

    public void FadeOutBGMFrom(float duration)
    {
        var bgmGroup = GetGroupByCodename("BGM");
        float curVolume = bgmGroup.Source.volume;
        bgmGroup.Source.DOFade(0, duration).OnComplete(() => StopBGM());
    }
    public void LowerBGMFor(float duration)
    {
        var bgmGroup = GetGroupByCodename("BGM");
        float curVolume = bgmGroup.Source.volume;
        bgmGroup.Source.volume = Mathf.Min(curVolume, 0.1f);
        DOTween.Kill(bgmGroup.Source);
        bgmGroup.Source.DOFade(curVolume, 1).SetDelay(duration);
    }
    public string GetCurrentBGMClip()
    {
        var bgmGroup = GetGroupByCodename("BGM");
        if (bgmGroup.Source.clip == null) return "";
        foreach (var d in bgmGroup.Data)
        {
            if (Path.GetFileName(d.ResPath) == bgmGroup.Source.clip.name)
            {
                return d.Codename;
            }
        }
        return "";
    }
    public void StopGroup(string groupname, float fadeTimer = 0)
    {
        var group = GetGroupByCodename(groupname);
        if (group != null)
        {
            // float fadeTime = 0.1f;
            if (fadeTimer == 0)
                group.Source.clip = null;
            else
            {
                group.Source.DOFade(0, fadeTimer).onComplete = () =>
                {
                    group.Source.clip = null;
                    group.Source.volume = group.InitVolume;
                };

            }
        }
    }

    public void StopGroup(AudioType audioType, float fadeTimer = 0)
    {
        StopGroup(audioType.ToString(), fadeTimer);
    }

    public void StopVoiceGroup(float fadeTimer = 0)
    {
        StopGroup(AudioType.Voice, fadeTimer);
    }

    public void CheckAndPlayBGM(string BGM, float startTime = 0, float fadeIn = 0)
    {
        if (string.IsNullOrEmpty(BGM))
            return;
        AudioGroup group = null;
        AudioData data = null;
        Debug.Log("CheckAndPlayBGM " + BGM);
        var bgmGroup = GetGroupByCodename("BGM");
        if (bgmGroup == null)
        {
            //Debug.LogWarning("Cannot find group BGM");
        }
        else
        {
            GetDataByDataCodename(BGM, out group, out data);
            StartCoroutine(PlayBGM(group, data, startTime, fadeIn));
        }
    }

    public void CheckAndPlayBGMRes(string BGM)
    {
        if (string.IsNullOrEmpty(BGM))
            return;
        AudioData data = null;
        ////Debug.Log("CheckAndPlayBGM " + BGM);
        var bgmGroup = GetGroupByCodename("BGM");
        if (bgmGroup == null)
        {
            //Debug.LogWarning("Cannot find group BGM");
        }
        else
        {
            GetOrAddDataByDataCodename(BGM, bgmGroup, out data);
            StartCoroutine(PlayBGM(bgmGroup, data));
        }
    }

    public void ChangeDefaultVolumeOfGroup(string groupname, float value)
    {
        var group = GetGroupByCodename(groupname);
        if (group == null)
        {
            //Debug.LogWarning("Cannot find group " + groupname);
            return;
        }

        group.Source.volume = value;
        group.InitVolume = value;
    }
    string CurrentBGM;
    IEnumerator PlayBGM(AudioGroup bgmGroup, AudioData data, float startTime = 0, float fadeIn = 0)
    {
        if (data.Codename == CurrentBGM) yield break;
        float fadeTime = 0.5f;
        if (data == null)
        {
            //Debug.Log("stop play");
            bgmGroup.Source.DOFade(0, fadeTime);
            yield return new WaitForSeconds(fadeTime);
            bgmGroup.Source.Stop();
            bgmGroup.Source.clip = null;
        }
        else
        {
            if (bgmGroup.Source.clip != data.Clip || bgmGroup.Source.clip == null)
            {
                if (bgmGroup.Source.clip != null)
                {
                    bgmGroup.Source.DOFade(0, fadeTime);
                    yield return new WaitForSeconds(fadeTime);
                }
            }
            var clip = data.Clip != null ? data.Clip : ResourceFactory.Load<AudioClip>(data.ResPath);
            Debug.Log($"PlayBGM ({data.Codename}): " + clip);
            CurrentBGM = data.Codename;
            bgmGroup.Source.clip = clip;
            bgmGroup.Source.loop = true;
            bgmGroup.Source.volume = bgmGroup.InitVolume;
            bgmGroup.Source.Play();
            bgmGroup.Source.time = startTime;
            if (fadeIn > 0 && bgmGroup.InitVolume > 0)
            {
                bgmGroup.Source.volume = 0;
                bgmGroup.Source.DOFade(bgmGroup.InitVolume, fadeIn);
            }

        }
    }


    public void CheckAndPlayAudioCodenameList(List<string> codenameList)
    {
        foreach (var codename in codenameList)
        {
            CheckAndPlayAudioCodename(codename);
        }
    }

    public void PlayAudioCodename(string codename)
    {
        CheckAndPlayAudioCodename(codename, false);
    }

    public void PlayAudioCodenameWithDelay(string codename, float delay)
    {
        CheckAndPlayAudioCodename(codename, false, delay);
    }

    public void CheckAndPlayAudioCodename(string codename, bool bLoop = false, float delay = -1)
    {
        ////Debug.Log("Try Play " + codename);
        AudioGroup group = null;
        AudioData data = null;
        GetDataByDataCodename(codename, out group, out data);
        if (data != null && group != null)
        {
            switch (group.Codename)
            {
                case "SFXUnique":
                    PlaySFXUnique(data.Clip.name, data.Clip, group, bLoop: bLoop);
                    break;
                default:
                    StartCoroutine(PlaySoundWithDelay(group.Source, data.Clip, delay >= 0 ? delay : group.Delay,
                        bLoop));
                    break;
            }

        }
    }

    public void StopAllAudioGroup()
    {
        foreach (var group in Groups)
        {
            group.Source.Stop();
            group.Source.clip = null;
        }
    }
    public void StopAllAudioUnique()
    {
        foreach (var item in SfxUniqueSources)
        {
            item.source.Stop();
            Destroy(item.source);
        }
        SfxUniqueSources.Clear();
    }

    IEnumerator PlaySoundWithDelay(AudioSource source, AudioClip clip, float delay, bool bLoop = false, float timeScale = 1)
    {
        //Debug.Log($"[AudioControl] Try Play {clip.name} bLoop: {bLoop}".AddColor("blue"));
        yield return new WaitForSeconds(delay);
        source.clip = clip;
        source.loop = bLoop;
        source.Play();
    }

    public void PlaySoundRes(string path, AudioType type, float delay = 0, bool bLoop = false, bool bByPassTimeScale = false, float volumnScale = 1)
    {
        if (string.IsNullOrEmpty(path)) return;
        DebugLog("PlaySoundRes: " + path);
        if (delay < 0) delay = 0;
        var audio = ResourceFactory.Load<AudioClip>(path);
        var group = GetGroupByCodename(type.ToString());
        if (audio == null)
        {
            //Debug.LogError($"[AudioControl] Not found clip at path: {path}");
        }
        else
        {
            switch (type)
            {
                case AudioType.BGM:
                    AudioData data = new AudioData() { Clip = audio, Codename = path };
                    StartCoroutine(PlayBGM(group, data));
                    break;
                case AudioType.SFX:
                    StartCoroutine(PlaySoundWithDelay(group.Source, audio, group.Delay + delay, bLoop));
                    break;
                case AudioType.SFXUnique:
                    PlaySFXUnique(path, audio, group, delay, bLoop: bLoop);
                    break;
                case AudioType.SFXBattle:
                    float timeScale = Time.timeScale; // N6: was A1.TimeControl
                    if (bByPassTimeScale)
                        timeScale = 1;
                    PlaySFXBattle(path, audio, group, delay, timeScale, volumnScale);
                    break;
                case AudioType.Voice:
                    //if(group.Source.clip)
                    StartCoroutine(PlaySoundWithDelay(group.Source, audio, group.Delay + delay, false));
                    break;
                default:
                    break;
            }
        }
    }

    public void PlaySoundRes(AudioClip audio, AudioType type, float delay = 0, bool loop = false)
    {
        var group = GetGroupByCodename(type.ToString());
        DebugLog($"PlaySoundRes [{type}]: " + audio);
        if (audio != null)
        {
            switch (type)
            {
                case AudioType.BGM:
                    AudioData data = new AudioData() { Clip = audio, Codename = audio.name };
                    StartCoroutine(PlayBGM(group, data));
                    break;
                case AudioType.SFX:
                    StartCoroutine(PlaySoundWithDelay(group.Source, audio, group.Delay + delay, loop));
                    break;
                case AudioType.SFXUnique:
                    PlaySFXUnique(audio.name, audio, group, delay);
                    break;
                case AudioType.Voice:
                    //if(group.Source.clip)
                    StartCoroutine(PlaySoundWithDelay(group.Source, audio, group.Delay + delay, loop));
                    break;
                case AudioType.VoiceBG:
                    //if(group.Source.clip)
                    StartCoroutine(PlaySoundWithDelay(group.Source, audio, group.Delay + delay, loop));
                    break;
                default:
                    break;
            }
        }
    }

    public void PlaySoundAsyns(string path, AudioType type, float delay = 0, bool loop = false)
    {
        float t = Time.realtimeSinceStartup;
        DebugLog("PlaySoundAsyns: " + path);
        AddressablesManager.LoadAsset<AudioClip>(path, (s, clip) =>
        {
            float realDelay = delay - (Time.realtimeSinceStartup - t);
            if (realDelay < 0)
                realDelay = 0;

            PlaySoundRes(clip, type, realDelay, loop);
        }, s => UnuLogger.Log($"Can not load AudioClip: {s}"));
    }

    private void PlaySFXUnique(string path, AudioClip audio, AudioGroup group, float delay = -1, bool bLoop = false)
    {
        CheckToCreateSFXAS("SFX", path, audio, group, delay, bLoop: bLoop);
    }

    private void PlaySFXBattle(string path, AudioClip audio, AudioGroup group, float delay = -1, float timeScale = 1, float volumnScale = 1)
    {
        CheckToCreateSFXAS("SFXBattle", path, audio, group, delay, timeScale, volumnScale);
    }

    private void CheckToCreateSFXAS(string audioGroup, string path, AudioClip audio, AudioGroup group, float delay, float timeScale = 1, float volumnScale = 1, bool bLoop = false)
    {
        if (delay < 0) delay = 0;
        AudioSource source = null;
        SFXUniqueSource unique;
        var uniques = SfxUniqueSources.FindAll(m => m.clipPath == path);
        if (uniques.Count < UniqueSourcePerPath)
        {
            var uniqueData = new SFXUniqueSource();
            source = group.Source.gameObject.AddComponent<AudioSource>();
            uniqueData.source = source;
            //source.volume = group.Source.volume;
            uniqueData.clipPath = path;
            SfxUniqueSources.Add(uniqueData);
        }
        else
        {
            if (UniqueSourcePerPath == 2)
            {
                unique = uniques[0].source.time > uniques[1].source.time ? uniques[0] : uniques[1];
                source = unique.source;
                source.Stop();
            }
            else
            {
                unique = uniques.Find(m => m.source.isPlaying == false);
                if (unique == null)
                    unique = uniques.Random();
                source = unique.source;
                source.Stop();
            }

        }
        //if (unique != null)
        //{
        //    source = unique.source;
        //    source.Stop();
        //}
        //else
        //{
        //    //if(SfxUniqueSources.Count >= MaxSfxUniqueSources)
        //    //{
        //    //    return;
        //    //}

        //}
        timeScale = Mathf.Max(timeScale, 1);
        source.pitch = timeScale;
        var mixerGroup = group.MixerGroup;
        source.outputAudioMixerGroup = mixerGroup;
        if (mixerGroup != null)
            mixerGroup.audioMixer.SetFloat("PitchShifter_Pitch", 1f / timeScale);
        source.volume = GetGroupByCodename("SFXBattle").Source.volume * volumnScale;
        StartCoroutine(PlaySoundWithDelay(source, audio, delay, bLoop, timeScale));
    }


    #region MISC Voice

    public void PlayMiscVoice(string skincode, string voiceType, float delay = 0) // N6: was A2 MiscVoiceType enum
    {
        if (delay <= 0)
            PlaySoundAsyns($"{skincode.ToLower()}_{voiceType.ToString().ToLower()}", AudioType.Voice);
        else
            StartCoroutine(_PlayMiscVoice(skincode, voiceType, delay));
    }
    IEnumerator _PlayMiscVoice(string girlID, string voiceType, float delay)
    {
        yield return new WaitForSeconds(delay);
        PlaySoundAsyns($"{girlID.ToLower()}_{voiceType.ToString().ToLower()}", AudioType.Voice);
    }
    #endregion

    #region Addressable

    private Dictionary<string, AudioClip> voiceDict;

    public IEnumerator PrepareAudioAsync(bool silent, List<string> keys)
    {
        if (voiceDict == null)
        {
            voiceDict = new Dictionary<string, AudioClip>();
        }

        foreach (var key in keys)
        {
            if (string.IsNullOrEmpty(key))
            {
                if (!silent)
                    UnuLogger.Log("Empty Key ???? " + key.AddColor("green"));
                continue;
            }

            // if (!AddressablesManager.ContainsKey(key))
            // {
            //     UnuLogger.Log("Cannot find any Voice with key= " + key.AddColor("red"));
            //     continue;
            // }

            if (voiceDict.ContainsKey(key))
            {
                if (!silent)
                    UnuLogger.Log("Duplicate Voice key= " + key.AddColor("red"));

                continue;
            }

            yield return AddressablesManager.LoadAssetCoroutine<AudioClip>(key);
        }
    }

    public void PrepareAudio(bool silent, List<string> keys)
    {
        StartCoroutine(PrepareAudioAsync(silent, keys));
    }
    public void DebugLog(string msg)
    {
        if (bDebugging)
            Debug.Log($"[{gameObject.name}] ".AddColor("white") + msg);
    }
    #endregion
}
#if UNITY_EDITOR
[CustomEditor(typeof(AudioControl))]
public class AudioControlEditor : OdinEditor
{
    AudioControl comp;
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        if (comp == null)
            comp = (AudioControl)target;

        if (GUILayout.Button("convert BGM to Resources"))
        {
            var bgmGroup = comp.GetGroupByCodename("BGM");
            foreach (var item in bgmGroup.Data)
            {
                if (item.Clip != null)
                {
                    item.ResPath = "BGM/" + item.Clip.name;
                    item.Clip = null;
                }
            }
        }
        if (GUILayout.Button("List all BGM"))
        {
            var bgmGroup = comp.GetGroupByCodename("BGM");
            string str = "";
            foreach (var item in bgmGroup.Data)
            {
                str += item.Codename + "\n";
            }
            //Debug.Log(str);
        }
    }
}
#endif