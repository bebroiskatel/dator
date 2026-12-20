using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Visuals.Cards;
using Visuals.UI;

namespace Visuals
{
    [DisallowMultipleComponent]
    public sealed class StickyDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        private enum LayerTiming
        {
            Inherit,
            Always,
            WhileDragging
        }

        private enum LayerPlacement
        {
            At,
            Above,
            Below
        }

        [SerializeField] private LayerTiming applyLayer = LayerTiming.Inherit;
        [SerializeField] private string sortingLayerName = "Cards";
        [SerializeField] private int orderInLayer;
        [SerializeField] private LayerPlacement placement = LayerPlacement.Above;

        private Canvas _uiLayer;
        private SortingGroup _spriteLayer;
        private int _originalLayer;
        private int _originalOrder;
        private bool _originalOverride;
        private bool _layerApplied;

        [SerializeField] private bool horizontal = true;
        [SerializeField] private bool vertical = true;
        [SerializeField, Min(0.01f)] private float maxStretch = 120f;
        [SerializeField, Min(0f)] private float sensitivity = 1f;
        [SerializeField, Min(0.1f)] private float resistance = 1f;

        [SerializeField, Min(0f)] private float followTime = 0.065f;
        [SerializeField] private float rollDegrees = 9f;
        [SerializeField, Min(0f)] private float growthPercent = 5f;

        [SerializeField, Min(0f)] private float returnTime = 0.32f;
        [SerializeField] private Ease returnEase = Ease.OutBack;
        [SerializeField] private bool unscaledTime = true;

        private Transform _body;
        private Transform _parent;
        private Camera _eventCamera;
        private bool _useGlass;
        private int? _owner;
        private Vector2 _press;
        private Vector2 _homeScreen;
        private Plane _dragPlane;
        private Vector3 _homePosition;
        private Quaternion _homeRotation;
        private Vector3 _homeScale;
        private Vector3 _startOffset;
        private Vector3 _targetOffset;
        private float _startRoll;
        private float _targetRoll;
        private float _roll;
        private float _startGrowth;
        private float _targetGrowth;
        private float _growth;
        private Tween _motion;
        private bool _moving;

        private void Awake()
        {
            _body = transform;
            _motion = DOTween.To(Zero, Apply, 1f, 1f).SetAutoKill(false).SetEase(Ease.Linear)
                .SetUpdate(unscaledTime).OnComplete(Finish).Pause();
            _motion.ForceInit();
        }

        private void OnEnable()
        {
            if (applyLayer == LayerTiming.Always)
                RaiseLayer();
        }

        private void RaiseLayer()
        {
            if (_layerApplied)
                return;

            var order = orderInLayer + (placement == LayerPlacement.Above ? 1 :
                placement == LayerPlacement.Below ? -1 : 0);
            if (_body is RectTransform && GetComponentInParent<Canvas>() is { } parentCanvas)
            {
                if (!TryGetComponent(out _uiLayer))
                {
                    _uiLayer = gameObject.AddComponent<Canvas>();
                    _uiLayer.worldCamera = parentCanvas.rootCanvas.worldCamera;
                }

                // свой рейкастер нужен чтобы клик по поднятому окну совпадал с crt
                if (!TryGetComponent<GraphicRaycaster>(out _))
                {
                    if (parentCanvas.rootCanvas.TryGetComponent<TerminalGraphicRaycaster>(out _))
                        gameObject.AddComponent<TerminalGraphicRaycaster>();
                    else
                        gameObject.AddComponent<GraphicRaycaster>();
                }

                _originalOverride = _uiLayer.overrideSorting;
                _originalLayer = _uiLayer.sortingLayerID;
                _originalOrder = _uiLayer.sortingOrder;
                _uiLayer.overrideSorting = true;
                _uiLayer.sortingLayerName = sortingLayerName;
                _uiLayer.sortingOrder = order;
            }
            else
            {
                if (!TryGetComponent(out _spriteLayer))
                {
                    _spriteLayer = gameObject.AddComponent<SortingGroup>();
                    _spriteLayer.enabled = false;
                }

                _originalOverride = _spriteLayer.enabled;
                _originalLayer = _spriteLayer.sortingLayerID;
                _originalOrder = _spriteLayer.sortingOrder;
                _spriteLayer.enabled = true;
                _spriteLayer.sortingLayerName = sortingLayerName;
                _spriteLayer.sortingOrder = order;
            }

            _layerApplied = true;
        }

        private void RestoreLayer()
        {
            if (!_layerApplied)
                return;
            if (_uiLayer)
            {
                _uiLayer.sortingLayerID = _originalLayer;
                _uiLayer.sortingOrder = _originalOrder;
                _uiLayer.overrideSorting = _originalOverride;
            }
            else if (_spriteLayer)
            {
                _spriteLayer.sortingLayerID = _originalLayer;
                _spriteLayer.sortingOrder = _originalOrder;
                _spriteLayer.enabled = _originalOverride;
            }

            _layerApplied = false;
        }

