using System;
using System.Collections.Generic;
using System.Linq;

namespace NCoinPoker.Core
{
    public static class PotManager
    {
        public static Dictionary<int, int> AwardSingleWinner(int winnerSeatIndex, int pot)
        {
            return new Dictionary<int, int> { [winnerSeatIndex] = Math.Max(0, pot) };
        }

        public static Dictionary<int, int> SplitShowdownPots(
            IReadOnlyDictionary<int, int> contributions,
            IReadOnlyDictionary<int, HandResult> handResults,
            IReadOnlyCollection<int> foldedSeatIndexes)
        {
            var payouts = contributions.Keys.ToDictionary(seatIndex => seatIndex, _ => 0);
            var levels = contributions.Values.Where(value => value > 0).Distinct().OrderBy(value => value).ToList();
            int previousLevel = 0;

            foreach (int level in levels)
            {
                int potAmount = contributions.Values.Sum(contribution => Math.Max(0, Math.Min(contribution, level) - previousLevel));
                if (potAmount <= 0)
                {
                    previousLevel = level;
                    continue;
                }

                List<int> eligible = contributions
                    .Where(pair => pair.Value >= level && !foldedSeatIndexes.Contains(pair.Key) && handResults.ContainsKey(pair.Key))
                    .Select(pair => pair.Key)
                    .ToList();

                if (eligible.Count == 0)
                {
                    previousLevel = level;
                    continue;
                }

                HandResult best = eligible.Select(seatIndex => handResults[seatIndex]).Max();
                List<int> winners = eligible.Where(seatIndex => handResults[seatIndex].CompareTo(best) == 0).OrderBy(seatIndex => seatIndex).ToList();
                int share = potAmount / winners.Count;
                int remainder = potAmount % winners.Count;

                for (int i = 0; i < winners.Count; i++)
                {
                    payouts[winners[i]] += share + (i < remainder ? 1 : 0);
                }

                previousLevel = level;
            }

            return payouts;
        }
    }
}
