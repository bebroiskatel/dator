using System;
using System.Collections.Generic;
using Data;
using Logic;
using Logic.Model;
using UnityEngine;
using UnityEngine.InputSystem;
using Visuals.Cards;

namespace Visuals.UI
{
    internal sealed class BattleTooltipHover : IDisposable
    {
        private readonly BattleTooltip _tooltip;
        private readonly RectTransform _canvasRect;
        private readonly Camera _uiCamera;
        private readonly CardPoolManager _cards;
        private readonly BattleStateMachine _battle;
        private readonly Func<CardData, TableItem> _resolveItem;
        private readonly List<(RectTransform rect, Func<string> getText)> _hudTargets = new();
        private readonly RectTransform _shoeRect;

        private CardView _describedCard;
        private int _describedRevision;
        private string _cardDescription;

        internal BattleTooltipHover(Canvas canvas, BattleTooltip tooltip, CardPoolManager cards, BattleStateMachine battle,
            RectTransform shoeRect, Func<CardData, TableItem> resolveItem)
        {
            _tooltip = tooltip;
            _canvasRect = (RectTransform)canvas.transform;
            _uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            _cards = cards;
            _battle = battle;
            _shoeRect = shoeRect;
            _resolveItem = resolveItem;
            battle.Changed += InvalidateCard;
        }

        internal void AddHudTarget(RectTransform rect, string text) => AddHudTarget(rect, () => text);

        internal void AddHudTarget(RectTransform rect, Func<string> getText) => _hudTargets.Add((rect, getText));

        internal void Refresh()
        {
            var device = Pointer.current;
            if (!Application.isFocused || _cards.IsDraftDragging || device is not (Mouse or Pen))
            {
                Hide();
                return;
            }

            if (!TerminalCrt.TryScreenToScenePoint(device.position.ReadValue(), out var screenPosition) ||
                !Contains(_canvasRect, screenPosition))
            {
                Hide();
                return;
            }

            foreach (var target in _hudTargets)
            {
                if (!Contains(target.rect, screenPosition))
                    continue;

                _tooltip.Show(target.getText(), target.rect, _uiCamera);
                return;
            }

            if (_cards.FindTooltipCard(screenPosition) is { } card)
                _tooltip.Show(DescribeCard(card), card, _cards.WorldCamera);
            else if (Contains(_shoeRect, screenPosition))
                _tooltip.Show("Shoe", _shoeRect, _uiCamera);
            else
                Hide();
        }

        internal void Hide() => _tooltip.Hide();

        private bool Contains(RectTransform rect, Vector2 screenPosition) =>
            rect.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(rect, screenPosition, _uiCamera);

        private string DescribeCard(CardView card)
        {
            if (card == _describedCard && card.TooltipRevision == _describedRevision)
                return _cardDescription;

            _describedCard = card;
            _describedRevision = card.TooltipRevision;
            _cardDescription = BuildCardDescription(card);
            return _cardDescription;
        }

        private string BuildCardDescription(CardView card)
        {
            if (card.RevealedCard is { } data)
            {
                return BattleUi.DescribeCard(data, _resolveItem(data));
            }

            if (card.DraftColor is not { } color)
                return "Face-down card";

            if (color == CardColor.Blue)
                return "Item";

            if (card.TryGetDraftRankRange(color, out var range))
                return $"Rank: {BattleUi.FormatRank(range.MinimumRank)}-{BattleUi.FormatRank(range.MaximumRank)}";

            return "Draft card";
        }

        private void InvalidateCard() => _describedCard = null;

        public void Dispose() => _battle.Changed -= InvalidateCard;
    }
}
