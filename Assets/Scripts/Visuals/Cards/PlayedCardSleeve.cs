using System;
using System.Collections.Generic;
using Logic.Model;
using UnityEngine;
using UnityEngine.UI;

namespace Visuals.Cards
{
    // СЂСѓРєР°РІ СЂР°СЃС‚РµС‚ РїРѕ РјРµСЂРµ РЅР°РґРѕР±РЅРѕСЃС‚Рё РїРѕС‚РѕРјСѓ С‡С‚Рѕ РїСЂРµРґРјРµС‚ РјРѕР¶РµС‚ РїСЂРѕРґР»РёС‚СЊ СЂР°СѓРЅРґ
    internal sealed class PlayedCardSleeve
    {
        private readonly List<CardInteraction> cards = new List<CardInteraction>();
        private readonly HorizontalLayoutGroup layout;
        private readonly List<RectTransform> slots = new List<RectTransform>();
        private readonly GameObject cardPrefab;
        private readonly Transform tableSpace;
        private readonly BattleAudio sounds;
        private readonly Action hideTooltip;
        private readonly Action<CardInteraction> initializeCard;
        private readonly CardReorderMode reorderMode;
        private readonly float maximumSpacingInCardWidths;
        private CardInteraction draggedCard;
        private int cardCount;
        private int previewIndex = -1;

        internal bool IsDragging => draggedCard != null;
        internal RectTransform Zone { get; }

        internal PlayedCardSleeve(RectTransform zone, GameObject cardPrefab, Transform tableSpace, BattleAudio sounds,
            Action hideTooltip, Action<CardInteraction> initializeCard, CardReorderMode reorderMode, float maximumSpacingInCardWidths)
        {
            Zone = zone;
            layout = zone.GetComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            this.cardPrefab = cardPrefab;
            this.tableSpace = tableSpace;
            this.sounds = sounds;
            this.hideTooltip = hideTooltip;
            this.initializeCard = initializeCard;
            this.reorderMode = reorderMode;
            this.maximumSpacingInCardWidths = maximumSpacingInCardWidths;
            cards.Add(CreateCard());
        }

        internal Vector3 GetNextCardPosition()
        {
            int cardCountAfterTransfer = cardCount + 1;
            ArrangeSlots(cardCountAfterTransfer);
            return GetCardPosition(cardCount);
        }

        internal void KeepCard(CardData card, Sprite itemSprite)
        {
            ClearPreview();
            if (cardCount == cards.Count)
                cards.Add(CreateCard());

            CardInteraction view = cards[cardCount];
            view.View.Reveal(card, itemSprite);
            cardCount++;

            ArrangeSlots(cardCount);
            for (int index = 0; index < cardCount; index++)
                if (cards[index] != draggedCard)
                    PlaceCard(index, animate: index < cardCount - 1);

            view.gameObject.SetActive(true);
            view.SetInputEnabled(reorderMode != CardReorderMode.Disabled);
        }

        internal void Clear()
        {
            ClearPreview();
            draggedCard = null;
            for (int index = 0; index < cardCount; index++)
                cards[index].gameObject.SetActive(false);
            foreach (RectTransform slot in slots)
                slot.gameObject.SetActive(false);
            cardCount = 0;
        }

        internal bool TryBeginDrag(CardInteraction card)
        {
            if (draggedCard != null || cardCount < 2 || GetSpacing(cardCount) <= 0f)
                return false;

            draggedCard = card;
            card.View.SetSortingOrder(Mathf.Max(CardPoolManager.movingCardSortingOrder, cardCount));
            hideTooltip();
            return true;
        }

        internal void PreviewDrag(Vector2 point, Camera eventCamera)
        {
            int target = CardRowDrop.FindSlot(Zone, point, eventCamera, cardCount, GetSpacing(cardCount), cards);
            CardRowDrop.Preview(cards, cardCount, cards.IndexOf(draggedCard), target, reorderMode, ref previewIndex);
        }

        private void ClearPreview() =>
            CardRowDrop.Preview(cards, cardCount, cards.IndexOf(draggedCard), -1, reorderMode, ref previewIndex);

