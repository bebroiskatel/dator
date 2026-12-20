using System;
using System.Collections;
using System.Collections.Generic;
using Data;
using DG.Tweening;
using Logic;
using Logic.Model;
using UnityEngine;
using Visuals.UI;

namespace Visuals.Cards
{
    [DisallowMultipleComponent]
    public sealed class CardPoolManager : MonoBehaviour
    {
        internal const int movingCardSortingOrder = BattleRules.TargetScore;

        [SerializeField] private GameObject cardPrefab;
        [SerializeField] private RectTransform shoe;
        [SerializeField] private ShoeCardFeedback shoeFeedback;
        [SerializeField] private RectTransform draftZone;
        [SerializeField] private CardPhysicsRaycaster cardRaycaster;
        [SerializeField] private RectTransform firstSlot;
        [SerializeField] private RectTransform secondSlot;
        [SerializeField] private RectTransform thirdSlot;

        [SerializeField, Min(0f)] private float draftLaunchInterval = 0.065f;
        [SerializeField, Min(0f)] private float draftReturnDuration = 0.18f;

        [SerializeField, Min(0f)] private float battleLaunchDelayMinimum = 0.1f;
        [SerializeField, Min(0f)] private float battleLaunchDelayMaximum = 0.4f;

        [SerializeField] private CardReorderMode combatRowReorder = CardReorderMode.Shift;
        [SerializeField] private CardReorderMode playerHandReorder = CardReorderMode.Shift;
        [SerializeField] private CardReorderMode dealerHandReorder = CardReorderMode.Shift;
        [SerializeField] private CardReorderMode draftReorder = CardReorderMode.Shift;
        [SerializeField, Min(0f)] private float playedCardSpacingInCardWidths = 0.6f;

        private Sequence battleDealSequence;
        private int pendingBattleSlots;

        private readonly CardInteraction[] draftCards = new CardInteraction[BattleRules.MaximumDeckSize];
        private readonly List<CardView> tooltipCards = new List<CardView>();
        private CardInteraction[] combatCards;
        private RectTransform[] combatSlots;
        private int previewSlot = -1;
        private BattleCardDrag drag;
        private CardColorRules cardColors;
        private BattleAudio sounds;
        private BattleTableMotion tableMotion;
        private Func<CardData, TableItem> resolveItem;
        private DraftHand draftHand;
        private Action onCardArrived;
        private Action onTransferFinished;
        private Action onItemLanded;
        private int returningItemSlot = -1;
        private int transferringSlotIndex = -1;
        private PlayedCardSleeve playerSleeve;
        private PlayedCardSleeve dealerSleeve;
        private PlayedCardSleeve receivingSleeve;
        private CardData transferringCard;

        internal event Action CardArrived;
        internal event Action CardTransferred;
        internal event Action DraftDealt;
        internal event Action DraftReturned;
        internal event Action ItemsReturned;

        internal bool IsDraftReady => draftHand.CanConfirm;
        internal bool IsDraftDragging => draftHand.IsDragging;
        internal bool IsDraftDealing => draftHand.IsDealing;
        internal bool IsDraftReturning => draftHand.IsReturning;
        internal float TransferDuration => combatCards[transferringSlotIndex].Motion.TransferDuration;
        internal float ItemReturnDuration => combatCards.Length * draftReturnDuration;
        internal RectTransform Shoe => shoe;
        internal RectTransform PlayerZone => playerSleeve.Zone;
        internal RectTransform DealerZone => dealerSleeve.Zone;
        internal Camera WorldCamera { get; private set; }
        internal int SortingLayerId => combatCards[0].View.SortingLayerId;
        internal CardReorderMode CombatReorderMode => combatRowReorder;

