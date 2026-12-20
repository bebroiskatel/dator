using Data;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Visuals.Cards
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform), typeof(CardView), typeof(CardTransform))]
    public sealed class CardInteraction : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerMoveHandler, IPointerDownHandler, IPointerUpHandler,
        IBeginDragHandler, IDragHandler, IEndDragHandler, ISelectHandler, IDeselectHandler
    {
        private BattleCardDrag _drag;
        private BattleAudio _sounds;
        private BoxCollider2D _pointerCollider;
        private Vector2 _fullHitSize;
        private Vector2 _fullHitOffset;
        private bool _inputEnabled;
        internal bool CanPickCombatCard { get; private set; }
        private bool _isInDraftRow;
        private bool _isHovered;
        private bool _isFocused;
        private bool _isDraggingInDraft;
        private int? _pressedPointerId;
        private int? _draggingPointerId;
        private Vector2 _pointerOnCard;

        internal RectTransform Rect => (RectTransform)transform;
        private bool IsInReorderRow => _isInDraftRow || Sleeve != null;
        internal bool CanPickRowCard => _inputEnabled && IsInReorderRow && isActiveAndEnabled;
        internal PlayedCardSleeve Sleeve { get; set; }
        internal CardView View { get; private set; }
        internal CardTransform Motion { get; private set; }

        internal void Initialize(CardColorRules cardColors, BattleCardDrag drag, BattleAudio sounds)
        {
            _drag = drag;
            _sounds = sounds;
            View = GetComponent<CardView>();
            Motion = GetComponent<CardTransform>();
            _pointerCollider = GetComponent<BoxCollider2D>();
            GetComponent<Rigidbody2D>().simulated = false;
            _fullHitSize = _pointerCollider.size;
            _fullHitOffset = _pointerCollider.offset;
            View.Initialize(cardColors);
            Motion.Initialize();
            SetInputEnabled(false);
        }

        internal void SetInputEnabled(bool enabled, bool canHover = false)
        {
            _inputEnabled = enabled;
            CanPickCombatCard = (enabled || canHover) && !IsInReorderRow;
        }

        internal bool TryHitSlot(Ray ray, float clipDistance, out float distance)
        {
            var toLocal = Rect.worldToLocalMatrix;
            var origin = toLocal.MultiplyPoint3x4(ray.origin);
            var direction = toLocal.MultiplyVector(ray.direction);
            distance = 0f;
            if (Mathf.Approximately(direction.z, 0f))
                return false;

            distance = -origin.z / direction.z;
            Vector2 point = origin + direction * distance;
            var offset = point - _fullHitOffset;
            return distance >= 0f && distance <= clipDistance &&
                   Mathf.Abs(offset.x) <= _fullHitSize.x * 0.5f && Mathf.Abs(offset.y) <= _fullHitSize.y * 0.5f;
        }

        internal void SetDraftMode(bool enabled)
        {
            _isInDraftRow = enabled;
            CanPickCombatCard = false;
            _isFocused = false;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (_inputEnabled && !_isHovered && !_draggingPointerId.HasValue)
                _sounds.Point();
            _isHovered = true;
            OnPointerMove(eventData);
        }

        public void OnPointerMove(PointerEventData eventData)
        {
            if (!_inputEnabled || !_isHovered || _draggingPointerId.HasValue)
                return;

            _pointerOnCard = GetNormalizedPointer(TerminalCrt.ScreenToScenePoint(eventData.position), eventData.enterEventCamera);
            RefreshRestPose();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _isHovered = false;
            RefreshRestPose();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (BattleTime.IsPaused || !_inputEnabled || _pressedPointerId.HasValue || _draggingPointerId.HasValue ||
                eventData.button != PointerEventData.InputButton.Left)
                return;
            
            var scenePoint = TerminalCrt.ScreenToScenePoint(eventData.position);
            if (!Motion.TryCaptureGrabPoint(scenePoint, eventData.pressEventCamera))
                return;

            _pressedPointerId = eventData.pointerId;
            _pointerOnCard = GetNormalizedPointer(scenePoint, eventData.pressEventCamera);
            _isFocused = false;
            Motion.Press(_pointerOnCard, keepHorizontalPosition: IsInReorderRow);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (_pressedPointerId != eventData.pointerId || eventData.button != PointerEventData.InputButton.Left)
                return;
            
            if (!eventData.dragging && !_draggingPointerId.HasValue)
            {
                var threshold = eventData.useDragThreshold ? EventSystem.current.pixelDragThreshold : 0f;
                var travel = (eventData.position - eventData.pressPosition).sqrMagnitude;
                if (travel > 0f && travel >= threshold * threshold)
                {
                    OnBeginDrag(eventData);
                    if (_draggingPointerId == eventData.pointerId)
                    {
                        OnEndDrag(eventData);
                        return;
                    }
                }
            }

            _pressedPointerId = null;
            if (_inputEnabled && !_draggingPointerId.HasValue)
            {
                if (!BattleTime.IsPaused && _isHovered && !eventData.dragging)
                    _sounds.FlickCard();

                Motion.Release(_isHovered, _isFocused, _pointerOnCard);
            }
        }

        public void OnSelect(BaseEventData eventData)
        {
            _isFocused = !IsInReorderRow;
            RefreshRestPose();
        }

        public void OnDeselect(BaseEventData eventData)
        {
            _isFocused = false;
            RefreshRestPose();
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (BattleTime.IsPaused || !_inputEnabled || _pressedPointerId != eventData.pointerId ||
                eventData.button != PointerEventData.InputButton.Left)
                return;

            var started = Sleeve != null
                ? Sleeve.TryBeginDrag(this)
                : _drag.TryBeginCardDrag(this, out _isDraggingInDraft);
            if (!started)
                return;

            _draggingPointerId = eventData.pointerId;
            Motion.BeginFollow();
            OnDrag(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (BattleTime.IsPaused || _draggingPointerId != eventData.pointerId)
                return;

            var scenePoint = TerminalCrt.ScreenToScenePoint(eventData.position);
            Motion.FollowPointer(scenePoint, eventData.pressEventCamera);
            if (Sleeve != null)
                Sleeve.PreviewDrag(scenePoint, eventData.pressEventCamera);
            else if (_isDraggingInDraft)
                _drag.PreviewDraftDrag(scenePoint, eventData.pressEventCamera);
            else
                _drag.UpdateDropPreview(scenePoint, eventData.pressEventCamera);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (_draggingPointerId != eventData.pointerId)
                return;

            if (BattleTime.IsPaused)
            {
                CancelPointerDrag();
                Motion.ResetPose();
                return;
            }

            _draggingPointerId = null;
            _pressedPointerId = null;
            var screenPosition = TerminalCrt.ScreenToScenePoint(eventData.position);
            Camera eventCamera = eventData.pressEventCamera;

            if (Sleeve != null)
            {
                Sleeve.EndDrag(screenPosition, eventCamera);
                return;
            }

            if (_isDraggingInDraft)
            {
                _isDraggingInDraft = false;
                _drag.FinishDraftDrag(screenPosition, eventCamera);
                return;
            }

            if (!_drag.Drop(this, screenPosition, eventCamera))
                ReturnToSlot(screenPosition, eventCamera);
        }

        private void ReturnToSlot(Vector2 screenPosition, Camera eventCamera)
        {
            _isHovered = RectTransformUtility.RectangleContainsScreenPoint(Rect, screenPosition, eventCamera);
            _pointerOnCard = GetNormalizedPointer(screenPosition, eventCamera);
            Motion.Rest(_isHovered, _isFocused, _pointerOnCard, returning: true);
        }

        private void RefreshRestPose()
        {
            if (_inputEnabled && !Motion.IsPreviewing && !_pressedPointerId.HasValue && !_draggingPointerId.HasValue)
                Motion.Rest(_isHovered, _isFocused, _pointerOnCard);
        }

        private Vector2 GetNormalizedPointer(Vector2 screenPosition, Camera eventCamera)
        {
            var pointerPlane = Rect;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(pointerPlane, screenPosition, eventCamera,
                out Vector2 localPosition))
                return Vector2.zero;

            var offsetFromCenter = localPosition - _fullHitOffset;
            var halfWidth = Mathf.Max(1f, _fullHitSize.x * 0.5f);
            var halfHeight = Mathf.Max(1f, _fullHitSize.y * 0.5f);
            var horizontal = Mathf.Clamp(offsetFromCenter.x / halfWidth, -1f, 1f);
            var vertical = Mathf.Clamp(offsetFromCenter.y / halfHeight, -1f, 1f);
            return new Vector2(horizontal, vertical);
        }

        private void CancelPointerDrag()
        {
            if (_draggingPointerId.HasValue && Sleeve != null)
                Sleeve.CancelDrag(this);
            else if (_isDraggingInDraft)
                _drag.CancelDraftDrag(this);
            else if (_draggingPointerId.HasValue)
                _drag.CancelCombatDrag(this);
            _isDraggingInDraft = false;
            _draggingPointerId = null;
            _pressedPointerId = null;
        }

        private void OnDisable()
        {
            CancelPointerDrag();
            _inputEnabled = false;
            _isHovered = false;
            _isFocused = false;
            CanPickCombatCard = false;
            Motion?.ResetPose();
        }
    }
}
