using System.IO;
using UnityEngine;
using UnityEngine.Video;

public class AutoVideoPlayer : MonoBehaviour
{
    [Header("Video file inside StreamingAssets")]
    public string videoFileName = "intro.mp4";

    private VideoPlayer videoPlayer;

    void Awake()
    {
        videoPlayer = GetComponent<VideoPlayer>();

        string videoPath = Path.Combine(Application.streamingAssetsPath, videoFileName);

        videoPlayer.source = VideoSource.Url;
        videoPlayer.url = videoPath;
        videoPlayer.isLooping = true;
        videoPlayer.playOnAwake = false;

        videoPlayer.Prepare();
        videoPlayer.prepareCompleted += OnVideoPrepared;
    }

    void OnVideoPrepared(VideoPlayer vp)
    {
        vp.Play();
    }

    void Update()
    {
        if (!gameObject.activeSelf) return;
        if (Input.GetKeyDown(KeyCode.F10))
        {
            Screen.fullScreen = !Screen.fullScreen;
        }
    }
}