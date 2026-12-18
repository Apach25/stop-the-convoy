using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

namespace StopConvoy.Editor
{
    // Builds Assets/Audio/StopConvoy.mixer and Assets/Configs/SoundBank.asset from the clips Tools/sfx.py writes.
    // Mixer layout:  Master ─┬─ Music  (Lowpass Simple → MusicCutoff)
    //                        ├─ SFX (SfxPitch) ─┬─ Weapons
    //                        │                  ├─ Explosions
    //                        │                  └─ Alerts
    //                        └─ UI  (stingers, clicks: not bent by slow-mo)
    // Exposed: MasterVol, MusicVol, SfxVol, SfxPitch, MusicCutoff.
    // Unity has no public API for authoring mixers, so this uses the editor's internal AudioMixerController
    // through reflection (the same calls the Audio Mixer window makes). Run once; afterwards the asset is tweaked in the window.
    public static class AudioSetup
    {
        public const string AudioDir = "Assets/Audio";
        public const string MixerPath = AudioDir + "/StopConvoy.mixer";
        public const string BankPath = "Assets/Configs/SoundBank.asset";
        const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        [MenuItem("Stop the Convoy/Audio/Setup Mixer + Sound Bank")]
        public static SoundBank Ensure()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            if (mixer == null)
            {
                CreateMixer(MixerPath);
                AssetDatabase.SaveAssets();
                AssetDatabase.ImportAsset(MixerPath, ImportAssetOptions.ForceUpdate);
                mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            }
            if (mixer == null) throw new Exception("[StopConvoy] Audio mixer could not be created");

            var bank = AssetDatabase.LoadAssetAtPath<SoundBank>(BankPath);
            bool fresh = bank == null;
            if (fresh)
            {
                bank = ScriptableObject.CreateInstance<SoundBank>();
                AssetDatabase.CreateAsset(bank, BankPath);
            }
            Wire(bank, mixer, fresh);
            EditorUtility.SetDirty(bank);

            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigAssets.GameConfigPath);
            if (config != null && config.sound != bank)
            {
                config.sound = bank;
                EditorUtility.SetDirty(config);
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[StopConvoy] Audio: mixer groups = {string.Join(", ", mixer.FindMatchingGroups(string.Empty).Select(g => g.name))}");
            return bank;
        }

        // Clips and buses are re-linked every time (new variations are picked up); tuning values only on creation.
        static void Wire(SoundBank b, AudioMixer mixer, bool fresh)
        {
            AudioMixerGroup G(string name) => mixer.FindMatchingGroups(name).FirstOrDefault(g => g.name == name);
            var weapons = G("Weapons"); var explosions = G("Explosions"); var alerts = G("Alerts");
            var ui = G("UI"); var music = G("Music");
            b.mixer = mixer;

            Set(b.shot, Clips("shot_"), weapons);
            Set(b.casing, Clips("casing_"), weapons);
            Set(b.hit, Clips("hit_"), weapons);
            Set(b.explosion, Clips("explosion_"), explosions);
            Set(b.coreHit, Clips("core_hit"), alerts);
            Set(b.waveHorn, Clips("wave_horn"), alerts);
            Set(b.click, Clips("ui_click"), ui);
            Set(b.win, Clips("stinger_win"), ui);
            Set(b.lose, Clips("stinger_lose"), ui);
            b.alarmLoop = Clip("alarm_loop"); b.alarmOutput = alerts;
            b.musicBase = Clip("music_base"); b.musicHot = Clip("music_hot"); b.musicOutput = music;

            if (!fresh) return;
            // 9 shots/s: short cooldown, 3 overlapping voices is enough for a dense but clean burst.
            Tune(b.shot, 0.55f, 0.93f, 1.07f, 0.05f, 3, 64);
            Tune(b.casing, 0.22f, 0.85f, 1.2f, 0.07f, 2, 200);
            Tune(b.hit, 0.5f, 0.9f, 1.12f, 0.035f, 4, 96);
            Tune(b.explosion, 0.95f, 0.85f, 1.12f, 0.04f, 5, 32);
            Tune(b.coreHit, 1f, 0.95f, 1.05f, 0.15f, 2, 16);
            Tune(b.waveHorn, 0.6f, 1f, 1f, 0.5f, 1, 48);
            Tune(b.click, 0.6f, 0.97f, 1.03f, 0.05f, 2, 48);
            Tune(b.win, 0.9f, 1f, 1f, 1f, 1, 0);
            Tune(b.lose, 0.9f, 1f, 1f, 1f, 1, 0);
        }

