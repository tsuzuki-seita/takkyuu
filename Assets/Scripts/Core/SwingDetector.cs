using System;

namespace Takkyuu
{
    public enum SwingState { Idle, Swinging, Locked }

    public class SwingDetector
    {
        private const float ReleaseRatio = 0.6f;

        private readonly float maxContinuousSwingSec;
        private readonly float unlockHoldSec;
        private readonly float gapToleranceSec;
        private float activeDuration;
        private float belowDuration;

        public event Action<float> SwingActive;
        public event Action LockedEntered;

        public float Threshold { get; set; }
        public float Magnitude { get; private set; }
        public SwingState State { get; private set; }

        public SwingDetector(float threshold, float maxContinuousSwingSec, float unlockHoldSec, float gapToleranceSec)
        {
            Threshold = threshold;
            this.maxContinuousSwingSec = maxContinuousSwingSec;
            this.unlockHoldSec = unlockHoldSec;
            this.gapToleranceSec = gapToleranceSec;
        }

        public void Feed(float magnitude, float deltaTime)
        {
            Magnitude = magnitude;
            if (State == SwingState.Locked)
            {
                UpdateLocked(deltaTime);
                return;
            }

            bool active = magnitude >= Threshold;
            if (State == SwingState.Idle)
            {
                if (!active) return;
                State = SwingState.Swinging;
                activeDuration = 0f;
                belowDuration = 0f;
            }
            else
            {
                activeDuration += deltaTime;
                belowDuration = active ? 0f : belowDuration + deltaTime;
                // 往復で振り続けると折り返しで加速度が一瞬落ちるため、短い谷では継続時間をリセットしない
                if (!active && belowDuration >= gapToleranceSec)
                {
                    State = SwingState.Idle;
                    return;
                }
            }

            if (!active) return;
            if (activeDuration >= maxContinuousSwingSec)
            {
                State = SwingState.Locked;
                belowDuration = 0f;
                LockedEntered?.Invoke();
                return;
            }
            SwingActive?.Invoke(magnitude);
        }

        private void UpdateLocked(float deltaTime)
        {
            belowDuration = Magnitude < Threshold * ReleaseRatio ? belowDuration + deltaTime : 0f;
            if (belowDuration >= unlockHoldSec) State = SwingState.Idle;
        }
    }
}
