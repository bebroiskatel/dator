using System;
using Logic.Model;

namespace Logic
{
    public readonly struct RoundResult
    {
        public BattleSide Winner { get; }
        public int PlayerHealthLost { get; }
        public int DealerHealthLost { get; }
        public bool EndsBattle { get; }
        public bool PlayerReachedScoreLimit { get; }
        public bool DealerReachedScoreLimit { get; }

        internal RoundResult(BattleSide winner, int playerHealthLost, int dealerHealthLost, bool endsBattle,
            bool playerReachedScoreLimit, bool dealerReachedScoreLimit)
        {
            Winner = winner;
            PlayerHealthLost = playerHealthLost;
            DealerHealthLost = dealerHealthLost;
            EndsBattle = endsBattle;
            PlayerReachedScoreLimit = playerReachedScoreLimit;
            DealerReachedScoreLimit = dealerReachedScoreLimit;
        }
    }

    public sealed class BattleStateMachine
    {
        private readonly BattleContext _context;
        private readonly Random _dealerRandom;
        private readonly ClockProgressionModel _progression;
        private bool _hasStarted;
        private bool _isChanging;

        public BattleStateMachine(int seed, CardColorRanges cardColors, BattleItem[] tableItems = null)
            : this(seed, cardColors, tableItems, new ClockProgressionModel())
        {
        }

        internal BattleStateMachine(int seed, CardColorRanges cardColors, BattleItem[] tableItems, ClockProgressionModel progression)
        {
            if (cardColors == null)
                throw new ArgumentNullException(nameof(cardColors));

            // чтобы одинаковый seed и ходы давали тот же бой
            _context = new BattleContext(new Random(seed), cardColors, tableItems);
            _dealerRandom = new Random(seed ^ 104729);
            this._progression = progression;
        }

        public event Action Changed;

        public BattlePhase Phase { get; private set; }
        public FighterStatus Player => _context.Player;
        public FighterStatus Dealer => _context.Dealer;
        public BattleSide ActiveSide => _context.ActiveSide;
        public BattleSide? OpeningSide { get; private set; }
        public RoundResult? Result { get; private set; }
        public BattleSide? RoundWinner => Result?.Winner;
        public int OpenSlot => HasCardsOnTable ? _context.CardPool.OldestSlot : -1;
        public int ActiveCardCount => HasCardsOnTable ? _context.CardPool.Count : 0;
        public int DeckSize => _context.DeckSize;
        public int DraftCount => _context.DraftCount;
        public long CurrentCycle => _progression.CurrentCycle;
        public int GetRoundDamage(BattleSide winner) => _progression.GetRoundDamage(winner);
        internal int DealerSkillPercent => _progression.DealerSkillPercent;
        internal int RollDealerDecision(int choices) => _dealerRandom.Next(choices);
        public long ClearedCycles { get; private set; }
        public float DamageProgress => Dealer.MaximumHealth > 0
            ? 1f - (float)Dealer.Health / Dealer.MaximumHealth
            : 0f;
        public bool CanPush => Phase == BattlePhase.Action && _context.CanPush;
        private bool HasCardsOnTable => Phase is BattlePhase.AwaitingCoinToss or BattlePhase.CoinToss or BattlePhase.Action;

        public CardColor GetDraftColor(int index) => _context.GetDraftColor(index);
        public CardData? GetSlotCard(int slotIndex) => _context.CardPool.GetCard(slotIndex);
        public bool IsSlotOccupied(int slotIndex) => GetSlotCard(slotIndex).HasValue;
        private BattleItem GetTableItem(int index) => _context.GetTableItem(index);

        public bool Start()
        {
            if (_hasStarted && Phase is not (BattlePhase.BossProgression or BattlePhase.RunOver))
                return false;

            return TryChange(() =>
            {
                if (_hasStarted && Phase == BattlePhase.BossProgression)
                    _progression.AdvanceClockSector();
                else
                {
                    _progression.ResetRun();
                    ClearedCycles = 0;
                }
                _context.ResetBattle(_progression.GetCurrentHP());
                Result = null;
                OpeningSide = null;
                _hasStarted = true;
                Phase = BattlePhase.DeckBuild;
                return true;
            });
        }

