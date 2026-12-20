using System;
using DG.Tweening;
using Logic;
using Logic.Model;
using UnityEngine;

namespace Visuals.Cards
{
    internal sealed class DraftHand
    {
        // драфт виден поверх общего ряда если шуз закончился посреди раунда
        private const int draftSortingOffset = BattleRules.ActiveCardSlots;

        private readonly CardInteraction[] cards;
        private readonly RectTransform draftZone;
        private readonly RectTransform shoe;
        private readonly Action onCardArrived;
        private readonly Action onAllCardsDealt;
        private readonly Action onCardReturnFinished;
        private readonly Action onDraftReturnFinished;
        private readonly Action notifyShoeEject;
        private readonly BattleAudio sounds;
        private readonly CardReorderMode reorderMode;
        private readonly TweenCallback onLaunch;

        private BattleStateMachine battle;
        private Sequence dealSequence;
        private int nextLaunchIndex;
        private int returningCardIndex = -1;
        private float returnDuration;
        private float slotSpacing;
        private int cardCount;
        private int remainingArrivals;
        private CardInteraction draggedCard;
        private int draggedCardIndex;
        private int previewIndex = -1;

        internal bool IsActive => battle != null;
        internal bool IsDragging => draggedCard != null;
        internal bool CanConfirm => isDealt && !IsDragging;
        internal bool IsReturning => returningCardIndex >= 0;
        internal bool IsDealing => IsActive && !isDealt && !IsReturning;
        private bool isDealt;

        internal DraftHand(CardInteraction[] cards, RectTransform draftZone, RectTransform shoe, Action onAllCardsDealt,
            Action onAllCardsReturned, Action onShoeEject, BattleAudio sounds, CardReorderMode reorderMode)
        {
            this.cards = cards;
            this.draftZone = draftZone;
            this.shoe = shoe;
            this.onAllCardsDealt = onAllCardsDealt;
            onDraftReturnFinished = onAllCardsReturned;
            onCardReturnFinished = FinishCardReturn;
            onCardArrived = OnCardArrived;
            notifyShoeEject = onShoeEject;
            this.sounds = sounds;
            this.reorderMode = reorderMode;
            onLaunch = LaunchNextCard;
        }

        internal void Begin(BattleStateMachine battle, float launchInterval)
        {
            this.battle = battle;
            cardCount = battle.DraftCount;
            remainingArrivals = cardCount;
            nextLaunchIndex = cardCount - 1;

            for (int index = 0; index < cardCount; index++)
                cards[index].View.ShowDraftColor(battle.GetDraftColor(index));

            float cardWidth = cards[0].View.GetWidthIn(draftZone);
            float rowSpan = Mathf.Max(0f, draftZone.rect.width - cardWidth);
            slotSpacing = rowSpan / Mathf.Max(1, cardCount - 1);

            LaunchNextCard();
            if (launchInterval <= 0f)
                while (nextLaunchIndex >= 0)
                    LaunchNextCard();

            if (nextLaunchIndex < 0)
                return;
            dealSequence = DOTween.Sequence().SetAutoKill(true).SetUpdate(true).Pause();
            for (int index = nextLaunchIndex; index >= 0; index--)
                dealSequence.AppendInterval(launchInterval).AppendCallback(onLaunch);

            dealSequence.Play();
        }

        internal bool TryBeginDrag(CardInteraction card)
        {
            if (!CanConfirm || reorderMode == CardReorderMode.Disabled || slotSpacing <= 0f)
                return false;

            int cardIndex = Array.IndexOf(cards, card, 0, cardCount);
            if (cardIndex < 0)
                return false;

            draggedCard = card;
            draggedCardIndex = cardIndex;
            card.View.SetSortingOrder(draftSortingOffset + cardCount);
            SetDraftInputEnabled(false);
            return true;
        }

        internal bool TryPickCard(Ray ray, float clipDistance, int layerMask, out CardInteraction pickedCard,
            out float distance)
        {
            for (int index = cardCount - 1; index >= 0; index--)
            {
                CardInteraction card = cards[index];
                int cardLayer = 1 << card.gameObject.layer;
                if (!card.CanPickRowCard || (layerMask & cardLayer) == 0 || !card.TryHitSlot(ray, clipDistance, out distance))
                    continue;

                pickedCard = card;
                return true;
            }

            pickedCard = null;
            distance = 0f;
            return false;
        }

        internal void PreviewDrag(Vector2 point, Camera eventCamera)
        {
            int target = CardRowDrop.FindSlot(draftZone, point, eventCamera, cardCount, slotSpacing, cards);
            CardRowDrop.Preview(cards, cardCount, draggedCardIndex, target, reorderMode, ref previewIndex);
        }

        private void ClearPreview() =>
            CardRowDrop.Preview(cards, cardCount, draggedCardIndex, -1, reorderMode, ref previewIndex);

