using System;
using System.Text;
using DG.Tweening;
using Logic;
using Logic.Model;
using UnityEngine;
using UnityEngine.UI;
using Visuals.UI;

namespace Visuals
{
    internal sealed class BattleDropPreview : IDisposable
    {
        [Serializable]
        internal sealed class Appearance
        {
            [SerializeField, Min(0f)] private float minimumAlpha = 0.34f;
            internal float MinimumAlpha => minimumAlpha;
            [SerializeField, Min(0f)] private float maximumAlpha = 0.54f;
            internal float MaximumAlpha => maximumAlpha;
            [SerializeField, Min(0.01f)] private float pulseDuration = 4f;
            internal float PulseDuration => pulseDuration;
            [SerializeField, Min(0f)] private float fadeDuration = 0.18f;
            internal float FadeDuration => fadeDuration;
        }

        private sealed class Zone
        {
            internal RectTransform Rect { get; }
            internal Image Highlight { get; }
            internal CanvasRenderer Renderer { get; }
            internal bool IsAllowed { get; set; }
            internal string Description { get; set; }
            internal CardActionPreview Outcome { get; set; }

            internal Zone(Image highlight)
            {
                Highlight = highlight;
                Rect = highlight.rectTransform;
                Renderer = highlight.canvasRenderer;
                highlight.raycastTarget = false;
                Color tint = highlight.color;
                tint.a = 1f;
                highlight.color = tint;
                Renderer.SetAlpha(0f);
            }
        }

        private readonly RectTransform _canvasRect;
        private readonly Camera _uiCamera;
        private readonly BattleTooltip _tooltip;
        private readonly Action<CardActionPreview?> _showHealthPreview;
        private readonly Zone[] _zones;
        private readonly Tween _pulse;
        private readonly Appearance _style;
        private Vector2? _hoverPosition;
        private Camera _hoverCamera;
        private CardAction? _hoveredAction;
        private float _startedAt;

        internal bool IsActive { get; private set; }

        internal BattleDropPreview(Canvas canvas, BattleTooltip tooltip, Image playerZone, Image dealerZone, Image shoe,
            Appearance style, Action<CardActionPreview?> showHealthPreview)
        {
            _style = style;
            _canvasRect = (RectTransform)canvas.transform;
            _uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            _tooltip = tooltip;
            _showHealthPreview = showHealthPreview;
            _zones = new[]
            {
                new Zone(playerZone),
                new Zone(dealerZone),
                new Zone(shoe)
            };

            _pulse = DOVirtual.Float(0f, 1f, style.PulseDuration, UpdateHighlights)
                .SetEase(Ease.Linear).SetLoops(-1).SetUpdate(true).SetAutoKill(false).Pause();
        }

        internal void Begin(BattleStateMachine battle, int slotIndex)
        {
            IsActive = true;
            ClearHover();

            var player = battle.Player;
            var dealer = battle.Dealer;
            var hasAllowedZone = false;
            for (var index = 0; index < _zones.Length; index++)
            {
                var action = (CardAction)index;
                var zone = _zones[index];
                var preview = battle.PreviewCardAction(BattleSide.Player, slotIndex, action);
                zone.Outcome = preview;
                zone.IsAllowed = preview.Block == CardActionBlock.None;
                hasAllowedZone |= zone.IsAllowed;
                zone.Description = zone.IsAllowed
                    ? Describe(action, player, dealer, preview)
                    : BattleUi.DescribeActionBlock(preview.Block, preview.RequiredMana);
            }

            if (hasAllowedZone)
            {
                _startedAt = (float)BattleTime.Now;
                UpdateHighlights(0f);
                _pulse.Restart();
            }
        }

        internal void Hover(Vector2 screenPosition, Camera eventCamera)
        {
            if (!IsActive)
                return;

            _hoverPosition = screenPosition;
            _hoverCamera = eventCamera;
            RefreshTooltip();
        }

        internal void RefreshTooltip()
        {
            if (_hoverPosition is { } screenPosition && PickZone(screenPosition, _hoverCamera) is CardAction action)
            {
                var zone = _zones[(int)action];
                if (_hoveredAction != action)
                {
                    _hoveredAction = action;
                    _showHealthPreview(zone.IsAllowed && action != CardAction.Bottom ? zone.Outcome : null);
                }
                _tooltip.Show(zone.Description, zone.Rect, _uiCamera);
            }
            else
                HideHoveredZone();
        }

        internal void ClearHover()
        {
            _hoverPosition = null;
            HideHoveredZone();
        }

        private void HideHoveredZone()
        {
            if (_hoveredAction.HasValue)
            {
                _hoveredAction = null;
                _showHealthPreview(null);
            }
            _tooltip.Hide();
        }

        internal CardAction? PickZone(Vector2 screenPosition, Camera eventCamera)
        {
            if (!RectTransformUtility.RectangleContainsScreenPoint(_canvasRect, screenPosition, _uiCamera))
                return null;

            // если зоны пересеклись шуз должен оставаться доступен для сброса
            for (var index = _zones.Length - 1; index >= 0; index--)
            {
                var rect = _zones[index].Rect;
                if (rect.gameObject.activeInHierarchy &&
                    RectTransformUtility.RectangleContainsScreenPoint(rect, screenPosition, eventCamera))
                    return (CardAction)index;
            }

            return null;
        }

        internal void End()
        {
            if (!IsActive)
                return;

            IsActive = false;
            _pulse.Pause();
            foreach (var zone in _zones)
                if (zone.Highlight)
                    zone.Renderer.SetAlpha(0f);
            ClearHover();
        }

        private void UpdateHighlights(float progress)
        {
            var fade = _style.FadeDuration > 0f ? Mathf.Clamp01(((float)BattleTime.Now - _startedAt) / _style.FadeDuration) : 1f;
            var alpha = Mathf.Lerp(Mathf.Clamp01(_style.MinimumAlpha), Mathf.Clamp01(_style.MaximumAlpha),
                Mathf.PingPong(progress * 2f, 1f)) * fade;
            foreach (var zone in _zones)
                if (zone.IsAllowed)
                    zone.Renderer.SetAlpha(alpha);
        }

        private static string Describe(CardAction action, FighterStatus player, FighterStatus dealer,
            CardActionPreview preview)
        {
            var text = new StringBuilder(128);
            text.AppendLine(action switch
            {
                CardAction.Take => "Play on yourself",
                CardAction.Push => "Play on the dealer",
                _ => "Return to shoe"
            });
            AppendChange(text, "Your points", player.Score, preview.Player.Score);
            AppendChange(text, "Dealer points", dealer.Score, preview.Dealer.Score);
            AppendChange(text, "Your HP", player.Health, preview.PlayerHealthAfterAction);
            AppendChange(text, "Dealer HP", dealer.Health, preview.DealerHealthAfterAction);
            AppendChange(text, "Your MP", player.Mana, preview.Player.Mana);
            AppendChange(text, "Dealer MP", dealer.Mana, preview.Dealer.Mana);
            if (preview.ActorManaCost > 0)
                text.Append("Cost: ").Append(preview.ActorManaCost).AppendLine(" MP");
            if (preview.TargetManaCost > 0)
                text.Append("Target cost: ").Append(preview.TargetManaCost).AppendLine(" MP");
            return text.ToString().TrimEnd();
        }

        private static void AppendChange(StringBuilder text, string name, int before, int after)
        {
            if (before != after)
                text.Append(name).Append(" ").Append(before).Append(" -> ").Append(after).AppendLine();
        }

        public void Dispose()
        {
            End();
            _pulse.Kill();
        }
    }
}
