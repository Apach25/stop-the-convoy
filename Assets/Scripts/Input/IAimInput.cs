using UnityEngine;

namespace StopConvoy
{
    // Where the turret should aim this frame. Player touch and the autoplay bot are two implementations.
    public interface IAimInput
    {
        bool TryGetAim(out Vector2 worldPoint);
        bool HasInteracted { get; }
    }
}
