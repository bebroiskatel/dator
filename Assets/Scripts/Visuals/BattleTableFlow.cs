using System;
using Logic;
using UnityEngine;
using Visuals.Cards;
using Visuals.UI;

namespace Visuals
{
    internal sealed class BattleTableFlow : IDisposable
    {
        private readonly BattleStateMachine _battle;
        private readonly BattleHud _battleHud;
        private readonly CardPoolManager _cardPool;
        private readonly BattleAudio _sounds;
        private readonly CoinTossSequence _coin;
        private readonly BattleCardPlay _play;
        private readonly BattleAnimationRecovery _recovery;
        private readonly BattleOpeningToss _opening;
        private readonly BattleTurnSchedule _turnSchedule;

        internal BattleCardDrag Drag { get; }

        internal BattleTableFlow(MonoBehaviour owner, BattleStateMachine battle, BattleHud battleHud,
            CardPoolManager cardPool, BattleAudio sounds, BattleTableMotion tableMotion, BattleTurnSchedule turnSchedule)
        {
            _battle = battle;
            _battleHud = battleHud;
            _cardPool = cardPool;
            _sounds = sounds;
            _turnSchedule = turnSchedule;
            _coin = battleHud.Clock.Coin;
            _play = new BattleCardPlay(owner, battle, cardPool, sounds);
            Drag = new BattleCardDrag(battle, battleHud, cardPool, _play, sounds);
            Drag.Reordered += RenderTable;
            _recovery = new BattleAnimationRecovery(owner, battle, cardPool, _play, _coin, RenderTable);
            _play.TransferStarted += _recovery.Refresh;
            _opening = new BattleOpeningToss(owner, battle, battleHud, cardPool, sounds, _play, _recovery);
            turnSchedule.Initialize(owner, battle, cardPool, _play, sounds, tableMotion, battleHud.Clock.Progression);
            cardPool.CardArrived += OnCardArrived;
            cardPool.CardTransferred += OnCardTransferred;
            cardPool.DraftDealt += OnDraftDealt;
            cardPool.DraftReturned += CommitDeck;
            cardPool.ItemsReturned += OnItemsReturned;
        }

        internal void Start()
        {
            _battle.Changed += RenderTable;
            _battle.Start();
        }

        private void CommitDeck() => _battle.CommitDeck();
        private void OnItemsReturned() => _battle.CompleteItemReturn();

        internal void Next()
        {
            if (!_play.CanAcceptInput)
                return;

            switch (_battle.Phase)
            {
                case BattlePhase.AwaitingCoinToss:
                    _coin.TryToss();
                    _recovery.Refresh();
                    break;
                case BattlePhase.DeckBuild:
                    if (_battle.DraftCount == 0)
                    {
                        _sounds.Click();
                        _battle.PrepareDraft();
                    }
                    else if (_cardPool.IsDraftReady)
                    {
                        _sounds.Click();
                        _battleHud.RenderTurnControls(_battle, false);
                        _cardPool.ReturnDraftToShoe();
                        _coin.Start();
                        _recovery.Refresh();
                    }
                    break;
                case BattlePhase.BossProgression:
                case BattlePhase.RunOver:
                    _sounds.Click();
                    _cardPool.ClearPlayedCards();
                    _battle.Start();
                    break;
            }
        }

        private void OnCardArrived()
        {
            if (_play.IsTransferring)
                return;

            if (_battle.Phase == BattlePhase.Action)
            {
                var ready = _play.CanPlay;
                _cardPool.SetCombatInput(ready && _battle.ActiveSide == BattleSide.Player, canHover: true);
                if (ready)
                {
                    _battleHud.Render(_battle, false);
                    _turnSchedule.ScheduleDealerTurn();
                }
            }
            _recovery.Refresh();
        }

        private void OnCardTransferred()
        {
            _play.CompleteTransfer();
            RenderTable();
        }

        private void OnDraftDealt()
        {
            _battleHud.Render(_battle, true);
            _recovery.Refresh();
        }

        private void RenderTable()
        {
            _battleHud.RenderRunProgress(_battle.ClearedCycles);
            if (_play.IsTransferring || Drag.IsReordering)
                return;

            _cardPool.Sync(_battle);
            if (_battle.Phase == BattlePhase.Action)
                _cardPool.SetCombatInput(_play.CanPlay && _battle.ActiveSide == BattleSide.Player, canHover: true);
            var buttonReady = _battle.Phase switch
            {
                BattlePhase.DeckBuild => _battle.DraftCount == 0 || _cardPool.IsDraftReady,
                BattlePhase.BossProgression or BattlePhase.RunOver => true,
                _ => false
            };
            var cardsInFlight = _battle.Phase == BattlePhase.Action &&
                !_cardPool.AreOpenCardsReady(_battle);
            _battleHud.Render(_battle, buttonReady, cardsInFlight);
            _opening.Refresh();
            if (_battle.Phase == BattlePhase.RoundResult)
                _turnSchedule.ScheduleRoundContinuation();
            else
                _turnSchedule.ScheduleDealerTurn();
            _recovery.Refresh();
        }

        internal void Resume()
        {
            if (_play.IsTransferring)
                _recovery.Refresh();
            else
                RenderTable();
        }

        internal void Suspend()
        {
            _recovery.Stop();
            _turnSchedule.Stop();
        }

        public void Dispose()
        {
            Drag.Dispose();
            _battle.Changed -= RenderTable;
            _cardPool.CardArrived -= OnCardArrived;
            _cardPool.CardTransferred -= OnCardTransferred;
            _cardPool.DraftDealt -= OnDraftDealt;
            _cardPool.DraftReturned -= CommitDeck;
            _cardPool.ItemsReturned -= OnItemsReturned;
            _opening.Dispose();
        }
    }
}