        internal void EndDrag(Vector2? screenPosition, Camera eventCamera)
        {
            if (draggedCard == null)
                return;

            int targetIndex = CardRowDrop.FindSlot(draftZone, screenPosition, eventCamera, cardCount, slotSpacing,
                cards);
            ClearPreview();
            if (targetIndex >= 0 && battle.ReorderDraftCard(draggedCardIndex, targetIndex, reorderMode))
                RearrangeCards(targetIndex);
            draggedCard.Motion.MoveToRowPosition(GetSlotPosition(draggedCardIndex));
            sounds.PlaceCard(false);
            draggedCard.View.SetSortingOrder(draftSortingOffset + draggedCardIndex);
            draggedCard = null;
            SetDraftInputEnabled(true);
        }

        internal void CancelDrag(CardInteraction card)
        {
            if (draggedCard != card)
                return;
            ClearPreview();
            card.Rect.anchoredPosition = GetSlotPosition(draggedCardIndex);
            card.View.SetSortingOrder(draftSortingOffset + draggedCardIndex);
            draggedCard = null;
            SetDraftInputEnabled(true);
        }

        private void RearrangeCards(int toIndex)
        {
            int fromIndex = draggedCardIndex;
            CardRowOrder.Move(cards, fromIndex, toIndex, reorderMode);
            draggedCardIndex = toIndex;

            for (int index = Mathf.Min(fromIndex, toIndex); index <= Mathf.Max(fromIndex, toIndex); index++)
            {
                if (index == toIndex || (reorderMode == CardReorderMode.Swap && index != fromIndex))
                    continue;
                cards[index].View.SetSortingOrder(draftSortingOffset + index);
                cards[index].Motion.MoveToRowPosition(GetSlotPosition(index));
            }
        }

        internal void End()
        {
            CancelPendingAnimations();
            for (int index = 0; index < cardCount; index++)
            {
                cards[index].View.RestoreSortingOrder();
                cards[index].SetDraftMode(false);
                cards[index].gameObject.SetActive(false);
            }

            isDealt = false;
            battle = null;
        }

        internal void CancelPendingAnimations()
        {
            dealSequence?.Kill();
            dealSequence = null;
            returningCardIndex = -1;
        }

        internal void CompleteDealImmediately()
        {
            CancelPendingAnimations();
            for (int index = 0; index < cardCount; index++)
            {
                PlaceCardInSlot(index);
                cards[index].Motion.ResetPose();
            }
            FinishDeal();
        }

        internal void CompleteReturnImmediately()
        {
            CancelPendingAnimations();
            onDraftReturnFinished();
        }

        internal void ReturnToShoe(float duration)
        {
            isDealt = false;
            SetDraftInputEnabled(false);
            returningCardIndex = 0;
            returnDuration = duration;
            SendCardToShoe();
        }

        private void SendCardToShoe()
        {
            sounds.Slide();
            CardInteraction card = cards[returningCardIndex];
            card.View.SetSortingOrder(CardPoolManager.movingCardSortingOrder);
            Vector3 landingPosition = shoe.TransformPoint(shoe.rect.center);
            card.Motion.TransferTo(landingPosition, intoShoe: true, onCardReturnFinished, returnDuration);
        }

        private void FinishCardReturn()
        {
            if (returningCardIndex < 0)
                return;

            cards[returningCardIndex].gameObject.SetActive(false);
            returningCardIndex++;
            if (returningCardIndex < cardCount)
            {
                SendCardToShoe();
                return;
            }

            // подтверждаем порядок только когда последняя карта вернулась в шуз
            returningCardIndex = -1;
            onDraftReturnFinished();
        }

        private void OnCardArrived()
        {
            if (cardCount > 1)
                sounds.SeatBatchCard();

            remainingArrivals--;
            if (remainingArrivals == 0)
                FinishDeal();
        }

        private void FinishDeal()
        {
            isDealt = true;
            SetDraftInputEnabled(true);
            onAllCardsDealt();
        }

        private void LaunchNextCard()
        {
            int index = nextLaunchIndex--;
            PlaceCardInSlot(index);

            notifyShoeEject();
            sounds.Slide();
            cards[index].Motion.DealFrom(shoe, onCardArrived);
        }

        private void PlaceCardInSlot(int index)
        {
            CardInteraction card = cards[index];
            card.Rect.anchoredPosition = GetSlotPosition(index);
            card.View.SetSortingOrder(draftSortingOffset + index);
            card.SetDraftMode(true);
            card.gameObject.SetActive(true);
        }

        private void SetDraftInputEnabled(bool enabled)
        {
            for (int index = 0; index < cardCount; index++)
                cards[index].SetInputEnabled(enabled);
        }

        private Vector2 GetSlotPosition(int index) => new Vector2((index - (cardCount - 1) * 0.5f) * slotSpacing, 0f);
    }
}
