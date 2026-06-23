using System;

namespace NCoinPoker.Core
{
    public enum Suit
    {
        Clubs = 0,
        Diamonds = 1,
        Hearts = 2,
        Spades = 3
    }

    public enum Rank
    {
        Two = 2,
        Three = 3,
        Four = 4,
        Five = 5,
        Six = 6,
        Seven = 7,
        Eight = 8,
        Nine = 9,
        Ten = 10,
        Jack = 11,
        Queen = 12,
        King = 13,
        Ace = 14
    }

    public readonly struct Card : IEquatable<Card>
    {
        public Card(Suit suit, Rank rank)
        {
            Suit = suit;
            Rank = rank;
        }

        public Suit Suit { get; }
        public Rank Rank { get; }
        public int RankValue => (int)Rank;

        public int SpriteIndex => ((int)Suit * 13) + (RankValue - 2);

        public static Card FromSpriteIndex(int spriteIndex)
        {
            if (spriteIndex < 0 || spriteIndex >= 52)
            {
                throw new ArgumentOutOfRangeException(nameof(spriteIndex), "Card sprite index must be between 0 and 51.");
            }

            return new Card((Suit)(spriteIndex / 13), (Rank)((spriteIndex % 13) + 2));
        }

        public bool Equals(Card other) => Suit == other.Suit && Rank == other.Rank;
        public override bool Equals(object obj) => obj is Card other && Equals(other);
        public override int GetHashCode() => (((int)Suit + 1) * 397) ^ (int)Rank;
        public override string ToString() => $"{Rank} of {Suit}";
    }
}
