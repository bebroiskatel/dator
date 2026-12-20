using System;
using System.Collections;
using DG.Tweening;
using UnityEngine;

namespace Visuals.Cards
{
    // корень держим в слоте чтобы анимация не меняла область ввода
    [DisallowMultipleComponent]
    public sealed class CardTransform : MonoBehaviour
    {
        private const float maximumDealRoll = 12f;

        [SerializeField] private RectTransform visualRoot;

        [SerializeField, Min(0f)] private float hoverLift = 10f;
        [SerializeField, Min(0.01f)] private float hoverScale = 1.06f;
        [SerializeField, Min(0.01f)] private float focusScale = 1.04f;
        [SerializeField, Min(0f)] private float focusLift = 3f;
        [SerializeField] private Vector2 hoverTilt = new Vector2(8f, 10f);
        [SerializeField, Min(0f)] private float tiltDeadZone = 0.08f;
        [SerializeField, Min(0f)] private float hoverTime = 0.10f;
        [SerializeField] private Ease hoverEase = Ease.OutBack;

        [SerializeField, Min(0.01f)] private float pressScale = 0.95f;
        [SerializeField] private float pressDepth = 5f;
        [SerializeField] private Vector2 pressTilt = new Vector2(15f, 18f);
        [SerializeField, Min(0f)] private float pressTime = 0.045f;
        [SerializeField, Min(0f)] private float releaseTime = 0.12f;
        [SerializeField] private Ease releaseEase = Ease.OutBack;

        [SerializeField, Min(0.01f)] private float dragScale = 1.12f;
        [SerializeField, Min(0f)] private float dragFollowTime = 0.055f;
        [SerializeField, Min(0f)] private float dragRollPerPixel = 0.65f;
        [SerializeField, Min(0f)] private float maximumDragRoll = 16f;
        [SerializeField, Min(0.001f)] private float dragTiltRecovery = 0.075f;
        [SerializeField, Min(0f)] private float edgeGrabTorque = 1.2f;
        [SerializeField, Min(0f)] private float returnTime = 0.18f;
        [SerializeField] private Ease returnEase = Ease.OutBack;

        [SerializeField, Min(0f)] private float dealTime = 0.25f;
        [SerializeField, Min(0f)] private float transferTime = 0.20f;
        [SerializeField] private float flightArc = 28f;
        [SerializeField] private float flightRoll = -9f;
        [SerializeField, Min(0.01f)] private float shoeScale = 0.75f;
        [SerializeField] private Ease flightEase = Ease.OutCubic;

        private readonly struct Pose
        {
            public Vector3 Position { get; }
            public Vector3 Tilt { get; }
            public float Scale { get; }

            public Pose(Vector3 position, Vector3 tilt, float scale)
            {
                Position = position;
                Tilt = tilt;
                Scale = scale;
            }
        }

        private RectTransform visualParent;
        private Quaternion restRotation;
        private Vector3 restScale;
        private Pose restPose;
        private Pose currentPose;
        private Pose startPose;
        private Pose targetPose;
        private Vector3 localGrabPoint;
        private Tween tween;
        private Action animationCompleted;
        private Action onPressCompleted;
        private Pose pendingReleasePose;
        private Ease animationEase;
        private float animationArcHeight;
        private bool isFlying;
        private bool isPlayingPress;
        private bool hasPendingRelease;
        private Coroutine dragMotion;
        private Vector3 dragPointer;
        private Vector3 dragGrabOffset;
        private Vector3 dragVelocity;
        private float dragScaleVelocity;
        private float dragRollVelocity;

        internal bool IsFlying => isFlying;
        internal float DealDuration => dealTime;
        internal float TransferDuration => transferTime;
        internal RectTransform VisualRoot => visualRoot;

