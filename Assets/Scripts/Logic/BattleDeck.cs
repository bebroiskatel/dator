using System.Collections.Generic;
using Logic.Model;

namespace Logic
{
    internal sealed class BattleDeck
    {
        private readonly List<CardData> _cards = new List<CardData>();

        public int Count => _cards.Count;

        public void AddDraft(IReadOnlyList<CardData> draft) => _cards.AddRange(draft);

        public bool TryDraw(out CardData card)
        {
            if (_cards.Count == 0)
            {
                card = default;
                return false;
            }

            card = _cards[0];
            _cards.RemoveAt(0);
            return true;
        }

        public void ReturnToBottom(CardData card) => _cards.Add(card);

        public void Clear() => _cards.Clear();
    }
}
