
using UnityEngine;
using Unity.Netcode;
using System.Collections;

public class VoiceChatManager : NetworkBehaviour
{
    private int sampleRate = 16000;

#if !UNITY_WEBGL
    private AudioClip micClip;
    private string micName;
    private bool isRecording = false;
    private int lastSamplePos = 0;
    private Coroutine recordingCoroutine;
#endif

    public AudioSource audioSource;

#if !UNITY_WEBGL
    void Start()
    {
        micName = Microphone.devices.Length > 0
            ? Microphone.devices[0]
            : null;
    }
#endif

    public void StartRecording()
    {
#if !UNITY_WEBGL
        if (isRecording) return;

        StartCoroutine(RequestMicPermission());
#else
        Debug.LogWarning("Voice chat microphone recording is disabled on WebGL.");
#endif
    }

    public void StopRecording()
    {
#if !UNITY_WEBGL
        if (!isRecording) return;

        isRecording = false;

        if (recordingCoroutine != null)
        {
            StopCoroutine(recordingCoroutine);
            recordingCoroutine = null;
        }

        Microphone.End(micName);
#endif
    }

#if !UNITY_WEBGL

    private IEnumerator RecordAndSend()
    {
        while (isRecording)
        {
            int pos = Microphone.GetPosition(micName);
            int length = pos - lastSamplePos;

            if (length < 0)
                length += micClip.samples;

            if (length > 0)
            {
                float[] samples = new float[length];

                micClip.GetData(samples, lastSamplePos);

                byte[] byteData = FloatArrayToByteArray(samples);

                if (IsHost)
                    PlayVoiceClientRpc(byteData);
                else
                    SendVoiceServerRpc(byteData);

                lastSamplePos = pos;
            }

            yield return new WaitForSeconds(0.1f);
        }
    }

    private IEnumerator RequestMicPermission()
    {
        yield return Application.RequestUserAuthorization(
            UserAuthorization.Microphone
        );

        if (Application.HasUserAuthorization(UserAuthorization.Microphone))
        {
            if (Microphone.devices.Length == 0)
            {
                Debug.LogError("No microphone detected.");
                yield break;
            }

            micClip = Microphone.Start(micName, true, 10, sampleRate);

            if (micClip == null)
            {
                Debug.LogError("Failed to start microphone.");
                yield break;
            }

            lastSamplePos = 0;
            isRecording = true;

            recordingCoroutine = StartCoroutine(RecordAndSend());
        }
        else
        {
            Debug.LogError("Microphone permission denied.");
        }
    }

    private byte[] FloatArrayToByteArray(float[] floatArray)
    {
        byte[] byteArray = new byte[floatArray.Length * 4];

        for (int i = 0; i < floatArray.Length; i++)
        {
            System.Buffer.BlockCopy(
                System.BitConverter.GetBytes(floatArray[i]),
                0,
                byteArray,
                i * 4,
                4
            );
        }

        return byteArray;
    }

#endif

    [ServerRpc(RequireOwnership = false)]
    void SendVoiceServerRpc(byte[] data)
    {
        PlayVoiceClientRpc(data);
    }

    [ClientRpc]
    void PlayVoiceClientRpc(byte[] data)
    {
        if (audioSource == null)
        {
            Debug.LogWarning("AudioSource is null on this client!");
            return;
        }

        float[] samples = ByteArrayToFloatArray(data);

        AudioClip clip = AudioClip.Create(
            "voice",
            samples.Length,
            1,
            sampleRate,
            false
        );

        clip.SetData(samples, 0);
        audioSource.PlayOneShot(clip);
    }

    private float[] ByteArrayToFloatArray(byte[] byteArray)
    {
        float[] floatArray = new float[byteArray.Length / 4];

        for (int i = 0; i < floatArray.Length; i++)
        {
            floatArray[i] = System.BitConverter.ToSingle(
                byteArray,
                i * 4
            );
        }

        return floatArray;
    }
}