        public bool TryStartOpeningToss() => InPhase(BattlePhase.AwaitingCoinToss) && TryChange(() =>
        {
            OpeningSide = _context.RollOpeningSide(_progression);
            Phase = BattlePhase.CoinToss;
            return true;
        });

        internal bool AdvanceClockSector() => _hasStarted && Phase == BattlePhase.DeckBuild &&
            TryChange(() =>
            {
                _progression.AdvanceClockSector();
                _context.ResetHealth(_progression.GetCurrentHP());
                return true;
            });

        public bool PrepareDraft() => InPhase(BattlePhase.DeckBuild) && TryChange(_context.TryPrepareDraft);

        internal bool CompleteItemReturn() => InPhase(BattlePhase.ReturningItems) && TryChange(() =>
        {
            _context.PrepareNextDeck();
            Phase = BattlePhase.DeckBuild;
            return _context.TryPrepareDraft();
        });

        public bool MoveDraftCard(int fromIndex, int toIndex) =>
            ReorderDraftCard(fromIndex, toIndex, CardReorderMode.Shift);

        internal bool ReorderDraftCard(int fromIndex, int toIndex, CardReorderMode mode) =>
            InPhase(BattlePhase.DeckBuild) && TryChange(() => _context.TryMoveDraftCard(fromIndex, toIndex, mode));

        internal bool ReorderCombatCard(int fromSlot, int toSlot, CardReorderMode mode) =>
            InPhase(BattlePhase.Action) && ActiveSide == BattleSide.Player &&
            TryChange(() => _context.CardPool.TryReorder(fromSlot, toSlot, mode));

        public bool CommitDeck() => InPhase(BattlePhase.DeckBuild) && TryChange(() =>
        {
            if (!_context.TryBuildDeck())
                return false;

            if (OpeningSide.HasValue)
                BeginTurn();
            else
                Phase = BattlePhase.AwaitingCoinToss;
            return true;
        });

        public bool CompleteOpeningToss() => InPhase(BattlePhase.CoinToss) && TryChange(() =>
        {
            _context.SetOpeningSide(OpeningSide.Value);
            BeginTurn();
            return true;
        });

        public bool ResolveCard(BattleSide side, CardAction action) => ResolveCard(side, OpenSlot, action);

        private CardActionBlock GetCardActionBlock(BattleSide side, int slotIndex, CardAction action) =>
            EvaluateCardAction(side, slotIndex, action, out _, out _);

        private CardActionBlock EvaluateCardAction(BattleSide side, int slotIndex, CardAction action,
            out BattleItem item, out long requiredMana)
        {
            item = null;
            requiredMana = 0;
            if (!InPhase(BattlePhase.Action))
                return CardActionBlock.CombatNotStarted;
            if (side != ActiveSide)
                return CardActionBlock.WrongTurn;
            if (GetSlotCard(slotIndex) is not { } card)
                return CardActionBlock.CardUnavailable;

            if (action == CardAction.Bottom)
                return CardActionBlock.None;
            if (action is not (CardAction.Take or CardAction.Push))
                return CardActionBlock.InvalidAction;
            if (card.ItemIndex is { } itemIndex)
            {
                item = GetTableItem(itemIndex);
                if (item == null)
                    return CardActionBlock.CardUnavailable;
            }

            requiredMana = _context.GetRequiredMana(action, item);
            return requiredMana == 0 ? CardActionBlock.None : CardActionBlock.NotEnoughMana;
        }

        internal CardActionPreview PreviewCardAction(BattleSide side, int slotIndex, CardAction action)
        {
            var block = EvaluateCardAction(side, slotIndex, action, out var item, out var requiredMana);
            if (block != CardActionBlock.None)
                return new CardActionPreview(block, requiredMana: requiredMana);

            var card = GetSlotCard(slotIndex).Value;
            var playerAfter = Player;
            var dealerAfter = Dealer;
            if (side == BattleSide.Player)
                BattleContext.ApplyCardStats(card, action, item, ref playerAfter, ref dealerAfter);
            else
                BattleContext.ApplyCardStats(card, action, item, ref dealerAfter, ref playerAfter);

            var winner = FindWinner(playerAfter, dealerAfter, side);
            var damage = winner.HasValue ? GetRoundDamage(winner.Value) : 0;
            var costs = BattleContext.GetManaCosts(action, item);
            return new CardActionPreview(block, playerAfter, dealerAfter, winner, damage,
                actorManaCost: costs.actor, targetManaCost: costs.target);
        }

