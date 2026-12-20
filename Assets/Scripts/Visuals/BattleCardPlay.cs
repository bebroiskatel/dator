using System;
using Logic;
using UnityEngine;
using Visuals.Cards;

namespace Visuals
{
    internal sealed class BattleCardPlay
    {
        private readonly MonoBehaviour _owner;
        private readonly BattleStateMachine _battle;
        private readonly CardPoolManager _cardPool;
        private readonly BattleAudio _sounds;

        internal event Action TransferStarted;
        internal bool IsTransferring { get; private set; }
        internal bool CanAcceptInput => _owner.isActiveAndEnabled && !IsTransferring && !BattleTime.IsPaused;
        internal bool CanPlay => CanAcceptInput && _battle.Phase == BattlePhase.Action && _cardPool.AreOpenCardsReady(_battle);

        internal BattleCardPlay(MonoBehaviour owner, BattleStateMachine battle, CardPoolManager cardPool, BattleAudio sounds)
        {
            _owner = owner;
            _battle = battle;
            _cardPool = cardPool;
            _sounds = sounds;
        }

        internal void CompleteTransfer() => IsTransferring = false;

        internal bool TryPlayCard(BattleSide side, int slotIndex, CardAction action)
        {
            var selectedCard = _battle.GetSlotCard(slotIndex);
            if (!CanPlay || !selectedCard.HasValue || !_cardPool.IsReady(slotIndex))
                return false;

            // показываем новый ход только когда сыгранная карта долетела
            IsTransferring = true;
            var previousMana = _battle.Player.Mana;
            if (!_battle.ResolveCard(side, slotIndex, action))
            {
                IsTransferring = false;
                return false;
            }

            if (_battle.Player.Mana > previousMana && !selectedCard.Value.IsItem && _battle.Phase == BattlePhase.Action)
                _sounds.RestoreMana();
            _cardPool.SetCombatInput(false);

            var destination = action switch
            {
                CardAction.Bottom => _cardPool.Shoe,
                CardAction.Push => side == BattleSide.Player ? _cardPool.DealerZone : _cardPool.PlayerZone,
                _ => side == BattleSide.Player ? _cardPool.PlayerZone : _cardPool.DealerZone
            };
            _cardPool.Transfer(slotIndex, destination, selectedCard.Value);
            TransferStarted?.Invoke();
            return true;
        }
    }
}