        internal void Initialize()
        {
            if (tween != null)
                return;
            visualParent = (RectTransform)visualRoot.parent;
            restScale = visualRoot.localScale;
            restRotation = visualRoot.localRotation;
            restPose = new Pose(visualRoot.localPosition, Vector3.zero, 1f);
            currentPose = restPose;
            startPose = restPose;
            targetPose = restPose;
            onPressCompleted = FinishPress;
            CreateTween();
        }

        private void CreateTween()
        {
            // один tween нужен чтобы движения от мыши не спорили друг с другом
            tween = DOTween.To(GetInitialProgress, ApplyTweenProgress, 1f, 1f)
                .SetEase(Ease.Linear).SetAutoKill(false).SetUpdate(true).OnComplete(FinishAnimation).Pause();
            tween.ForceInit();
        }

        internal void Rest(bool hovering, bool focused, Vector2 pointer, bool returning = false)
        {
            Pose rest = CalculateRestPose(hovering, focused, pointer);
            if (isPlayingPress && hasPendingRelease && !returning)
            {
                pendingReleasePose = rest;
                return;
            }
            float durationSeconds = returning ? returnTime : hoverTime;
            Ease transitionEase = returning ? returnEase : hoverEase;
            Animate(rest, durationSeconds, transitionEase);
        }

        internal void Press(Vector2 pointer, bool keepHorizontalPosition)
        {
            Vector3 pressedPosition = restPose.Position - Vector3.up * pressDepth;
            if (keepHorizontalPosition)
                pressedPosition.x = currentPose.Position.x;

            Animate(new Pose(pressedPosition, Tilt(pointer, pressTilt), pressScale),
                pressTime, Ease.OutQuad, onComplete: onPressCompleted);
            isPlayingPress = pressTime > 0f;
        }

        internal void Release(bool hovering, bool focused, Vector2 pointer)
        {
            Pose rest = CalculateRestPose(hovering, focused, pointer);
            if (isPlayingPress)
            {
                // короткий клик должен успеть показать нажатие
                pendingReleasePose = rest;
                hasPendingRelease = true;
                return;
            }
            Animate(rest, releaseTime, releaseEase);
        }

        internal bool TryCaptureGrabPoint(Vector2 screenPosition, Camera eventCamera)
        {
            // карта должна оставаться схваченной за тот же угол
            if (!RectTransformUtility.ScreenPointToWorldPointInRectangle(visualRoot, screenPosition, eventCamera,
                out Vector3 grabPosition))
                return false;

            localGrabPoint = visualRoot.InverseTransformPoint(grabPosition);
            return true;
        }

        internal void BeginFollow()
        {
            tween.Pause();
            isPlayingPress = false;
            hasPendingRelease = false;
            animationCompleted = null;
            dragGrabOffset = Vector3.zero;
            dragVelocity = Vector3.zero;
            dragScaleVelocity = dragRollVelocity = 0f;
        }

        internal void FollowPointer(Vector2 screenPosition, Camera eventCamera)
        {
            if (!TryGetLocalPointer(screenPosition, eventCamera, out Vector3 pointer))
                return;
            dragPointer = pointer;
            if (dragMotion != null)
                return;
            dragGrabOffset = GrabPosition(currentPose) - dragPointer;
            dragMotion = StartCoroutine(FollowGrabPoint());
        }

