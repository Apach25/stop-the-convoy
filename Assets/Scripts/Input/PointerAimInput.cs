using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using ETouch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace StopConvoy
{
    // Input System: first active finger (EnhancedTouch) on device, left mouse button in the Editor / desktop.
    // Hold and drag = aim and fire.
    public sealed class PointerAimInput : IAimInput, IDisposable
    {
        readonly Camera cam;
        public bool HasInteracted { get; private set; }

        public PointerAimInput(Camera cam)
        {
            this.cam = cam;
            EnhancedTouchSupport.Enable();
        }

        public bool TryGetAim(out Vector2 worldPoint)
        {
            Vector2 screen;
            var touches = ETouch.activeTouches;
            if (touches.Count > 0)
                screen = touches[0].screenPosition;
            else if (Mouse.current != null && Mouse.current.leftButton.isPressed)
                screen = Mouse.current.position.ReadValue();
            else
            {
                worldPoint = default;
                return false;
            }
            HasInteracted = true;
            // The camera is a tilted perspective one: the aim point is where the pointer's ray meets the deck (z = 0).
            var ray = cam.ScreenPointToRay(screen);
            worldPoint = ray.origin - ray.direction * (ray.origin.z / ray.direction.z);
            return true;
        }

        public void Dispose() => EnhancedTouchSupport.Disable();
    }
}
