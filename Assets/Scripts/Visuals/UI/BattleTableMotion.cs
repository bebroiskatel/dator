using UnityEngine;

namespace Visuals.UI
{
    [DisallowMultipleComponent]
    public sealed class BattleTableMotion : MonoBehaviour
    {
        [SerializeField] private bool motionEnabled = true;
        [SerializeField] private Vector2 idlePixels = new(6f, 4f);
        [SerializeField, Min(0f)] private Vector2 idleCyclesPerSecond = new(0.17f, 0.23f);
        [SerializeField] private Vector2 dealPixels = new(0.6f, -1.6f);
        [SerializeField] private Vector2 roundResultPixels = new(2.4f, -2f);
        [SerializeField, Min(0.01f)] private float dealDuration = 0.22f;
        [SerializeField, Min(0.01f)] private float roundResultDuration = 0.32f;
        [SerializeField] private AnimationCurve impulseCurve = new(
            new Keyframe(0f, 0f), new Keyframe(0.15f, 1f),
            new Keyframe(0.47f, -0.22f), new Keyframe(1f, 0f));

        [SerializeField] private float rotationZ;
        [SerializeField, Min(0f)] private float idleDegrees = 0.35f;
        [SerializeField, Min(0f)] private float rotationCyclesPerSecond = 0.12f;
        [SerializeField] private float dealDegrees = 0.18f;
        [SerializeField] private float roundResultDegrees = 0.65f;

        [SerializeField] private bool spinWithWheel = true;
        [SerializeField, Min(0f)] private float spinStartSpeed = 650f;
        [SerializeField, Min(0.01f)] private float spinSpeedRange = 650f;
        [SerializeField] private float screenDegreesPerSecond = 160f;
        [SerializeField] private AnimationCurve speedResponse = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        [SerializeField, Min(0.001f)] private float levelTime = 0.4f;

        private float _wheelAngle;
        private float _levelVelocity;
        private float _impactDegrees;
        private Vector2 _impactPixels;
        private float _impactDuration;
        private double _impactStarted;

        internal bool StepWheel(float velocity, float delta)
        {
            var speed = Mathf.Abs(velocity);
            if (motionEnabled && spinWithWheel && isActiveAndEnabled && speed > spinStartSpeed)
            {
                var response = speedResponse.Evaluate(Mathf.Clamp01((speed - spinStartSpeed) / spinSpeedRange));
                _wheelAngle = Mathf.DeltaAngle(0f, _wheelAngle +
                    Mathf.Sign(velocity) * screenDegreesPerSecond * response * delta);
                _levelVelocity = 0f;
                return false;
            }

            // экран должен выровняться по короткой дуге даже после нескольких оборотов
            _wheelAngle = Mathf.SmoothDamp(_wheelAngle, 0f, ref _levelVelocity, levelTime, Mathf.Infinity, delta);
            if (Mathf.Abs(_wheelAngle) > 0.01f)
                return false;
            ResetWheel();
            return true;
        }

        internal void ResetWheel() => _wheelAngle = _levelVelocity = 0f;

        internal void Deal() => Pulse(dealPixels, dealDuration, dealDegrees);
        internal void RoundResult(bool playerWon) =>
            Pulse(new Vector2(playerWon ? -roundResultPixels.x : roundResultPixels.x, roundResultPixels.y),
                roundResultDuration, playerWon ? -roundResultDegrees : roundResultDegrees);

        private void Pulse(Vector2 pixels, float duration, float degrees)
        {
            _impactDegrees = degrees;
            _impactPixels = pixels;
            _impactDuration = duration;
            _impactStarted = BattleTime.Now;
        }

        internal Vector3 GetScreenPose(double now)
        {
            if (!isActiveAndEnabled)
                return Vector3.zero;
            if (!motionEnabled)
                return new Vector3(0f, 0f, rotationZ);

            var progress = _impactDuration > 0f ? (float)((now - _impactStarted) / _impactDuration) : 1f;
            var pulseWeight = progress < 1f ? impulseCurve.Evaluate(progress) : 0f;
            return new Vector3(
                idlePixels.x * Wave(now, idleCyclesPerSecond.x) + _impactPixels.x * pulseWeight,
                idlePixels.y * Wave(now, idleCyclesPerSecond.y) + _impactPixels.y * pulseWeight,
                rotationZ + _wheelAngle + idleDegrees * Wave(now, rotationCyclesPerSecond) + _impactDegrees * pulseWeight);
        }

        private static float Wave(double now, float frequency) =>
            Mathf.Sin((float)((now * frequency) % 1d) * (2f * Mathf.PI));

        private void OnDisable() => _impactDuration = 0f;
    }
}