        public bool ResolveCard(BattleSide side, int slotIndex, CardAction action) =>
            GetCardActionBlock(side, slotIndex, action) == CardActionBlock.None && TryChange(() =>
        {
            var playerHealth = Player.Health;
            var dealerHealth = Dealer.Health;
            if (!_context.TryPlayCard(slotIndex, action))
                return false;

            // последняя карта еще может закончить раунд до нового драфта
            var roundEnded = TryFinishRound(playerHealth, dealerHealth);
            _context.RefillAfterPlay(slotIndex);
            if (!roundEnded)
            {
                _context.AdvanceCardTurn();
                ContinuePlay();
            }

            return true;
        });

        public bool ContinueAfterRound() => InPhase(BattlePhase.RoundResult) && TryChange(() =>
        {
            var finishedRound = Result.Value;
            _context.ResetRound(finishedRound.PlayerReachedScoreLimit, finishedRound.DealerReachedScoreLimit);
            if (finishedRound.EndsBattle)
                Phase = finishedRound.Winner == BattleSide.Player ? BattlePhase.BossProgression : BattlePhase.RunOver;
            else
            {
                _context.StartNextRound(finishedRound.Winner);
                Result = null;
                ContinuePlay();
            }

            return true;
        });

        private bool InPhase(BattlePhase phase) => _hasStarted && Phase == phase;
        private bool TryChange(Func<bool> change)
        {
            // один ход дает одно уведомление и не может запустить себя снова
            if (_isChanging)
                return false;

            _isChanging = true;
            try
            {
                if (!change())
                    return false;
                Changed?.Invoke();
                return true;
            }
            finally
            {
                _isChanging = false;
            }
        }

        private void BeginTurn()
        {
            _context.BeginTurn();
            Phase = BattlePhase.Action;
        }

        private void ContinuePlay()
        {
            if (_context.ShouldReturnItems)
            {
                Phase = BattlePhase.ReturningItems;
                return;
            }

            if (_context.CardPool.Count == 0)
            {
                _context.PrepareNextDeck();
                Phase = BattlePhase.DeckBuild;
                return;
            }

            BeginTurn();
        }

        private bool TryFinishRound(int playerHealth, int dealerHealth)
        {
            if (FindWinner(Player, Dealer, ActiveSide) is not { } winner)
                return false;

            var endsBattle = _context.ApplyRoundDamage(winner, GetRoundDamage(winner));
            // засчитываем круг сразу чтобы выход во время анимации не забрал рекорд
            if (endsBattle && winner == BattleSide.Player && _progression.Sector == ClockSector.Red &&
                ClearedCycles < long.MaxValue)
                ClearedCycles++;

            Result = new RoundResult(winner, Math.Max(0, playerHealth - Player.Health),
                Math.Max(0, dealerHealth - Dealer.Health), endsBattle,
                Player.Score >= BattleRules.TargetScore, Dealer.Score >= BattleRules.TargetScore);
            Phase = BattlePhase.RoundResult;
            return true;
        }

        private static BattleSide? FindWinner(FighterStatus player, FighterStatus dealer, BattleSide activeSide)
        {
            // сначала проверяем хп, при обоюдном нуле проигрывает тот кто сыграл карту
            if (player.Health == 0 && dealer.Health == 0)
                return activeSide == BattleSide.Player ? BattleSide.Dealer : BattleSide.Player;
            if (player.Health == 0)
                return BattleSide.Dealer;
            if (dealer.Health == 0)
                return BattleSide.Player;
            if (player.Score == BattleRules.TargetScore || dealer.Score > BattleRules.TargetScore)
                return BattleSide.Player;
            if (dealer.Score == BattleRules.TargetScore || player.Score > BattleRules.TargetScore)
                return BattleSide.Dealer;
            return null;
        }
    }
}
