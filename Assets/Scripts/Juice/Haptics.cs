using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace StopConvoy
{
    // Light tap per shot (throttled), medium on a kill, heavy on big explosions and core damage.
    // iOS: UIImpactFeedbackGenerator (Plugins/iOS/StopConvoyHaptics.mm). Android: Vibrator + VibrationEffect
    // through raw JNI with cached ids and argument arrays, so a tap allocates nothing. Elsewhere: no-op.
    public static class Haptics
    {
        public enum Kind { Light = 0, Medium = 1, Heavy = 2 }

        public static bool Enabled = true;
        const float LightMinInterval = 0.09f;
        static float lastLight = -1f;

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void CG_Haptic(int style);
#endif

        public static void Play(Kind kind)
        {
            if (!Enabled) return;
            if (kind == Kind.Light)
            {
                if (Time.unscaledTime - lastLight < LightMinInterval) return;
                lastLight = Time.unscaledTime;
            }
#if UNITY_IOS && !UNITY_EDITOR
            CG_Haptic((int)kind);
#elif UNITY_ANDROID && !UNITY_EDITOR
            AndroidVibrate(kind);
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        static bool androidReady, androidFailed;
        static System.IntPtr vibrator, vibrateMethod;
        static readonly System.IntPtr[] effects = new System.IntPtr[3];
        static readonly jvalue[] args = new jvalue[1];

        static void AndroidVibrate(Kind kind)
        {
            if (!androidReady && !androidFailed) InitAndroid();
            if (androidFailed) return;
            args[0].l = effects[(int)kind];
            AndroidJNI.CallVoidMethod(vibrator, vibrateMethod, args);
        }

        static void InitAndroid()
        {
            try
            {
                using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
                    if (version.GetStatic<int>("SDK_INT") < 26)
                    {
                        // Pre-Oreo has no VibrationEffect: fall back to the stock buzz. This reference is also what
                        // makes Unity add the VIBRATE permission to the Android manifest.
                        Handheld.Vibrate();
                        androidFailed = true;
                        return;
                    }
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var service = activity.Call<AndroidJavaObject>("getSystemService", "vibrator"))
                using (var effectClass = new AndroidJavaClass("android.os.VibrationEffect"))
                {
                    vibrator = AndroidJNI.NewGlobalRef(service.GetRawObject());
                    long[] ms = { 12, 24, 45 };
                    int[] amplitude = { 70, 150, 255 };
                    for (int i = 0; i < 3; i++)
                        using (var e = effectClass.CallStatic<AndroidJavaObject>("createOneShot", ms[i], amplitude[i]))
                            effects[i] = AndroidJNI.NewGlobalRef(e.GetRawObject());
                    var cls = AndroidJNI.GetObjectClass(vibrator);
                    vibrateMethod = AndroidJNIHelper.GetMethodID(cls, "vibrate", "(Landroid/os/VibrationEffect;)V");
                    AndroidJNI.DeleteLocalRef(cls);
                }
                androidReady = true;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[StopConvoy] Haptics unavailable: " + e.Message);
                androidFailed = true;
            }
        }
#endif
    }
}
