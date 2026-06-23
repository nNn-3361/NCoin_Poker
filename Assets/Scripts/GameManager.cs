using UnityEngine;
using TMPro;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using NCoinPoker.Core;

public class GameManager : MonoBehaviour
{
    // ==========================================
    // 1. 變數宣告區 (Variables)
    // ==========================================
    public enum GameState { Start, PreFlop, Flop, Turn, River, End }
    [Header("遊戲狀態與節奏")]
    public GameState currentState;
    public float dealSpeed = 0.5f;

    [Header("撲克牌資料")]
    public int[] deck = new int[52];
    public Image[] tableCards;       // 0~4是公牌，5~6是玩家手牌
    public Sprite cardBackSprite;
    public Sprite[] cardSprites;
    public Transform deckPosition;

    [Header("玩家與經濟系統")]
    public List<Player> playerList = new List<Player>();
    public int pot = 0;
    public TextMeshProUGUI playerMoneyText;
    public TextMeshProUGUI computerMoneyText; // 顯示電腦的籌碼 UI
    public TextMeshProUGUI potText;
    public TextMeshProUGUI resultText;

    [Header("UI 按鈕控制")]
    public GameObject dealButtonObj;       // 發牌 / 下一階段按鈕
    public GameObject bettingButtonsGroup; // 下注按鈕面板 (Call, Raise, Fold)
    public GameObject[] aiSeatObjects;
    public TextMeshProUGUI[] aiChipsTexts;
    public GameObject gameOverPanel;
    public int currentTableBet = 50;
    public TextMeshProUGUI[] aiActionTexts;

    [Header("Raise UI")]
    public Slider raiseSlider;            // 加注拉桿
    public Button raiseButton;            // 加注按鈕
    public TextMeshProUGUI raiseValueText; // 顯示拉桿數值的文字

    [Header("Game End UI")]
    public GameObject gameEndPanel;    // 結算面板
    public TextMeshProUGUI gameEndText; // 結算文字

    [Header("Dealer & Blinds System")]
    public int dealerIndex = -1;      // 莊家位置 (-1代表遊戲還沒開始)
    public int smallBlindAmount = 25; // 小盲注金額
    public int bigBlindAmount = 50;   // 大盲注金額
    public int currentTurnIndex = 0;  // 記錄現在輪到誰講話 (0=玩家, 1~N=AI)

    [Header("Player Actions UI")]
    public Button callButton;     // 跟注按鈕 (Follow / Call)
    public Button foldButton;     // 棄牌按鈕 (Give up / Fold)

    [Header("Pause Menu & Guide UI")]
    public GameObject pauseMenuPanel; // 暫停選單面板
    public GameObject guidePanel;     // 牌型教學面板

    // 回合計數器
    public int playersActedThisRound = 0;

    private readonly HashSet<int> pendingActionSeats = new HashSet<int>();
    private readonly HashSet<int> handSeats = new HashSet<int>();
    private readonly List<Card> communityCards = new List<Card>(5);
    private readonly List<Card[]> playerHoleCards = new List<Card[]>();
    private Deck runtimeDeck;
    private GameMode gameMode = GameMode.PlayerVsAI;
    private Coroutine aiTurnCoroutine;
    private bool isResolvingRound;
    private bool isDealingCards;
    private GameObject passAndPlayOverlay;
    private TextMeshProUGUI passAndPlayText;
    private int pendingPassAndPlaySeat = -1;
    private TextMeshProUGUI[] seatNameTexts;
    private Image[] seatBackgroundImages;
    private Color[] seatDefaultColors;
    private readonly Dictionary<int, string> latestSeatActions = new Dictionary<int, string>();
    private readonly Dictionary<int, CardSlotLayout> originalCardLayouts = new Dictionary<int, CardSlotLayout>();
    private bool cardLayoutsCached;
    private bool holeCardClickHandlersBound;
    private readonly Color activeSeatColor = new Color(0.34f, 0.48f, 0.62f, 0.42f);

    // ==========================================
    // 2. 初始化與重置 (Initialization)
    // ==========================================

    void Start()
    {
        gameMode = MainMenuController.selectedGameMode;
        SetupPlayers();
        CacheCardLayouts();
        EnsureHoleCardClickHandlers();
        CacheSeatListReferences();
        ConfigureSeatVisibility();
        for (int i = 0; i < deck.Length; i++) deck[i] = i;
        ResetTable();
    }

    private void SetupPlayers()
    {
        playerList.Clear();

        if (gameMode == GameMode.LocalMultiplayer)
        {
            int localCount = Mathf.Clamp(MainMenuController.localPlayerCount, 2, 6);
            for (int i = 0; i < localCount; i++)
            {
                playerList.Add(new Player("Player " + (i + 1), 3000, false));
            }
            return;
        }

        playerList.Add(new Player("You", 3000, false));
        int aiCount = Mathf.Clamp(MainMenuController.aiCount, 1, 6);
        for (int i = 0; i < aiCount; i++)
        {
            playerList.Add(new Player("AI " + (i + 1), 3000, true));
        }
    }

    private void ConfigureSeatVisibility()
    {
        CacheSeatListReferences();

        if (aiSeatObjects != null)
        {
            foreach (GameObject seat in aiSeatObjects)
            {
                if (seat != null) seat.SetActive(false);
            }

            int visibleRows = gameMode == GameMode.LocalMultiplayer ? playerList.Count : Mathf.Max(0, playerList.Count - 1);
            for (int i = 0; i < visibleRows && i < aiSeatObjects.Length; i++)
            {
                if (aiSeatObjects[i] != null) aiSeatObjects[i].SetActive(true);
            }
        }

        UpdateSeatListDisplay();
    }

    // 🌟 處理莊家輪替與強制扣款盲注
    public void SetRolesAndPayBlinds()
    {
        List<int> activeSeats = GetSeatsWithChips();
        if (activeSeats.Count < 2)
        {
            CheckGameOver();
            return;
        }

        dealerIndex = GetNextSeatWithChips(dealerIndex);
        int smallBlindIndex;
        int bigBlindIndex;

        if (activeSeats.Count == 2)
        {
            smallBlindIndex = dealerIndex;
            bigBlindIndex = GetNextSeatWithChips(smallBlindIndex);
        }
        else
        {
            smallBlindIndex = GetNextSeatWithChips(dealerIndex);
            bigBlindIndex = GetNextSeatWithChips(smallBlindIndex);
        }

        PostBlind(smallBlindIndex, smallBlindAmount, "SB");
        PostBlind(bigBlindIndex, bigBlindAmount, "BB");

        currentTableBet = Mathf.Max(playerList[smallBlindIndex].currentBet, playerList[bigBlindIndex].currentBet);
        currentTurnIndex = GetNextActiveSeat(bigBlindIndex);
        UpdateMoneyUI();
    }

    private void PostBlind(int seatIndex, int amount, string label)
    {
        int paid = playerList[seatIndex].PayAdditional(amount);
        pot += paid;
        SetSeatActionText(seatIndex, $"<color=#FFFF00>{label} (${paid})</color>");
    }

    // 🌟 鎖定或解鎖玩家面板
    public void SetPlayerButtonsInteractable(bool state)
    {
        if (foldButton != null) foldButton.interactable = state;
        if (callButton != null) callButton.interactable = state;
        if (raiseButton != null) raiseButton.interactable = state;
        if (raiseSlider != null) raiseSlider.interactable = state;
    }

