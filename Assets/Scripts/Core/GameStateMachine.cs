using System;

namespace StopConvoy
{
    public enum GameState { Boot, Playing, Won, Lost }

    // Level flow: Boot -> Playing -> Won | Lost -> (restart / next) -> Playing.
    // Only the transitions listed in IsAllowed are possible; everything else is a bug and is rejected.
    public sealed class GameStateMachine
    {
        public GameState Current { get; private set; } = GameState.Boot;
        public float TimeInState { get; private set; }

        public event Action<GameState, GameState> StateChanged;

        public bool IsPlaying => Current == GameState.Playing;
        public bool IsFinished => Current == GameState.Won || Current == GameState.Lost;

        static bool IsAllowed(GameState from, GameState to) => (from, to) switch
        {
            (GameState.Boot, GameState.Playing) => true,
            (GameState.Playing, GameState.Won) => true,
            (GameState.Playing, GameState.Lost) => true,
            (GameState.Won, GameState.Playing) => true,
            (GameState.Lost, GameState.Playing) => true,
            _ => false,
        };

        public bool TryTransition(GameState to)
        {
            if (!IsAllowed(Current, to)) return false;
            var from = Current;
            Current = to;
            TimeInState = 0;
            StateChanged?.Invoke(from, to);
            return true;
        }

        public void Tick(float dt) => TimeInState += dt;
    }
}
