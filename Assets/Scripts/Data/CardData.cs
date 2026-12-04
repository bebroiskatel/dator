namespace Data
{
    [System.Serializable]
    public struct CardData
    {
        public sbyte suitIndex; //0-cl 1-di 2-he 3-sp
        public sbyte valueIndex; //0-ace 1-two etc 12-king (card-x-13)
        public sbyte scoreValue; //11-ace 10-faces else - nominal

        private static readonly string[] SuitNames = { "clubs", "diamonds", "hearts", "spades" };
        
        public bool IsAce => valueIndex == 0;

        public CardData(sbyte suitIndex, sbyte valueIndex)
        {
            this.suitIndex = suitIndex;
            this.valueIndex = valueIndex;
            scoreValue = CalcScore(valueIndex);
        }

        private static sbyte CalcScore(sbyte value)
        {
            if (value == 0) return 11; //туз 
            if (value >= 9) return 10; //рожы
            return (sbyte)(value + 1); //остальное
        }

        public override string ToString()
        {
            var spriteNumber = valueIndex == 0 ? 14 : valueIndex + 1;
            return $"card-{SuitNames[suitIndex]}-{spriteNumber}";
        }
    }
}
