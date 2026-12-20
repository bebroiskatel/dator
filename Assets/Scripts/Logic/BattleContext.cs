using System;
using System.Collections.Generic;
using Logic.Model;

namespace Logic
{
    public enum BattleSide { Player, Dealer }
    public enum BattlePhase { DeckBuild, Action, BossProgression, RoundResult, CoinToss, AwaitingCoinToss, RunOver, ReturningItems }
    public enum CardAction { Take, Push, Bottom }

    public struct FighterStatus
    {
        private const int AceBonus = 10;
        private long _scoreWithHighAces;
        private int _aceCount;

        public int Health { get; internal set; }
        public int MaximumHealth { get; internal set; }
        public int Mana { get; internal set; }
        public int Score { get; private set; }
        public int ShoeBonus { get; private set; }
        public int CardsInHand { get; private set; }

        internal void AddCard(CardData card)
        {
            // предмет меняет очки без добавления карты в руку
            CardsInHand++;
            var points = card.Value;
            if (card.IsAce)
            {
                _aceCount++;
                points += AceBonus;
            }

            AddScore(points);
        }

        internal void ApplyItem(BattleItem item)
        {
            var changes = item.Recipient;
            AddScore(item.GetScoreChange(Score));
            Health = (int)Math.Clamp((long)Health + changes.Health, 0, MaximumHealth);
            Mana = item.FillRecipientMana ? BattleRules.MaximumMana :
                (int)Math.Clamp((long)Mana + changes.Mana, 0, BattleRules.MaximumMana);
        }

        private void AddScore(long points)
        {
            // если счет упадет туз может снова стоить 11
            var totalAceBonus = (long)_aceCount * AceBonus;
            _scoreWithHighAces = Math.Clamp(_scoreWithHighAces + points, 0L, int.MaxValue + totalAceBonus);
            var excess = Math.Max(0L, _scoreWithHighAces - BattleRules.TargetScore);
            var downgradedAces = Math.Min(_aceCount, (excess + AceBonus - 1) / AceBonus);
            Score = (int)(_scoreWithHighAces - downgradedAces * AceBonus);
        }

        internal void ReceiveShoeBonus()
        {
            const int points = BattleRules.BottomOpponentPoints;
            ShoeBonus = (int)Math.Min(int.MaxValue, (long)ShoeBonus + points);
            AddScore(points);
        }

        internal void ClearHand()
        {
            Score = 0;
            ShoeBonus = 0;
            CardsInHand = 0;
            _scoreWithHighAces = 0;
            _aceCount = 0;
        }
    }

    internal sealed class BattleContext
    {
        private sealed class Fighter
        {
            internal FighterStatus status;
            internal bool hasBegunTurn;
        }

        private readonly Fighter _player = new Fighter();
        private readonly Fighter _dealer = new Fighter();
        private readonly BattleDeck _shoe = new BattleDeck();
        private readonly Random _random;
        private readonly CardColorRanges _cardColors;
        private readonly BattleItem[] _tableItems;
        private readonly List<int> _unassignedItems = new List<int>();
        private readonly List<CardData> _draft = new List<CardData>(BattleRules.MaximumDeckSize);

        public BattleContext(Random random, CardColorRanges cardColors, BattleItem[] tableItems)
        {
            _random = random;
            _cardColors = cardColors;
            _tableItems = tableItems == null ? Array.Empty<BattleItem>() : (BattleItem[])tableItems.Clone();
        }

        private Fighter ActiveFighter => ActiveSide == BattleSide.Player ? _player : _dealer;
        private Fighter Opponent => ActiveSide == BattleSide.Player ? _dealer : _player;

        public BattleSide ActiveSide { get; private set; }
        public FighterStatus Player => _player.status;
        public FighterStatus Dealer => _dealer.status;
        public BattleCardPool CardPool { get; } = new BattleCardPool();
        public int DeckSize { get; private set; }
        public int DraftCount => _draft.Count;
        public bool CanPush => ActiveFighter.status.Mana >= BattleRules.PushCost;
        public bool ShouldReturnItems => _shoe.Count == 0 && CardPool.HasOnlyItems();

        public CardColor GetDraftColor(int index) => _draft[index].Color;
        public BattleItem GetTableItem(int index) => index >= 0 && index < _tableItems.Length ? _tableItems[index] : null;

        public bool TryPrepareDraft()
        {
            if (_draft.Count != 0)
                return false;

            FillDraft(DeckSize);
            return true;
        }

        public bool TryMoveDraftCard(int fromIndex, int toIndex, CardReorderMode mode)
        {
            if (!CardRowOrder.CanMove(fromIndex, toIndex, _draft.Count, mode))
                return false;

            CardRowOrder.Move(_draft, fromIndex, toIndex, mode);
            return true;
        }

        public bool TryBuildDeck()
        {
            if (_draft.Count != DeckSize)
                return false;

            _shoe.AddDraft(_draft);
            _draft.Clear();

            CardPool.Refill(_shoe);
            return true;
        }

        private void FillDraft(int count)
        {
            var itemsToDeal = Math.Min(_unassignedItems.Count, count);
            for (var index = 0; index < count; index++)
            {
                if (itemsToDeal > 0 && _random.Next(count - index) < itemsToDeal)
                {
                    var itemPosition = _random.Next(_unassignedItems.Count);
                    _draft.Add(CardData.CreateItem(_unassignedItems[itemPosition]));
                    _unassignedItems.RemoveAt(itemPosition);
                    itemsToDeal--;
                    continue;
                }

                // перестановка и добор не должны менять номинал
                var color = _cardColors.PickDraftColor(_random);
                _draft.Add(_cardColors.Roll(color, _random));
            }
        }

