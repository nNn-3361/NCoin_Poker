using System;
using System.Collections.Generic;

namespace NCoinPoker.Core
{
    public sealed class Deck
    {
        private readonly List<Card> cards = new List<Card>(52);
        private int drawIndex;

        public Deck()
        {
            Reset();
        }

        public int Remaining => cards.Count - drawIndex;

        public void Reset()
        {
            cards.Clear();
            foreach (Suit suit in Enum.GetValues(typeof(Suit)))
            {
                for (int rank = (int)Rank.Two; rank <= (int)Rank.Ace; rank++)
                {
                    cards.Add(new Card(suit, (Rank)rank));
                }
            }

            drawIndex = 0;
        }

        public void Shuffle(Random random = null)
        {
            if (random == null)
            {
                random = new Random();
            }

            for (int i = cards.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                Card temp = cards[i];
                cards[i] = cards[j];
                cards[j] = temp;
            }

            drawIndex = 0;
        }

        public Card Draw()
        {
            if (drawIndex >= cards.Count)
            {
                throw new InvalidOperationException("Cannot draw from an empty deck.");
            }

            return cards[drawIndex++];
        }
    }
}
