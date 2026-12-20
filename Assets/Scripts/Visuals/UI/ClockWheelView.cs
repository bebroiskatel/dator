using UnityEngine;

namespace Visuals.UI
{
    internal sealed class ClockWheelView
    {
        private readonly RectTransform _frame;
        private readonly RectTransform _canvasBounds;
        private readonly RectTransform _clockFace;
        private readonly Vector2 _clockHome;
        private readonly Vector3 _clockScale;
        private readonly int _clockSiblingIndex;
        private RectTransform _raisedClockLayer;

        internal ClockWheelView(RectTransform frame, RectTransform canvasBounds, RectTransform clockFace)
        {
            _frame = frame;
            _canvasBounds = canvasBounds;
            _clockFace = clockFace;
            _clockHome = clockFace.anchoredPosition;
            _clockScale = clockFace.localScale;
            _clockSiblingIndex = clockFace.GetSiblingIndex();
        }

        internal void Apply(float amount, float size, float centerScale, int sortingOrder)
        {
            SetClockLayer(amount > 0.001f, sortingOrder);
            Vector2 center = _frame.InverseTransformPoint(_canvasBounds.TransformPoint(_canvasBounds.rect.center));
            _clockFace.anchoredPosition = Vector2.Lerp(_clockHome, center, amount);
            _clockFace.localScale = _clockScale * Mathf.Lerp(1f, centerScale, size);
        }

        private void SetClockLayer(bool raised, int sortingOrder)
        {
            if (raised == (_clockFace.parent != _frame))
                return;

            if (raised)
            {
                if (!_raisedClockLayer)
                    CreateRaisedClockLayer(sortingOrder);
                _raisedClockLayer.gameObject.SetActive(true);
                _clockFace.SetParent(_raisedClockLayer, false);
            }
            else
            {
                // в покое часы возвращаются на общий canvas для батчинга
                _clockFace.SetParent(_frame, false);
                _clockFace.SetSiblingIndex(_clockSiblingIndex);
                _raisedClockLayer.gameObject.SetActive(false);
            }
        }

        private void CreateRaisedClockLayer(int sortingOrder)
        {
            var layer = new GameObject("RaisedClock", typeof(RectTransform), typeof(Canvas), typeof(TerminalGraphicRaycaster))
                { layer = _clockFace.gameObject.layer };
            _raisedClockLayer = (RectTransform)layer.transform;
            _raisedClockLayer.SetParent(_frame, false);
            _raisedClockLayer.pivot = _frame.pivot;
            _raisedClockLayer.anchorMin = Vector2.zero;
            _raisedClockLayer.anchorMax = Vector2.one;
            _raisedClockLayer.offsetMin = _raisedClockLayer.offsetMax = Vector2.zero;
            var canvas = layer.GetComponent<Canvas>();
            canvas.worldCamera = _canvasBounds.GetComponent<Canvas>().worldCamera;
            canvas.overrideSorting = true;
            canvas.sortingLayerName = "Cards";
            canvas.sortingOrder = sortingOrder;
        }
    }
}