    // 🌟 每一輪發牌後，呼叫這個來開始新一輪的下注
    public void StartBettingRound()
    {
        if (isResolvingRound) return;
        if (bettingButtonsGroup != null) bettingButtonsGroup.SetActive(true);
        SetPlayerButtonsInteractable(false);

        bool isPreFlop = currentState == GameState.PreFlop;
        if (!isPreFlop)
        {
            foreach (Player player in playerList)
            {
                player.ResetForBettingRound();
            }
            currentTableBet = 0;
            currentTurnIndex = GetNextActiveSeat(dealerIndex);
        }

        pendingActionSeats.Clear();
        foreach (int seatIndex in GetActiveSeatsForAction())
        {
            pendingActionSeats.Add(seatIndex);
        }

        playersActedThisRound = 0;
        ProcessNextTurn();
    }

    // 🌟 判斷現在輪到誰講話
    public void ProcessNextTurn()
    {
        if (isResolvingRound || isDealingCards) return;

        int remaining = CountNotFoldedPlayers();
        if (remaining <= 1)
        {
            AwardCurrentPotToLastPlayer();
            return;
        }

        if (pendingActionSeats.Count == 0)
        {
            AdvanceAfterBettingRound();
            return;
        }

        currentTurnIndex = FindNextPendingSeat(currentTurnIndex);
        if (currentTurnIndex < 0)
        {
            AdvanceAfterBettingRound();
            return;
        }

        UpdateMoneyUI();

        if (IsHumanControlledSeat(currentTurnIndex))
        {
            if (resultText != null) resultText.text = playerList[currentTurnIndex].playerName + "'s turn";
            if (gameMode == GameMode.LocalMultiplayer)
            {
                PrepareMultiplayerPlayerTurn(currentTurnIndex);
            }
            else
            {
                UpdateHoleCardVisibility(currentTurnIndex);
                SetPlayerButtonsInteractable(true);
                UpdateRaiseUI();
            }
        }
        else
        {
            HidePassAndPlayOverlay();
            UpdateHoleCardVisibility(-1);
            SetPlayerButtonsInteractable(false);
            aiTurnCoroutine = StartCoroutine(AITurnDelay(currentTurnIndex));
        }
    }

    // 🌟 AI 的假裝思考延遲
    IEnumerator AITurnDelay(int aiIndex)
    {
        yield return new WaitForSeconds(1.0f);
        SingleAITurn(aiIndex);
        EndTurn();
    }

    // 🌟 結束當前回合，換下一個人
    public void EndTurn()
    {
        ResetMultiplayerCardPresentation();

        if (currentTurnIndex >= 0)
        {
            pendingActionSeats.Remove(currentTurnIndex);
            playersActedThisRound++;
            currentTurnIndex = GetNextActiveSeat(currentTurnIndex);
        }

        SetPlayerButtonsInteractable(false);
        UpdateMoneyUI();
        ProcessNextTurn();
    }

    void ResetTable()
    {
        currentState = GameState.Start;
        isResolvingRound = false;
        isDealingCards = false;
        pendingActionSeats.Clear();
        currentTableBet = 0;
        pot = 0;
        RestoreAllHoleCardLayouts();

        if (resultText != null) resultText.text = "Click to start a new game";

        if (tableCards != null)
        {
            foreach (Image card in tableCards)
            {
                if (card == null) continue;
                card.sprite = cardBackSprite;
                card.gameObject.SetActive(false);
            }
        }

        ClearSeatActionTexts();
        if (dealButtonObj != null) dealButtonObj.SetActive(true);
        if (bettingButtonsGroup != null) bettingButtonsGroup.SetActive(false);
        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (gameEndPanel != null) gameEndPanel.SetActive(false);
        HidePassAndPlayOverlay();

        foreach (Player player in playerList)
        {
            player.ResetForHand();
        }

        ConfigureSeatVisibility();
        UpdateMoneyUI();
        CheckGameOver();
    }

    void UpdateMoneyUI()
    {
        UpdateTopPlayerInfo();
        UpdateSeatListDisplay();

        if (computerMoneyText != null && playerList.Count > 1 && !IsAiChipsText(computerMoneyText))
        {
            int infoSeat = gameMode == GameMode.LocalMultiplayer ? GetCurrentInfoSeat() : 1;
            computerMoneyText.text = infoSeat >= 0 && infoSeat < playerList.Count ? "$" + playerList[infoSeat].chips : "";
        }

        if (potText != null) potText.text = "Pot: $" + pot;
        UpdateRaiseUI();
    }

    // 🌟 更新拉桿狀態與極限值
    public void UpdateRaiseUI()
    {
        if (raiseSlider == null || raiseButton == null) return;

        int seatIndex = GetManualInputSeat();
        if (seatIndex < 0 || seatIndex >= playerList.Count || !pendingActionSeats.Contains(seatIndex))
        {
            raiseSlider.interactable = false;
            raiseButton.interactable = false;
            if (raiseValueText != null) raiseValueText.text = "";
            return;
        }

        Player actor = playerList[seatIndex];
        int maxTotalBet = actor.currentBet + actor.chips;
        int minRaise = currentTableBet == 0 ? bigBlindAmount : currentTableBet + bigBlindAmount;

        if (maxTotalBet <= currentTableBet || maxTotalBet < minRaise)
        {
            raiseSlider.interactable = false;
            raiseButton.interactable = false;
            if (raiseValueText != null) raiseValueText.text = maxTotalBet > currentTableBet ? "All-in only" : "Not enough chips";
            return;
        }

        raiseSlider.interactable = true;
        raiseButton.interactable = true;
        raiseSlider.minValue = minRaise;
        raiseSlider.maxValue = maxTotalBet;
        if (raiseSlider.value < minRaise) raiseSlider.value = minRaise;
        if (raiseSlider.value > maxTotalBet) raiseSlider.value = maxTotalBet;
        UpdateRaiseValueText();
    }

    // 🌟 即時更新拉桿上的數字文字
    public void UpdateRaiseValueText()
    {
        if (raiseValueText != null && raiseSlider != null && raiseSlider.interactable)
        {
            raiseValueText.text = "Raise to $" + raiseSlider.value.ToString("0");
        }
    }

    // ==========================================
    // 暫停與教學選單功能
    // ==========================================

    public void PauseGame()
    {
        if (pauseMenuPanel != null) pauseMenuPanel.SetActive(true);
        Time.timeScale = 0f;
    }

    public void ResumeGame()
    {
        if (pauseMenuPanel != null) pauseMenuPanel.SetActive(false);
        if (guidePanel != null) guidePanel.SetActive(false);
        Time.timeScale = 1f;
    }

    public void ShowGuide()
    {
        if (guidePanel != null) guidePanel.SetActive(true);
    }

    public void HideGuide()
    {
        if (guidePanel != null) guidePanel.SetActive(false);
    }

