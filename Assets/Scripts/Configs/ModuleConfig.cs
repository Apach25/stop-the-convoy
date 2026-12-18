using UnityEngine;

namespace StopConvoy
{
    // One kind of convoy module (a link of the chain). The convoy itself is a list of these in LevelConfig.
    [CreateAssetMenu(menuName = "Stop the Convoy/Module", fileName = "Module")]
    public sealed class ModuleConfig : ScriptableObject
    {
        [Header("Look")]
        [Tooltip("Direction sheet in Assets/Resources/Sprites/Units (or a PNG in Sprites), without extension")]
        public string spriteName = "truck";
        [Min(0.1f)] public float spriteWidth = 1.35f;
        public Color tint = Color.white;
        [Tooltip("3D model in Assets/Resources/Models, without extension. Empty or missing = the sprite above")]
        public string modelName = "";
        [Tooltip("The model is scaled so that its longest side is this many world units")]
        [Min(0.1f)] public float modelLength = 1.5f;
        [Tooltip("Turn about the model's up axis, degrees (for models whose nose does not point along -X)")]
        public float modelYaw;
        public Color fallbackColor = new Color(0.58f, 0.28f, 0.85f);

        [Header("Stats (HP is multiplied by LevelConfig.hpMultiplier)")]
        [Min(1)] public float maxHp = 600f;
        [Tooltip("Bumper to bumper, world units: modules drive this close to each other")]
        [Min(0.2f)] public float length = 1.6f;
        [Min(0.05f)] public float colliderRadius = 0.45f;

        [Header("Weak spot: when destroyed, a blast wave damages the neighbours")]
        public bool weakSpot;
        [Min(0)] public float blastDamage = 450f;
        [Tooltip("Along the road, world units. Damage falls off to blastEdgeFactor at this distance")]
        [Min(0)] public float blastRadius = 3.8f;
        [Range(0, 1)] public float blastEdgeFactor = 0.35f;

        [Header("On death")]
        [Min(0.1f)] public float explosionSize = 1f;
        [Min(0)] public float screenShake = 0.25f;
        [Tooltip("Near-freeze on death, seconds (heavy modules: 0.03-0.06)")]
        [Range(0, 0.15f)] public float hitStop = 0f;
        [Range(0, 12)] public int debrisCount = 3;
    }
}