        static void Set(Sfx s, AudioClip[] clips, AudioMixerGroup output) { s.clips = clips; s.output = output; }

        static void Tune(Sfx s, float vol, float pMin, float pMax, float cooldown, int voices, int priority)
        {
            s.volume = vol; s.pitch = new Vector2(pMin, pMax); s.cooldown = cooldown; s.maxVoices = voices; s.priority = priority;
        }

        static AudioClip Clip(string name) => AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioDir}/{name}.wav");

        static AudioClip[] Clips(string prefix) => AssetDatabase.FindAssets("t:AudioClip", new[] { AudioDir })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => System.IO.Path.GetFileNameWithoutExtension(p).StartsWith(prefix, StringComparison.Ordinal))
            .OrderBy(p => p, StringComparer.Ordinal)
            .Select(AssetDatabase.LoadAssetAtPath<AudioClip>).ToArray();

        // ---------------------------------------------------------------- mixer authoring (internal API)

        static Type T(string name) => typeof(UnityEditor.Editor).Assembly.GetType(name)
            ?? AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name)).FirstOrDefault(t => t != null)
            ?? throw new Exception($"[StopConvoy] internal type {name} not found in this Unity version");

        static object Call(object target, string method, params object[] args)
        {
            var type = target as Type ?? target.GetType();
            var m = type.GetMethods(All).FirstOrDefault(x => x.Name == method && x.GetParameters().Length == args.Length)
                ?? throw new Exception($"[StopConvoy] {type.Name}.{method}({args.Length}) not found");
            return m.Invoke(target is Type ? null : target, args);
        }

        static object Prop(object target, params string[] names)
        {
            foreach (var n in names)
            {
                var p = target.GetType().GetProperty(n, All);
                if (p != null) return p.GetValue(target);
            }
            throw new Exception($"[StopConvoy] {target.GetType().Name}: none of {string.Join("/", names)}");
        }

        static void CreateMixer(string path)
        {
            System.IO.Directory.CreateDirectory(AudioDir);
            var ctrlT = T("UnityEditor.Audio.AudioMixerController");
            var ctrl = Call(ctrlT, "CreateMixerControllerAtPath", path);
            var master = Prop(ctrl, "masterGroup");
            var snapshot = Prop(ctrl, "TargetSnapshot", "startSnapshot");

            var groups = new System.Collections.Generic.List<object> { master };
            object Group(string name, object parent, float db)
            {
                var g = Call(ctrl, "CreateNewGroup", name, false);
                Call(ctrl, "AddChildToParent", g, parent);
                groups.Add(g);
                Call(g, "SetValueForVolume", ctrl, snapshot, db);
                return g;
            }

            Call(master, "SetValueForVolume", ctrl, snapshot, -1f);
            var music = Group("Music", master, -1f);
            var sfx = Group("SFX", master, 0f);
            Group("Weapons", sfx, -3f);
            Group("Explosions", sfx, 0f);
            Group("Alerts", sfx, 0f);
            Group("UI", master, -1f);

            ShowInView(ctrl, groups);

            var groupPathT = T("UnityEditor.Audio.AudioGroupParameterPath");
            Expose(ctrl, Activator.CreateInstance(groupPathT, master, Call(master, "GetGUIDForVolume")), "MasterVol");
            Expose(ctrl, Activator.CreateInstance(groupPathT, music, Call(music, "GetGUIDForVolume")), "MusicVol");
            Expose(ctrl, Activator.CreateInstance(groupPathT, sfx, Call(sfx, "GetGUIDForVolume")), "SfxVol");
            Expose(ctrl, Activator.CreateInstance(groupPathT, sfx, Call(sfx, "GetGUIDForPitch")), "SfxPitch");

            // Optional: music low-pass for the win/lose moment. If the internal API differs, the game simply skips it.
            try
            {
                var effT = T("UnityEditor.Audio.AudioMixerEffectController");
                var eff = Activator.CreateInstance(effT, "Lowpass Simple");
                Call(ctrl, "AddNewSubAsset", eff, false);
                Call(eff, "PreallocateGUIDs");
                Call(music, "InsertEffect", eff, 1);
                var guid = Call(eff, "GetGUIDForParameter", "Cutoff freq");
                Call(eff, "SetValueForParameter", ctrl, snapshot, "Cutoff freq", 22000f);
                var effPathT = T("UnityEditor.Audio.AudioEffectParameterPath");
                Expose(ctrl, Activator.CreateInstance(effPathT, music, eff, guid), "MusicCutoff");
            }
            catch (Exception e) { Debug.LogWarning($"[StopConvoy] music low-pass not added: {(e.InnerException ?? e).Message}"); }

            // Master bus compressor as a soft limiter: stacked explosions + stinger must not clip on phone speakers.
            try
            {
                var effT = T("UnityEditor.Audio.AudioMixerEffectController");
                var comp = Activator.CreateInstance(effT, "Compressor");
                Call(ctrl, "AddNewSubAsset", comp, false);
                Call(comp, "PreallocateGUIDs");
                Call(master, "InsertEffect", comp, 1);
                Call(comp, "SetValueForParameter", ctrl, snapshot, "Threshold", -7f);
                Call(comp, "SetValueForParameter", ctrl, snapshot, "Attack", 3f);
                Call(comp, "SetValueForParameter", ctrl, snapshot, "Release", 120f);
                Call(comp, "SetValueForParameter", ctrl, snapshot, "Make up gain", 1.5f);
            }
            catch (Exception e) { Debug.LogWarning($"[StopConvoy] master compressor not added: {(e.InnerException ?? e).Message}"); }

            Call(ctrl, "OnSubAssetChanged");
            EditorUtility.SetDirty((UnityEngine.Object)ctrl);
        }

        // A mixer made in batch mode has no group view yet (AddGroupToCurrentView then throws), so build "View" by hand;
        // without it the Audio Mixer window would show no groups.
        static void ShowInView(object ctrl, System.Collections.Generic.List<object> groups)
        {
            var viewsProp = ctrl.GetType().GetProperty("views", All);
            var views = (Array)viewsProp.GetValue(ctrl);
            if (views != null && views.Length > 0)
            {
                foreach (var g in groups.Skip(1)) Call(ctrl, "AddGroupToCurrentView", g);
                return;
            }
            var viewT = views?.GetType().GetElementType() ?? T("UnityEditor.Audio.MixerGroupView");
            var view = Activator.CreateInstance(viewT);
            var ids = groups.Select(g => (GUID)Prop(g, "groupID")).ToArray();
            viewT.GetField("guids", All).SetValue(view, ids);
            viewT.GetField("name", All).SetValue(view, "View");
            var arr = Array.CreateInstance(viewT, 1);
            arr.SetValue(view, 0);
            viewsProp.SetValue(ctrl, arr);
            ctrl.GetType().GetProperty("currentViewIndex", All)?.SetValue(ctrl, 0);
        }

        static void Expose(object ctrl, object paramPath, string name)
        {
            Call(ctrl, "AddExposedParameter", paramPath);
            var guid = paramPath.GetType().GetField("parameter", All)?.GetValue(paramPath);
            var prop = ctrl.GetType().GetProperty("exposedParameters", All);
            var arr = (Array)prop.GetValue(ctrl);
            for (int i = 0; i < arr.Length; i++)
            {
                var el = arr.GetValue(i);
                var gf = el.GetType().GetField("guid", All);
                if (guid != null && !gf.GetValue(el).Equals(guid)) continue;
                if (guid == null && i != arr.Length - 1) continue;
                el.GetType().GetField("name", All).SetValue(el, name);
                arr.SetValue(el, i);
                break;
            }
            prop.SetValue(ctrl, arr);
            Call(ctrl, "OnChangedExposedParameter");
        }
    }

    // Import settings for Assets/Audio: short SFX decompressed in memory as ADPCM (cheap to start, no per-play decode),
    // music streamed as Vorbis (two 31 s stereo layers would be ~11 MB as PCM).
    sealed class AudioImport : AssetPostprocessor
    {
        public override uint GetVersion() => 1;

        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(AudioSetup.AudioDir + "/", StringComparison.Ordinal)) return;
            var imp = (AudioImporter)assetImporter;
            bool music = System.IO.Path.GetFileName(assetPath).StartsWith("music_", StringComparison.Ordinal);
            imp.forceToMono = !music;
            imp.loadInBackground = music;
            var s = imp.defaultSampleSettings;
            s.loadType = music ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            s.compressionFormat = music ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM;
            s.quality = music ? 0.55f : 1f;
            s.preloadAudioData = !music;
            imp.defaultSampleSettings = s;
        }
    }
}

namespace StopConvoy.Editor
{
    public static class AudioSetupBatch
    {
        // -executeMethod StopConvoy.Editor.AudioSetupBatch.Run
        public static void Run()
        {
            int code = 0;
            try { AudioSetup.Ensure(); } catch (System.Exception e) { UnityEngine.Debug.LogException(e); code = 1; }
            if (UnityEngine.Application.isBatchMode) UnityEditor.EditorApplication.Exit(code);
        }
    }
}
