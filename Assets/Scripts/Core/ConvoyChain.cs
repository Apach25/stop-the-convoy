using System;
using System.Collections.Generic;

namespace StopConvoy
{
    public enum DamageSource { Bullet, Blast }

    // The convoy as pure rules: a chain of modules driving nose to tail along the road (positions are arc lengths).
    //   * every module has its own HP; a destroyed one is gone and the rest drive on;
    //   * the tail closes the hole (catchUp), the leading module never speeds up;
    //   * a destroyed weak spot sends a blast wave along the chain: modules within its radius take damage,
    //     the further the later and the weaker - and a weak spot killed by a blast goes off as well;
    //   * a module that gets to `goal` has reached the reactor (Breached) and the chain stops.
    // No Unity types: the view (Convoy / ConvoyModule) listens to the events, EditMode tests drive it directly.
    public sealed class ConvoyChain
    {
        public struct ModuleSetup
        {
            public float Hp, Length;
            public bool WeakSpot;
            public float BlastDamage, BlastRadius, BlastEdgeFactor;
        }

        struct PendingHit { public int Index; public float Amount, Delay; }

        ModuleSetup[] setup = Array.Empty<ModuleSetup>();
        float[] progress = Array.Empty<float>(), hp = Array.Empty<float>();
        bool[] alive = Array.Empty<bool>();
        readonly List<PendingHit> pending = new List<PendingHit>(64);
        float speed, gap, catchUp, goal, blastDelayPerUnit;

        public int Count { get; private set; }
        public int AliveCount { get; private set; }
        public bool Breached { get; private set; }
        public float Goal => goal;

        public event Action<int, float, DamageSource> Damaged;   // index, amount dealt
        public event Action<int, DamageSource> Destroyed;
        public event Action<int> Blast;                            // a weak spot went off
        public event Action<int> Breach;                           // a module reached the reactor

        public float Progress(int i) => progress[i];
        public float Hp(int i) => hp[i];
        public float MaxHp(int i) => setup[i].Hp;
        public float HpFraction(int i) => hp[i] > 0 ? hp[i] / setup[i].Hp : 0;
        public bool IsAlive(int i) => alive[i];
        public bool IsWeakSpot(int i) => setup[i].WeakSpot;

        // Front-most module still alive (-1 when the convoy is gone).
        public int LeadIndex
        {
            get
            {
                for (int i = 0; i < Count; i++) if (alive[i]) return i;
                return -1;
            }
        }

        // Modules are listed head first; the head starts at headProgress and the rest queue up behind it.
        public void Reset(IReadOnlyList<ModuleSetup> modules, float headProgress, float speed, float gap, float catchUp,
                          float goal, float blastDelayPerUnit)
        {
            Count = AliveCount = modules.Count;
            if (setup.Length != Count)
            {
                setup = new ModuleSetup[Count];
                progress = new float[Count];
                hp = new float[Count];
                alive = new bool[Count];
            }
            this.speed = speed;
            this.gap = gap;
            this.catchUp = Math.Max(1f, catchUp);
            this.goal = goal;
            this.blastDelayPerUnit = blastDelayPerUnit;
            Breached = false;
            pending.Clear();
            for (int i = 0; i < Count; i++)
            {
                setup[i] = modules[i];
                hp[i] = modules[i].Hp;
                alive[i] = true;
                progress[i] = i == 0 ? headProgress : progress[i - 1] - Spacing(i - 1, i);
            }
        }

        float Spacing(int front, int back) => (setup[front].Length + setup[back].Length) * 0.5f + gap;

        public void Tick(float dt)
        {
            if (Breached) return;
            TickBlasts(dt);

            int ahead = -1;
            for (int i = 0; i < Count; i++)
            {
                if (!alive[i]) continue;
                if (ahead < 0) progress[i] += speed * dt;
                else progress[i] = Math.Min(progress[ahead] - Spacing(ahead, i), progress[i] + speed * catchUp * dt);
                ahead = i;
                if (progress[i] >= goal)
                {
                    Breached = true;
                    Breach?.Invoke(i);
                    return;
                }
            }
        }

        // A hit from the turret.
        public void Damage(int index, float amount) => Apply(index, amount, DamageSource.Bullet);

        void Apply(int i, float amount, DamageSource source)
        {
            if (Breached || !alive[i] || amount <= 0) return;
            hp[i] -= amount;
            Damaged?.Invoke(i, amount, source);
            if (hp[i] > 0) return;

            hp[i] = 0;
            alive[i] = false;
            AliveCount--;
            Destroyed?.Invoke(i, source);
            if (!setup[i].WeakSpot || setup[i].BlastRadius <= 0) return;

            Blast?.Invoke(i);
            var s = setup[i];
            for (int j = 0; j < Count; j++)
            {
                if (!alive[j]) continue;
                float d = Math.Abs(progress[j] - progress[i]);
                if (d > s.BlastRadius) continue;
                float k = d / s.BlastRadius;
                pending.Add(new PendingHit
                {
                    Index = j,
                    Amount = s.BlastDamage * (1f + (s.BlastEdgeFactor - 1f) * k),
                    Delay = d * blastDelayPerUnit,
                });
            }
        }

        void TickBlasts(float dt)
        {
            // Backwards with swap-remove: a hit that sets off another weak spot appends new entries at the end,
            // and those wait for the next tick.
            for (int i = pending.Count - 1; i >= 0; i--)
            {
                var p = pending[i];
                p.Delay -= dt;
                if (p.Delay > 0) { pending[i] = p; continue; }
                int last = pending.Count - 1;
                pending[i] = pending[last];
                pending.RemoveAt(last);
                Apply(p.Index, p.Amount, DamageSource.Blast);
            }
        }
    }
}
