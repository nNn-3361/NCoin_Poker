using System;
using System.Collections.Generic;
using System.Linq;

namespace NCoinPoker.Core
{
    public enum HandCategory
    {
        HighCard = 1,
        Pair = 2,
        TwoPair = 3,
        ThreeOfAKind = 4,
        Straight = 5,
        Flush = 6,
        FullHouse = 7,
        FourOfAKind = 8,
        StraightFlush = 9,
        RoyalFlush = 10
    }

    public sealed class HandResult : IComparable<HandResult>
    {
        public HandResult(HandCategory category, IReadOnlyList<int> tieBreakers, IReadOnlyList<Card> cards)
        {
            Category = category;
            TieBreakers = tieBreakers;
            Cards = cards;
        }

        public HandCategory Category { get; }
        public IReadOnlyList<int> TieBreakers { get; }
        public IReadOnlyList<Card> Cards { get; }

        public int CompareTo(HandResult other)
        {
            if (other == null) return 1;
            int categoryCompare = Category.CompareTo(other.Category);
            if (categoryCompare != 0) return categoryCompare;

            int length = Math.Max(TieBreakers.Count, other.TieBreakers.Count);
            for (int i = 0; i < length; i++)
            {
                int left = i < TieBreakers.Count ? TieBreakers[i] : 0;
                int right = i < other.TieBreakers.Count ? other.TieBreakers[i] : 0;
                int compare = left.CompareTo(right);
                if (compare != 0) return compare;
            }

            return 0;
        }

        public override string ToString() => Category.ToString();
    }

    public static class HandEvaluator
    {
        public static HandResult Evaluate(IReadOnlyList<Card> cards)
        {
            if (cards == null) throw new ArgumentNullException(nameof(cards));
            if (cards.Count < 5) throw new ArgumentException("At least five cards are required.", nameof(cards));

            HandResult best = null;
            for (int a = 0; a < cards.Count - 4; a++)
            for (int b = a + 1; b < cards.Count - 3; b++)
            for (int c = b + 1; c < cards.Count - 2; c++)
            for (int d = c + 1; d < cards.Count - 1; d++)
            for (int e = d + 1; e < cards.Count; e++)
            {
                Card[] five =
                {
                    cards[a],
                    cards[b],
                    cards[c],
                    cards[d],
                    cards[e]
                };
                HandResult result = EvaluateFive(five);
                if (best == null || result.CompareTo(best) > 0)
                {
                    best = result;
                }
            }

            return best;
        }

        private static HandResult EvaluateFive(IReadOnlyList<Card> cards)
        {
            bool flush = cards.All(card => card.Suit == cards[0].Suit);
            int straightHigh = GetStraightHigh(cards.Select(card => card.RankValue));

            if (flush && straightHigh > 0)
            {
                return new HandResult(
                    straightHigh == (int)Rank.Ace ? HandCategory.RoyalFlush : HandCategory.StraightFlush,
                    new[] { straightHigh },
                    cards.ToArray());
            }

            var groups = cards
                .GroupBy(card => card.RankValue)
                .Select(group => new { Rank = group.Key, Count = group.Count() })
                .OrderByDescending(group => group.Count)
                .ThenByDescending(group => group.Rank)
                .ToList();

            if (groups[0].Count == 4)
            {
                int kicker = groups.First(group => group.Count == 1).Rank;
                return new HandResult(HandCategory.FourOfAKind, new[] { groups[0].Rank, kicker }, cards.ToArray());
            }

            if (groups[0].Count == 3 && groups[1].Count == 2)
            {
                return new HandResult(HandCategory.FullHouse, new[] { groups[0].Rank, groups[1].Rank }, cards.ToArray());
            }

            if (flush)
            {
                return new HandResult(
                    HandCategory.Flush,
                    cards.Select(card => card.RankValue).OrderByDescending(rank => rank).ToArray(),
                    cards.ToArray());
            }

            if (straightHigh > 0)
            {
                return new HandResult(HandCategory.Straight, new[] { straightHigh }, cards.ToArray());
            }

            if (groups[0].Count == 3)
            {
                var kickers = groups.Where(group => group.Count == 1).Select(group => group.Rank).OrderByDescending(rank => rank);
                return new HandResult(HandCategory.ThreeOfAKind, new[] { groups[0].Rank }.Concat(kickers).ToArray(), cards.ToArray());
            }

            if (groups[0].Count == 2 && groups[1].Count == 2)
            {
                int highPair = Math.Max(groups[0].Rank, groups[1].Rank);
                int lowPair = Math.Min(groups[0].Rank, groups[1].Rank);
                int kicker = groups.First(group => group.Count == 1).Rank;
                return new HandResult(HandCategory.TwoPair, new[] { highPair, lowPair, kicker }, cards.ToArray());
            }

            if (groups[0].Count == 2)
            {
                var kickers = groups.Where(group => group.Count == 1).Select(group => group.Rank).OrderByDescending(rank => rank);
                return new HandResult(HandCategory.Pair, new[] { groups[0].Rank }.Concat(kickers).ToArray(), cards.ToArray());
            }

            return new HandResult(
                HandCategory.HighCard,
                cards.Select(card => card.RankValue).OrderByDescending(rank => rank).ToArray(),
                cards.ToArray());
        }

        private static int GetStraightHigh(IEnumerable<int> ranks)
        {
            List<int> distinct = ranks.Distinct().OrderBy(rank => rank).ToList();
            if (distinct.Contains((int)Rank.Ace))
            {
                distinct.Insert(0, 1);
            }

            int consecutive = 1;
            int bestHigh = 0;
            for (int i = 1; i < distinct.Count; i++)
            {
                if (distinct[i] == distinct[i - 1] + 1)
                {
                    consecutive++;
                    if (consecutive >= 5)
                    {
                        bestHigh = distinct[i] == 1 ? 5 : distinct[i];
                    }
                }
                else
                {
                    consecutive = 1;
                }
            }

            return bestHigh;
        }
    }
}
