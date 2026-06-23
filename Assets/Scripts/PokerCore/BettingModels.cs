using System;
using System.Collections.Generic;

namespace NCoinPoker.Core
{
    public enum GameMode
    {
        PlayerVsAI,
        LocalMultiplayer
    }

    public enum BettingAction
    {
        Fold,
        Check,
        Call,
        Raise,
        AllIn
    }

    public sealed class GameConfig
    {
        public GameMode Mode { get; set; } = GameMode.PlayerVsAI;
        public int AiCount { get; set; } = 3;
        public int LocalPlayerCount { get; set; } = 2;
        public int StartingChips { get; set; } = 3000;
        public int SmallBlind { get; set; } = 25;
        public int BigBlind { get; set; } = 50;
    }

    public sealed class PokerPlayerState
    {
        public PokerPlayerState(int seatIndex, string playerName, int chips, bool isAI)
        {
            SeatIndex = seatIndex;
            PlayerName = playerName;
            Chips = chips;
            IsAI = isAI;
        }

        public int SeatIndex { get; }
        public string PlayerName { get; }
        public bool IsAI { get; }
        public int Chips { get; private set; }
        public int CurrentBet { get; private set; }
        public int TotalContribution { get; private set; }
        public bool HasFolded { get; private set; }
        public bool IsAllIn => Chips <= 0 && !HasFolded;

        public void ResetForHand()
        {
            CurrentBet = 0;
            TotalContribution = 0;
            HasFolded = false;
        }

        public void ResetForBettingRound()
        {
            CurrentBet = 0;
        }

        public int ContributeTo(int targetRoundBet)
        {
            int needed = Math.Max(0, targetRoundBet - CurrentBet);
            return ContributeAdditional(needed);
        }

        public int ContributeAdditional(int amount)
        {
            int contribution = Math.Min(Math.Max(0, amount), Chips);
            Chips -= contribution;
            CurrentBet += contribution;
            TotalContribution += contribution;
            return contribution;
        }

        public void Fold()
        {
            HasFolded = true;
        }

        public void AddChips(int amount)
        {
            Chips += Math.Max(0, amount);
        }
    }

    public sealed class BettingRoundState
    {
        private readonly HashSet<int> pendingSeatIndexes = new HashSet<int>();

        public int CurrentBet { get; set; }
        public IReadOnlyCollection<int> PendingSeatIndexes => pendingSeatIndexes;
        public bool IsComplete => pendingSeatIndexes.Count == 0;

        public void Reset(IEnumerable<int> seatIndexes, int currentBet)
        {
            CurrentBet = currentBet;
            pendingSeatIndexes.Clear();
            foreach (int seatIndex in seatIndexes)
            {
                pendingSeatIndexes.Add(seatIndex);
            }
        }

        public void MarkActed(int seatIndex)
        {
            pendingSeatIndexes.Remove(seatIndex);
        }

        public void RequireResponsesFrom(IEnumerable<int> seatIndexes, int exceptSeatIndex)
        {
            pendingSeatIndexes.Clear();
            foreach (int seatIndex in seatIndexes)
            {
                if (seatIndex != exceptSeatIndex)
                {
                    pendingSeatIndexes.Add(seatIndex);
                }
            }
        }

        public bool NeedsAction(int seatIndex) => pendingSeatIndexes.Contains(seatIndex);
    }
}
