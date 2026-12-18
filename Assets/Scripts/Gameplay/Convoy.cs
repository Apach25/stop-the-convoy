using System.Collections.Generic;
using UnityEngine;

namespace StopConvoy
{
    // Runtime side of the convoy: builds a ConvoyChain (the rules) from the level config, keeps one pooled
    // ConvoyModule (the view + collider) per link, moves the views to where the chain says they are and
    // forwards the chain's events to the game with the view attached.
    public sealed class Convoy
    {
        readonly ConvoyChain chain = new ConvoyChain();
        readonly ComponentPool<ConvoyModule> pool;
        readonly List<ConvoyChain.ModuleSetup> setups = new List<ConvoyChain.ModuleSetup>(8);
        readonly List<ConvoyModule> byIndex = new List<ConvoyModule>(8);
        readonly IConvoyListener listener;
        RoadPath road;

        public ConvoyChain Chain => chain;
        public IReadOnlyList<ConvoyModule> Active => pool.Active;
        public int PoolSize => pool.CountAll;

        public Convoy(Transform poolRoot, IConvoyListener listener)
        {
            this.listener = listener;
            pool = new ComponentPool<ConvoyModule>(ConvoyModule.Create, poolRoot, prewarm: 8, maxSize: 32);
            chain.Damaged += OnDamaged;
            chain.Destroyed += OnDestroyed;
            chain.Blast += i => this.listener.OnWeakSpotBlast(byIndex[i]);
            chain.Breach += i => this.listener.OnModuleReachedReactor(byIndex[i]);
        }

        // `hpMul` toughens the whole convoy (endless laps); the blast multipliers are the player's CHAIN BLAST upgrade.
        public void Begin(LevelConfig cfg, ConvoyRoute route, RoadPath path, float headProgress, float hpMul = 1f, float blastDamageMul = 1f, float blastRadiusMul = 1f)
        {
            Clear();
            road = path;
            setups.Clear();
            foreach (var m in route.convoy)
            {
                if (m == null) continue;
                setups.Add(new ConvoyChain.ModuleSetup
                {
                    Hp = m.maxHp * cfg.hpMultiplier * hpMul,
                    Length = m.length,
                    WeakSpot = m.weakSpot,
                    BlastDamage = m.blastDamage * blastDamageMul,
                    BlastRadius = m.blastRadius * blastRadiusMul,
                    BlastEdgeFactor = m.blastEdgeFactor,
                });
            }
            chain.Reset(setups, headProgress, cfg.speed, cfg.gap, cfg.catchUp, path.Length - cfg.breachDistance, cfg.blastDelayPerUnit);

            int index = 0;
            foreach (var m in route.convoy)
            {
                if (m == null) continue;
                var view = pool.Get();
                view.Spawn(this, index, m, road, chain.Progress(index));
                byIndex.Add(view);
                index++;
            }
        }

        public void Clear()
        {
            pool.ReleaseAll();
            byIndex.Clear();
        }

        // Physics step: advance the rules, then put every living view where its module is.
        public void FixedTick(float dt)
        {
            chain.Tick(dt);
            var list = pool.Active;
            for (int i = 0; i < list.Count; i++) list[i].MoveTo(chain.Progress(list[i].Index), dt);
        }

        public void Hit(ConvoyModule module, in DamageInfo info) => chain.Damage(module.Index, info.Amount);

        public void Freeze()
        {
            var list = pool.Active;
            for (int i = 0; i < list.Count; i++) list[i].Freeze();
        }

        void OnDamaged(int i, float amount, DamageSource source)
        {
            var view = byIndex[i];
            view.ShowDamage(chain.HpFraction(i));
            listener.OnModuleDamaged(view, amount, source);
        }

        void OnDestroyed(int i, DamageSource source)
        {
            var view = byIndex[i];
            view.MarkDestroyed();
            listener.OnModuleDestroyed(view, source);
            pool.Release(view);
        }
    }
}
