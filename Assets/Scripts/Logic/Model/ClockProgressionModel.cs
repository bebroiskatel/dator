using System;

namespace Logic.Model
{
    public enum ClockSector { Green, Yellow, Blue, Red }

    public sealed class ClockProgressionModel
    {
        public const int SectorCount = 4;

        private readonly float[] _playerChances;
        private readonly int _playerStartingDamage;
        private readonly int _dealerStartingDamage;
        private long _completedCycles;

        public ClockProgressionModel(float[] playerChances = null,
            int playerStartingDamage = BattleRules.PlayerStartingRoundDamage,
            int dealerStartingDamage = BattleRules.DealerStartingRoundDamage)
        {
            if (playerChances != null && playerChances.Length != SectorCount)
                throw new ArgumentException("Supply one chance per clock sector.", nameof(playerChances));

            _playerChances = playerChances == null ? CreateDefaultPlayerChances() : (float[])playerChances.Clone();
            _playerStartingDamage = Math.Max(1, playerStartingDamage);
            _dealerStartingDamage = Math.Max(1, dealerStartingDamage);
        }

        public ClockSector Sector { get; private set; }
        public long CurrentCycle => _completedCycles + 1;
        public int GetRoundDamage(BattleSide winner)
        {
            var startingDamage = winner == BattleSide.Player ? _playerStartingDamage : _dealerStartingDamage;
            var cycle = CurrentCycle;
            var earlyIncreases = (cycle >= 2 ? 1 : 0) + (cycle >= 4 ? 1 : 0) +
                (cycle >= 5 ? 1 : 0) + (cycle >= 8 ? 1 : 0);
            var regularIncreases = Math.Max(0L, cycle / 5 - 1);
            return (int)Math.Min(int.MaxValue, regularIncreases + startingDamage + earlyIncreases);
        }
        internal int DealerSkillPercent => 50 + 5 * (int)Math.Min(_completedCycles, 10L);

        internal void ResetRun()
        {
            _completedCycles = 0;
            Sector = ClockSector.Green;
        }

        public static float[] CreateDefaultPlayerChances() => new[] { 80f, 60f, 40f, 20f };

        public int GetCurrentHP() => GetUpcomingHP(0);

        public int GetUpcomingHP(int stepsAhead)
        {
            if ((uint)stepsAhead >= SectorCount)
                throw new ArgumentOutOfRangeException(nameof(stepsAhead));

            var position = (int)Sector + stepsAhead;
            var sectorIndex = position % SectorCount;
            var cycle = _completedCycles + position / SectorCount;
            if (cycle > int.MaxValue / 6L)
                return int.MaxValue;

            // после первого круга каждая четверка делений поднимает свою планку на 6
            var health = cycle == 0 ? sectorIndex switch
            {
                0 => BattleRules.StartingHealth,
                1 => 8,
                2 => 9,
                _ => 10
            } : 9L + (cycle - 1) * 6 + (sectorIndex == 3 ? 7 : sectorIndex * 2);

            return (int)Math.Min(int.MaxValue, health);
        }

        public void AdvanceClockSector()
        {
            Sector = (ClockSector)(((int)Sector + 1) % SectorCount);
            // часы идут дальше даже когда хп дошло до предела хранения
            if (Sector == ClockSector.Green && _completedCycles < long.MaxValue - 1)
                _completedCycles++;
        }

        private double GetPlayerFirstProbability() => Math.Clamp(_playerChances[(int)Sector], 0d, 100d) / 100d;

        public bool RollPlayerFirst(Random randomSource) => randomSource.NextDouble() < GetPlayerFirstProbability();
    }
}
