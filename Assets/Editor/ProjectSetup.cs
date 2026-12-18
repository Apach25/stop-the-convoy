using UnityEditor;
using UnityEngine;

namespace StopConvoy.Editor
{
    // Writes the project settings the runtime code relies on: physics layers, the 2D collision matrix
    // and the Input System as the only input backend. Idempotent; runs before every build.
    public static class ProjectSetup
    {
        [MenuItem("Stop the Convoy/Apply Project Settings")]
        public static void Apply()
        {
            SetLayers();
            SetSortingLayers();
            SetCollisionMatrix();
            SetInputSystemOnly();
            RenderSetup.Apply();
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
            AssetDatabase.SaveAssets();
        }

        static void SetLayers()
        {
            var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tm.FindProperty("layers");
            layers.GetArrayElementAtIndex(Layers.Enemy).stringValue = "Enemy";
            layers.GetArrayElementAtIndex(Layers.Projectile).stringValue = "Projectile";
            layers.GetArrayElementAtIndex(Layers.Core).stringValue = "Core";
            tm.ApplyModifiedPropertiesWithoutUndo();
        }

        // Appends Units and Fx after Default (order in the list = draw order). Existing layers are kept.
        static void SetSortingLayers()
        {
            var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var list = tm.FindProperty("m_SortingLayers");
            string[] wanted = { SortLayers.UnitsName, SortLayers.FxName };
            for (int w = 0; w < wanted.Length; w++)
            {
                bool found = false;
                for (int i = 0; i < list.arraySize; i++)
                    if (list.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue == wanted[w]) found = true;
                if (found) continue;
                list.InsertArrayElementAtIndex(list.arraySize);
                var e = list.GetArrayElementAtIndex(list.arraySize - 1);
                e.FindPropertyRelative("name").stringValue = wanted[w];
                e.FindPropertyRelative("uniqueID").longValue = 0x434700 + w;   // any unique non-zero id
                e.FindPropertyRelative("locked").boolValue = false;
            }
            tm.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetCollisionMatrix()
        {
            int[] ours = { Layers.Enemy, Layers.Projectile, Layers.Core };
            // Our layers start colliding with nothing...
            foreach (int a in ours)
                for (int b = 0; b < 32; b++)
                    Physics2D.IgnoreLayerCollision(a, b, true);
            // ...except these pairs.
            Physics2D.IgnoreLayerCollision(Layers.Projectile, Layers.Enemy, false);
            Physics2D.IgnoreLayerCollision(Layers.Enemy, Layers.Core, false);

            // Physics2D.IgnoreLayerCollision changes the live settings; mark the asset dirty so it is saved.
            var settings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/Physics2DSettings.asset")[0];
            EditorUtility.SetDirty(settings);
        }

        static void SetInputSystemOnly()
        {
            var ps = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            var prop = ps.FindProperty("activeInputHandler");
            if (prop != null && prop.intValue != 1)
            {
                prop.intValue = 1;   // 0 = old Input Manager, 1 = Input System package, 2 = both
                ps.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }
}
