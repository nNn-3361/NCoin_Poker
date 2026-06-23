using UnityEngine;

public class Player
{
    public string playerName;
    public int chips;
    public bool isAI;
    public int currentBet;
    public bool hasFolded;
    public int totalContribution;
    public bool isAllIn;

    public Player(string name, int startingChips, bool aiStatus)
    {
        playerName = name;
        chips = startingChips;
        isAI = aiStatus;
        currentBet = 0;
        hasFolded = false;
        totalContribution = 0;
        isAllIn = false;
    }

    public bool isFolded = false;

    public void ResetForHand()
    {
        currentBet = 0;
        totalContribution = 0;
        hasFolded = false;
        isFolded = false;
        isAllIn = chips <= 0;
    }

    public void ResetForBettingRound()
    {
        currentBet = 0;
    }

    public int PayTo(int targetRoundBet)
    {
        int needed = Mathf.Max(0, targetRoundBet - currentBet);
        return PayAdditional(needed);
    }

    public int PayAdditional(int amount)
    {
        int paid = Mathf.Min(Mathf.Max(0, amount), chips);
        chips -= paid;
        currentBet += paid;
        totalContribution += paid;
        isAllIn = chips <= 0 && !isFolded;
        return paid;
    }

    public void Fold()
    {
        hasFolded = true;
        isFolded = true;
    }
}
