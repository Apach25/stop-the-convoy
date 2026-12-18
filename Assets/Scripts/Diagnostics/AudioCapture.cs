using System.IO;
using UnityEngine;

namespace StopConvoy
{
    // Records the final mix (it sits next to the AudioListener) into a preallocated buffer and writes
    // <persistentDataPath>/capture.wav. Opt-in only (PlayerPrefs "recaudio" = seconds, or -recaudio): used to put sound
    // under `simctl io recordVideo`, which captures picture only. Sample 0 = the first audio block after start-up.
    public sealed class AudioCapture : MonoBehaviour
    {
        float[] buffer;
        int channels, sampleRate;
        volatile int written;
        volatile bool full;
        bool saved;

        void Awake()
        {
            int seconds = Mathf.Clamp(PlayerPrefs.GetInt("recaudio", 150), 5, 180);
            sampleRate = AudioSettings.outputSampleRate;
            channels = AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : 2;
            buffer = new float[seconds * sampleRate * channels];
            Debug.Log($"[Audio] capture start unix={System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}");
            Debug.Log($"[Audio] capture {seconds}s @ {sampleRate} Hz x{channels} -> {Path.Combine(Application.persistentDataPath, "capture.wav")}");
        }

        // Audio thread.
        void OnAudioFilterRead(float[] data, int ch)
        {
            if (full || buffer == null) return;
            channels = ch;
            int n = Mathf.Min(data.Length, buffer.Length - written);
            System.Array.Copy(data, 0, buffer, written, n);
            written += n;
            if (written >= buffer.Length) full = true;
        }

        void Update()
        {
            if (full && !saved) Save();
        }

        void OnApplicationPause(bool paused) { if (paused) Save(); }
        void OnApplicationQuit() => Save();

        void Save()
        {
            if (saved || written == 0) return;
            saved = true;
            int n = written;
            var path = Path.Combine(Application.persistentDataPath, "capture.wav");
            using (var w = new BinaryWriter(File.Create(path)))
            {
                int bytes = n * 2;
                w.Write(new[] { 'R', 'I', 'F', 'F' }); w.Write(36 + bytes);
                w.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' }); w.Write(16);
                w.Write((short)1); w.Write((short)channels); w.Write(sampleRate);
                w.Write(sampleRate * channels * 2); w.Write((short)(channels * 2)); w.Write((short)16);
                w.Write(new[] { 'd', 'a', 't', 'a' }); w.Write(bytes);
                for (int i = 0; i < n; i++) w.Write((short)(Mathf.Clamp(buffer[i], -1f, 1f) * 32767f));
            }
            Debug.Log($"[Audio] capture saved: {path} ({n / channels / (float)sampleRate:0.0}s)");
        }
    }
}
