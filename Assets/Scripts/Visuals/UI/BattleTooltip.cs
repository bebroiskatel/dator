using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Visuals.Cards;

namespace Visuals.UI
{
    internal sealed class BattleTooltip
    {
        [System.Serializable]
        internal sealed class Appearance
        {
            [SerializeField, Min(0f)] private float showDelay = 0.35f;
            internal float ShowDelay => showDelay;
            [SerializeField, Min(0f)] private float screenMargin = 12f;
            internal float ScreenMargin => screenMargin;
            [SerializeField, Min(0f)] private float targetGap = 10f;
            internal float TargetGap => targetGap;
            [SerializeField, Min(0f)] private float padding = 14f;
            internal float Padding => padding;
            [SerializeField, Min(1f)] private float maximumWidth = 320f;
            internal float MaximumWidth => maximumWidth;
            [SerializeField, Min(1f)] private float fontSize = 24f;
            internal float FontSize => fontSize;
            [SerializeField, Min(0.01f)] private float borderScale = 0.5f;
            internal float BorderScale => borderScale;
            [SerializeField] private Color textColor = new Color32(255, 232, 198, 255);
            internal Color TextColor => textColor;
            [SerializeField] private Color panelColor = Color.white;
            internal Color PanelColor => panelColor;
            [SerializeField] private TextAlignmentOptions alignment = TextAlignmentOptions.Center;
            internal TextAlignmentOptions Alignment => alignment;
        }

        private readonly Appearance _style;
        private readonly RectTransform _canvasRect;
        private readonly Camera _overlayCamera;
        private readonly RectTransform _panel;
        private readonly TMP_Text _label;
        private readonly Vector3[] _worldCorners = new Vector3[4];
        private CardView _anchoredCard;
        private Object _pendingTarget;
        private int _pendingRevision;
        private double _showAt;
        private float _measuredWidth;
        private float _measuredHeight;

        internal BattleTooltip(Canvas canvas, TMP_Text label, Sprite panelArtwork, Appearance style)
        {
            _style = style;
            _canvasRect = (RectTransform)canvas.transform;
            _overlayCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            _label = label;

            var panelObject = new GameObject("BattleTooltip", typeof(RectTransform), typeof(Image))
            {
                layer = canvas.gameObject.layer
            };
            _panel = (RectTransform)panelObject.transform;
            _panel.SetParent(_canvasRect, false);
            var background = panelObject.GetComponent<Image>();
            background.sprite = panelArtwork;
            background.type = Image.Type.Sliced;
            background.pixelsPerUnitMultiplier = style.BorderScale;
            background.color = style.PanelColor;
            background.raycastTarget = false;

            var labelRect = label.rectTransform;
            labelRect.SetParent(_panel, false);
            labelRect.localRotation = Quaternion.identity;
            labelRect.localScale = Vector3.one;
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.one * style.Padding;
            labelRect.offsetMax = -Vector2.one * style.Padding;
            label.fontSize = style.FontSize;
            label.color = style.TextColor;
            label.enableAutoSizing = false;
            label.alignment = style.Alignment;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.margin = Vector4.zero;
            label.raycastTarget = false;
            Hide();
        }

        internal void Show(string text, RectTransform target, Camera targetCamera)
        {
            if (!IsReadyToShow(target, 0))
                return;

            _anchoredCard = null;
            target.GetWorldCorners(_worldCorners);
            Show(text, targetCamera);
        }

        internal void Show(string text, CardView target, Camera targetCamera)
        {
            if (!IsReadyToShow(target, target.TooltipRevision))
                return;

            // подсказка держится за исходную точку чтобы не качаться вместе с картой
            if (_anchoredCard != target)
            {
                target.GetSpriteWorldCorners(_worldCorners);
                _anchoredCard = target;
            }
            Show(text, targetCamera);
        }

        private bool IsReadyToShow(Object target, int revision)
        {
            var now = BattleTime.Now;
            if (_pendingTarget != target || _pendingRevision != revision)
            {
                _pendingTarget = target;
                _pendingRevision = revision;
                _showAt = now + _style.ShowDelay;
                HidePanel();
            }

            return now >= _showAt;
        }

        internal void Hide()
        {
            _pendingTarget = null;
            HidePanel();
        }

        private void HidePanel()
        {
            _anchoredCard = null;
            // оверлей может выгрузиться раньше hud
            if (_panel && _panel.gameObject.activeSelf)
                _panel.gameObject.SetActive(false);
        }

        private void Show(string text, Camera targetCamera)
        {
            var canvasBounds = _canvasRect.rect;
            var screenMargin = _style.ScreenMargin;
            var padding = _style.Padding;
            var bounds = Rect.MinMaxRect(canvasBounds.xMin + screenMargin, canvasBounds.yMin + screenMargin,
                canvasBounds.xMax - screenMargin, canvasBounds.yMax - screenMargin);
            var width = Mathf.Min(_style.MaximumWidth, bounds.width);
            if (width <= 2f * padding || bounds.height <= 2f * padding)
            {
                Hide();
                return;
            }

            if (_label.text != text || _measuredWidth != width || _measuredHeight != bounds.height)
            {
                _label.text = text;
                var preferred = _label.GetPreferredValues(text, width - 2f * padding, float.PositiveInfinity);
                _panel.sizeDelta = new Vector2(
                    Mathf.Min(width, Mathf.Ceil(preferred.x) + 2f * padding),
                    Mathf.Min(bounds.height, Mathf.Ceil(preferred.y) + 2f * padding));
                _measuredWidth = width;
                _measuredHeight = bounds.height;
            }

            Vector3 position = CalculatePosition(bounds, ProjectTarget(targetCamera), _panel.sizeDelta, _style.TargetGap);
            if (_panel.localPosition != position)
                _panel.localPosition = position;
            if (!_panel.gameObject.activeSelf)
                _panel.gameObject.SetActive(true);
        }

        private Rect ProjectTarget(Camera targetCamera)
        {
            var min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            var max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            foreach (var corner in _worldCorners)
            {
                var screenPoint = RectTransformUtility.WorldToScreenPoint(targetCamera, corner);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, screenPoint, _overlayCamera, out var localPoint);
                min = Vector2.Min(min, localPoint);
                max = Vector2.Max(max, localPoint);
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        internal static Vector2 CalculatePosition(Rect bounds, Rect target, Vector2 size, float targetGap = 10f)
        {
            var halfSize = size * 0.5f;
            var center = target.center;
            var above = target.yMax + targetGap + halfSize.y;
            var below = target.yMin - targetGap - halfSize.y;
            var right = target.xMax + targetGap + halfSize.x;
            var left = target.xMin - targetGap - halfSize.x;

            // ищем свободную сторону чтобы подсказка не закрывала цель у края экрана
            if (above <= bounds.yMax - halfSize.y)
                center.y = above;
            else if (below >= bounds.yMin + halfSize.y)
                center.y = below;
            else if (right <= bounds.xMax - halfSize.x)
                center.x = right;
            else if (left >= bounds.xMin + halfSize.x)
                center.x = left;
            else
                center.y = bounds.yMax - target.yMax >= target.yMin - bounds.yMin ? above : below;

            return new Vector2(
                Mathf.Clamp(center.x, bounds.xMin + halfSize.x, bounds.xMax - halfSize.x),
                Mathf.Clamp(center.y, bounds.yMin + halfSize.y, bounds.yMax - halfSize.y));
        }
    }
}