        public BattleSide RollOpeningSide(ClockProgressionModel progression) =>
            progression.RollPlayerFirst(_random) ? BattleSide.Player : BattleSide.Dealer;

        public void SetOpeningSide(BattleSide openingSide)
        {
            ActiveSide = openingSide;
            ActiveFighter.status.Mana = BattleRules.StartingMana;
            Opponent.status.Mana = BattleRules.SecondPlayerStartingMana;
        }

        public void BeginTurn()
        {
            var currentFighter = ActiveFighter;
            // в первый ход стартовая мана заменяет обычное пополнение
            if (!currentFighter.hasBegunTurn)
            {
                currentFighter.hasBegunTurn = true;
                return;
            }

            if (ActiveSide == BattleSide.Player && currentFighter.status.CardsInHand == 0)
                return;

            var mana = currentFighter.status.Mana + BattleRules.ManaPerTurn;
            currentFighter.status.Mana = Math.Min(BattleRules.MaximumMana, mana);
        }

        public void RefillAfterPlay(int slotIndex)
        {
            CardPool.TryRefillSlot(slotIndex, _shoe);
            if (_shoe.Count > 0)
                CardPool.ReplaceLastItem(_shoe);
        }

        internal static (long actor, int target) GetManaCosts(CardAction action, BattleItem item)
        {
            var transferCost = action == CardAction.Push ? BattleRules.PushCost : 0L;
            if (item == null)
                return (transferCost, 0);

            return item.ChargeOpponent(action) ? (transferCost, item.ManaCost) : (transferCost + item.ManaCost, 0);
        }

        internal long GetRequiredMana(CardAction action, BattleItem item)
        {
            var costs = GetManaCosts(action, item);
            if (Opponent.status.Mana < costs.target)
                return costs.target;
            return ActiveFighter.status.Mana < costs.actor ? costs.actor : 0L;
        }

        public bool TryPlayCard(int slotIndex, CardAction action)
        {
            if (CardPool.GetCard(slotIndex) is not { } card)
                return false;

            BattleItem item = null;
            if (action is CardAction.Take or CardAction.Push && card.ItemIndex is int itemIndex)
            {
                item = GetTableItem(itemIndex);
                if (item == null)
                    return false;
            }

            if (GetRequiredMana(action, item) > 0)
                return false;

            if (action == CardAction.Bottom)
                _shoe.ReturnToBottom(card);

            ApplyCardStats(card, action, item, ref ActiveFighter.status, ref Opponent.status);

            // чтобы не потерять карту когда действие не прошло
            CardPool.ConsumeCard(slotIndex);
            return true;
        }

        internal static void ApplyCardStats(CardData card, CardAction action, BattleItem item,
            ref FighterStatus actor, ref FighterStatus target)
        {
            var costs = GetManaCosts(action, item);
            actor.Mana -= (int)costs.actor;
            target.Mana -= costs.target;

            switch (action)
            {
                case CardAction.Take or CardAction.Push when card.IsItem:
                    ApplyItemStats(item, action, ref actor, ref target);
                    break;
                case CardAction.Take:
                    actor.AddCard(card);
                    break;
                case CardAction.Push:
                    target.AddCard(card);
                    break;
                case CardAction.Bottom when target.Score < BattleRules.TargetScore:
                    target.ReceiveShoeBonus();
                    break;
            }
        }

        private static void ApplyItemStats(BattleItem item, CardAction action, ref FighterStatus actor, ref FighterStatus target)
        {
            if (action == CardAction.Take)
                actor.ApplyItem(item);
            else
                target.ApplyItem(item);
        }

        public void AdvanceCardTurn() => ActiveSide = ActiveSide == BattleSide.Player ? BattleSide.Dealer : BattleSide.Player;

        public void PrepareNextDeck()
        {
            CardPool.Clear();
            DeckSize = Math.Min(BattleRules.MaximumDeckSize, DeckSize + BattleRules.DeckSizeStep);
            // предметы из старого шуза снова доступны в драфте
            _shoe.Clear();
            ResetDeckItems();
        }

        public void ResetBattle(int maximumHealth)
        {
            var initialStatus = new FighterStatus
            {
                Health = maximumHealth,
                MaximumHealth = maximumHealth
            };
            _player.status = initialStatus;
            _dealer.status = initialStatus;
            _player.hasBegunTurn = false;
            _dealer.hasBegunTurn = false;
            DeckSize = BattleRules.MinimumDeckSize;
            _shoe.Clear();
            CardPool.Clear();
            _draft.Clear();
            ActiveSide = BattleSide.Player;
            ResetRound();
            ResetDeckItems();
        }

        public void ResetHealth(int maximumHealth)
        {
            _player.status.MaximumHealth = _player.status.Health = maximumHealth;
            _dealer.status.MaximumHealth = _dealer.status.Health = maximumHealth;
        }

        public bool ApplyRoundDamage(BattleSide winner, int damage)
        {
            var loser = winner == BattleSide.Player ? _dealer : _player;
            loser.status.Health = Math.Max(0, loser.status.Health - damage);
            return loser.status.Health == 0;
        }

        public void ResetRound(bool clearPlayerHand = false, bool clearDealerHand = false)
        {
            // рука остается на столе пока сторона не дошла до лимита
            if (clearPlayerHand)
                _player.status.ClearHand();
            if (clearDealerHand)
                _dealer.status.ClearHand();
        }

        public void StartNextRound(BattleSide winner) =>
            ActiveSide = winner == BattleSide.Player ? BattleSide.Dealer : BattleSide.Player;

        private void ResetDeckItems()
        {
            _unassignedItems.Clear();
            if (_cardColors.HasItemColor)
            {
                for (var index = 0; index < _tableItems.Length; index++)
                {
                    if (_tableItems[index] != null)
                        _unassignedItems.Add(index);
                }
            }
        }
    }
}