        private IEnumerator FollowGrabPoint()
        {
            while (true)
            {
                yield return null;
                float delta = BattleTime.DeltaTime;
                if (delta <= 0f)
                    continue;
                float followTime = Mathf.Max(0.001f, dragFollowTime);
                Vector3 grab = GrabPosition(currentPose);
                Vector3 position = Vector3.SmoothDamp(grab, dragPointer + dragGrabOffset, ref dragVelocity,
                    followTime, Mathf.Infinity, delta);
                dragGrabOffset *= Mathf.Exp(-delta / followTime);

                // за угол карта должна наклоняться сильнее чем за центр
                Vector3 lever = (grab - currentPose.Position) / Mathf.Max(1f, visualRoot.rect.height * 0.5f);
                float momentum = -dragVelocity.x + edgeGrabTorque * Vector3.Cross(lever, dragVelocity).z;
                float targetRoll = Mathf.Clamp(momentum * dragRollPerPixel / 60f, -maximumDragRoll, maximumDragRoll);
                var tilt = new Vector3(
                    Mathf.Lerp(currentPose.Tilt.x, 0f, 1f - Mathf.Exp(-delta / followTime)),
                    Mathf.Lerp(currentPose.Tilt.y, 0f, 1f - Mathf.Exp(-delta / followTime)),
                    Mathf.SmoothDamp(currentPose.Tilt.z, targetRoll, ref dragRollVelocity, dragTiltRecovery, Mathf.Infinity, delta));
                float scale = Mathf.SmoothDamp(currentPose.Scale, dragScale, ref dragScaleVelocity,
                    followTime, Mathf.Infinity, delta);
                var dragPose = new Pose(Vector3.zero, tilt, scale);
                Vector3 center = position - GrabPosition(dragPose);
                center.z = restPose.Position.z;
                ApplyPose(new Pose(center, tilt, scale));
            }
        }

        private Vector3 GrabPosition(Pose pose) => pose.Position + restRotation * Quaternion.Euler(pose.Tilt) *
            Vector3.Scale(localGrabPoint, restScale * pose.Scale);

        private void StopFollowing()
        {
            if (dragMotion == null)
                return;
            StopCoroutine(dragMotion);
            dragMotion = null;
        }

        internal void DealFrom(RectTransform shoe, Action onFinished = null)
        {
            ApplyPose(new Pose(GetLocalCenter(shoe), new Vector3(0f, 0f, flightRoll), shoeScale));
            Animate(restPose, dealTime, flightEase, flightArc, true, onFinished);
        }

        internal void TransferTo(Vector3 worldPosition, bool intoShoe, Action onFinished, float? duration = null)
        {
            // карта должна заходить в шуз ровно даже после наклона при драге
            if (intoShoe)
                ApplyPose(new Pose(currentPose.Position, Vector3.zero, currentPose.Scale));
            var destination = new Pose(GetPositionOnCardPlane(worldPosition), Vector3.zero, intoShoe ? shoeScale : 1f);
            Animate(destination, duration ?? transferTime, flightEase, flightArc, true, onFinished);
        }

        internal bool IsPreviewing { get; private set; }

        internal void PreviewSlot(Vector3 worldPosition, bool displaced)
        {
            IsPreviewing = displaced;
            Vector3 position = displaced ? GetPositionOnCardPlane(worldPosition) : restPose.Position;
            Animate(new Pose(position, Vector3.zero, 1f), returnTime, returnEase);
        }

        internal void MoveToRowPosition(Vector2 anchoredPosition)
        {
            // при переносе в другой слот карта не должна прыгнуть
            Vector3 worldPosition = visualRoot.position;
            visualParent.anchoredPosition = anchoredPosition;
            ReturnFrom(worldPosition);
        }

        internal void MoveToSlot(RectTransform slot)
        {
            Vector3 worldPosition = visualRoot.position;
            visualParent.SetParent(slot, false);
            visualParent.anchoredPosition = Vector2.zero;
            if (isActiveAndEnabled)
                ReturnFrom(worldPosition);
        }

        private void ReturnFrom(Vector3 worldPosition)
        {
            ApplyPose(new Pose(GetPositionOnCardPlane(worldPosition), currentPose.Tilt, currentPose.Scale));
            Animate(restPose, returnTime, returnEase);
        }

        internal void ResetPose()
        {
            IsPreviewing = false;
            StopFollowing();
            if (tween == null)
                return;
            if (tween.IsActive())
                tween.Pause();
            animationCompleted = null;
            isFlying = false;
            isPlayingPress = false;
            hasPendingRelease = false;
            ApplyPose(restPose);
        }

