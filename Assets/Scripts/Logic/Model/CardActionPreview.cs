using System;

namespace Logic.Model
{
    internal enum CardActionBlock
    {
        None,
        CombatNotStarted,
        WrongTurn,
        CardUnavailable,
        NotEnoughMana,
        InvalidAction
    }

    internal readonly struct CardActionPreview
    {
        internal CardActionBlock Block { get; }
        internal FighterStatus Player { get; }
        internal FighterStatus Dealer { get; }
        internal BattleSide? RoundWinner { get; }
        internal bool EndsBattle { get; }
        internal long RequiredMana { get; }
        internal long ActorManaCost { get; }
        internal int TargetManaCost { get; }
        internal int PlayerHealthAfterAction { get; }
        internal int DealerHealthAfterAction { get; }

        internal CardActionPreview(CardActionBlock block, FighterStatus player = default, FighterStatus dealer = default,
            BattleSide? roundWinner = null, int roundDamage = 0, long requiredMana = 0,
            long actorManaCost = 0, int targetManaCost = 0)
        {
            Block = block;
            Player = player;
            Dealer = dealer;
            RoundWinner = roundWinner;
            RequiredMana = requiredMana;
            ActorManaCost = actorManaCost;
            TargetManaCost = targetManaCost;
            PlayerHealthAfterAction = roundWinner == BattleSide.Dealer ? Math.Max(0, player.Health - roundDamage) : player.Health;
            DealerHealthAfterAction = roundWinner == BattleSide.Player ? Math.Max(0, dealer.Health - roundDamage) : dealer.Health;
            EndsBattle = roundWinner.HasValue &&
                (roundWinner.Value == BattleSide.Player ? dealer.Health : player.Health) <= roundDamage;
        }
    }
}
