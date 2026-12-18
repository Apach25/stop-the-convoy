using UnityEngine;

namespace StopConvoy
{
    // Game audio: a fixed pool of 2D AudioSources (voice limits, cooldowns, stealing), two sample-synced music layers,
    // a looping low-HP alarm and AudioMixer parameters (user volumes, music low-pass, SFX pitch that follows slow-mo).
    // Allocation-free after construction; ticks in unscaled time so it keeps working during hit-stop.
    public sealed class AudioService
    {
        // Exposed AudioMixer parameters (Editor/AudioSetup.cs creates them).
        public const string MasterVol = "MasterVol", MusicVol = "MusicVol", SfxVol = "SfxVol";
        const string SfxPitch = "SfxPitch", MusicCutoff = "MusicCutoff";
        const int VoiceCount = 24;
        const float ArenaHalfWidth = 7.8f, MaxPan = 0.55f, OpenCutoff = 22000f;

        readonly SoundBank bank;
        readonly AudioSource[] voices = new AudioSource[VoiceCount];
        readonly Sfx[] owner = new Sfx[VoiceCount];
        readonly float[] startedAt = new float[VoiceCount];
        readonly AudioSource musicBase, musicHot, alarm;
        readonly bool hasPitchParam, hasCutoffParam;
        readonly float pitchUnit = 1f;   // the SFX bus pitch value that means "normal speed"

        float intensity, intensityTarget, tempo = 1f, tempoTarget = 1f;
        float alarmLevel, alarmTarget, duck = 1f, duckTarget = 1f, cutoff = OpenCutoff, cutoffTarget = OpenCutoff;
        float slowPitch = 1f;
        float masterBaseDb, musicBaseDb, sfxBaseDb;   // levels authored in the mixer; user volume is relative to them
        bool volumesApplied;

