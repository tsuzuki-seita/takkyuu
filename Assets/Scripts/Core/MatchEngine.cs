using System;

namespace Takkyuu
{
    public class MatchEngine
    {
        private const float ElapsedTolerance = 0.05f;

        private readonly MatchState state = new MatchState();
        private readonly float intermissionSec;
        private readonly float networkGraceSec;
        private float elapsed;
        private bool hostServes;

        public event Action<MatchState> Changed;

        public MatchState State => state;

        public MatchEngine(int winScore, float returnWindowSec, float swingThreshold, float intermissionSec, float networkGraceSec)
        {
            state.winScore = Math.Max(1, winScore);
            state.returnWindowSec = returnWindowSec;
            state.swingThreshold = swingThreshold;
            this.intermissionSec = intermissionSec;
            this.networkGraceSec = networkGraceSec;
        }

        public void StartMatch()
        {
            state.hostScore = 0;
            state.guestScore = 0;
            state.rally = 0;
            state.maxRally = 0;
            state.window = 0f;
            hostServes = true;
            state.hostTurn = hostServes;
            Advance(MatchPhase.Ready, MatchEvent.None, false);
        }

        public void SetSettings(float returnWindowSec, float swingThreshold)
        {
            state.returnWindowSec = returnWindowSec;
            state.swingThreshold = swingThreshold;
            Changed?.Invoke(state);
        }

        public bool TrySwing(bool byHost, int turnId, float swingElapsed, float strength)
        {
            if (turnId != state.turnId || byHost != state.hostTurn) return false;
            if (state.phase != MatchPhase.Serve && state.phase != MatchPhase.Rally) return false;
            if (state.phase == MatchPhase.Rally && !(swingElapsed <= state.window + ElapsedTolerance)) return false;

            state.rally++;
            state.maxRally = Math.Max(state.maxRally, state.rally);
            state.hostTurn = !byHost;
            state.window = CalculateReturnWindow(state.rally, strength);
            Advance(MatchPhase.Rally, MatchEvent.Hit, byHost);
            return true;
        }

        public void ReportGuestMiss(int turnId)
        {
            if (turnId != state.turnId || state.phase != MatchPhase.Rally || state.hostTurn) return;
            ScorePoint(true);
        }

        public void Tick(float deltaTime)
        {
            elapsed += deltaTime;
            switch (state.phase)
            {
                case MatchPhase.Ready:
                    if (elapsed >= intermissionSec) BeginServe();
                    break;
                case MatchPhase.Point:
                    if (elapsed >= intermissionSec)
                    {
                        hostServes = !hostServes;
                        BeginServe();
                    }
                    break;
                case MatchPhase.Rally:
                    // ゲストの制限時間はゲスト端末で音が鳴った時点から数えるため、ホスト側では通信遅延分だけ長く待つ
                    float limit = state.hostTurn ? state.window : state.window + networkGraceSec;
                    if (elapsed > limit) ScorePoint(!state.hostTurn);
                    break;
            }
        }

        private float CalculateReturnWindow(int rallyCount, float swingStrength)
        {
            return state.returnWindowSec;
        }

        private void BeginServe()
        {
            state.rally = 0;
            state.window = 0f;
            state.hostTurn = hostServes;
            Advance(MatchPhase.Serve, MatchEvent.None, false);
        }

        private void ScorePoint(bool toHost)
        {
            if (toHost) state.hostScore++;
            else state.guestScore++;
            bool finished = Math.Max(state.hostScore, state.guestScore) >= state.winScore;
            Advance(finished ? MatchPhase.Finished : MatchPhase.Point, MatchEvent.Point, toHost);
        }

        private void Advance(MatchPhase phase, MatchEvent matchEvent, bool eventByHost)
        {
            state.phase = phase;
            state.lastEvent = matchEvent;
            state.eventByHost = eventByHost;
            state.turnId++;
            elapsed = 0f;
            Changed?.Invoke(state);
        }
    }
}
