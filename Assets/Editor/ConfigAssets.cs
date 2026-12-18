using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace StopConvoy.Editor
{
    // Generates the initial balance assets in Assets/Configs (only if GameConfig.asset is missing).
    // After that the assets are the source of truth: tweak them in the Inspector, no code changes.
    public static class ConfigAssets
    {
        const string Root = "Assets/Configs";
        public const string GameConfigPath = Root + "/GameConfig.asset";

        // The road of the brief's level: out of the hangar at the far end, four sweeping bends down the deck, to the reactor.
        static readonly Vector2[] Road =
        {
            new Vector2(-3.5f, 31f), new Vector2(-3.5f, 22.5f), new Vector2(3.6f, 22.5f), new Vector2(3.6f, 14f),
            new Vector2(-3.5f, 14f), new Vector2(-3.5f, 5.5f), new Vector2(3.2f, 5.5f), new Vector2(3.2f, -4.6f),
        };
        const float Sweep = 2.3f;   // corner radius: wide, sweeping bends
        static readonly Vector2 Core = new Vector2(3.2f, -6.3f), TurretAt = new Vector2(-1.2f, -6.9f);
        // The other layout: in from the right, one long sweep across the deck. Shorter, so the convoy is slower on it.
        static readonly Vector2[] RoadB =
        {
            new Vector2(3.6f, 31f), new Vector2(3.6f, 20f), new Vector2(-3.5f, 20f), new Vector2(-3.5f, 8f), new Vector2(3.2f, 8f), new Vector2(3.2f, -4.6f),
        };

        // The big field (view scale 1.3): the turret stands in the middle, the reactor below it, and two roads wind
        // down the two sides of the deck and close in on the reactor from the left and from the right.
        static readonly Vector2[] RoadLeft =
        {
            new Vector2(-8.2f, 8.5f), new Vector2(-1.2f, 8.5f), new Vector2(-1.2f, 5f), new Vector2(-4.4f, 5f), new Vector2(-4.4f, 1f),
            new Vector2(-1.7f, 1f), new Vector2(-1.7f, -2.6f), new Vector2(-4.4f, -2.6f), new Vector2(-4.4f, -10f), new Vector2(-1.6f, -10f),
        };
        const float BigScale = 1.3f;
        static readonly Vector2 BigCore = new Vector2(0f, -10.4f), BigTurret = new Vector2(0f, -6f);

        static Vector2[] Mirror(Vector2[] road)
        {
            var r = new Vector2[road.Length];
            for (int i = 0; i < road.Length; i++) r[i] = new Vector2(-road[i].x, road[i].y);
            return r;
        }

        // The campaign after the first level. Convoy, head first: T truck, H heavy, K tanker (weak spot), A armoured;
        // "|" splits the modules between the two routes of the big field (the second convoy enters a few seconds later).
        // Toughness grows faster than one upgrade per win pays back, so the shop matters from level 3 on.
        static readonly (string convoy, float hp, char road)[] Campaign =
        {
            ("TTKHTAHT", 1.12f, 'B'),
            ("HTKT|TKTH", 1.2f, 'D'),
            ("ATHKTTHKA", 1.5f, 'A'),
            ("THKTA|HTKTH", 1.55f, 'D'),
            ("AHKTAHKTHA", 2.0f, 'B'),
            ("HKTHAT|AHKTHK", 2.2f, 'D'),
            ("AAKHTKAHKTA", 2.8f, 'A'),
            ("AHKTHAK|HAKTKAH", 3.0f, 'D'),
            ("AAKAHKAH|AKHAKHAA", 3.6f, 'D'),
        };
        const float SecondRouteDelay = 6f;

        [MenuItem("Stop the Convoy/Regenerate Config Assets")]
        static void Regenerate()
        {
            if (!EditorUtility.DisplayDialog("Regenerate configs", "Overwrite everything in Assets/Configs?", "Overwrite", "Cancel")) return;
            AssetDatabase.DeleteAsset(Root);
            EnsureCreated();
        }

        public static GameConfig EnsureCreated()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
            if (existing != null) return existing;

            if (!AssetDatabase.IsValidFolder(Root)) AssetDatabase.CreateFolder("Assets", "Configs");
            if (!AssetDatabase.IsValidFolder(Root + "/Modules")) AssetDatabase.CreateFolder(Root, "Modules");

            var truck = Create<ModuleConfig>(Root + "/Modules/Truck.asset", e =>
            {
                e.spriteName = "truck"; e.modelName = "tripo_truck"; e.modelLength = 2.48f; e.spriteWidth = 1.35f; e.maxHp = 700; e.length = 2.48f;
                e.colliderRadius = 0.68f; e.explosionSize = 1.35f; e.screenShake = 0.25f; e.debrisCount = 3;
            });
            var heavy = Create<ModuleConfig>(Root + "/Modules/Heavy.asset", e =>
            {
                e.spriteName = "truck_heavy"; e.modelName = "tripo_heavy"; e.modelLength = 2.87f; e.spriteWidth = 1.6f; e.maxHp = 1100; e.length = 2.87f;
                e.colliderRadius = 0.83f; e.explosionSize = 2.16f; e.screenShake = 0.35f; e.hitStop = 0.04f; e.debrisCount = 5;
                e.fallbackColor = new Color(0.78f, 0.2f, 0.45f);
            });
            var tanker = Create<ModuleConfig>(Root + "/Modules/Tanker.asset", e =>
            {
                e.spriteName = "enemy_buggy"; e.modelName = "tripo_tanker"; e.modelLength = 2.71f; e.spriteWidth = 1.15f; e.maxHp = 450; e.length = 2.79f;
                e.colliderRadius = 0.63f; e.explosionSize = 3.24f; e.screenShake = 0.5f; e.hitStop = 0.06f; e.debrisCount = 8;
                e.tint = new Color(1f, 0.86f, 0.62f);
                e.fallbackColor = new Color(1f, 0.6f, 0.15f);
                e.weakSpot = true; e.blastDamage = 450; e.blastRadius = 5.89f; e.blastEdgeFactor = 0.35f;
            });
            var apc = Create<ModuleConfig>(Root + "/Modules/Armored.asset", e =>
            {
                e.spriteName = "enemy_apc"; e.modelName = "tripo_apc"; e.modelLength = 2.94f; e.spriteWidth = 1.75f; e.maxHp = 1500; e.length = 3.02f;
                e.colliderRadius = 0.9f; e.explosionSize = 2.56f; e.screenShake = 0.45f; e.hitStop = 0.06f; e.debrisCount = 7;
                e.fallbackColor = new Color(0.85f, 0.55f, 0.15f);
            });
            var turret = Create<TurretConfig>(Root + "/Turret.asset", _ => { });

            ModuleConfig[] Modules(string code)
            {
                var list = new List<ModuleConfig>();
                foreach (char ch in code) list.Add(ch == 'T' ? truck : ch == 'H' ? heavy : ch == 'K' ? tanker : apc);
                return list.ToArray();
            }

            // Level 1, the level of the brief: one road, seven modules, the weak spot in the middle
            // (its blast reaches two modules each way).
            var level = Create<LevelConfig>(Root + "/Level.asset", lv =>
            {
                lv.routes = new[] { new ConvoyRoute { road = Road, convoy = Modules("THTKTHA") } };
                lv.cornerRadius = Sweep;
                lv.corePosition = Core;
                lv.turretPosition = TurretAt;
                lv.breachDistance = 1.9f;
                lv.speed = 1.22f;
                lv.gap = 0.55f;
                lv.catchUp = 1.8f;
            });

            // Levels 2..10: longer convoys, more weak spots to chain, tougher armour, and from level 3 the big field
            // with two convoys at once.
            if (!AssetDatabase.IsValidFolder(Root + "/Levels")) AssetDatabase.CreateFolder(Root, "Levels");
            var levels = new List<LevelConfig> { level };
            for (int i = 0; i < Campaign.Length; i++)
            {
                var c = Campaign[i];
                levels.Add(Create<LevelConfig>($"{Root}/Levels/Level{i + 2:00}.asset", lv =>
                {
                    lv.cornerRadius = 1f;
                    lv.gap = 0.55f;
                    lv.catchUp = 1.8f;
                    lv.hpMultiplier = c.hp;
                    if (c.road == 'D')
                    {
                        var parts = c.convoy.Split('|');
                        lv.routes = new[]
                        {
                            new ConvoyRoute { road = RoadLeft, convoy = Modules(parts[0]) },
                            new ConvoyRoute { road = Mirror(RoadLeft), convoy = Modules(parts[1]), startDelay = SecondRouteDelay },
                        };
                        lv.viewScale = BigScale;
                        lv.corePosition = BigCore;
                        lv.turretPosition = BigTurret;
                        lv.speed = 0.62f;
                    }
                    else
                    {
                        lv.routes = new[] { new ConvoyRoute { road = c.road == 'B' ? RoadB : Road, convoy = Modules(c.convoy) } };
                        lv.cornerRadius = Sweep;
                        lv.corePosition = Core;
                        lv.turretPosition = TurretAt;
                        lv.breachDistance = 1.9f;
                        lv.speed = c.road == 'B' ? 1.05f : 1.2f;
                    }
                }));
            }

            var game = Create<GameConfig>(GameConfigPath, g =>
            {
                g.levels = levels.ToArray();
                g.turret = turret;
            });
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            return AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
        }

        static T Create<T>(string path, System.Action<T> init) where T : ScriptableObject
        {
            var a = ScriptableObject.CreateInstance<T>();
            init(a);
            AssetDatabase.CreateAsset(a, path);
            return a;
        }
    }
}