        public AudioService(Transform parent, SoundBank bank)
        {
            this.bank = bank;
            var root = new GameObject("Audio");
            root.transform.SetParent(parent, false);
            root.AddComponent<AudioListener>();

            for (int i = 0; i < VoiceCount; i++)
            {
                voices[i] = NewSource(root.transform, "Voice", null, false);
                startedAt[i] = -999f;
            }

            musicBase = NewSource(root.transform, "MusicBase", bank.musicOutput, true);
            musicHot = NewSource(root.transform, "MusicHot", bank.musicOutput, true);
            musicBase.clip = bank.musicBase;
            musicHot.clip = bank.musicHot;
            musicBase.priority = musicHot.priority = 0;   // never stolen / virtualised
            alarm = NewSource(root.transform, "Alarm", bank.alarmOutput, true);
            alarm.clip = bank.alarmLoop;
            alarm.priority = 16;

            // Both layers start on the same DSP sample, so they stay locked for the whole session.
            double at = AudioSettings.dspTime + 0.2;
            if (musicBase.clip != null) { musicBase.volume = 0; musicBase.PlayScheduled(at); }
            if (musicHot.clip != null) { musicHot.volume = 0; musicHot.PlayScheduled(at); }

            if (bank.mixer != null)
            {
                hasPitchParam = bank.mixer.GetFloat(SfxPitch, out pitchUnit);
                hasCutoffParam = bank.mixer.GetFloat(MusicCutoff, out _);
                if (!hasPitchParam) pitchUnit = 1f;
                bank.mixer.GetFloat(MasterVol, out masterBaseDb);
                bank.mixer.GetFloat(MusicVol, out musicBaseDb);
                bank.mixer.GetFloat(SfxVol, out sfxBaseDb);
                Debug.Log($"[Audio] mixer ok: pitch={hasPitchParam}({pitchUnit}) cutoff={hasCutoffParam} music={musicBaseDb}dB sfx={sfxBaseDb}dB rate={AudioSettings.outputSampleRate}");
            }

            // Debug capture of the final mix for videos (simctl records picture only): -recaudio or PlayerPrefs "recaudio".
            if ((PlayerPrefs.GetInt("recaudio", 0) > 0 ||
                System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-recaudio") >= 0))
                root.AddComponent<AudioCapture>();
        }

        static AudioSource NewSource(Transform parent, string name, UnityEngine.Audio.AudioMixerGroup output, bool loop)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = loop;
            s.spatialBlend = 0f;   // top-down 2D: position only drives stereo pan
            s.dopplerLevel = 0f;
            s.outputAudioMixerGroup = output;
            return s;
        }

        // ---------------------------------------------------------------- one-shots

        public void Play(Sfx sfx, Vector2 worldPos, float volumeMul = 1f, float pitchMul = 1f)
            => PlayPanned(sfx, Mathf.Clamp(worldPos.x / ArenaHalfWidth, -1f, 1f) * MaxPan, volumeMul, pitchMul);

        public void PlayUi(Sfx sfx, float volumeMul = 1f) => PlayPanned(sfx, 0f, volumeMul, 1f);

        void PlayPanned(Sfx sfx, float pan, float volumeMul, float pitchMul)
        {
            if (sfx == null || !sfx.IsValid) return;
            float now = Time.unscaledTime;
            if (now - sfx.lastStart < sfx.cooldown) return;

            int v = FindVoice(sfx, now);
            if (v < 0) return;
            sfx.lastStart = now;

            var s = voices[v];
            s.Stop();
            s.clip = sfx.Pick();
            s.outputAudioMixerGroup = sfx.output;
            s.volume = Mathf.Clamp01(sfx.volume * volumeMul);
            s.pitch = Random.Range(sfx.pitch.x, sfx.pitch.y) * pitchMul;
            s.panStereo = pan;
            s.priority = sfx.priority;
            s.Play();
            owner[v] = sfx;
            startedAt[v] = now;
        }

        // Free voice first; at the voice limit steal this sound's oldest; when the pool is full steal the oldest
        // voice that is not more important than the new sound; otherwise drop the new one.
        int FindVoice(Sfx sfx, float now)
        {
            int playingSame = 0, oldestSame = -1, free = -1, oldestAny = -1;
            for (int i = 0; i < VoiceCount; i++)
            {
                if (!voices[i].isPlaying) { if (free < 0) free = i; owner[i] = null; continue; }
                if (owner[i] == sfx)
                {
                    playingSame++;
                    if (oldestSame < 0 || startedAt[i] < startedAt[oldestSame]) oldestSame = i;
                }
                if (owner[i] != null && owner[i].priority >= sfx.priority &&
                    (oldestAny < 0 || startedAt[i] < startedAt[oldestAny])) oldestAny = i;
            }
            if (playingSame >= sfx.maxVoices) return oldestSame;
            if (free >= 0) return free;
            return oldestAny;
        }

        // ---------------------------------------------------------------- music / alarm / mix state

        // 0..1: how much of the hot layer (drums + arp) plays over the base groove.
        public void SetIntensity(float value) => intensityTarget = Mathf.Clamp01(value);

        // Music playback speed (both layers together, so they stay in sync).
        public void SetTempo(float value) => tempoTarget = value;

        // 0 = silent, 1 = full alarm. Driven every frame by the core HP.
        public void SetAlarm(float value) => alarmTarget = Mathf.Clamp01(value);

        // Level end: duck + muffle the music under the win/lose stinger. Off on restart.
        public void SetEnded(bool ended)
        {
            duckTarget = ended ? bank.endDuck : 1f;
            cutoffTarget = ended ? bank.endCutoff : OpenCutoff;
        }

        // User settings (0..1, stored in PlayerPrefs): MusicVol / SfxVol / MasterVol.
        public void SetVolume(string param, float linear)
        {
            PlayerPrefs.SetFloat(param, linear);
            if (bank.mixer == null) return;
            float baseDb = param == MusicVol ? musicBaseDb : param == SfxVol ? sfxBaseDb : masterBaseDb;
            bank.mixer.SetFloat(param, Mathf.Max(-80f, baseDb + LinearToDb(linear)));
        }

        static float LinearToDb(float v) => v > 0.0001f ? 20f * Mathf.Log10(v) : -80f;

        public void Tick(float realDt)
        {
            // Mixer SetFloat is ignored before the mixer is awake, so apply the saved volumes on the first tick.
            if (!volumesApplied && bank.mixer != null)
            {
                volumesApplied = true;
                SetVolume(MasterVol, PlayerPrefs.GetFloat(MasterVol, 1f));
                SetVolume(MusicVol, PlayerPrefs.GetFloat(MusicVol, 1f));
                SetVolume(SfxVol, PlayerPrefs.GetFloat(SfxVol, 1f));
            }

            intensity = Mathf.MoveTowards(intensity, intensityTarget, realDt * 0.5f);   // 2 s fade
            tempo = Mathf.MoveTowards(tempo, tempoTarget, realDt * 0.02f);
            duck = Mathf.MoveTowards(duck, duckTarget, realDt * 1.5f);
            float m = bank.musicVolume * duck;
            musicBase.volume = m;
            musicHot.volume = m * intensity;
            musicBase.pitch = musicHot.pitch = tempo;

            // Alarm: fade in quickly, out slowly; the source only runs while audible.
            alarmLevel = Mathf.MoveTowards(alarmLevel, alarmTarget, realDt * (alarmTarget > alarmLevel ? 3f : 0.8f));
            if (alarm.clip != null)
            {
                alarm.volume = alarmLevel * bank.alarmVolume;
                if (alarmLevel > 0.001f && !alarm.isPlaying) alarm.Play();
                else if (alarmLevel <= 0.001f && alarm.isPlaying) alarm.Stop();
            }

            if (bank.mixer == null) return;
            if (hasCutoffParam)
            {
                // Glide in log-frequency so the sweep sounds even.
                float l = Mathf.MoveTowards(Mathf.Log(cutoff), Mathf.Log(cutoffTarget), realDt * 3f);
                cutoff = Mathf.Exp(l);
                bank.mixer.SetFloat(MusicCutoff, cutoff);
            }
            if (hasPitchParam)
            {
                // Slow-mo bends the SFX bus down; smoothed so a 40 ms hit-stop is only a tiny dip.
                float target = Mathf.Lerp(bank.slowMoPitch, 1f, Time.timeScale);
                slowPitch = Mathf.Lerp(slowPitch, target, 1f - Mathf.Exp(-realDt * 6f));
                bank.mixer.SetFloat(SfxPitch, pitchUnit * slowPitch);
            }
        }

        // Restart: reset the music state (the groove keeps playing; ringing stingers/explosions finish naturally).
        public void ResetLevel()
        {
            SetIntensity(0);
            SetTempo(1);
            SetEnded(false);
            alarmTarget = 0;
        }
    }
}
