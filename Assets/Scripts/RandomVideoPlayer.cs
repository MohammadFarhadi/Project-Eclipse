using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;
using System.Collections;

public class RandomVideoPlayer : MonoBehaviour
{
    public VideoPlayer videoPlayer;          // ویدیوپلیر یونیتی
    public string[] videoPaths;              // مسیر یا اسم ویدیوها (StreamingAssets)
    public CanvasGroup fadeCanvas;           // برای فید این/اوت
    public float fadeDuration = 1f;          // مدت زمان فید
    public float fadeBeforeEnd = 2f;         // چند ثانیه قبل از پایان ویدیو فید شروع بشه

    private bool isError;

    private void Start()
    {
        if (fadeCanvas != null)
            fadeCanvas.alpha = 0f;

        if (videoPlayer == null)
            videoPlayer = GetComponent<VideoPlayer>();

        if (videoPlayer == null || videoPaths == null || videoPaths.Length == 0)
        {
            Debug.LogWarning("[RandomVideoPlayer] VideoPlayer or videoPaths is not assigned.");
            return;
        }

        videoPlayer.playOnAwake = false;
        videoPlayer.errorReceived += OnVideoError;
        StartCoroutine(PlayRandomVideos());
    }

    private void OnDestroy()
    {
        if (videoPlayer != null)
            videoPlayer.errorReceived -= OnVideoError;
    }

    private void OnVideoError(VideoPlayer source, string message)
    {
        isError = true;
        Debug.LogError($"[RandomVideoPlayer] Video error: {message} (url={source.url})");
    }

    private IEnumerator PlayRandomVideos()
    {
        while (true)
        {
            isError = false;
            string selected = videoPaths[Random.Range(0, videoPaths.Length)];
            string videoPath = WebGLVideoPlayer.BuildStreamingAssetsUrl(selected);

            videoPlayer.Stop();
            videoPlayer.source = VideoSource.Url;
            videoPlayer.url = videoPath;

#if UNITY_WEBGL && !UNITY_EDITOR
            // Mute on WebGL so browsers allow autoplay without waiting for a user gesture.
            videoPlayer.audioOutputMode = VideoAudioOutputMode.None;
#endif

            videoPlayer.Prepare();

            float timeout = 15f;
            float elapsed = 0f;
            while (!videoPlayer.isPrepared && !isError && elapsed < timeout)
            {
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            if (isError || !videoPlayer.isPrepared)
            {
                yield return new WaitForSeconds(1f);
                continue;
            }

            videoPlayer.Play();
            double videoLength = videoPlayer.length;

            if (fadeCanvas != null)
                fadeCanvas.alpha = 0f;

            if (videoLength > 0.0)
            {
                float waitTime = Mathf.Max(0f, (float)videoLength - fadeBeforeEnd);
                yield return new WaitForSeconds(waitTime);
            }
            else
            {
                // Fallback for WebGL streams where length may not be reported immediately.
                while (videoPlayer.isPlaying)
                    yield return null;
            }

            if (fadeCanvas != null)
                yield return StartCoroutine(Fade(0f, 1f, fadeDuration));

            if (fadeCanvas != null)
                yield return StartCoroutine(Fade(1f, 0f, fadeDuration));

            yield return null;
        }
    }

    private IEnumerator Fade(float from, float to, float duration)
    {
        if (fadeCanvas == null)
            yield break;

        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            fadeCanvas.alpha = Mathf.Lerp(from, to, t / duration);
            yield return null;
        }
        fadeCanvas.alpha = to;
    }
}
