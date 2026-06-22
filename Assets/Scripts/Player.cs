using UnityEngine;

public class Player
{
    public string playerName;
    public int chips;
    public bool isAI;
    public int currentBet;
    public bool hasFolded;
    public Player(string name, int startingChips, bool aiStatus)
    {
        playerName = name;
        chips = startingChips;
        isAI = aiStatus;
        currentBet = 0;
        hasFolded = false;
    }
    public bool isFolded = false;
}
