using DG.Tweening;
using UnityEngine;

namespace Visuals
{
    internal static class BattleTime
    {
        private static double _pauseStarted;
        private static double _pausedDuration;
        private static float _previousUnityScale;
        private static float _previousTweenScale;
        private static int _resumedFrame = -1;

        internal static bool IsPaused { get; private set; }
        internal static bool IsInputBlocked => IsPaused || _resumedFrame == Time.frameCount;
        internal static float DeltaTime => IsPaused ? 0f : Time.unscaledDeltaTime;
        internal static double Now => (IsPaused ? _pauseStarted : Time.unscaledTimeAsDouble) - _pausedDuration;

        internal static void Pause()
        {
            _pauseStarted = Time.unscaledTimeAsDouble;
            _previousUnityScale = Time.timeScale;
            _previousTweenScale = DOTween.timeScale;
            IsPaused = true;
            Time.timeScale = 0f;
            DOTween.timeScale = 0f;
        }

        internal static void Resume()
        {
            _pausedDuration += Time.unscaledTimeAsDouble - _pauseStarted;
            _resumedFrame = Time.frameCount;
            IsPaused = false;
            Time.timeScale = _previousUnityScale;
            DOTween.timeScale = _previousTweenScale;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            IsPaused = false;
            _pausedDuration = 0d;
            _resumedFrame = -1;
        }
    }

    // пауза должна замораживать и задержки боя
    internal sealed class BattleWait : CustomYieldInstruction
    {
        private double _deadline = double.NaN;
        internal float Duration { get; set; }

        public override bool keepWaiting
        {
            get
            {
                if (BattleTime.IsPaused)
                    return true;

                var now = BattleTime.Now;
                if (double.IsNaN(_deadline))
                    _deadline = now + Duration;
                if (now < _deadline)
                    return true;

                Reset();
                return false;
            }
        }

        public override void Reset() => _deadline = double.NaN;
    }
}