using System;

namespace StopConvoy
{
    // What the HUD and the win/lose rules read about one run. Plain C# (no MonoBehaviour), so it is trivially
    // resettable and testable. Restart = Reset(); nothing else in the game keeps per-run counters.
    //
    // Rules of the level: every module destroyed = win; any module at the reactor = lose.
    public sealed class LevelState
    {
        public int Total { get; private set; }
        public int Destroyed { get; private set; }
        public bool Breached { get; private set; }
        public float Elapsed { get; private set; }
        public int Seconds { get; private set; }
        // 0 = the leading module has just entered the road, 1 = it is at the reactor.
        public float Threat { get; private set; }
        public int MetresLeft { get; private set; }

        public int Alive => Total - Destroyed;
        public bool IsCleared => !Breached && Total > 0 && Destroyed >= Total;

        // Raised whenever a value shown in the HUD changes (never per frame).
        public event Action Changed;

        public void Reset(int totalModules)
        {
            Total = totalModules;
            Destroyed = 0;
            Breached = false;
            Elapsed = 0;
            Seconds = 0;
            Threat = 0;
            MetresLeft = -1;
            Changed?.Invoke();
        }

        public void RegisterDestroyed()
        {
            Destroyed++;
            Changed?.Invoke();
        }

        public void RegisterBreach()
        {
            if (Breached) return;
            Breached = true;
            Threat = 1f;
            MetresLeft = 0;
            Changed?.Invoke();
        }

        // Called every frame while playing; notifies only when a displayed whole number changes.
        public void Tick(float dt, float threat, int metresLeft)
        {
            Elapsed += dt;
            Threat = threat;
            int s = (int)Elapsed;
            if (s == Seconds && metresLeft == MetresLeft) return;
            Seconds = s;
            MetresLeft = metresLeft;
            Changed?.Invoke();
        }
    }
}
