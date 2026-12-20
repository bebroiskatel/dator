using System;
using Logic;
using UnityEngine;
using Visuals.Cards;
using Visuals.UI;

namespace Visuals
{
    internal sealed class BattleCardDrag
    {
        private readonly BattleStateMachine _battle;
        private readonly BattleHud _battleHud;
        private readonly CardPoolManager _cardPool;
        private readonly BattleCardPlay _play;
        private readonly BattleAudio _sounds;
        private CardInteraction _draggedCombatCard;
        private bool _disposed;

        internal event Action Reordered;
        internal bool IsReordering { get; private set; }

        internal BattleCardDrag(BattleStateMachine battle, BattleHud battleHud, CardPoolManager cardPool,
            BattleCardPlay play, BattleAudio sounds)
        {
            _battle = battle;
            _battleHud = battleHud;
            _cardPool = cardPool;
            _play = play;
            _sounds = sounds;
        }

        internal bool TryBeginCardDrag(CardInteraction card, out bool isDraftDrag)
        {
            isDraftDrag = false;
            if (!_play.CanAcceptInput)
                return false;
            if (_battle.Phase != BattlePhase.DeckBuild)
                return TryBeginCombatDrag(card);

            isDraftDrag = _cardPool.TryBeginDraftDrag(card);
            if (isDraftDrag)
            {
                _battleHud.HideTooltip();
                _battleHud.RenderTurnControls(_battle, false);
            }
            return isDraftDrag;
        }

        internal void PreviewDraftDrag(Vector2 point, Camera eventCamera) =>
            _cardPool.PreviewDraftDrag(point, eventCamera);

        internal void FinishDraftDrag(Vector2? screenPosition, Camera eventCamera)
        {
            _cardPool.FinishDraftDrag(screenPosition, eventCamera);
            _battleHud.RenderTurnControls(_battle, _cardPool.IsDraftReady);
        }

        internal void CancelDraftDrag(CardInteraction card)
        {
            if (_disposed || !_cardPool)
                return;
            _cardPool.CancelDraftDrag(card);
            if (_battleHud != null)
                _battleHud.RenderTurnControls(_battle, _cardPool.IsDraftReady);
        }

        private bool TryBeginCombatDrag(CardInteraction card)
        {
            if (!_play.CanPlay || _battle.ActiveSide != BattleSide.Player || _draggedCombatCard != null)
                return false;

            var slotIndex = _cardPool.FindCombatSlot(card);
            if (!_battle.IsSlotOccupied(slotIndex) || !_cardPool.IsReady(slotIndex))
                return false;

            _draggedCombatCard = card;
            _cardPool.SetDraggedCard(card);
            card.View.SetSortingOrder(CardPoolManager.movingCardSortingOrder);
            _battleHud.BeginDropPreview(_battle, slotIndex);
            return true;
        }

        internal void UpdateDropPreview(Vector2 screenPosition, Camera eventCamera)
        {
            var target = ResolveCombatSlot(screenPosition, eventCamera);
            _cardPool.PreviewCombatMove(_draggedCombatCard, target);
            if (target >= 0)
                _battleHud.ClearDropZoneHover();
            else
                _battleHud.HoverDropZone(screenPosition, eventCamera);
        }

        private int ResolveCombatSlot(Vector2 point, Camera eventCamera)
        {
            var direct = _cardPool.PickCombatSlot(point, eventCamera);
            if (direct >= 0 || _battleHud.GetDropAction(point, eventCamera).HasValue)
                return direct;
            return _cardPool.PickCombatColumn(point, eventCamera);
        }

        internal void CancelCombatDrag(CardInteraction card)
        {
            if (_disposed || !_cardPool || _draggedCombatCard != card)
                return;

            _cardPool.PreviewCombatMove(card, -1);
            card.View.SetSortingOrder(_cardPool.FindCombatSlot(card));
            _draggedCombatCard = null;
            _cardPool.SetDraggedCard(null);
            _battleHud.EndDropPreview();
        }

        internal bool Drop(CardInteraction card, Vector2? screenPosition, Camera eventCamera)
        {
            if (_draggedCombatCard != card)
                return false;

            CancelCombatDrag(card);
            var slotIndex = _cardPool.FindCombatSlot(card);
            if (!_play.CanPlay || screenPosition is not { } point)
                return false;

            var targetSlot = ResolveCombatSlot(point, eventCamera);
            if (targetSlot >= 0)
                return TryReorderCombatCard(slotIndex, targetSlot);

            return _battleHud.GetDropAction(point, eventCamera) is { } action &&
                _play.TryPlayCard(BattleSide.Player, slotIndex, action);
        }

        private bool TryReorderCombatCard(int fromSlot, int toSlot)
        {
            // сохраняем позиции чтобы перестановка не раздавала те же карты заново
            IsReordering = true;
            try
            {
                if (!_battle.ReorderCombatCard(fromSlot, toSlot, _cardPool.CombatReorderMode))
                    return false;
                _cardPool.ReorderCombatViews(fromSlot, toSlot);
            }
            finally
            {
                IsReordering = false;
            }

            Reordered?.Invoke();
            _sounds.PlaceCard(false);
            return true;
        }

        internal void Dispose() => _disposed = true;
    }
}