        internal void Initialize(RectTransform playerHand, RectTransform dealerHand, BattleCardDrag drag,
            CardColorRules cardColors, BattleAudio sounds, BattleTableMotion tableMotion,
            Func<CardData, TableItem> resolveItem, Action hideTooltip)
        {
            this.drag = drag;
            this.cardColors = cardColors;
            this.sounds = sounds;
            this.tableMotion = tableMotion;
            this.resolveItem = resolveItem;
            WorldCamera = cardRaycaster.eventCamera;
            shoeFeedback.TableCamera = WorldCamera;
            onCardArrived = CardArrived;
            onTransferFinished = FinishTransfer;
            onItemLanded = FinishItemFlight;

            for (int index = 0; index < draftCards.Length; index++)
                draftCards[index] = CreateCardView(draftZone);
            combatCards = new[] { CreateCardView(firstSlot), CreateCardView(secondSlot), CreateCardView(thirdSlot) };
            combatSlots = new[] { firstSlot, secondSlot, thirdSlot };
            Action<CardInteraction> initializeCard = InitializeCard;
            playerSleeve = new PlayedCardSleeve(playerHand, cardPrefab, draftZone, sounds, hideTooltip, initializeCard,
                playerHandReorder, playedCardSpacingInCardWidths);
            dealerSleeve = new PlayedCardSleeve(dealerHand, cardPrefab, draftZone, sounds, hideTooltip, initializeCard,
                dealerHandReorder, playedCardSpacingInCardWidths);
            draftHand = new DraftHand(draftCards, draftZone, shoe, DraftDealt, DraftReturned,
                shoeFeedback.Eject, sounds, draftReorder);
            cardRaycaster.CombatCards = combatCards;
            cardRaycaster.Draft = draftHand;
            cardRaycaster.PlayerSleeve = playerSleeve;
            cardRaycaster.DealerSleeve = dealerSleeve;
        }

        internal bool IsReady(int slotIndex)
        {
            if (combatCards == null || slotIndex < 0 || slotIndex >= combatCards.Length)
                return false;
            CardInteraction cardView = combatCards[slotIndex];
            return (pendingBattleSlots & (1 << slotIndex)) == 0 &&
                   cardView.gameObject.activeInHierarchy && !cardView.Motion.IsFlying;
        }

        internal bool AreOpenCardsReady(BattleStateMachine battle)
        {
            // Р¶РґРµРј РїРѕСЃР»РµРґРЅСЋСЋ РєР°СЂС‚Сѓ С‡С‚РѕР±С‹ РґРёР»РµСЂ РІРёРґРµР» РІСЃРµ РІР°СЂРёР°РЅС‚С‹
            for (int slot = 0; slot < BattleRules.ActiveCardSlots; slot++)
            {
                if (battle.IsSlotOccupied(slot) && !IsReady(slot))
                    return false;
            }

            return battle.ActiveCardCount > 0;
        }

        internal void SetDraggedCard(CardInteraction card)
        {
            cardRaycaster.DraggingCombatCard = card != null;
            shoeFeedback.DraggedVisual = card != null ? card.Motion.VisualRoot : null;
        }

        internal int FindCombatSlot(CardInteraction card) =>
            Array.IndexOf(combatCards, card);

        internal int PickCombatSlot(Vector2 screenPosition, Camera eventCamera)
        {
            // СЃРѕСЃРµРґРЅСЏСЏ РєР°СЂС‚Р° РЅРµ РґРѕР»Р¶РЅР° СЃРґРІРёРіР°С‚СЊ Р·РѕРЅСѓ СЃР±СЂРѕСЃР°
            for (int index = 0; index < combatSlots.Length; index++)
                if (RectTransformUtility.RectangleContainsScreenPoint(combatSlots[index], screenPosition, eventCamera))
                    return index;

            return CardRowDrop.FindVisibleCard(combatCards, combatCards.Length,
                screenPosition, eventCamera);
        }

        internal int PickCombatColumn(Vector2 point, Camera eventCamera)
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(draftZone, point, eventCamera, out Vector2 local))
                return -1;

