using System;

namespace Logic.Model
{
    public readonly struct CardData
    {
        public const int MinimumRank = 2;
        public const int JackRank = 11;
        public const int QueenRank = 12;
        public const int KingRank = 13;
        public const int AceRank = 14;

        public CardColor Color { get; }
        public int Rank { get; }
        public int? ItemIndex { get; }
        public bool IsItem => ItemIndex.HasValue;
        public int Value => IsItem ? 0 : IsAce ? 1 : Math.Min(Rank, 10);
        public bool IsAce => !IsItem && Rank == AceRank;

        internal CardData(CardColor color, int rank)
        {
            Color = color;
            Rank = rank;
            ItemIndex = null;
        }

        private CardData(int itemIndex)
        {
            Color = CardColor.Blue;
            Rank = 0;
            ItemIndex = itemIndex;
        }

        internal static CardData CreateItem(int itemIndex) => new CardData(itemIndex);
    }
}
