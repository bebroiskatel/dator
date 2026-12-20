using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Visuals.Cards
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CardTransform), typeof(BoxCollider2D))]
    public sealed class ShoeCardFeedback : MonoBehaviour, IPointerEnterHandler, IPointerMoveHandler,
        IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        [SerializeField] private RectTransform artwork;

        [SerializeField, Min(0f)] private float avoidDistance = 21f;
        [SerializeField, Min(0.01f)] private float proximity = 48f;
        [SerializeField, Min(0.001f)] private float glideTime = 0.075f;

        [SerializeField, Min(0f)] private float pullDistance = 26f;
        [SerializeField, Min(0.01f)] private float pullRadius = 160f;
        [SerializeField, Min(0f)] private float growthPercent = 9f;
        [SerializeField, Min(0.001f)] private float pullTime = 0.065f;
        [SerializeField, Min(0.001f)] private float scaleTime = 0.09f;

        internal RectTransform DraggedVisual { private get; set; }
        private Vector3 homeScale;
        private float growth;
        private float growthVelocity;

        internal Camera TableCamera { private get; set; }
        private Vector2 avoidOffset;
        private Vector2 glideVelocity;

        [SerializeField] private Vector2 recoil = new(-6f, -2f);
        [SerializeField] private float recoilRoll = 3f;
        [SerializeField, Min(0.01f)] private float recoilDuration = 0.13f;
        [SerializeField] private AnimationCurve recoilCurve = new(
            new Keyframe(0f, 0f), new Keyframe(0.18f, 1f),
            new Keyframe(0.55f, -0.25f), new Keyframe(1f, 0f));

        private CardTransform motion;
        private RectTransform hitRect;
        private Tween recoilTween;
        private Vector2 home;
        private Quaternion artworkRotation;
        private float displayedRecoil;
        private float recoilBaseline;
        private bool hovered;
        private Vector2 pointer;
        private int? pressOwner;

        private void Awake()
        {
            hitRect = (RectTransform)transform;
            motion = GetComponent<CardTransform>();
            motion.Initialize();
            home = artwork.anchoredPosition;
            homeScale = artwork.localScale;
            artworkRotation = artwork.localRotation;
            recoilTween = DOTween.To(InitialProgress, RenderRecoil, 1f, 1f).SetEase(Ease.Linear)
                .SetUpdate(true).SetAutoKill(false).Pause();
            recoilTween.ForceInit();
        }

        // шуз отодвигается только картинкой чтобы зона сброса оставалась на месте
        private void Update()
        {
            Mouse device = Mouse.current;
            Vector2 target = Vector2.zero;
            float targetGrowth = 0f;
            float response = glideTime;
            if (DraggedVisual != null)
            {
                // шуз тянется к карте даже когда ее держат за угол
                Vector2 local = hitRect.InverseTransformPoint(DraggedVisual.position);
                float strength = ProximityAt(local, pullRadius);
                target = Vector2.ClampMagnitude(local - hitRect.rect.center, pullDistance) * strength;
                targetGrowth = growthPercent * 0.01f * strength;
                response = pullTime;
            }
            else if (device != null && TerminalCrt.TryScreenToScenePoint(device.position.ReadValue(), out Vector2 point))
                target = GetAvoidance(point);

            if (target == avoidOffset && glideVelocity == Vector2.zero &&
                growth == targetGrowth && growthVelocity == 0f)
                return;

            float delta = BattleTime.DeltaTime;
            if (delta <= 0f)
                return;
            avoidOffset = Vector2.SmoothDamp(avoidOffset, target, ref glideVelocity, response, Mathf.Infinity, delta);
            if ((avoidOffset - target).sqrMagnitude < 0.00000001f && glideVelocity.sqrMagnitude < 0.00000001f)
            {
                avoidOffset = target;
                glideVelocity = Vector2.zero;
            }
            growth = Mathf.SmoothDamp(growth, targetGrowth, ref growthVelocity, scaleTime, Mathf.Infinity, delta);
            if (Mathf.Abs(growth - targetGrowth) < 0.00001f && Mathf.Abs(growthVelocity) < 0.0001f)
            {
                growth = targetGrowth;
                growthVelocity = 0f;
            }
            artwork.localScale = homeScale * (1f + growth);
            artwork.anchoredPosition = home + avoidOffset + recoil * displayedRecoil;
        }

        private Vector2 GetAvoidance(Vector2 point)
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(hitRect, point, TableCamera, out Vector2 local))
                return Vector2.zero;
            Vector2 away = hitRect.rect.center - local;
            return Vector2.ClampMagnitude(away / (hitRect.rect.width * 0.25f), 1f) *
                   (ProximityAt(local, proximity) * avoidDistance);
        }

        private float ProximityAt(Vector2 local, float radius)
        {
            Rect bounds = hitRect.rect;
            Vector2 nearest = new(Mathf.Clamp(local.x, bounds.xMin, bounds.xMax),
                Mathf.Clamp(local.y, bounds.yMin, bounds.yMax));
            return 1f - Mathf.SmoothStep(0f, 1f, (local - nearest).magnitude / radius);
        }

        internal void Eject()
        {
            if (!isActiveAndEnabled)
                return;
            recoilBaseline = displayedRecoil;
            recoilTween.timeScale = 1f / recoilDuration;
            recoilTween.Restart();
        }

        private static float InitialProgress() => 0f;

        private void RenderRecoil(float progress)
        {
            float pulse = progress is > 0f and < 1f ? recoilCurve.Evaluate(progress) : 0f;
            float amount = Mathf.Lerp(recoilBaseline, pulse, Mathf.Clamp01(progress * 5f));
            displayedRecoil = amount;
            artwork.anchoredPosition = home + avoidOffset + recoil * amount;
            artwork.localRotation = artworkRotation * Quaternion.Euler(0f, 0f, recoilRoll * amount);
        }

        public void OnPointerEnter(PointerEventData pointerEvent)
        {
            hovered = true;
            OnPointerMove(pointerEvent);
        }

        public void OnPointerMove(PointerEventData pointerEvent)
        {
            if (!hovered || pressOwner.HasValue)
                return;
            ReadPointer(pointerEvent, pointerEvent.enterEventCamera);
            motion.Rest(true, false, pointer);
        }

        public void OnPointerExit(PointerEventData pointerEvent)
        {
            hovered = false;
            if (!pressOwner.HasValue)
                motion.Rest(false, false, pointer);
        }

        public void OnPointerDown(PointerEventData pointerEvent)
        {
            if (pointerEvent.button != PointerEventData.InputButton.Left || pressOwner.HasValue)
                return;
            pressOwner = pointerEvent.pointerId;
            ReadPointer(pointerEvent, pointerEvent.pressEventCamera);
            motion.Press(pointer, keepHorizontalPosition: false);
        }

        public void OnPointerUp(PointerEventData pointerEvent)
        {
            if (pointerEvent.button != PointerEventData.InputButton.Left || pressOwner != pointerEvent.pointerId)
                return;
            pressOwner = null;
            ReadPointer(pointerEvent, pointerEvent.pressEventCamera);
            motion.Release(hovered, false, pointer);
        }

        private void ReadPointer(PointerEventData pointerEvent, Camera camera)
        {
            Vector2 point = TerminalCrt.ScreenToScenePoint(pointerEvent.position);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(hitRect, point, camera, out Vector2 local);
            Vector2 halfSize = hitRect.rect.size * 0.5f;
            pointer = new Vector2(Mathf.Clamp(local.x / halfSize.x, -1f, 1f),
                Mathf.Clamp(local.y / halfSize.y, -1f, 1f));
        }

        private void OnDisable()
        {
            pressOwner = null;
            hovered = false;
            avoidOffset = glideVelocity = Vector2.zero;
            growth = growthVelocity = 0f;
            artwork.localScale = homeScale;
            recoilTween.Pause();
            motion.ResetPose();
            RenderRecoil(1f);
        }

        private void OnDestroy() => recoilTween.Kill();
    }
}
