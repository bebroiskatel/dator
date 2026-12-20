using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Visuals.UI
{
    [Serializable]
    internal sealed class ClockWheelSpin
    {
        [SerializeField] private WheelSound spinSound = new();
        [SerializeField] private GameAudio audioOutput;
        [SerializeField] private BattleTableMotion tableMotion;
        [SerializeField, Min(0f)] private float centerStartSpeed = 300f;
        [SerializeField, Min(0.01f)] private float centerSpeedRange = 550f;
        [SerializeField, Min(1f)] private float centerScale = 1.85f;
        [SerializeField, Min(0.001f)] private float centerTime = 0.22f;
        [SerializeField, Min(0.001f)] private float returnTime = 0.32f;
        [SerializeField] private int spinSortingOrder = 150;
        [SerializeField] private bool clickToStop = true;
        [SerializeField, Min(0f)] private float wheelDragResponse = 0.72f;
        [SerializeField, Min(0.01f)] private float wheelFriction = 4.5f;

        private MonoBehaviour _owner;
        private Func<bool> _canSpin;
        private RectTransform _frame;
        private RectTransform _clockFace;
        private ClockWheelView _view;
        private int? _clockDragPointer;
        private Vector2 _lastWheelPoint;
        private float _focus;
        private float _focusVelocity;
        private float _spinDirection;
        private float _wheelVelocity;
        private Coroutine _wheelMotion;

        internal void Initialize(MonoBehaviour owner, RectTransform frame, RectTransform canvasBounds,
            RectTransform clockFace, Func<bool> canSpin)
        {
            _owner = owner;
            _frame = frame;
            _clockFace = clockFace;
            _canSpin = canSpin;
            _view = new ClockWheelView(frame, canvasBounds, clockFace);
        }

        internal void Enable() => spinSound.Initialize(audioOutput);
        internal void Dispose() => spinSound.Dispose();

        internal void Interrupt()
        {
            _clockDragPointer = null;
            StopWheelMotion();
            spinSound.FadeOut();
        }

        internal void Suspend()
        {
            _clockDragPointer = null;
            StopWheelMotion();
            spinSound.Silence();
        }

        internal void OnBeginDrag(PointerEventData eventData)
        {
            if (BattleTime.IsPaused || _clockDragPointer.HasValue || !_canSpin() ||
                eventData.button != PointerEventData.InputButton.Left ||
                !TerminalCrt.TryScreenToScenePoint(eventData.pressPosition, out Vector2 pressPoint) ||
                !RectTransformUtility.RectangleContainsScreenPoint(_clockFace, pressPoint, eventData.pressEventCamera))
                return;

            _lastWheelPoint = eventData.pressPosition;
            _clockDragPointer = eventData.pointerId;
            _spinDirection = 0f;
            OnDrag(eventData);
        }

        internal void OnDrag(PointerEventData eventData)
        {
            if (BattleTime.IsPaused || _clockDragPointer != eventData.pointerId || !_canSpin() ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(_frame,
                    TerminalCrt.ScreenToScenePoint(eventData.position), eventData.pressEventCamera, out Vector2 point))
                return;

            // обе точки читаем в одном повороте чтобы экран сам не разгонял колесо
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_frame,
                    TerminalCrt.ScreenToScenePoint(_lastWheelPoint), eventData.pressEventCamera, out Vector2 previous))
                return;
            var delta = point - previous;
            var radius = previous - (Vector2)_clockFace.localPosition;
            _lastWheelPoint = eventData.position;
            var travel = delta.magnitude;
            if (travel <= 0f)
                return;

            // прямой рывок тоже должен давать толчок колесу
            var tangent = radius.x * delta.y - radius.y * delta.x;
            if (Mathf.Abs(tangent) > radius.magnitude * travel * 0.15f)
                _spinDirection = Mathf.Sign(tangent);
            else if (_spinDirection == 0f)
                _spinDirection = Mathf.Sign(Mathf.Abs(delta.x) > Mathf.Abs(delta.y) ? -delta.x : delta.y);

            var turn = _spinDirection * travel * Mathf.Rad2Deg * wheelDragResponse / (_clockFace.rect.width * 0.5f);
            // колесо докручивается даже если мышь не двигается
            _wheelVelocity += turn * wheelFriction;
            if (_wheelMotion == null && Mathf.Abs(_wheelVelocity) > 1f)
                _wheelMotion = _owner.StartCoroutine(CoastWheel());
        }

        internal void OnEndDrag(PointerEventData eventData)
        {
            if (_clockDragPointer == eventData.pointerId)
                _clockDragPointer = null;
        }

        internal void OnPointerClick(PointerEventData eventData)
        {
            if (!BattleTime.IsPaused && clickToStop && _canSpin() && !eventData.dragging &&
                eventData.button == PointerEventData.InputButton.Left &&
                RectTransformUtility.RectangleContainsScreenPoint(_clockFace,
                    TerminalCrt.ScreenToScenePoint(eventData.position), eventData.pressEventCamera))
                _wheelVelocity = 0f;
        }

        private IEnumerator CoastWheel()
        {
            while (_canSpin())
            {
                yield return null;
                var delta = BattleTime.DeltaTime;
                if (delta <= 0f)
                    continue;

                var speed = Mathf.Abs(_wheelVelocity);
                var retainedSpeed = Mathf.Exp(-wheelFriction * delta);
                if (speed > 1f)
                    RotateWheel(_wheelVelocity * (1f - retainedSpeed) / wheelFriction);
                _wheelVelocity = speed > 1f ? _wheelVelocity * retainedSpeed : 0f;
                var size = spinSound.Step(speed, delta);
                var settled = tableMotion.StepWheel(_wheelVelocity, delta);
                var target = Mathf.SmoothStep(0f, 1f, (speed - centerStartSpeed) / centerSpeedRange);
                _focus = Mathf.SmoothDamp(_focus, target, ref _focusVelocity,
                    target > _focus ? centerTime : returnTime, Mathf.Infinity, delta);
                if (_wheelVelocity == 0f && _focus < 0.0001f && size < 0.0001f && settled)
                    break;
                _view.Apply(_focus, size, centerScale, spinSortingOrder);
            }

            ResetSpin();
            spinSound.FadeOut();
        }

        private void ResetSpin()
        {
            _wheelMotion = null;
            _wheelVelocity = _focus = _focusVelocity = 0f;
            tableMotion.ResetWheel();
            _view.Apply(0f, 0f, centerScale, spinSortingOrder);
        }

        private void StopWheelMotion()
        {
            if (_wheelMotion != null)
                _owner.StopCoroutine(_wheelMotion);
            ResetSpin();
        }

        private void RotateWheel(float degrees)
        {
            _clockFace.localRotation = Quaternion.Euler(0f, 0f, _clockFace.localEulerAngles.z + degrees);
        }
    }
}
