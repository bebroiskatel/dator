namespace Logic.Model
{
    public readonly struct ItemStatChanges
    {
        public int Score { get; }
        public int Health { get; }
        public int Mana { get; }

        public ItemStatChanges(int score, int health, int mana)
        {
            Score = score;
            Health = health;
            Mana = mana;
        }
    }

    public sealed class BattleItem
    {
        public ItemStatChanges Recipient { get; }
        public bool FillRecipientMana { get; }
        public int ManaCost { get; }
        public bool LimitScoreGainNearTarget { get; }
        public bool RecipientPaysManaCost { get; }

        public BattleItem(ItemStatChanges recipient, bool fillRecipientMana, int manaCost,
            bool limitScoreGainNearTarget = false, bool recipientPaysManaCost = false)
        {
            Recipient = recipient;
            FillRecipientMana = fillRecipientMana;
            ManaCost = System.Math.Max(0, manaCost);
            LimitScoreGainNearTarget = limitScoreGainNearTarget;
            RecipientPaysManaCost = recipientPaysManaCost;
        }

        internal bool ChargeOpponent(CardAction action) => RecipientPaysManaCost && action == CardAction.Push;

        internal int GetScoreChange(int currentScore) =>
            LimitScoreGainNearTarget && currentScore == BattleRules.TargetScore - 1
                ? System.Math.Min(Recipient.Score, 1)
                : Recipient.Score;
    }
}
