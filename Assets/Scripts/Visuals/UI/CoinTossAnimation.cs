using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Visuals.UI
{
    [Serializable]
    internal sealed class CoinTossAnimation
    {
        [SerializeField, Min(0.01f)] private float flightDuration = 0.95f;
        [SerializeField, Min(0.01f)] private float apexSpeed = 0.28f;
        [SerializeField, Min(0.5f)] private float idlePulseInterval = 2.4f;
        [SerializeField] private AnimationCurve spinCurve = new AnimationCurve(
            new Keyframe(0f, 0f, 1.35f, 1.35f), new Keyframe(0.75f, 0.89f, 0.6f, 0.6f),
            new Keyframe(1f, 1f));
        [SerializeField, Min(0f)] private float wobbleDegrees = 5f;
        [SerializeField, Min(0f)] private float wobbleDuration = 0.26f;

        internal float FlightDuration => new CoinFlightTiming(flightDuration, apexSpeed).Duration;
        internal float WobbleDuration => wobbleDuration;

        internal void Wobble(RectTransform coinFace, float phase)
        {
            var damping = (1f - phase) * (1f - phase);
            var roll = wobbleDegrees * damping * Mathf.Sin(phase * 5f * Mathf.PI);
            coinFace.localRotation = Quaternion.Euler(0f, 0f, roll);
        }

        internal IEnumerator Idle(RectTransform coinFace, Vector2 coinHome, Action ready)
        {
            ready();
            const float pulseDuration = 0.42f;
            var elapsed = idlePulseInterval - 0.65f;
            while (true)
            {
                elapsed = Mathf.Repeat(elapsed + BattleTime.DeltaTime, idlePulseInterval);
                var progress = Mathf.Clamp01(elapsed / pulseDuration);
                var pulse = Mathf.Sin(progress * Mathf.PI);
                var shake = pulse * Mathf.Sin(progress * 6f * Mathf.PI);
                coinFace.anchoredPosition = coinHome + new Vector2(4f * shake, 3f * pulse);
                coinFace.localRotation = Quaternion.Euler(0f, 0f, 4f * shake);
                coinFace.localScale = Vector3.one * (1f + 0.035f * pulse);
                yield return null;
            }
        }

        internal IEnumerator Fly(BattleCoinButton tossCoin, bool playerFirst)
        {
            var timing = new CoinFlightTiming(flightDuration, apexSpeed);
            var duration = timing.Duration;
            var finalAngle = Mathf.PI * (playerFirst ? 8f : 9f);
            var elapsed = 0f;
            while (elapsed < duration)
            {
                var progress = timing.GetProgress(elapsed);
                var lift = 4f * progress * (1f - progress);
                tossCoin.SetFace(finalAngle * spinCurve.Evaluate(progress), 1f + 1.1f * lift, lift);
                yield return null;
                if (!BattleTime.IsInputBlocked && Mouse.current?.leftButton.wasPressedThisFrame == true)
                    yield break;
                elapsed += BattleTime.DeltaTime;
            }
        }
    }
}
