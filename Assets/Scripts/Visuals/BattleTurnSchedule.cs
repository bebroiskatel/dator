using System;
using System.Collections;
using Logic;
using Logic.Model;
using UnityEngine;
using Visuals.Cards;
using Visuals.UI;

namespace Visuals
{
    [Serializable]
    internal sealed class BattleTurnSchedule
    {
        [SerializeField, Min(0f)] private float dealerTurnDelayMin = 0.4f;
        [SerializeField, Min(0f)] private float dealerTurnDelayMax = 0.9f;
        [SerializeField, Min(0.1f)] private float roundResultDuration = 1.25f;

        private readonly BattleWait _dealerTurnWait = new();
        private readonly BattleWait _roundResultWait = new();
        private MonoBehaviour _owner;
        private BattleStateMachine _battle;
        private CardPoolManager _cardPool;
        private BattleCardPlay _play;
        private BattleAudio _sounds;
        private BattleTableMotion _tableMotion;
        private ClockProgressionModel _progression;
        private Coroutine _dealerTurnRoutine;
        private Coroutine _roundResultRoutine;

        private bool CanScheduleDealerTurn => _play.CanPlay && _battle.ActiveSide == BattleSide.Dealer;

        internal void Initialize(MonoBehaviour owner, BattleStateMachine battle, CardPoolManager cardPool,
            BattleCardPlay play, BattleAudio sounds, BattleTableMotion tableMotion, ClockProgressionModel progression)
        {
            _owner = owner;
            _battle = battle;
            _cardPool = cardPool;
            _play = play;
            _sounds = sounds;
            _tableMotion = tableMotion;
            _progression = progression;
        }

        internal void Stop()
        {
            Stop(ref _dealerTurnRoutine, _dealerTurnWait);
            Stop(ref _roundResultRoutine, _roundResultWait);
        }

        private void Stop(ref Coroutine routine, BattleWait wait)
        {
            if (routine != null)
                _owner.StopCoroutine(routine);
            routine = null;
            wait.Reset();
        }

        internal void ScheduleDealerTurn()
        {
            if (_dealerTurnRoutine != null || !CanScheduleDealerTurn)
                return;

            var minimum = Mathf.Max(0f, dealerTurnDelayMin);
            var maximum = Mathf.Max(minimum, dealerTurnDelayMax);
            _dealerTurnWait.Duration = UnityEngine.Random.Range(minimum, maximum);
            _dealerTurnRoutine = _owner.StartCoroutine(WaitForDealerTurn());
        }

        private IEnumerator WaitForDealerTurn()
        {
            // ждем хотя бы кадр чтобы дилер не сыграл прямо из колбэка прилета
            yield return _dealerTurnWait;
            _dealerTurnRoutine = null;
            if (!CanScheduleDealerTurn)
                yield break;

            var decision = DealerTurn.ChooseCard(_battle);
            _play.TryPlayCard(BattleSide.Dealer, decision.slot, decision.action);
        }

        internal void ScheduleRoundContinuation()
        {
            if (!_owner.isActiveAndEnabled || _roundResultRoutine != null)
                return;

            _roundResultWait.Duration = roundResultDuration;
            _tableMotion.RoundResult(_battle.RoundWinner == BattleSide.Player);
            if (_battle.Result != null) _sounds.Resolve(_battle.Result.Value, _progression.Sector);
            _roundResultRoutine = _owner.StartCoroutine(WaitForRoundResult());
        }

        private IEnumerator WaitForRoundResult()
        {
            yield return _roundResultWait;
            _roundResultRoutine = null;
            var result = _battle.Result.Value;
            _cardPool.ClearPlayedCards(result.PlayerReachedScoreLimit, result.DealerReachedScoreLimit);
            if (_battle.ContinueAfterRound() && _battle.Phase == BattlePhase.BossProgression)
            {
                _cardPool.ClearPlayedCards();
                _battle.Start();
            }
        }
    }
}