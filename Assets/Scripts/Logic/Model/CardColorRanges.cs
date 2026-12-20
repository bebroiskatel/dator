using System;

namespace Logic.Model
{
    public readonly struct CardColorRange
    {
        public CardColor Color { get; }
        public int MinimumRank { get; }
        public int MaximumRank { get; }

        public CardColorRange(CardColor color, int minimumRank, int maximumRank)
        {
            Color = color;
            MinimumRank = Math.Clamp(Math.Min(minimumRank, maximumRank), CardData.MinimumRank, CardData.AceRank);
            MaximumRank = Math.Clamp(Math.Max(minimumRank, maximumRank), CardData.MinimumRank, CardData.AceRank);
        }
    }

    public sealed class CardColorRanges
    {
        private readonly CardColorRange[] ranges;
        internal bool HasItemColor { get; }

        public CardColorRanges(params CardColorRange[] ranges)
        {
            if (ranges == null || ranges.Length == 0)
                throw new ArgumentException("Specify at least one rank range.", nameof(ranges));

            HasItemColor = Array.Exists(ranges, range => range.Color == CardColor.Blue);
            // синий занят предметами поэтому его нет среди числовых карт
            this.ranges = Array.FindAll(ranges, range => range.Color != CardColor.Blue);
            if (this.ranges.Length == 0)
                throw new ArgumentException("Specify at least one numeric card color.", nameof(ranges));
        }

        internal CardColor PickDraftColor(Random random) => ranges[random.Next(ranges.Length)].Color;

        internal CardData Roll(CardColor color, Random random)
        {
            foreach (var range in ranges)
            {
                if (range.Color == color)
                    return new CardData(color, random.Next(range.MinimumRank, range.MaximumRank + 1));
            }

            throw new ArgumentOutOfRangeException(nameof(color), color, "Card color is missing from the configured ranges.");
        }

    }
}
