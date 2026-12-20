using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

/// <summary>
/// Plays a video from Assets/StreamingAssets using VideoSource.Url so it works
/// reliably across WebGL, Windows Standalone, and the Unity Editor.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(VideoPlayer))]
public class WebGLVideoPlayer : MonoBehaviour
{
    [Header("StreamingAssets Video")]
    [Tooltip("File name (or relative path) inside Assets/StreamingAssets, e.g. MainMenuVideo.mp4")]
    [SerializeField] private string streamingAssetsFileName;

    [Header("Playback")]
    [SerializeField] private bool playOnStart = true;
    [SerializeField] private bool loop = false;
    [Tooltip("Mutes audio on WebGL builds so browsers allow autoplay before a user gesture.")]
#pragma warning disable 0414
    [SerializeField] private bool muteOnWebGL = true;
#pragma warning restore 0414
    [SerializeField] private float prepareTimeoutSeconds = 15f;

    [Header("Optional UI References")]
    [Tooltip("If assigned, its aspectRatio is updated to match the video dimensions once prepared.")]
    [SerializeField] private AspectRatioFitter aspectRatioFitter;
    [SerializeField] private RawImage targetRawImage;
    [SerializeField] private bool clearTargetTextureOnStart = true;

    private VideoPlayer videoPlayer;
    private bool hasError;

    private void Awake()
    {
        videoPlayer = GetComponent<VideoPlayer>();
        if (videoPlayer == null)
            return;

        if (targetRawImage == null)
            targetRawImage = GetComponent<RawImage>();

        if (aspectRatioFitter == null && targetRawImage != null)
            aspectRatioFitter = targetRawImage.GetComponent<AspectRatioFitter>();

        // Prevent Unity from trying to play an unassigned VideoClip/URL before we configure it.
        videoPlayer.playOnAwake = false;
        videoPlayer.isLooping = loop;

        if (clearTargetTextureOnStart && videoPlayer.renderMode == VideoRenderMode.RenderTexture && videoPlayer.targetTexture != null)
        {
            ClearRenderTexture(videoPlayer.targetTexture);
        }

        videoPlayer.prepareCompleted += OnPrepareCompleted;
        videoPlayer.errorReceived += OnErrorReceived;
    }

    private void Start()
    {
        if (playOnStart && !string.IsNullOrWhiteSpace(streamingAssetsFileName))
        {
            PlayStreamingVideo(streamingAssetsFileName);
        }
    }

    private void OnDestroy()
    {
        if (videoPlayer != null)
        {
            videoPlayer.prepareCompleted -= OnPrepareCompleted;
            videoPlayer.errorReceived -= OnErrorReceived;
        }
    }

    public void PlayStreamingVideo(string fileName)
    {
        if (videoPlayer == null)
            return;

        streamingAssetsFileName = fileName;
        string url = BuildStreamingAssetsUrl(fileName);
        if (string.IsNullOrEmpty(url))
        {
            Debug.LogError($"[WebGLVideoPlayer] Invalid video file name on '{name}'.");
            return;
        }

        StopAllCoroutines();
        StartCoroutine(PrepareAndPlayRoutine(url));
    }

    private IEnumerator PrepareAndPlayRoutine(string url)
    {
        hasError = false;

        videoPlayer.Stop();
        videoPlayer.source = VideoSource.Url;
        videoPlayer.url = url;
        videoPlayer.isLooping = loop;

#if UNITY_WEBGL && !UNITY_EDITOR
        if (muteOnWebGL)
        {
            videoPlayer.audioOutputMode = VideoAudioOutputMode.None;
            for (ushort i = 0; i < videoPlayer.controlledAudioTrackCount; i++)
            {
                videoPlayer.SetDirectAudioMute(i, true);
            }
        }
#endif

        videoPlayer.Prepare();

        float elapsed = 0f;
        while (!videoPlayer.isPrepared && !hasError && elapsed < prepareTimeoutSeconds)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        if (hasError)
        {
            Debug.LogError($"[WebGLVideoPlayer] Failed to prepare video '{url}' on '{name}'.");
            yield break;
        }

        if (!videoPlayer.isPrepared)
        {
            Debug.LogWarning($"[WebGLVideoPlayer] Timed out waiting for video '{url}' to prepare on '{name}'. Trying Play().");
        }

        ApplyVideoAspectRatio();
        videoPlayer.Play();
    }

    private void OnPrepareCompleted(VideoPlayer vp)
    {
        ApplyVideoAspectRatio();

        if (targetRawImage != null && vp.renderMode == VideoRenderMode.RenderTexture && vp.targetTexture != null)
        {
            targetRawImage.texture = vp.targetTexture;
        }
    }

    private void OnErrorReceived(VideoPlayer vp, string message)
    {
        hasError = true;
        Debug.LogError($"[WebGLVideoPlayer] VideoPlayer error on '{name}': {message} (url={vp.url})");
    }

    private void ApplyVideoAspectRatio()
    {
        if (aspectRatioFitter == null || videoPlayer == null)
            return;

        if (videoPlayer.width > 0 && videoPlayer.height > 0)
        {
            aspectRatioFitter.aspectRatio = (float)videoPlayer.width / videoPlayer.height;
        }
    }

    public static string BuildStreamingAssetsUrl(string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
            return string.Empty;

        string normalized = relativePath.Replace("\\", "/").TrimStart('/');

#if UNITY_WEBGL && !UNITY_EDITOR
        string[] segments = normalized.Split('/');
        StringBuilder encoded = new StringBuilder();
        for (int i = 0; i < segments.Length; i++)
        {
            if (i > 0)
                encoded.Append('/');
            encoded.Append(Uri.EscapeDataString(segments[i]));
        }
        return Application.streamingAssetsPath.Replace("\\", "/").TrimEnd('/') + "/" + encoded;
#elif UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        // WindowsMediaFoundation fails on percent-encoded file:/// URLs (e.g. %20 in paths);
        // pass the raw filesystem path directly.
        return System.IO.Path.Combine(Application.streamingAssetsPath, normalized).Replace("\\", "/");
#else
        string fullPath = Application.streamingAssetsPath.Replace("\\", "/").TrimEnd('/') + "/" + normalized;
        if (!fullPath.Contains("://"))
            fullPath = "file://" + fullPath;
        return fullPath;
#endif
    }

    private static void ClearRenderTexture(RenderTexture rt)
    {
        if (rt == null)
            return;

        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = rt;
        GL.Clear(true, true, Color.black);
        RenderTexture.active = previous;
    }
}