        private void Animate(Pose destination, float durationSeconds, Ease easing, float height = 0f,
            bool isFlight = false, Action onComplete = null)
        {
            StopFollowing();
            if (tween.IsActive())
                tween.Pause();
            else
                CreateTween();
            startPose = currentPose;
            targetPose = destination;
            animationArcHeight = height;
            animationEase = easing;
            isFlying = isFlight;
            isPlayingPress = false;
            hasPendingRelease = false;
            animationCompleted = onComplete;
            if (durationSeconds <= 0f)
            {
                FinishAnimation();
                return;
            }

            tween.timeScale = 1f / durationSeconds;
            tween.Restart();
        }

        private static float GetInitialProgress() => 0f;

        private void ApplyTweenProgress(float progress)
        {
            float easedProgress = DOVirtual.EasedValue(0f, 1f, progress, animationEase);
            Vector3 position = Vector3.LerpUnclamped(startPose.Position, targetPose.Position, easedProgress);
            if (animationArcHeight != 0f)
                position.y += Mathf.Sin(Mathf.PI * progress) * animationArcHeight;
            Vector3 tilt = Vector3.LerpUnclamped(startPose.Tilt, targetPose.Tilt, easedProgress);
            float scale = Mathf.LerpUnclamped(startPose.Scale, targetPose.Scale, easedProgress);
            ApplyPose(new Pose(position, tilt, scale));
        }

        private void ApplyPose(Pose pose)
        {
            currentPose = pose;
            visualRoot.localPosition = pose.Position;
            visualRoot.localRotation = restRotation * Quaternion.Euler(pose.Tilt);
            visualRoot.localScale = restScale * pose.Scale;
        }

        private void FinishAnimation()
        {
            ApplyPose(targetPose);
            isFlying = false;
            Action onFinished = animationCompleted;
            // колбэк может сразу начать следующее движение
            animationCompleted = null;
            onFinished?.Invoke();
        }

        private void FinishPress()
        {
            isPlayingPress = false;
            if (hasPendingRelease)
                Animate(pendingReleasePose, releaseTime, releaseEase);
        }

        private Pose CalculateRestPose(bool hovering, bool focused, Vector2 pointer)
        {
            if (hovering)
                return new Pose(restPose.Position + Vector3.up * hoverLift, Tilt(pointer, hoverTilt), hoverScale);
            if (focused)
                return new Pose(restPose.Position + Vector3.up * focusLift, Vector3.zero, focusScale);
            return restPose;
        }

        private Vector3 GetLocalCenter(RectTransform rect) =>
            GetPositionOnCardPlane(rect.TransformPoint(rect.rect.center));

        private Vector3 GetPositionOnCardPlane(Vector3 worldPosition)
        {
            // позицию берем из интерфейса а глубину оставляем на плоскости карты
            Vector3 localPosition = visualParent.InverseTransformPoint(worldPosition);
            localPosition.z = restPose.Position.z;
            return localPosition;
        }

        private bool TryGetLocalPointer(Vector2 screenPosition, Camera camera, out Vector3 point)
        {
            bool found = RectTransformUtility.ScreenPointToLocalPointInRectangle(visualParent, screenPosition, camera,
                out Vector2 local);
            point = new Vector3(local.x, local.y, restPose.Position.z);
            return found;
        }

        private Vector3 Tilt(Vector2 pointer, Vector2 strength) =>
            new Vector3(-RemoveTiltDeadZone(pointer.y) * strength.x, RemoveTiltDeadZone(pointer.x) * strength.y, 0f);

        private float RemoveTiltDeadZone(float value)
        {
            float activeMagnitude = Mathf.Max(0f, Mathf.Abs(value) - tiltDeadZone);
            return Mathf.Sign(value) * activeMagnitude / (1f - tiltDeadZone);
        }

        private void OnDestroy() => tween?.Kill();
    }
}
