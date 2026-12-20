using System;
using System.Collections.Generic;
using Logic.Model;

namespace Logic
{
    internal sealed class BattleCardPool
    {
        private readonly CardData?[] _cardsBySlot = new CardData?[BattleRules.ActiveCardSlots];
        private readonly List<int> _slotsInDealOrder = new List<int>(BattleRules.ActiveCardSlots);

        public int Count => _slotsInDealOrder.Count;
        public int OldestSlot => Count > 0 ? _slotsInDealOrder[0] : -1;

        public CardData? GetCard(int slotIndex) =>
            slotIndex >= 0 && slotIndex < _cardsBySlot.Length ? _cardsBySlot[slotIndex] : null;

        internal bool TryReorder(int fromSlot, int toSlot, CardReorderMode mode)
        {
            if (!CardRowOrder.CanMove(fromSlot, toSlot, _cardsBySlot.Length, mode) ||
                !_cardsBySlot[fromSlot].HasValue)
                return false;

            CardRowOrder.Move(_cardsBySlot, fromSlot, toSlot, mode);
            // перестановка не должна менять какая карта пришла первой
            for (var index = 0; index < _slotsInDealOrder.Count; index++)
                _slotsInDealOrder[index] = CardRowOrder.GetDestinationSlot(_slotsInDealOrder[index], fromSlot, toSlot, mode);
            return true;
        }

        public void Refill(BattleDeck deck)
        {
            for (var slotIndex = 0; slotIndex < _cardsBySlot.Length; slotIndex++)
            {
                if (!_cardsBySlot[slotIndex].HasValue && !TryRefillSlot(slotIndex, deck))
                    return;
            }
        }

        public bool TryRefillSlot(int slotIndex, BattleDeck deck)
        {
            if (_cardsBySlot[slotIndex].HasValue || !deck.TryDraw(out CardData card))
                return false;

            _cardsBySlot[slotIndex] = card;
            _slotsInDealOrder.Add(slotIndex);
            return true;
        }

        public void ReplaceLastItem(BattleDeck deck)
        {
            var slot = OldestSlot;
            if (Count != 1 || GetCard(slot) is not { IsItem: true } item)
                return;

            // чтобы использованный предмет сразу не вернулся в ряд
            ConsumeCard(slot);
            Refill(deck);
            deck.ReturnToBottom(item);
        }

        public bool HasOnlyItems()
        {
            foreach (var slot in _slotsInDealOrder)
                if (!_cardsBySlot[slot].Value.IsItem)
                    return false;

            return Count > 0;
        }

        public void ConsumeCard(int slotIndex)
        {
            _cardsBySlot[slotIndex] = null;
            _slotsInDealOrder.Remove(slotIndex);
        }

        public void Clear()
        {
            Array.Clear(_cardsBySlot, 0, _cardsBySlot.Length);
            _slotsInDealOrder.Clear();
        }
    }
}
