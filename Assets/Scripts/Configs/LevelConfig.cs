using System;
using UnityEngine;

namespace StopConvoy
{
    [CreateAssetMenu(menuName = "Stop the Convoy/Level", fileName = "Level")]
    public sealed class LevelConfig : ScriptableObject
    {
        [Tooltip("One convoy per route. The first level has a single route; later ones attack along several at once")]
        public ConvoyRoute[] routes = Array.Empty<ConvoyRoute>();
        [Min(0)] public float cornerRadius = 1f;

        [Header("Field")]
        [Tooltip("1 = the 10-unit-wide field. Bigger = the camera pulls back and the deck grows")]
        [Min(0.5f)] public float viewScale = 1f;
        public Vector2 corePosition = new Vector2(3.3f, -5.4f);
        public Vector2 turretPosition = new Vector2(-0.6f, -7.4f);

        [Header("Convoys")]
        [Tooltip("World units per second along the road")]
        [Min(0.05f)] public float speed = 0.75f;
        [Tooltip("Extra space between two modules, world units")]
        [Min(0)] public float gap = 0.06f;
        [Tooltip("How much faster the tail drives while closing the hole left by a destroyed module (1 = holes stay)")]
        [Min(1)] public float catchUp = 1.8f;
        [Min(0.1f)] public float hpMultiplier = 1f;

        [Header("Rules")]
        [Tooltip("A module this close to the end of the road has reached the reactor: the level is lost")]
        [Min(0)] public float breachDistance = 1.2f;
        [Tooltip("The blast wave of a weak spot travels this many seconds per world unit")]
        [Min(0)] public float blastDelayPerUnit = 0.07f;
    }

    // A road and the convoy that drives along it.
    [Serializable]
    public sealed class ConvoyRoute
    {
        [Tooltip("Road polyline in world units; the last point should end next to the reactor")]
        public Vector2[] road = Array.Empty<Vector2>();
        [Tooltip("Head first")]
        public ModuleConfig[] convoy = Array.Empty<ModuleConfig>();
        [Tooltip("Seconds after the level starts before the head enters the road")]
        [Min(0)] public float startDelay;
    }
}