            for (int index = 1; index < combatSlots.Length; index++)
            {
                float midpoint = (combatSlots[index - 1].localPosition.x + combatSlots[index].localPosition.x) * 0.5f;
                if (local.x < midpoint)
                    return index - 1;
            }
            return combatSlots.Length - 1;
        }

        internal void PreviewCombatMove(CardInteraction draggedCard, int target) =>
            CardRowDrop.Preview(combatCards, combatCards.Length, FindCombatSlot(draggedCard), target,
                combatRowReorder, ref previewSlot);

        internal void ReorderCombatViews(int fromSlot, int toSlot)
        {
            CardRowOrder.Move(combatCards, fromSlot, toSlot, combatRowReorder);
            for (int index = Mathf.Min(fromSlot, toSlot); index <= Mathf.Max(fromSlot, toSlot); index++)
            {
                if (combatRowReorder == CardReorderMode.Swap && index != fromSlot && index != toSlot)
                    continue;

                CardInteraction card = combatCards[index];
                card.View.SetSortingOrder(index);
                card.Motion.MoveToSlot(combatSlots[index]);
            }
        }

        internal CardView FindTooltipCard(Vector2 screenPosition)
        {
            if (!WorldCamera.pixelRect.Contains(screenPosition))
                return null;

            Ray ray = WorldCamera.ScreenPointToRay(screenPosition);
            float clipDistance = (WorldCamera.farClipPlane - WorldCamera.nearClipPlane) /
                                 Vector3.Dot(WorldCamera.transform.forward, ray.direction);
            int visibleLayers = WorldCamera.cullingMask;
            CardView bestCard = null;
            int bestLayer = int.MinValue;
            int bestOrder = int.MinValue;
            float bestDistance = float.PositiveInfinity;

            // РїРѕРґСЃРєР°Р·РєР° РґРѕР»Р¶РЅР° СЂР°Р±РѕС‚Р°С‚СЊ РґР°Р¶Рµ РїРѕРєР° РєР°СЂС‚Р° Р»РµС‚РёС‚ Р±РµР· РєРѕР»Р»Р°Р№РґРµСЂР°
            foreach (CardView card in tooltipCards)
            {
                if (!card.isActiveAndEnabled || (visibleLayers & (1 << card.gameObject.layer)) == 0 ||
                    !card.TryHitSprite(ray, clipDistance, out float distance))
                    continue;

                int layer = SortingLayer.GetLayerValueFromID(card.SortingLayerId);
                int order = card.SortingOrder;
                if (layer < bestLayer || (layer == bestLayer &&
                    (order < bestOrder || (order == bestOrder && distance >= bestDistance))))
                    continue;

                bestCard = card;
                bestLayer = layer;
                bestOrder = order;
                bestDistance = distance;
            }

            return bestCard;
        }

        internal void SetCombatInput(bool enabled, bool canHover = false)
        {
            for (int slotIndex = 0; slotIndex < combatCards.Length; slotIndex++)
            {
                bool ready = IsReady(slotIndex);
                combatCards[slotIndex].SetInputEnabled(enabled && ready, canHover && ready);
            }
        }

        internal void Sync(BattleStateMachine battle)
        {
            if (battle.Phase is BattlePhase.BossProgression or BattlePhase.RunOver or BattlePhase.DeckBuild)
            {
                CancelBattleDeal();
                foreach (CardInteraction card in combatCards)
                    if (card.gameObject.activeSelf)
                        ClearCombatCard(card);
            }

            if (draftHand.IsActive)
            {
                if (battle.Phase == BattlePhase.DeckBuild)
                    return;

                draftHand.End();
            }

            if (battle.Phase == BattlePhase.Action)
                SyncCombatSlots(battle);
            if (battle.Phase != BattlePhase.Action)
                SetCombatInput(false);

            if (battle.Phase == BattlePhase.ReturningItems && returningItemSlot < 0)
            {
                returningItemSlot = combatCards.Length;
                StartCoroutine(BeginItemReturn());
            }

            if (battle.Phase == BattlePhase.DeckBuild && battle.DraftCount > 0)
            {
                tableMotion.Deal();
                draftHand.Begin(battle, draftLaunchInterval);
            }
        }

        internal void ClearPlayedCards(bool clearPlayer = true, bool clearDealer = true)
        {
            if (clearPlayer)
                playerSleeve.Clear();
            if (clearDealer)
                dealerSleeve.Clear();
        }

        internal bool TryBeginDraftDrag(CardInteraction card) => draftHand.TryBeginDrag(card);

        internal void ReturnDraftToShoe() => draftHand.ReturnToShoe(draftReturnDuration);

        private IEnumerator BeginItemReturn()
        {
            // даем закончиться уведомлению о ходе даже если на столе не было видно предметов
            yield return null;
            if (returningItemSlot >= 0)
                ReturnNextItem();
        }

        private void ReturnNextItem()
        {
            while (--returningItemSlot >= 0)
            {
                CardInteraction card = combatCards[returningItemSlot];
                if (!card.gameObject.activeSelf || card.View.RevealedCard is not { IsItem: true })
                    continue;

                sounds.Slide();
                card.View.SetSortingOrder(movingCardSortingOrder);
                card.Motion.TransferTo(shoe.TransformPoint(shoe.rect.center), intoShoe: true, onItemLanded, draftReturnDuration);
                return;
            }

            ItemsReturned?.Invoke();
        }

        private void FinishItemFlight()
        {
            ClearCombatCard(combatCards[returningItemSlot]);
            ReturnNextItem();
        }

        internal void CompleteItemReturn()
        {
            returningItemSlot = -1;
            foreach (CardInteraction card in combatCards)
            {
                card.Motion.ResetPose();
                ClearCombatCard(card);
            }
            ItemsReturned?.Invoke();
        }

        internal void PreviewDraftDrag(Vector2 point, Camera eventCamera) =>
            draftHand.PreviewDrag(point, eventCamera);

        internal void FinishDraftDrag(Vector2? screenPosition, Camera eventCamera) =>
            draftHand.EndDrag(screenPosition, eventCamera);

        internal void CancelDraftDrag(CardInteraction card) => draftHand.CancelDrag(card);

        internal float GetDraftDuration(int cardCount, bool returning) => returning
            ? cardCount * Mathf.Max(0f, draftReturnDuration)
            : (cardCount - 1) * Mathf.Max(0f, draftLaunchInterval) +
              GetDealDuration(draftCards);

        internal float GetTableDealDuration() => GetDealDuration(combatCards) +
            (combatCards.Length - 1) * Mathf.Max(battleLaunchDelayMinimum, battleLaunchDelayMaximum);

        private static float GetDealDuration(CardInteraction[] cards)
        {
            float duration = 0f;
            foreach (CardInteraction card in cards)
                duration = Mathf.Max(duration, card.Motion.DealDuration);
            return duration;
        }

        internal void CompleteDraftDeal() => draftHand.CompleteDealImmediately();
        internal void CompleteDraftReturn() => draftHand.CompleteReturnImmediately();
        internal void DealOpeningCards(BattleStateMachine battle) => SyncCombatSlots(battle);

        internal void CompleteTableDeal(BattleStateMachine battle) => SyncCombatSlots(battle, landImmediately: true);

        private void SyncCombatSlots(BattleStateMachine battle, bool landImmediately = false)
        {
            if (landImmediately)
                CancelBattleDeal();
            else if (pendingBattleSlots != 0)
                return;

            int slotsToDeal = 0;
            int dealCount = 0;
            for (int index = combatCards.Length - 1; index >= 0; index--)
            {
                CardInteraction view = combatCards[index];
                if (battle.GetSlotCard(index) is not CardData card)
                    ClearCombatCard(view);
                else if (landImmediately)
                    DealToSlot(view, index, card, landImmediately: true, isBatch: false);
                else if (NeedsDeal(view, card))
                {
                    slotsToDeal |= 1 << index;
                    dealCount++;
                }
            }

            if (dealCount == 0)
                return;

            pendingBattleSlots = slotsToDeal;
            bool isBatch = dealCount > 1;
            float minimumDelay = Mathf.Min(battleLaunchDelayMinimum, battleLaunchDelayMaximum);
            float maximumDelay = Mathf.Max(battleLaunchDelayMinimum, battleLaunchDelayMaximum);
            bool firstLaunch = true;
            for (int index = combatCards.Length - 1; index >= 0; index--)
            {
                if ((slotsToDeal & (1 << index)) == 0)
                    continue;

                int slot = index;
                if (firstLaunch || maximumDelay <= 0f)
                {
                    LaunchBattleCard(battle, slot, isBatch);
                    firstLaunch = false;
                    continue;
                }

                battleDealSequence ??= DOTween.Sequence().SetUpdate(true).Pause();
                battleDealSequence.AppendInterval(UnityEngine.Random.Range(minimumDelay, maximumDelay))
                    .AppendCallback(() => LaunchBattleCard(battle, slot, isBatch));
            }

            battleDealSequence?.OnComplete(() => battleDealSequence = null).Play();
            shoeFeedback.Eject();
            sounds.Slide();
            tableMotion.Deal();
        }

        private void LaunchBattleCard(BattleStateMachine battle, int slot, bool isBatch)
        {
            pendingBattleSlots &= ~(1 << slot);
            if (battle.GetSlotCard(slot) is CardData card)
                DealToSlot(combatCards[slot], slot, card, landImmediately: false, isBatch: isBatch);
        }

        private void CancelBattleDeal()
        {
            battleDealSequence?.Kill();
            battleDealSequence = null;
            pendingBattleSlots = 0;
        }

        private static bool NeedsDeal(CardInteraction view, CardData card) =>
            !view.gameObject.activeSelf || !view.View.ShowsCard(card);

        private static void ClearCombatCard(CardInteraction card)
        {
            card.gameObject.SetActive(false);
            card.View.ForgetCard();
        }

        internal void Transfer(int slotIndex, RectTransform destination, CardData card)
        {
            // РґРµСЂР¶РёРј СЃС‚Р°СЂС‹Рµ РґР°РЅРЅС‹Рµ РґРѕ РїСЂРёР»РµС‚Р° РїРѕС‚РѕРјСѓ С‡С‚Рѕ СЃР»РѕС‚ СѓР¶Рµ РјРѕРі РїРѕР»СѓС‡РёС‚СЊ РґСЂСѓРіСѓСЋ РєР°СЂС‚Сѓ
            transferringSlotIndex = slotIndex;
            transferringCard = card;
            bool returnToShoe = destination == shoe;
            receivingSleeve = null;
            Vector3 landingPosition = destination.TransformPoint(destination.rect.center);
            if (!returnToShoe)
            {
                receivingSleeve = destination == playerSleeve.Zone ? playerSleeve : dealerSleeve;
                landingPosition = receivingSleeve.GetNextCardPosition();
            }

            CardInteraction cardView = combatCards[slotIndex];
            cardView.View.SetSortingOrder(movingCardSortingOrder);
            cardView.Motion.TransferTo(landingPosition, returnToShoe, onTransferFinished);
        }

        private CardInteraction CreateCardView(RectTransform slot)
        {
            GameObject cardObject = Instantiate(cardPrefab, slot, false);
            var cardView = cardObject.GetComponent<CardInteraction>();
            cardView.Rect.anchoredPosition = Vector2.zero;
            InitializeCard(cardView);
            cardObject.SetActive(false);
            return cardView;
        }

        private void InitializeCard(CardInteraction card)
        {
            card.Initialize(cardColors, drag, sounds);
            tooltipCards.Add(card.View);
        }

        private void DealToSlot(CardInteraction cardView, int slotIndex, CardData card, bool landImmediately, bool isBatch)
        {
            cardView.View.SetSortingOrder(slotIndex);
            cardView.View.Reveal(card, resolveItem(card)?.CardSprite);
            cardView.gameObject.SetActive(true);
            if (landImmediately)
                cardView.Motion.ResetPose();
            else
            {
                Action onArrival = isBatch ? OnBatchCardArrived : onCardArrived;
                cardView.Motion.DealFrom(shoe, onArrival);
            }
        }

        private void OnBatchCardArrived()
        {
            sounds.SeatBatchCard();
            onCardArrived();
        }

        internal void FinishTransfer()
        {
            if (transferringSlotIndex < 0)
                return;

            // СЃС‹РіСЂР°РЅРЅР°СЏ РєР°СЂС‚Р° РѕСЃС‚Р°РµС‚СЃСЏ РІРёРґРЅР° Р° Р±РѕРµРІРѕР№ СЃР»РѕС‚ РјРѕР¶РЅРѕ РёСЃРїРѕР»СЊР·РѕРІР°С‚СЊ СЃРЅРѕРІР°
            int slotIndex = transferringSlotIndex;
            transferringSlotIndex = -1;
            ClearCombatCard(combatCards[slotIndex]);
            sounds.PlaceCard(transferringCard.IsItem && receivingSleeve != null);
            receivingSleeve?.KeepCard(transferringCard, resolveItem(transferringCard)?.CardSprite);
            receivingSleeve = null;
            CardTransferred?.Invoke();
        }

        private void OnDestroy()
        {
            CancelBattleDeal();
            draftHand?.CancelPendingAnimations();
            // РєР°РјРµСЂР° РјРѕР¶РµС‚ Р¶РёС‚СЊ РґРѕР»СЊС€Рµ СЃС‚РѕР»Р° РїРѕСЌС‚РѕРјСѓ СѓР±РёСЂР°РµРј РёР· РЅРµРµ СЃС‚Р°СЂС‹Рµ РєР°СЂС‚С‹
            if (cardRaycaster != null && cardRaycaster.Draft == draftHand)
            {
                cardRaycaster.CombatCards = null;
                cardRaycaster.Draft = null;
                cardRaycaster.PlayerSleeve = null;
                cardRaycaster.DealerSleeve = null;
            }
        }
    }
}
