using System;
using System.Collections;
using Logic;
using UnityEngine;
using Visuals.Cards;
using Visuals.UI;

namespace Visuals
{
    internal sealed class BattleAnimationRecovery
    {
        private enum PresentationStep { None, DraftDeal, DraftReturn, TableDeal, PlayedCardTransfer, ItemReturn, CoinEntrance, CoinToss }

        private const float RecoveryGrace = 0.5f;
        private readonly BattleWait _presentationWait = new();
        private readonly MonoBehaviour _owner;
        private readonly BattleStateMachine _battle;
        private readonly CardPoolManager _cardPool;
        private readonly BattleCardPlay _play;
        private readonly CoinTossSequence _coin;
        private readonly Action _renderTable;
        private Coroutine _presentationRoutine;
        private PresentationStep _watchedStep;
        private bool _recoveringToss;

        internal BattleAnimationRecovery(MonoBehaviour owner, BattleStateMachine battle, CardPoolManager cardPool,
            BattleCardPlay play, CoinTossSequence coin, Action renderTable)
        {
            _owner = owner;
            _battle = battle;
            _cardPool = cardPool;
            _play = play;
            _coin = coin;
            _renderTable = renderTable;
        }

        internal void FinishToss() => _recoveringToss = false;

        private PresentationStep GetPresentationStep()
        {
            if (_play.IsTransferring)
                return PresentationStep.PlayedCardTransfer;

            return _battle.Phase switch
            {
                BattlePhase.DeckBuild when _cardPool.IsDraftReturning => PresentationStep.DraftReturn,
                BattlePhase.DeckBuild when _cardPool.IsDraftDealing => PresentationStep.DraftDeal,
                BattlePhase.ReturningItems => PresentationStep.ItemReturn,
                BattlePhase.CoinToss => PresentationStep.CoinToss,
                BattlePhase.Action when !_cardPool.AreOpenCardsReady(_battle) =>
                    PresentationStep.TableDeal,
                BattlePhase.AwaitingCoinToss when _coin.State == CoinTossSequence.PresentationState.TransitionToCoin =>
                    PresentationStep.CoinEntrance,
                _ => PresentationStep.None
            };
        }

        internal void Refresh()
        {
            if (!_owner.isActiveAndEnabled)
                return;

            PresentationStep step = GetPresentationStep();
            if (step == _watchedStep)
                return;

            Stop();
            if (step == PresentationStep.None)
                return;

            float duration = step switch
            {
                PresentationStep.DraftDeal => _cardPool.GetDraftDuration(_battle.DraftCount, returning: false),
                PresentationStep.DraftReturn => _cardPool.GetDraftDuration(_battle.DraftCount, returning: true),
                PresentationStep.TableDeal => _cardPool.GetTableDealDuration(),
                PresentationStep.PlayedCardTransfer => _cardPool.TransferDuration,
                PresentationStep.ItemReturn => _cardPool.ItemReturnDuration,
                PresentationStep.CoinEntrance => _coin.EntranceDuration,
                PresentationStep.CoinToss => _recoveringToss ? _coin.RecoveryDuration : _coin.TossDuration,
                _ => 0f
            };
            _watchedStep = step;
            _presentationWait.Duration = duration + RecoveryGrace;
            _presentationRoutine = _owner.StartCoroutine(RecoverPresentation(step));
        }

        internal void Stop()
        {
            if (_presentationRoutine != null)
                _owner.StopCoroutine(_presentationRoutine);
            _presentationRoutine = null;
            _presentationWait.Reset();
            _watchedStep = PresentationStep.None;
        }

        private IEnumerator RecoverPresentation(PresentationStep step)
        {
            // если анимация прервалась догоняем состояние боя
            yield return _presentationWait;
            _presentationRoutine = null;
            _watchedStep = PresentationStep.None;
            if (GetPresentationStep() != step)
            {
                _renderTable();
                yield break;
            }

            switch (step)
            {
                case PresentationStep.DraftDeal:
                    _cardPool.CompleteDraftDeal();
                    break;
                case PresentationStep.DraftReturn:
                    _cardPool.CompleteDraftReturn();
                    break;
                case PresentationStep.TableDeal:
                    _cardPool.CompleteTableDeal(_battle);
                    _renderTable();
                    break;
                case PresentationStep.PlayedCardTransfer:
                    _cardPool.FinishTransfer();
                    break;
                case PresentationStep.ItemReturn:
                    _cardPool.CompleteItemReturn();
                    break;
                case PresentationStep.CoinEntrance:
                    _coin.CompleteEntrance();
                    break;
                case PresentationStep.CoinToss:
                    if (_recoveringToss || !_coin.IsActive)
                        _coin.CompleteTossImmediately();
                    else
                    {
                        _recoveringToss = true;
                        _coin.RecoverToss();
                        Refresh();
                    }
                    break;
            }
        }
    }
}