        private static float Zero() => 0f;

        public void OnBeginDrag(PointerEventData pointerEvent)
        {
            if (_owner.HasValue || pointerEvent.button != PointerEventData.InputButton.Left)
                return;


            if (applyLayer == LayerTiming.WhileDragging)
                RaiseLayer();
            _owner = pointerEvent.pointerId;
            _eventCamera = pointerEvent.pressEventCamera;
            _useGlass = pointerEvent.pointerPressRaycast.module is CardPhysicsRaycaster or TerminalGraphicRaycaster;
            _press = Map(pointerEvent.pressPosition);
            _motion.Pause();

            // чтобы повторный захват не сдвигал исходную позицию окна
            if (!_moving)
            {
                _parent = _body.parent;
                _homePosition = _body.localPosition;
                _homeRotation = _body.localRotation;
                _homeScale = _body.localScale;
            }

            _moving = true;
            var origin = _parent ? _parent.TransformPoint(_homePosition) : _homePosition;
            _homeScreen = RectTransformUtility.WorldToScreenPoint(_eventCamera, origin);
            _dragPlane = new Plane(_eventCamera ? _eventCamera.transform.forward : Vector3.forward, origin);
            OnDrag(pointerEvent);
        }

        public void OnDrag(PointerEventData pointerEvent)
        {
            if (_owner != pointerEvent.pointerId)
                return;

            var travel = Map(pointerEvent.position) - _press;
            if (!horizontal) travel.x = 0f;
            if (!vertical) travel.y = 0f;
            var distance = travel.magnitude;
            var fraction = 1f - Mathf.Pow(1f + distance * sensitivity * resistance / maxStretch, -1f / resistance);
            var pull = travel.normalized * fraction;
            var screen = _homeScreen + pull * maxStretch;
            Vector3 offset;
            if (_eventCamera)
            {
                Ray ray = _eventCamera.ScreenPointToRay(screen);
                if (!_dragPlane.Raycast(ray, out float depth))
                    return;
                var world = ray.GetPoint(depth);
                offset = (_parent ? _parent.InverseTransformPoint(world) : world) - _homePosition;
            }
            else
            {
                Vector3 delta = screen - _homeScreen;
                offset = _parent ? _parent.InverseTransformVector(delta) : delta;
            }

            Animate(offset, -pull.x * rollDegrees, fraction * growthPercent * 0.01f, followTime);
        }

        public void OnEndDrag(PointerEventData pointerEvent)
        {
            if (_owner != pointerEvent.pointerId)
                return;
            _owner = null;
            Animate(Vector3.zero, 0f, 0f, returnTime);
        }

        private Vector2 Map(Vector2 point) => _useGlass ? TerminalCrt.ScreenToScenePoint(point) : point;

        private void Animate(Vector3 offset, float angle, float scale, float duration)
        {
            _motion.Pause();
            _startOffset = _body.localPosition - _homePosition;
            _startRoll = _roll;
            _startGrowth = _growth;
            _targetOffset = offset;
            _targetRoll = angle;
            _targetGrowth = scale;
            if (duration <= 0f)
            {
                Apply(1f);
                Finish();
                return;
            }

            _motion.timeScale = 1f / duration;
            _motion.Restart();
        }

        private void Apply(float progress)
        {
            if (!_moving)
                return;
            var t = DOVirtual.EasedValue(0f, 1f, progress, _owner.HasValue ? Ease.OutQuad : returnEase);
            _roll = Mathf.LerpUnclamped(_startRoll, _targetRoll, t);
            _growth = Mathf.LerpUnclamped(_startGrowth, _targetGrowth, t);
            _body.localPosition = _homePosition + Vector3.LerpUnclamped(_startOffset, _targetOffset, t);
            _body.localRotation = _homeRotation * Quaternion.Euler(0f, 0f, _roll);
            _body.localScale = _homeScale * (1f + _growth);
        }

        private void Finish()
        {
            if (!_owner.HasValue)
                Restore();
        }

        private void Restore()
        {
            if (applyLayer != LayerTiming.Always)
                RestoreLayer();
            _moving = false;
            _roll = _growth = 0f;
            _body.localPosition = _homePosition;
            _body.localRotation = _homeRotation;
            _body.localScale = _homeScale;
        }

        private void OnDisable()
        {
            RestoreLayer();
            if (!_moving)
                return;
            _motion.Pause();
            _owner = null;
            Restore();
        }

        private void OnDestroy() => _motion.Kill();
    }
}