    public void QuitToMainMenu()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene("MainMenu");
    }

    // ==========================================
    // 3. UI 按鈕互動功能 (Button Events)
    // ==========================================

    public void OnCallButton()
    {
        if (currentState == GameState.End) return;
        if (IsPassAndPlayOverlayActive()) return;
        int seatIndex = GetManualInputSeat();
        if (seatIndex < 0) return;

        Player actor = playerList[seatIndex];
        int paid = actor.PayTo(currentTableBet);
        pot += paid;
        SetSeatActionText(seatIndex, FormatCallAction(actor, paid));
        EndTurn();
    }

    public void OnFoldButton()
    {
        if (currentState == GameState.End) return;
        if (IsPassAndPlayOverlayActive()) return;
        int seatIndex = GetManualInputSeat();
        if (seatIndex < 0) return;

        playerList[seatIndex].Fold();
        SetSeatActionText(seatIndex, "<color=#808080>Fold</color>");
        EndTurn();
    }

    public void OnRaiseButton()
    {
        if (currentState == GameState.End || raiseSlider == null) return;
        if (IsPassAndPlayOverlayActive()) return;
        int seatIndex = GetManualInputSeat();
        if (seatIndex < 0) return;

        int targetBet = Mathf.RoundToInt(raiseSlider.value);
        ApplyBetOrRaise(seatIndex, targetBet, true);
        EndTurn();
    }

    void SingleAITurn(int i)
    {
        if (i <= 0 || i >= playerList.Count || playerList[i].isFolded) return;

        Player actor = playerList[i];
        int callCost = Mathf.Max(0, currentTableBet - actor.currentBet);
        int confidence = EstimateSeatStrength(i) + UnityEngine.Random.Range(-15, 26);
        bool expensiveCall = callCost > Mathf.Max(bigBlindAmount, actor.chips / 4);

        if (callCost > 0 && confidence < 35 && expensiveCall)
        {
            actor.Fold();
            SetSeatActionText(i, "<color=#808080>Fold</color>");
            return;
        }

        bool canRaise = actor.currentBet + actor.chips > currentTableBet + bigBlindAmount;
        if (confidence >= 75 && canRaise)
        {
            int raiseTarget = currentTableBet + UnityEngine.Random.Range(bigBlindAmount, bigBlindAmount * 3 + 1);
            ApplyBetOrRaise(i, raiseTarget, true);
            return;
        }

        int paid = actor.PayTo(currentTableBet);
        pot += paid;
        SetSeatActionText(i, FormatCallAction(actor, paid));
    }

    private void ApplyBetOrRaise(int seatIndex, int targetBet, bool allowRaise)
    {
        Player actor = playerList[seatIndex];
        int previousTableBet = currentTableBet;
        targetBet = Mathf.Clamp(targetBet, currentTableBet, actor.currentBet + actor.chips);
        int paid = actor.PayTo(targetBet);
        pot += paid;

        if (allowRaise && actor.currentBet > previousTableBet)
        {
            currentTableBet = actor.currentBet;
            ResetPendingActionAfterRaise(seatIndex);
            SetSeatActionText(seatIndex, actor.chips <= 0 ? "All-in $" + actor.currentBet : "Raise $" + actor.currentBet);
        }
        else
        {
            SetSeatActionText(seatIndex, FormatCallAction(actor, paid));
        }
    }

    public void OnQuitButton()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
        Application.Quit();
    }

    public void OnNextStageButtonClick()
    {
        if (isDealingCards) return;

        switch (currentState)
        {
            case GameState.Start:
                StartCoroutine(StartNewGame());
                break;
            case GameState.PreFlop:
            case GameState.Flop:
            case GameState.Turn:
            case GameState.River:
                if (pendingActionSeats.Count > 0)
                {
                    if (resultText != null) resultText.text = "Finish the betting round first.";
                    ProcessNextTurn();
                    return;
                }
                AdvanceAfterBettingRound();
                break;
            case GameState.End:
                ResetTable();
                break;
        }
    }

    // ==========================================
    // 4. 發牌流程與動畫 (Coroutines)
    // ==========================================

    IEnumerator StartNewGame()
    {
        if (isDealingCards) yield break;
        isDealingCards = true;
        if (dealButtonObj != null) dealButtonObj.SetActive(false);
        SetPlayerButtonsInteractable(false);
        PrepareNewHand();

        if (CountNotFoldedPlayers() < 2)
        {
            isDealingCards = false;
            CheckGameOver();
            yield break;
        }

        if (resultText != null) resultText.text = "Dealing Hole Cards...";
        SetRolesAndPayBlinds();

        bool keepPlayerCardsFaceDown = gameMode == GameMode.LocalMultiplayer;
        yield return StartCoroutine(MoveAndFlipCard(5, keepPlayerCardsFaceDown));
        yield return StartCoroutine(MoveAndFlipCard(6, keepPlayerCardsFaceDown));

        for (int i = 1; i < playerList.Count; i++)
        {
            if (playerList[i].chips <= 0) continue;
            yield return StartCoroutine(MoveAndFlipCard(GetHoleCardSlot(i, 0), true));
            yield return StartCoroutine(MoveAndFlipCard(GetHoleCardSlot(i, 1), true));
        }

        currentState = GameState.PreFlop;
        if (resultText != null) resultText.text = "Waiting for bets...";
        UpdateHoleCardVisibility(-1);
        isDealingCards = false;
        StartBettingRound();
    }

    IEnumerator DealFlop()
    {
        if (isDealingCards) yield break;
        isDealingCards = true;
        SetPlayerButtonsInteractable(false);
        if (resultText != null) resultText.text = "Dealing Flop...";
        yield return StartCoroutine(MoveAndFlipCard(0));
        yield return StartCoroutine(MoveAndFlipCard(1));
        yield return StartCoroutine(MoveAndFlipCard(2));

        currentState = GameState.Flop;
        if (resultText != null) resultText.text = "Waiting for bets...";
        UpdateHoleCardVisibility(-1);
        isDealingCards = false;
        StartBettingRound();
    }

    IEnumerator DealTurn()
    {
        if (isDealingCards) yield break;
        isDealingCards = true;
        SetPlayerButtonsInteractable(false);
        if (resultText != null) resultText.text = "Dealing Turn...";
        yield return StartCoroutine(MoveAndFlipCard(3));

        currentState = GameState.Turn;
        if (resultText != null) resultText.text = "Waiting for bets...";
        UpdateHoleCardVisibility(-1);
        isDealingCards = false;
        StartBettingRound();
    }

    IEnumerator DealRiver()
    {
        if (isDealingCards) yield break;
        isDealingCards = true;
        SetPlayerButtonsInteractable(false);
        if (resultText != null) resultText.text = "Dealing River...";
        yield return StartCoroutine(MoveAndFlipCard(4));

        currentState = GameState.River;
        if (resultText != null) resultText.text = "Final betting round...";
        UpdateHoleCardVisibility(-1);
        isDealingCards = false;
        StartBettingRound();
    }

    IEnumerator MoveAndFlipCard(int targetIndex, bool keepFaceDown = false)
    {
        if (tableCards == null || targetIndex < 0 || targetIndex >= tableCards.Length || tableCards[targetIndex] == null)
        {
            yield break;
        }

        Image card = tableCards[targetIndex];
        Vector3 targetPosition = card.transform.position;
        Vector3 startPosition = deckPosition != null ? deckPosition.position : targetPosition;

        card.transform.position = startPosition;
        card.gameObject.SetActive(true);
        card.sprite = cardBackSprite;

        float elapsed = 0f;
        while (elapsed < dealSpeed)
        {
            card.transform.position = Vector3.Lerp(startPosition, targetPosition, elapsed / dealSpeed);
            elapsed += Time.deltaTime;
            yield return null;
        }

        card.transform.position = targetPosition;
        if (!keepFaceDown)
        {
            SetCardSprite(targetIndex, deck[targetIndex]);
        }
    }

    void Shuffle()
    {
        if (runtimeDeck == null)
        {
            runtimeDeck = new Deck();
        }

        runtimeDeck.Shuffle();
    }

    private void PrepareNewHand()
    {
        runtimeDeck = new Deck();
        runtimeDeck.Shuffle();
        communityCards.Clear();
        playerHoleCards.Clear();
        handSeats.Clear();
        pot = 0;
        currentTableBet = 0;
        pendingActionSeats.Clear();
        ClearSeatActionTexts();

        foreach (Player player in playerList)
        {
            player.ResetForHand();
        }

        for (int i = 0; i < 5; i++)
        {
            Card card = runtimeDeck.Draw();
            communityCards.Add(card);
            AssignCardToSlot(i, card);
        }

        for (int i = 0; i < playerList.Count; i++)
        {
            if (playerList[i].chips > 0)
            {
                handSeats.Add(i);
            }

            Card first = runtimeDeck.Draw();
            Card second = runtimeDeck.Draw();
            playerHoleCards.Add(new[] { first, second });
            AssignCardToSlot(GetHoleCardSlot(i, 0), first);
            AssignCardToSlot(GetHoleCardSlot(i, 1), second);
        }

        if (tableCards != null)
        {
            foreach (Image cardImage in tableCards)
            {
                if (cardImage == null) continue;
                cardImage.sprite = cardBackSprite;
                cardImage.gameObject.SetActive(false);
            }
        }

        UpdateMoneyUI();
    }

    // ==========================================
    // 5. 勝負判斷與解碼器 (Game Logic)
    // ==========================================

    void CheckWinner()
    {
        if (bettingButtonsGroup != null) bettingButtonsGroup.SetActive(false);
        SetPlayerButtonsInteractable(false);
        isResolvingRound = true;
        RestoreAllHoleCardLayouts();
        if (gameMode == GameMode.LocalMultiplayer) HideAllHoleCards();

        List<int> contenders = GetNotFoldedSeats();
        if (contenders.Count == 0)
        {
            ResetTable();
            return;
        }

        if (contenders.Count == 1)
        {
            AwardPot(contenders[0], playerList[contenders[0]].playerName + " wins uncontested");
            return;
        }

        RevealContenderHoleCards(contenders);

        Dictionary<int, int> contributions = playerList
            .Select((player, index) => new { index, contribution = player.totalContribution })
            .ToDictionary(pair => pair.index, pair => pair.contribution);
        HashSet<int> folded = new HashSet<int>(playerList
            .Select((player, index) => new { player, index })
            .Where(pair => pair.player.isFolded)
            .Select(pair => pair.index));
        Dictionary<int, HandResult> results = contenders.ToDictionary(seatIndex => seatIndex, EvaluateSeatHand);
        Dictionary<int, int> payouts = PotManager.SplitShowdownPots(contributions, results, folded);

        foreach (var payout in payouts)
        {
            if (payout.Value > 0)
            {
                playerList[payout.Key].chips += payout.Value;
            }
        }

        int bestSeat = results.OrderByDescending(pair => pair.Value).First().Key;
        string winnerSummary = string.Join(", ", payouts.Where(pair => pair.Value > 0).Select(pair => $"{playerList[pair.Key].playerName} +${pair.Value}"));
        if (resultText != null)
        {
            resultText.text = $"{winnerSummary}\nBest hand: {results[bestSeat].Category}";
        }

        pot = 0;
        currentState = GameState.End;
        if (dealButtonObj != null) dealButtonObj.SetActive(true);
        HidePassAndPlayOverlay();
        UpdateMoneyUI();
        CheckBankruptcy();
        isResolvingRound = false;
    }

    void CheckBankruptcy()
    {
        if (playerList.Count == 0) return;

        if (gameMode == GameMode.PlayerVsAI && playerList[0].chips <= 0)
        {
            if (gameOverPanel != null) gameOverPanel.SetActive(true);
        }

        if (gameMode == GameMode.LocalMultiplayer)
        {
            UpdateSeatListDisplay();
            return;
        }

        for (int i = 1; i < playerList.Count; i++)
        {
            if (playerList[i].chips <= 0 && aiSeatObjects != null && i - 1 < aiSeatObjects.Length && aiSeatObjects[i - 1] != null)
            {
                aiSeatObjects[i - 1].SetActive(false);
            }
        }
    }

    int EvaluatePlayerHand(int playerIndex)
    {
        if (playerIndex < 0 || playerIndex >= playerHoleCards.Count || communityCards.Count < 5)
        {
            return EstimateSeatStrength(playerIndex) * 100;
        }

        HandResult result = EvaluateSeatHand(playerIndex);
        int score = ((int)result.Category) * 100000;
        int multiplier = 1000;
        foreach (int tieBreaker in result.TieBreakers)
        {
            score += tieBreaker * multiplier;
            multiplier = Mathf.Max(1, multiplier / 10);
        }
        return score;
    }

    public void CheckGameOver()
    {
        int activePlayers = playerList.Count(player => player.chips > 0);
        if (activePlayers <= 1 && playerList.Count > 1)
        {
            Player winner = playerList.FirstOrDefault(player => player.chips > 0);
            if (gameMode == GameMode.LocalMultiplayer)
            {
                ShowEndScreen(winner != null ? winner.playerName + " wins the game!" : "Game Over");
                return;
            }

            ShowEndScreen(winner != null && !winner.isAI
                ? "CONGRATULATIONS!\nYou are the Champion!"
                : "GAME OVER\nYou ran out of chips!");
        }
    }

    void ShowEndScreen(string message)
    {
        if (gameEndPanel != null)
        {
            gameEndPanel.SetActive(true);
            if (gameEndText != null) gameEndText.text = message;
        }
    }

    public void ReturnToMainMenu()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene("MainMenu");
    }

    private void AdvanceAfterBettingRound()
    {
        if (isResolvingRound || isDealingCards) return;
        ResetMultiplayerCardPresentation();
        RestoreAllHoleCardLayouts();
        pendingActionSeats.Clear();
        SetPlayerButtonsInteractable(false);
        if (bettingButtonsGroup != null) bettingButtonsGroup.SetActive(false);
        HidePassAndPlayOverlay();

        switch (currentState)
        {
            case GameState.PreFlop:
                StartCoroutine(DealFlop());
                break;
            case GameState.Flop:
                StartCoroutine(DealTurn());
                break;
            case GameState.Turn:
                StartCoroutine(DealRiver());
                break;
            case GameState.River:
                CheckWinner();
                break;
        }
    }

    private void AwardCurrentPotToLastPlayer()
    {
        int winnerSeat = GetNotFoldedSeats().FirstOrDefault();
        AwardPot(winnerSeat, playerList[winnerSeat].playerName + " wins uncontested");
    }

    private void AwardPot(int winnerSeat, string message)
    {
        isResolvingRound = true;
        RestoreAllHoleCardLayouts();
        if (gameMode == GameMode.LocalMultiplayer) HideAllHoleCards();
        if (aiTurnCoroutine != null)
        {
            StopCoroutine(aiTurnCoroutine);
            aiTurnCoroutine = null;
        }

        playerList[winnerSeat].chips += pot;
        if (resultText != null) resultText.text = $"{message} (+${pot})";
        pot = 0;
        currentState = GameState.End;
        isDealingCards = false;
        pendingActionSeats.Clear();
        SetPlayerButtonsInteractable(false);
        if (bettingButtonsGroup != null) bettingButtonsGroup.SetActive(false);
        if (dealButtonObj != null) dealButtonObj.SetActive(true);
        HidePassAndPlayOverlay();
        UpdateMoneyUI();
        CheckBankruptcy();
        isResolvingRound = false;
    }

    private HandResult EvaluateSeatHand(int seatIndex)
    {
        List<Card> cards = new List<Card>(7);
        cards.AddRange(communityCards);
        cards.AddRange(playerHoleCards[seatIndex]);
        return HandEvaluator.Evaluate(cards);
    }

    private int EstimateSeatStrength(int seatIndex)
    {
        if (seatIndex < 0 || seatIndex >= playerHoleCards.Count) return 0;

        List<Card> knownCards = new List<Card>();
        knownCards.AddRange(playerHoleCards[seatIndex]);
        knownCards.AddRange(communityCards);

        if (knownCards.Count >= 5)
        {
            HandResult result = HandEvaluator.Evaluate(knownCards);
            return ((int)result.Category * 10) + Mathf.Clamp(result.TieBreakers[0] - 2, 0, 12);
        }

        Card first = playerHoleCards[seatIndex][0];
        Card second = playerHoleCards[seatIndex][1];
        int high = Mathf.Max(first.RankValue, second.RankValue);
        int score = high >= (int)Rank.Ace ? 45 : high >= (int)Rank.King ? 38 : high >= (int)Rank.Queen ? 32 : 24;
        if (first.Rank == second.Rank) score += 35;
        if (first.Suit == second.Suit) score += 8;
        if (Mathf.Abs(first.RankValue - second.RankValue) == 1) score += 6;
        return Mathf.Clamp(score, 0, 100);
    }

    private void ResetPendingActionAfterRaise(int raiserSeat)
    {
        pendingActionSeats.Clear();
        foreach (int seatIndex in GetActiveSeatsForAction())
        {
            if (seatIndex != raiserSeat)
            {
                pendingActionSeats.Add(seatIndex);
            }
        }
    }

    private string FormatCallAction(Player actor, int paid)
    {
        if (paid == 0) return "Check";
        return actor.isAllIn ? "All-in $" + actor.currentBet : "Call $" + paid;
    }

    private void CacheSeatListReferences()
    {
        if (aiSeatObjects == null)
        {
            seatNameTexts = null;
            seatBackgroundImages = null;
            seatDefaultColors = null;
            return;
        }

        if (seatNameTexts != null && seatNameTexts.Length == aiSeatObjects.Length)
        {
            return;
        }

        seatNameTexts = new TextMeshProUGUI[aiSeatObjects.Length];
        seatBackgroundImages = new Image[aiSeatObjects.Length];
        seatDefaultColors = new Color[aiSeatObjects.Length];
        for (int i = 0; i < aiSeatObjects.Length; i++)
        {
            GameObject seat = aiSeatObjects[i];
            if (seat == null) continue;

            TextMeshProUGUI[] texts = seat.GetComponentsInChildren<TextMeshProUGUI>(true);
            seatNameTexts[i] = texts.FirstOrDefault(text => text != null && text.gameObject.name == "AI_Name");
            seatBackgroundImages[i] = seat.GetComponent<Image>();
            if (seatBackgroundImages[i] == null)
            {
                seatBackgroundImages[i] = seat.GetComponentInChildren<Image>(true);
            }
            seatDefaultColors[i] = seatBackgroundImages[i] != null ? seatBackgroundImages[i].color : Color.clear;
        }
    }

    private void UpdateTopPlayerInfo()
    {
        if (playerMoneyText == null || playerList.Count == 0) return;

        int infoSeat = gameMode == GameMode.LocalMultiplayer ? GetCurrentInfoSeat() : 0;
        if (infoSeat < 0 || infoSeat >= playerList.Count)
        {
            playerMoneyText.text = "";
            return;
        }

        playerMoneyText.text = playerList[infoSeat].playerName + " Chips: $" + playerList[infoSeat].chips;
    }

    private void UpdateSeatListDisplay()
    {
        if (aiSeatObjects == null) return;

        if (gameMode == GameMode.LocalMultiplayer)
        {
            UpdateMultiplayerSeatListDisplay();
        }
        else
        {
            UpdateAiSeatListDisplay();
        }
    }

    private void UpdateAiSeatListDisplay()
    {
        for (int row = 0; row < aiSeatObjects.Length; row++)
        {
            int playerIndex = row + 1;
            bool active = playerIndex < playerList.Count && playerList[playerIndex].chips > 0;
            SetSeatRowActive(row, active);
            SetSeatRowHighlight(row, false);

            if (!active) continue;
            SetSeatRowText(row, playerIndex);
        }
    }

    private void UpdateMultiplayerSeatListDisplay()
    {
        for (int row = 0; row < aiSeatObjects.Length; row++)
        {
            int playerIndex = row;
            bool active = playerIndex < playerList.Count && playerList[playerIndex].chips > 0;
            SetSeatRowActive(row, active);

            if (!active)
            {
                SetSeatRowHighlight(row, false);
                continue;
            }

            SetSeatRowText(row, playerIndex);
            SetSeatRowHighlight(row, playerIndex == GetCurrentInfoSeat() && currentState != GameState.End);
        }
    }

    private int GetCurrentInfoSeat()
    {
        if (currentTurnIndex >= 0 && currentTurnIndex < playerList.Count && playerList[currentTurnIndex].chips > 0)
        {
            return currentTurnIndex;
        }

        int fallbackSeat = GetNextSeatWithChips(dealerIndex);
        return fallbackSeat >= 0 ? fallbackSeat : 0;
    }

    private void SetSeatRowText(int row, int playerIndex)
    {
        if (playerIndex < 0 || playerIndex >= playerList.Count) return;

        if (seatNameTexts != null && row < seatNameTexts.Length && seatNameTexts[row] != null)
        {
            seatNameTexts[row].text = playerList[playerIndex].playerName;
        }

        if (aiChipsTexts != null && row < aiChipsTexts.Length && aiChipsTexts[row] != null)
        {
            aiChipsTexts[row].text = "$" + playerList[playerIndex].chips;
        }

        if (aiActionTexts != null && row < aiActionTexts.Length && aiActionTexts[row] != null)
        {
            aiActionTexts[row].text = latestSeatActions.TryGetValue(playerIndex, out string actionText) ? actionText : "";
        }
    }

    private bool IsAiChipsText(TextMeshProUGUI text)
    {
        return aiChipsTexts != null && aiChipsTexts.Any(chipsText => chipsText == text);
    }

    private void SetSeatRowActive(int row, bool active)
    {
        if (row < 0 || aiSeatObjects == null || row >= aiSeatObjects.Length || aiSeatObjects[row] == null) return;
        aiSeatObjects[row].SetActive(active);
        if (!active)
        {
            ClearSeatRowText(row);
        }
    }

    private void SetSeatRowHighlight(int row, bool highlighted)
    {
        if (seatBackgroundImages == null || row < 0 || row >= seatBackgroundImages.Length || seatBackgroundImages[row] == null) return;
        Color defaultColor = seatDefaultColors != null && row < seatDefaultColors.Length ? seatDefaultColors[row] : seatBackgroundImages[row].color;
        seatBackgroundImages[row].color = highlighted ? activeSeatColor : defaultColor;
    }

    private void ClearSeatRowText(int row)
    {
        if (seatNameTexts != null && row < seatNameTexts.Length && seatNameTexts[row] != null)
        {
            seatNameTexts[row].text = "";
        }

        if (aiChipsTexts != null && row < aiChipsTexts.Length && aiChipsTexts[row] != null)
        {
            aiChipsTexts[row].text = "";
        }

        if (aiActionTexts != null && row < aiActionTexts.Length && aiActionTexts[row] != null)
        {
            aiActionTexts[row].text = "";
        }
    }

    private void CacheCardLayouts()
    {
        if (cardLayoutsCached || tableCards == null) return;

        originalCardLayouts.Clear();
        for (int i = 0; i < tableCards.Length; i++)
        {
            if (tableCards[i] == null) continue;
            originalCardLayouts[i] = new CardSlotLayout(tableCards[i].rectTransform);
        }

        cardLayoutsCached = true;
    }

    private void EnsureHoleCardClickHandlers()
    {
        if (holeCardClickHandlersBound || tableCards == null) return;

        for (int slotIndex = 5; slotIndex < tableCards.Length; slotIndex++)
        {
            Image cardImage = tableCards[slotIndex];
            if (cardImage == null) continue;

            cardImage.raycastTarget = true;
            EventTrigger trigger = cardImage.GetComponent<EventTrigger>();
            if (trigger == null)
            {
                trigger = cardImage.gameObject.AddComponent<EventTrigger>();
            }

            trigger.triggers.Clear();
            int capturedSlotIndex = slotIndex;
            AddCardPointerEvent(trigger, EventTriggerType.PointerDown, _ => OnHoleCardPointerDown(capturedSlotIndex));
            AddCardPointerEvent(trigger, EventTriggerType.PointerUp, _ => OnHoleCardPointerUp(capturedSlotIndex));
            AddCardPointerEvent(trigger, EventTriggerType.PointerExit, _ => OnHoleCardPointerUp(capturedSlotIndex));
        }

        holeCardClickHandlersBound = true;
    }

    private void AddCardPointerEvent(EventTrigger trigger, EventTriggerType eventType, UnityEngine.Events.UnityAction<BaseEventData> callback)
    {
        EventTrigger.Entry entry = new EventTrigger.Entry { eventID = eventType };
        entry.callback.AddListener(callback);
        trigger.triggers.Add(entry);
    }

    private void OnHoleCardPointerDown(int slotIndex)
    {
        if (!CanPeekMultiplayerHoleCard(slotIndex)) return;

        SetCardSprite(slotIndex, deck[slotIndex]);
    }

    private void OnHoleCardPointerUp(int slotIndex)
    {
        if (!CanPeekMultiplayerHoleCard(slotIndex)) return;

        SetCardBack(slotIndex);
    }

    private bool CanPeekMultiplayerHoleCard(int slotIndex)
    {
        if (gameMode != GameMode.LocalMultiplayer) return false;
        if (currentState == GameState.Start || currentState == GameState.End) return false;
        if (isDealingCards || isResolvingRound) return false;
        if (!IsHumanControlledSeat(currentTurnIndex) || !pendingActionSeats.Contains(currentTurnIndex)) return false;
        if (!IsCurrentTurnHoleCardSlot(slotIndex)) return false;
        return IsValidCardSlot(slotIndex) && tableCards[slotIndex].gameObject.activeInHierarchy;
    }

    private void RestoreAllHoleCardLayouts()
    {
        if (gameMode != GameMode.LocalMultiplayer) return;
        CacheCardLayouts();

        for (int seatIndex = 0; seatIndex < playerList.Count; seatIndex++)
        {
            RestoreCardLayout(GetHoleCardSlot(seatIndex, 0));
            RestoreCardLayout(GetHoleCardSlot(seatIndex, 1));
        }
    }

    private void RestoreCardLayout(int slotIndex)
    {
        if (tableCards == null || slotIndex < 0 || slotIndex >= tableCards.Length || tableCards[slotIndex] == null) return;
        if (!originalCardLayouts.TryGetValue(slotIndex, out CardSlotLayout layout)) return;

        layout.ApplyTo(tableCards[slotIndex].rectTransform);
    }

    private void MoveCurrentHoleCardsToMainSeat(int seatIndex)
    {
        if (gameMode != GameMode.LocalMultiplayer || seatIndex < 0) return;
        CacheCardLayouts();
        if (seatIndex == 0) return;

        MoveCardLayout(GetHoleCardSlot(seatIndex, 0), 5);
        MoveCardLayout(GetHoleCardSlot(seatIndex, 1), 6);
    }

    private void MoveCardLayout(int sourceSlotIndex, int targetSlotIndex)
    {
        MoveCardLayout(sourceSlotIndex, targetSlotIndex, null);
    }

    private void MoveCardLayout(int sourceSlotIndex, int targetSlotIndex, Transform parentOverride)
    {
        if (tableCards == null) return;
        if (sourceSlotIndex < 0 || sourceSlotIndex >= tableCards.Length || tableCards[sourceSlotIndex] == null) return;
        if (!originalCardLayouts.TryGetValue(targetSlotIndex, out CardSlotLayout targetLayout)) return;

        Image sourceCard = tableCards[sourceSlotIndex];
        targetLayout.ApplyTo(sourceCard.rectTransform, parentOverride);
        sourceCard.gameObject.SetActive(true);
        sourceCard.transform.SetAsLastSibling();
    }

    private void MoveHoleCardsToLeftSeat(int seatIndex)
    {
        int firstSourceSlot = GetHoleCardSlot(seatIndex, 0);
        int secondSourceSlot = GetHoleCardSlot(seatIndex, 1);
        int firstTargetSlot = GetLeftCardSlot(seatIndex, 0);
        int secondTargetSlot = GetLeftCardSlot(seatIndex, 1);
        if (!IsValidCardSlot(firstTargetSlot) || !IsValidCardSlot(secondTargetSlot)) return;

        MoveCardLayout(firstSourceSlot, firstTargetSlot);

        Transform secondParent = null;
        if (originalCardLayouts.TryGetValue(secondTargetSlot, out CardSlotLayout secondTargetLayout)
            && tableCards[firstTargetSlot] != null
            && secondTargetLayout.Parent == tableCards[firstTargetSlot].transform)
        {
            secondParent = tableCards[firstSourceSlot].transform;
        }

        MoveCardLayout(secondSourceSlot, secondTargetSlot, secondParent);
    }

    private void PrepareMultiplayerPlayerTurn(int seatIndex)
    {
        HidePassAndPlayOverlay();
        RestoreAllHoleCardLayouts();
        UpdateMoneyUI();
        UpdateHoleCardVisibility(seatIndex);
        SetPlayerButtonsInteractable(true);
        UpdateRaiseUI();
    }

    private void ResetMultiplayerCardPresentation()
    {
        if (gameMode != GameMode.LocalMultiplayer) return;
        RestoreAllHoleCardLayouts();
        for (int seatIndex = 0; seatIndex < playerList.Count; seatIndex++)
        {
            SetHoleCardsFaceDown(seatIndex);
        }
        HideAllHoleCards();
    }

    private bool IsCurrentTurnHoleCardSlot(int slotIndex)
    {
        if (currentTurnIndex < 0 || currentTurnIndex >= playerList.Count) return false;
        return slotIndex == GetHoleCardSlot(currentTurnIndex, 0)
            || slotIndex == GetHoleCardSlot(currentTurnIndex, 1);
    }

    private void ShowPassAndPlayOverlay(int seatIndex)
    {
        pendingPassAndPlaySeat = seatIndex;
        RestoreAllHoleCardLayouts();
        UpdateHoleCardVisibility(-1);
        SetPlayerButtonsInteractable(false);
        EnsurePassAndPlayOverlay();

        if (passAndPlayOverlay == null)
        {
            UpdateHoleCardVisibility(seatIndex);
            SetPlayerButtonsInteractable(true);
            UpdateRaiseUI();
            return;
        }

        if (passAndPlayText != null)
        {
            passAndPlayText.text = "Pass device to\n" + playerList[seatIndex].playerName;
        }

        if (passAndPlayOverlay != null)
        {
            passAndPlayOverlay.SetActive(true);
            passAndPlayOverlay.transform.SetAsLastSibling();
        }
    }

    public void ConfirmPassAndPlayTurn()
    {
        if (pendingPassAndPlaySeat != currentTurnIndex) return;

        HidePassAndPlayOverlay();
        RestoreAllHoleCardLayouts();
        MoveCurrentHoleCardsToMainSeat(currentTurnIndex);
        UpdateHoleCardVisibility(currentTurnIndex);
        SetPlayerButtonsInteractable(true);
        UpdateRaiseUI();

        if (resultText != null)
        {
            resultText.text = playerList[currentTurnIndex].playerName + "'s turn";
        }

        UpdateMoneyUI();
    }

    private bool IsPassAndPlayOverlayActive()
    {
        return passAndPlayOverlay != null && passAndPlayOverlay.activeSelf;
    }

    private void HidePassAndPlayOverlay()
    {
        pendingPassAndPlaySeat = -1;
        if (passAndPlayOverlay != null)
        {
            passAndPlayOverlay.SetActive(false);
        }
    }

    private void EnsurePassAndPlayOverlay()
    {
        if (passAndPlayOverlay != null) return;

        Canvas canvas = FindObjectOfType<Canvas>();
        if (canvas == null) return;

        passAndPlayOverlay = new GameObject("PassAndPlayOverlay", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        RectTransform overlayRect = passAndPlayOverlay.GetComponent<RectTransform>();
        overlayRect.SetParent(canvas.transform, false);
        overlayRect.anchorMin = Vector2.zero;
        overlayRect.anchorMax = Vector2.one;
        overlayRect.offsetMin = Vector2.zero;
        overlayRect.offsetMax = Vector2.zero;
        Image overlayImage = passAndPlayOverlay.GetComponent<Image>();
        overlayImage.color = new Color(0f, 0f, 0f, 0.88f);

        GameObject panel = new GameObject("Panel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        RectTransform panelRect = panel.GetComponent<RectTransform>();
        panelRect.SetParent(passAndPlayOverlay.transform, false);
        panelRect.anchorMin = new Vector2(0.5f, 0.5f);
        panelRect.anchorMax = new Vector2(0.5f, 0.5f);
        panelRect.sizeDelta = new Vector2(560f, 300f);
        panelRect.anchoredPosition = Vector2.zero;
        panel.GetComponent<Image>().color = new Color(0.08f, 0.1f, 0.14f, 0.96f);

        GameObject textObject = new GameObject("Message", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        RectTransform textRect = textObject.GetComponent<RectTransform>();
        textRect.SetParent(panel.transform, false);
        textRect.anchorMin = new Vector2(0.08f, 0.42f);
        textRect.anchorMax = new Vector2(0.92f, 0.88f);
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;
        passAndPlayText = textObject.GetComponent<TextMeshProUGUI>();
        passAndPlayText.alignment = TextAlignmentOptions.Center;
        passAndPlayText.fontSize = 36f;
        passAndPlayText.color = Color.white;
        if (resultText != null) passAndPlayText.font = resultText.font;

        GameObject buttonObject = new GameObject("ContinueButton", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        RectTransform buttonRect = buttonObject.GetComponent<RectTransform>();
        buttonRect.SetParent(panel.transform, false);
        buttonRect.anchorMin = new Vector2(0.25f, 0.12f);
        buttonRect.anchorMax = new Vector2(0.75f, 0.34f);
        buttonRect.offsetMin = Vector2.zero;
        buttonRect.offsetMax = Vector2.zero;
        buttonObject.GetComponent<Image>().color = new Color(0.18f, 0.44f, 0.78f, 1f);
        Button continueButton = buttonObject.GetComponent<Button>();
        continueButton.onClick.AddListener(ConfirmPassAndPlayTurn);

        GameObject buttonTextObject = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        RectTransform buttonTextRect = buttonTextObject.GetComponent<RectTransform>();
        buttonTextRect.SetParent(buttonObject.transform, false);
        buttonTextRect.anchorMin = Vector2.zero;
        buttonTextRect.anchorMax = Vector2.one;
        buttonTextRect.offsetMin = Vector2.zero;
        buttonTextRect.offsetMax = Vector2.zero;
        TextMeshProUGUI buttonText = buttonTextObject.GetComponent<TextMeshProUGUI>();
        buttonText.text = "Continue";
        buttonText.alignment = TextAlignmentOptions.Center;
        buttonText.fontSize = 30f;
        buttonText.color = Color.white;
        if (resultText != null) buttonText.font = resultText.font;

        passAndPlayOverlay.SetActive(false);
    }

    private IEnumerable<int> GetActiveSeatsForAction()
    {
        for (int i = 0; i < playerList.Count; i++)
        {
            Player player = playerList[i];
            if (handSeats.Contains(i) && player.chips > 0 && !player.isFolded)
            {
                yield return i;
            }
        }
    }

    private List<int> GetSeatsWithChips()
    {
        List<int> seats = new List<int>();
        for (int i = 0; i < playerList.Count; i++)
        {
            if (playerList[i].chips > 0) seats.Add(i);
        }
        return seats;
    }

    private List<int> GetNotFoldedSeats()
    {
        List<int> seats = new List<int>();
        for (int i = 0; i < playerList.Count; i++)
        {
            if (handSeats.Contains(i) && !playerList[i].isFolded)
            {
                seats.Add(i);
            }
        }
        return seats;
    }

    private int CountNotFoldedPlayers()
    {
        return GetNotFoldedSeats().Count;
    }

    private int GetNextSeatWithChips(int fromSeat)
    {
        if (playerList.Count == 0) return -1;
        for (int offset = 1; offset <= playerList.Count; offset++)
        {
            int index = (fromSeat + offset + playerList.Count) % playerList.Count;
            if (playerList[index].chips > 0) return index;
        }
        return -1;
    }

    private int GetNextActiveSeat(int fromSeat)
    {
        if (playerList.Count == 0) return -1;
        for (int offset = 1; offset <= playerList.Count; offset++)
        {
            int index = (fromSeat + offset + playerList.Count) % playerList.Count;
            if (!playerList[index].isFolded && playerList[index].chips > 0) return index;
        }
        return -1;
    }

    private int FindNextPendingSeat(int preferredSeat)
    {
        if (pendingActionSeats.Count == 0) return -1;
        if (pendingActionSeats.Contains(preferredSeat)) return preferredSeat;

        for (int offset = 1; offset <= playerList.Count; offset++)
        {
            int index = (preferredSeat + offset + playerList.Count) % playerList.Count;
            if (pendingActionSeats.Contains(index)) return index;
        }

        return pendingActionSeats.First();
    }

    private bool IsHumanControlledSeat(int seatIndex)
    {
        return seatIndex >= 0 && seatIndex < playerList.Count && !playerList[seatIndex].isAI;
    }

    private int GetManualInputSeat()
    {
        if (IsHumanControlledSeat(currentTurnIndex)) return currentTurnIndex;
        return playerList.Count > 0 && pendingActionSeats.Contains(0) ? 0 : -1;
    }

    private int GetHoleCardSlot(int playerIndex, int cardOffset)
    {
        return playerIndex == 0 ? 5 + cardOffset : 7 + ((playerIndex - 1) * 2) + cardOffset;
    }

    private void AssignCardToSlot(int slotIndex, Card card)
    {
        if (slotIndex >= 0 && slotIndex < deck.Length)
        {
            deck[slotIndex] = card.SpriteIndex;
        }
    }

    private void SetCardSprite(int slotIndex, int spriteIndex)
    {
        if (tableCards == null || cardSprites == null) return;
        if (slotIndex < 0 || slotIndex >= tableCards.Length || tableCards[slotIndex] == null) return;
        if (spriteIndex < 0 || spriteIndex >= cardSprites.Length) return;
        tableCards[slotIndex].sprite = cardSprites[spriteIndex];
    }

    private void RevealContenderHoleCards(IEnumerable<int> contenders)
    {
        foreach (int seatIndex in contenders)
        {
            SetHoleCardsActive(seatIndex, true);
            SetHoleCardsFaceUp(seatIndex);
        }
    }

    private void UpdateHoleCardVisibility(int visibleSeat)
    {
        if (playerHoleCards.Count == 0) return;
        if (gameMode == GameMode.LocalMultiplayer)
        {
            UpdateMultiplayerHoleCardVisibility(visibleSeat);
            return;
        }

        UpdateAiHoleCardVisibility(visibleSeat);
    }

    private void UpdateAiHoleCardVisibility(int visibleSeat)
    {
        for (int seatIndex = 0; seatIndex < playerList.Count; seatIndex++)
        {
            if (!handSeats.Contains(seatIndex))
            {
                SetHoleCardsActive(seatIndex, false);
                continue;
            }

            SetHoleCardsActive(seatIndex, true);

            bool shouldReveal = gameMode == GameMode.PlayerVsAI
                ? seatIndex == 0
                : seatIndex == visibleSeat;

            if (shouldReveal && !playerList[seatIndex].isFolded)
            {
                SetHoleCardsFaceUp(seatIndex);
            }
            else
            {
                SetHoleCardsFaceDown(seatIndex);
            }
        }
    }

    private void UpdateMultiplayerHoleCardVisibility(int activeSeat)
    {
        RestoreAllHoleCardLayouts();
        HideAllHoleCards();

        if (IsVisibleMultiplayerSeat(activeSeat))
        {
            MoveCurrentHoleCardsToMainSeat(activeSeat);
            SetHoleCardsActive(activeSeat, true);
            SetHoleCardsFaceDown(activeSeat);
        }

        ShowMultiplayerLeftHoleCards(activeSeat);
    }

    private void ShowMultiplayerLeftHoleCards(int activeSeat)
    {
        for (int seatIndex = 0; seatIndex < playerList.Count; seatIndex++)
        {
            if (seatIndex == activeSeat || !IsVisibleMultiplayerSeat(seatIndex)) continue;

            MoveHoleCardsToLeftSeat(seatIndex);
            SetHoleCardsActive(seatIndex, true);
            SetHoleCardsFaceDown(seatIndex);
        }
    }

    private void HideAllHoleCards()
    {
        for (int seatIndex = 0; seatIndex < playerList.Count; seatIndex++)
        {
            SetHoleCardsActive(seatIndex, false);
        }
    }

    private bool IsVisibleMultiplayerSeat(int seatIndex)
    {
        return seatIndex >= 0
            && seatIndex < playerList.Count
            && handSeats.Contains(seatIndex)
            && !playerList[seatIndex].isFolded;
    }

    private int GetLeftCardSlot(int row, int cardOffset)
    {
        return 7 + (row * 2) + cardOffset;
    }

    private bool IsValidCardSlot(int slotIndex)
    {
        return tableCards != null
            && slotIndex >= 0
            && slotIndex < tableCards.Length
            && tableCards[slotIndex] != null;
    }

    private void SetHoleCardsFaceUp(int seatIndex)
    {
        int firstSlot = GetHoleCardSlot(seatIndex, 0);
        int secondSlot = GetHoleCardSlot(seatIndex, 1);
        SetCardSprite(firstSlot, deck[firstSlot]);
        SetCardSprite(secondSlot, deck[secondSlot]);
    }

    private void SetHoleCardsFaceDown(int seatIndex)
    {
        int firstSlot = GetHoleCardSlot(seatIndex, 0);
        int secondSlot = GetHoleCardSlot(seatIndex, 1);
        SetCardBack(firstSlot);
        SetCardBack(secondSlot);
    }

    private void SetHoleCardsActive(int seatIndex, bool active)
    {
        SetCardSlotActive(GetHoleCardSlot(seatIndex, 0), active);
        SetCardSlotActive(GetHoleCardSlot(seatIndex, 1), active);
    }

    private void SetCardBack(int slotIndex)
    {
        if (tableCards == null || slotIndex < 0 || slotIndex >= tableCards.Length || tableCards[slotIndex] == null) return;
        tableCards[slotIndex].sprite = cardBackSprite;
    }

    private void SetCardSlotActive(int slotIndex, bool active)
    {
        if (tableCards == null || slotIndex < 0 || slotIndex >= tableCards.Length || tableCards[slotIndex] == null) return;
        tableCards[slotIndex].gameObject.SetActive(active);
    }

    private void SetSeatActionText(int seatIndex, string text)
    {
        if (seatIndex < 0 || seatIndex >= playerList.Count) return;

        latestSeatActions[seatIndex] = text;
        UpdateSeatListDisplay();

        if (gameMode == GameMode.PlayerVsAI && seatIndex > 0 && aiActionTexts != null)
        {
            int textIndex = seatIndex - 1;
            if (textIndex >= 0 && textIndex < aiActionTexts.Length && aiActionTexts[textIndex] != null)
            {
                aiActionTexts[textIndex].text = text;
            }
        }
    }

    private void ClearSeatActionTexts()
    {
        latestSeatActions.Clear();

        if (aiActionTexts != null)
        {
            foreach (TextMeshProUGUI text in aiActionTexts)
            {
                if (text != null) text.text = "";
            }
        }

        UpdateSeatListDisplay();
    }

    private readonly struct CardSlotLayout
    {
        private readonly Transform parent;
        private readonly int siblingIndex;
        private readonly Vector2 anchorMin;
        private readonly Vector2 anchorMax;
        private readonly Vector2 anchoredPosition;
        private readonly Vector2 sizeDelta;
        private readonly Vector2 pivot;
        private readonly Vector3 localScale;
        private readonly Quaternion localRotation;

        public CardSlotLayout(RectTransform rectTransform)
        {
            parent = rectTransform.parent;
            siblingIndex = rectTransform.GetSiblingIndex();
            anchorMin = rectTransform.anchorMin;
            anchorMax = rectTransform.anchorMax;
            anchoredPosition = rectTransform.anchoredPosition;
            sizeDelta = rectTransform.sizeDelta;
            pivot = rectTransform.pivot;
            localScale = rectTransform.localScale;
            localRotation = rectTransform.localRotation;
        }

        public void ApplyTo(RectTransform rectTransform)
        {
            ApplyTo(rectTransform, null);
        }

        public void ApplyTo(RectTransform rectTransform, Transform parentOverride)
        {
            Transform targetParent = parentOverride != null ? parentOverride : parent;
            rectTransform.SetParent(targetParent, false);
            rectTransform.SetSiblingIndex(Mathf.Min(siblingIndex, targetParent != null ? targetParent.childCount - 1 : siblingIndex));
            rectTransform.anchorMin = anchorMin;
            rectTransform.anchorMax = anchorMax;
            rectTransform.anchoredPosition = anchoredPosition;
            rectTransform.sizeDelta = sizeDelta;
            rectTransform.pivot = pivot;
            rectTransform.localScale = localScale;
            rectTransform.localRotation = localRotation;
        }

        public Transform Parent => parent;
    }
}
