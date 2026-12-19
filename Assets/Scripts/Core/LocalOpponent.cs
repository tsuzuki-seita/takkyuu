using System;

namespace Takkyuu
{
    public class LocalOpponent
    {
        private const float ServeDelaySec = 1.2f;

        private readonly Random random = new Random();
        private readonly float returnRate;
        private int handledTurnId = -1;
        private float delay = -1f;
        private float elapsed;

        public event Action<NetMessage> MessageSent;

        public LocalOpponent(float returnRate)
        {
            this.returnRate = returnRate;
        }

        public void OnState(MatchState state)
        {
            if (state.turnId == handledTurnId) return;
            handledTurnId = state.turnId;
            delay = -1f;
            elapsed = 0f;
            if (state.hostTurn) return;
            if (state.phase == MatchPhase.Serve) delay = ServeDelaySec;
            else if (state.phase == MatchPhase.Rally && random.NextDouble() < returnRate)
                delay = state.window * (0.4f + 0.5f * (float)random.NextDouble());
        }

        public void Tick(float deltaTime)
        {
            if (delay < 0f) return;
            elapsed += deltaTime;
            if (elapsed < delay) return;
            float swingElapsed = delay;
            delay = -1f;
            MessageSent?.Invoke(new NetMessage { type = NetMessage.Swing, turnId = handledTurnId, elapsed = swingElapsed, strength = 15f });
        }
    }
}
