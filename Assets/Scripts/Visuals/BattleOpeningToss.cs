using System;
using Logic;
using UnityEngine;
using Visuals.Cards;
using Visuals.UI;

namespace Visuals
{
    internal sealed class BattleOpeningToss : IDisposable
    {
        private readonly MonoBehaviour _owner;
        private readonly BattleStateMachine _battle;
        private readonly BattleHud _battleHud;
        private readonly CardPoolManager _cardPool;
        private readonly BattleAudio _sounds;
        private readonly BattleCardPlay _play;
        private readonly BattleAnimationRecovery _recovery;
        private readonly CoinTossSequence _coin;

        internal BattleOpeningToss(MonoBehaviour owner, BattleStateMachine battle, BattleHud battleHud,
            CardPoolManager cardPool, BattleAudio sounds, BattleCardPlay play, BattleAnimationRecovery recovery)
        {
            _owner = owner;
            _battle = battle;
            _battleHud = battleHud;
            _cardPool = cardPool;
            _sounds = sounds;
            _play = play;
            _recovery = recovery;
            _coin = battleHud.Clock.Coin;
            battleHud.Clock.BindBattle(CanPresentOpeningCoin, CanOfferOpeningToss, RollOpeningToss, AdvanceClockSector);
            _coin.TossFinished += ShowOpeningResult;
            _coin.Exited += DealOpeningCards;
            _coin.ClockRestored += FinishOpeningToss;
        }

        private bool CanOfferOpeningToss() => _play.CanAcceptInput && _battle.Phase == BattlePhase.AwaitingCoinToss;

        private bool CanPresentOpeningCoin() => CanOfferOpeningToss() ||
                                                _play.CanAcceptInput && _battle.Phase == BattlePhase.DeckBuild &&
                                                _cardPool.IsDraftReturning &&
                                                !_battle.OpeningSide.HasValue;

        internal void Refresh()
        {
            if (CanPresentOpeningCoin())
                _coin.Start();
            _coin.RefreshInput();
        }

        private bool? RollOpeningToss()
        {
            if (!CanOfferOpeningToss() || !_battle.TryStartOpeningToss())
                return null;
            _sounds.LaunchCoin();
            return _battle.OpeningSide == BattleSide.Player;
        }

        private void AdvanceClockSector() => _battle.AdvanceClockSector();

        private void ShowOpeningResult(bool playerFirst)
        {
            _sounds.LandCoin();
            _battleHud.ShowOpeningResult(playerFirst);
        }

        private void DealOpeningCards()
        {
            if (_owner.isActiveAndEnabled && _battle.Phase == BattlePhase.CoinToss)
                _cardPool.DealOpeningCards(_battle);
        }

        private void FinishOpeningToss()
        {
            _recovery.FinishToss();
            _battle.CompleteOpeningToss();
        }

        public void Dispose()
        {
            _coin.TossFinished -= ShowOpeningResult;
            _coin.Exited -= DealOpeningCards;
            _coin.ClockRestored -= FinishOpeningToss;
        }
    }
}