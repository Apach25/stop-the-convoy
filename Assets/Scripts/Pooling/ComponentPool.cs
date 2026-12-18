using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

namespace StopConvoy
{
    // Thin wrapper over UnityEngine.Pool.ObjectPool that also tracks the active objects,
    // so a level restart can return everything in one call. Objects are created once (prewarm) and reused.
    public sealed class ComponentPool<T> where T : Component
    {
        readonly ObjectPool<T> pool;
        readonly List<T> active;

        public IReadOnlyList<T> Active => active;
        public int CountAll => pool.CountAll;

        public ComponentPool(Func<Transform, T> factory, Transform root, int prewarm, int maxSize)
        {
            active = new List<T>(prewarm);
            pool = new ObjectPool<T>(
                createFunc: () => factory(root),
                actionOnGet: c => active.Add(c),
                actionOnRelease: c =>
                {
                    c.gameObject.SetActive(false);
                    active.Remove(c);
                },
                actionOnDestroy: c => UnityEngine.Object.Destroy(c.gameObject),
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                collectionCheck: true,
#else
                collectionCheck: false,
#endif
                defaultCapacity: prewarm,
                maxSize: maxSize);

            // Prewarm: instantiate now, not during the first fight.
            var tmp = new List<T>(prewarm);
            for (int i = 0; i < prewarm; i++) tmp.Add(pool.Get());
            foreach (var c in tmp) pool.Release(c);
        }

        // The caller activates the object after positioning it (avoids a one-frame pop at the old position).
        public T Get() => pool.Get();

        public void Release(T c) => pool.Release(c);

        public void ReleaseAll()
        {
            for (int i = active.Count - 1; i >= 0; i--) pool.Release(active[i]);
        }
    }
}