        internal void EndDrag(Vector2? screenPosition, Camera eventCamera)
        {
            int fromIndex = cards.IndexOf(draggedCard);
            float spacing = GetSpacing(cardCount);
            int targetIndex = CardRowDrop.FindSlot(Zone, screenPosition, eventCamera, cardCount, spacing, cards);
            ClearPreview();
            if (targetIndex < 0)
                targetIndex = fromIndex;

            if (CardRowOrder.CanMove(fromIndex, targetIndex, cardCount, reorderMode))
                CardRowOrder.Move(cards, fromIndex, targetIndex, reorderMode);

            draggedCard = null;
            for (int index = Mathf.Min(fromIndex, targetIndex); index <= Mathf.Max(fromIndex, targetIndex); index++)
                if (reorderMode == CardReorderMode.Shift || index == fromIndex || index == targetIndex)
                    PlaceCard(index, animate: true);

            sounds.PlaceCard(false);
        }

        internal void CancelDrag(CardInteraction card)
        {
            if (draggedCard != card)
                return;

            ClearPreview();
            int index = cards.IndexOf(card);
            draggedCard = null;
            PlaceCard(index, animate: false);
        }

        internal bool TryPickCard(Ray ray, float clipDistance, int layerMask, out CardInteraction pickedCard,
            out float distance)
        {
            if (reorderMode != CardReorderMode.Disabled && draggedCard == null && cardCount > 1)
            {
                for (int index = cardCount - 1; index >= 0; index--)
                {
                    CardInteraction card = cards[index];
                    if ((layerMask & (1 << card.gameObject.layer)) == 0 || !card.CanPickRowCard ||
                        !card.TryHitSlot(ray, clipDistance, out distance))
                        continue;

                    pickedCard = card;
                    return true;
                }
            }

            pickedCard = null;
            distance = 0f;
            return false;
        }

        private CardInteraction CreateCard()
        {
            GameObject cardObject = UnityEngine.Object.Instantiate(cardPrefab, tableSpace, false);
            cardObject.SetActive(false);

            CardInteraction card = cardObject.GetComponent<CardInteraction>();
            card.Sleeve = this;
            initializeCard(card);
            return card;
        }

        private void PlaceCard(int index, bool animate)
        {
            CardInteraction card = cards[index];
            card.View.SetSortingOrder(index);
            Vector3 worldPosition = GetCardPosition(index);
            if (animate)
            {
                Vector2 offset = tableSpace.InverseTransformVector(worldPosition - card.Rect.position);
                card.Motion.MoveToRowPosition(card.Rect.anchoredPosition + offset);
            }
            else
                card.Rect.position = worldPosition;
        }

        private float GetSpacing(int count)
        {
            float cardWidth = cards[0].View.GetWidthIn(Zone);
            float availableWidth = Mathf.Max(0f, Zone.rect.width - cardWidth);
            return Mathf.Min(cardWidth * maximumSpacingInCardWidths, availableWidth / Mathf.Max(1, count - 1));
        }

        private void ArrangeSlots(int count)
        {
            // СЃР»РѕС‚С‹ РЅСѓР¶РЅС‹ РґР»СЏ СЂР°СЃРєР»Р°РґРєРё Р° СЃРїСЂР°Р№С‚С‹ РѕСЃС‚Р°СЋС‚СЃСЏ РЅР° РїР»РѕСЃРєРѕСЃС‚Рё СЃС‚РѕР»Р°
            float width = cards[0].View.GetWidthIn(Zone);
            while (slots.Count < count)
            {
                RectTransform slot = (RectTransform)new GameObject("Card Slot", typeof(RectTransform)).transform;
                slot.SetParent(Zone, false);
                slot.gameObject.layer = Zone.gameObject.layer;
                slots.Add(slot);
            }

            for (int index = 0; index < count; index++)
            {
                slots[index].sizeDelta = new Vector2(width, Zone.rect.height);
                slots[index].gameObject.SetActive(true);
            }
            layout.spacing = GetSpacing(count) - width;
            LayoutRebuilder.ForceRebuildLayoutImmediate(Zone);
        }

        private Vector3 GetCardPosition(int index)
        {
            Vector3 tablePosition = tableSpace.InverseTransformPoint(slots[index].position);
            tablePosition.z = 0f;
            return tableSpace.TransformPoint(tablePosition);
        }
    }
}
