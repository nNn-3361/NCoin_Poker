using UnityEngine;
using TMPro;
using System.Collections;
using System.Collections.Generic; // List 需要用到這個
using UnityEngine.UI;
using UnityEngine.SceneManagement;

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
// 🌟 新增這個變數：用來記錄目前大家必須跟注的目標金額（預設為底注 50）
    public int currentTableBet = 50;
// 🌟 新增這個陣列，用來裝每個 AI 旁邊的狀態文字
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
    // (你原本應該已經有 raiseButton 和 raiseSlider 了，留著就好)

    [Header("Pause Menu & Guide UI")]
    public GameObject pauseMenuPanel; // 暫停選單面板
    public GameObject guidePanel;     // 牌型教學面板

    // 回合計數器
    public int playersActedThisRound = 0;
    // ==========================================
    // 2. 初始化與重置 (Initialization)
    // ==========================================
    
    void Start()
    {
        playerList.Clear();
        
        // 1. 加入玩家
        playerList.Add(new Player("You", 3000, false));

        // 2. 根據主選單傳來的靜態變數，動態加入 AI
        int count = MainMenuController.aiCount;
        for (int i = 0; i < count; i++)
        {
            playerList.Add(new Player("AI " + (i + 1), 3000, true));
        }

        // 1. 先把 6 個座位全部隱藏
foreach (GameObject seat in aiSeatObjects) 
{
    if(seat != null) seat.SetActive(false);
}

// 2. 根據人數打開座位
count = MainMenuController.aiCount;
for (int i = 0; i < count; i++)
{
    if(aiSeatObjects[i] != null) aiSeatObjects[i].SetActive(true);
}

        // 後面原本的初始化邏輯...
        for (int i = 0; i < 52; i++) deck[i] = i;
        ResetTable();
    }

    // 🌟 處理莊家輪替與強制扣款盲注
    public void SetRolesAndPayBlinds()
    {
        int totalPlayers = MainMenuController.aiCount + 1; // 玩家(1) + 參與的AI數量

        // 1. 移動莊家按鈕 (順時針換下一個人當莊家)
        dealerIndex = (dealerIndex + 1) % totalPlayers;

        // 2. 決定小盲 (SB) 與大盲 (BB) 的位置
        int sbIndex = (dealerIndex + 1) % totalPlayers;
        int bbIndex = (dealerIndex + 2) % totalPlayers;

        // 3. 強制扣款 (小盲注)
        if (playerList[sbIndex].chips >= smallBlindAmount)
        {
            playerList[sbIndex].chips -= smallBlindAmount;
            pot += smallBlindAmount;
            Debug.Log("💧 " + playerList[sbIndex].playerName + " 被迫付了小盲注 $" + smallBlindAmount);
            
            // 如果小盲是 AI，更新他的 UI 文字
            if (sbIndex != 0 && aiActionTexts[sbIndex - 1] != null) 
                aiActionTexts[sbIndex - 1].text = "<color=#FFFF00>SB ($25)</color>";
        }

        // 4. 強制扣款 (大盲注)
        if (playerList[bbIndex].chips >= bigBlindAmount)
        {
            playerList[bbIndex].chips -= bigBlindAmount;
            pot += bigBlindAmount;
            Debug.Log("💧 " + playerList[bbIndex].playerName + " 被迫付了大盲注 $" + bigBlindAmount);
            
            // 如果大盲是 AI，更新他的 UI 文字
            if (bbIndex != 0 && aiActionTexts[bbIndex - 1] != null) 
                aiActionTexts[bbIndex - 1].text = "<color=#FFA500>BB ($50)</color>";
        }

        // 5. 設定本局「最低過路費」起始值就是大盲注的錢
        currentTableBet = bigBlindAmount;

        // 6. 決定誰第一個發言 (翻牌前，是大盲注的下一個人先講話)
        currentTurnIndex = (bbIndex + 1) % totalPlayers;

        // 更新畫面上的籌碼
        UpdateMoneyUI();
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
        if (bettingButtonsGroup != null) bettingButtonsGroup.SetActive(true); // 顯示下注按鈕
        playersActedThisRound = 0;
        SetPlayerButtonsInteractable(false); // 一開始先鎖住玩家按鈕
        ProcessNextTurn();
    }

    // 🌟 判斷現在輪到誰講話
    public void ProcessNextTurn()
    {
        int totalPlayers = MainMenuController.aiCount + 1;

        // 檢查這回合是不是大家都表態過了？
        if (playersActedThisRound >= totalPlayers)
        {
            OnNextStageButtonClick(); // 大家都講完話了，推進遊戲狀態 (發公牌)
            return;
        }

        // 如果這個人破產了或棄牌了，直接跳過他
        if (playerList[currentTurnIndex].chips <= 0 || playerList[currentTurnIndex].isFolded)
        {
            EndTurn();
            return;
        }

        // 判斷身分
        if (currentTurnIndex == 0)
        {
            // 👤 輪到玩家發言！
            SetPlayerButtonsInteractable(true); 
            UpdateRaiseUI(); // 確保拉桿數值正確
        }
        else
        {
            // 🤖 輪到 AI 發言！給他 1 秒鐘的思考時間再做決定
            StartCoroutine(AITurnDelay(currentTurnIndex)); 
        }
    }

    // 🌟 AI 的假裝思考延遲
    IEnumerator AITurnDelay(int aiIndex)
    {
        yield return new WaitForSeconds(1.0f); // 停頓 1 秒
        SingleAITurn(aiIndex);                 // AI 做出決定
        EndTurn();                             // 結束 AI 回合
    }

    // 🌟 結束當前回合，換下一個人
    public void EndTurn()
    {
        int totalPlayers = MainMenuController.aiCount + 1;
        playersActedThisRound++;                               // 講話人數 +1
        currentTurnIndex = (currentTurnIndex + 1) % totalPlayers; // 順時針換下一個人
        ProcessNextTurn();                                     // 呼叫下一個
    }
    void ResetTable()
    {
        currentState = GameState.Start;
        resultText.text = "Click to start a new game";
        
        // 蓋牌並隱藏
        foreach (var card in tableCards)
        {
            card.sprite = cardBackSprite;
            card.gameObject.SetActive(false);
        }
        
        // 經濟與 UI 重置
        pot = 0;                
        UpdateMoneyUI();        

// 🌟 新增：把所有 AI 的狀態文字清空
        for (int i = 0; i < aiActionTexts.Length; i++)
        {
            if (aiActionTexts[i] != null)
            {
                aiActionTexts[i].text = "";
            }
        }

        // 按鈕狀態重置：顯示發牌按鈕，隱藏下注按鈕
        dealButtonObj.SetActive(true);        
        bettingButtonsGroup.SetActive(false); 

        CheckGameOver(); // 每次重置桌面時都檢查一次遊戲結束條件
    }

   void UpdateMoneyUI()
    {
        // 1. 更新你的錢
        if (playerMoneyText != null)
        {
            playerMoneyText.text = "Your Chips: $" + playerList[0].chips;
        }
        
        // 🌟 2. 迴圈更新所有「有上桌」的 AI 的錢
        int aiCount = MainMenuController.aiCount;
        for (int i = 0; i < aiCount; i++)
        {
            if (aiChipsTexts[i] != null)
            {
                // playerList[0] 是你，所以 AI 1 在名單裡是 playerList[1]
                // 陣列的索引是 i，對應的名單位置是 i + 1
                aiChipsTexts[i].text = "$" + playerList[i + 1].chips;
            }
        }
        
        // 3. 更新底池
        if (potText != null) 
        {
            potText.text = "Pot: $" + pot;
        }

        UpdateRaiseUI(); // 每次錢包更新後都檢查一次加注 UI 的狀態
    }

// 🌟 更新拉桿狀態與極限值
    public void UpdateRaiseUI()
    {
        if (raiseSlider == null || raiseButton == null) return;

        int minRaise = currentTableBet + 50; 

        // 判斷玩家錢包是否足夠支付最低加注額
        if (playerList[0].chips < minRaise)
        {
            raiseSlider.interactable = false;
            raiseButton.interactable = false;
            if (raiseValueText != null) raiseValueText.text = "Not enough chips";
        }
        else
        {
            raiseSlider.interactable = true;
            raiseButton.interactable = true;
            raiseSlider.minValue = minRaise;
            raiseSlider.maxValue = playerList[0].chips; // 最高可以 All-in
            
            // 確保拉桿目前的值不會低於下限
            if (raiseSlider.value < minRaise) raiseSlider.value = minRaise;
            
            UpdateRaiseValueText(); 
        }
    }

    // 🌟 即時更新拉桿上的數字文字
    public void UpdateRaiseValueText()
    {
        if (raiseValueText != null && raiseSlider.interactable)
        {
            raiseValueText.text = "Raise to $" + raiseSlider.value.ToString("0"); 
        }
    }

    // ==========================================
    // 暫停與教學選單功能
    // ==========================================

    // 🌟 打開暫停選單並凍結時間
    public void PauseGame()
    {
        if (pauseMenuPanel != null) pauseMenuPanel.SetActive(true);
        
        // 將時間縮放設為 0，這會完美凍結 AI 的計時器和所有動畫
        Time.timeScale = 0f; 
    }

    // 🌟 關閉暫停選單並恢復時間
    public void ResumeGame()
    {
        if (pauseMenuPanel != null) pauseMenuPanel.SetActive(false);
        if (guidePanel != null) guidePanel.SetActive(false); // 確保教學面板也關閉
        
        // 恢復正常時間
        Time.timeScale = 1f; 
    }

    // 🌟 顯示牌型教學圖片
    public void ShowGuide()
    {
        if (guidePanel != null) guidePanel.SetActive(true);
    }

    // 🌟 關閉牌型教學圖片
    public void HideGuide()
    {
        if (guidePanel != null) guidePanel.SetActive(false);
    }

    // 🌟 退出到主畫面
    public void QuitToMainMenu()
    {
        // ⚠️ 極度重要：換場景前一定要把時間恢復，否則主畫面的動畫和運算也會被凍結！
        Time.timeScale = 1f; 
        
        UnityEngine.SceneManagement.SceneManager.LoadScene("MainMenu"); // 確保引號內是你主畫面的 Scene 名稱
    }

    // ==========================================
    // 3. UI 按鈕互動功能 (Button Events)
    // ==========================================

    // 🌟 玩家點擊「跟注 (Call)」
    public void OnCallButton()
    {
        if (currentState == GameState.End) return;
        int betAmount = currentTableBet;

        // 情況 1：錢足夠，正常扣款
        if (playerList[0].chips >= betAmount)
        {
            playerList[0].chips -= betAmount;
            pot += betAmount;
        }
        else
        {
            // 情況 2：錢不夠就直接 All-In (全下)
            pot += playerList[0].chips;
            playerList[0].chips = 0;
        }

        UpdateMoneyUI();

        // 🌟 核心修改：不再呼叫 AITurn，而是結束回合，讓系統傳給下一個人
        EndTurn();
    }

    // 🌟 玩家點擊「棄牌 (Fold)」
    public void OnFoldButton()
    {
        if (currentState == GameState.End) return;

        // 統一使用 isFolded 變數
        playerList[0].isFolded = true; 
        
        // 鎖住玩家介面，因為這局你已經出局了
        SetPlayerButtonsInteractable(false);

        // 🌟 核心修改：不要直接跳到 GameState.End，而是讓剩下的 AI 把這局玩完
        EndTurn();
    }

    // 🌟 玩家點擊「加注 (Raise)」
    public void OnRaiseButton()
    {
        if (currentState == GameState.End) return;

        int raiseAmount = (int)raiseSlider.value;

        // 玩家扣錢並把錢丟入底池
        playerList[0].chips -= raiseAmount;
        pot += raiseAmount;
        
        // 把全場的跟注標準拉高
        currentTableBet = raiseAmount;

        Debug.Log("👤 Player Raised! Table bet is now $" + currentTableBet);
        UpdateMoneyUI();

        // 🌟 核心修改：結束回合，讓 AI 去面對你拉高的過路費
        EndTurn();
    }
    
// 🌟 單一 AI 的決策大腦 (沒有 for 迴圈了)
    void SingleAITurn(int i)
    {
        int currentScore = EvaluatePlayerHand(i);
        int bluff = UnityEngine.Random.Range(0, 800); 
        int totalConfidence = currentScore + bluff; 

        if (totalConfidence < 1500)
        {
            // 【棄牌】
            playerList[i].isFolded = true;
            Debug.Log("" + playerList[i].playerName + " Folded!");
            if (aiActionTexts[i - 1] != null) aiActionTexts[i - 1].text = "<color=#808080>Fold</color>";
        }
        else if (totalConfidence >= 1500 && totalConfidence < 4000) 
        {
            // 【跟注】
            int callAmount = Mathf.Min(playerList[i].chips, currentTableBet);
            playerList[i].chips -= callAmount;
            pot += callAmount;
            Debug.Log("" + playerList[i].playerName + " Called $" + callAmount);
            if (aiActionTexts[i - 1] != null) aiActionTexts[i - 1].text = "<color=#FFFFFF>Call $" + callAmount + "</color>";
        }
        else
        {
            // 【加注】
            int extraBet = UnityEngine.Random.Range(20, 80); 
            int raiseAmount = currentTableBet + extraBet;
            raiseAmount = Mathf.Min(playerList[i].chips, raiseAmount);

            playerList[i].chips -= raiseAmount;
            pot += raiseAmount;
            currentTableBet = raiseAmount; 

            Debug.Log("" + playerList[i].playerName + " Raised! Table bet is now $" + currentTableBet);
            if (aiActionTexts[i - 1] != null) aiActionTexts[i - 1].text = "<color=#FF0000>Raise! ($" + raiseAmount + ")</color>";
        }

        UpdateMoneyUI();
    }
    

    // 🔘 退出遊戲
    public void OnQuitButton()
    {
        #if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
        #endif
        Application.Quit();
    }

    // 🔘 推進遊戲狀態 (根據目前狀態決定要發什麼牌)
    public void OnNextStageButtonClick()
    {
        switch (currentState)
        {
            case GameState.Start:
                StartCoroutine(StartNewGame());
                break;
            case GameState.PreFlop:
                StartCoroutine(DealFlop());
                break;
            case GameState.Flop:
                StartCoroutine(DealTurn());
                break;
            case GameState.Turn:
                StartCoroutine(DealRiver());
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
        dealButtonObj.SetActive(false); 
        SetPlayerButtonsInteractable(false); 

        Shuffle(); 
        resultText.text = "Dealing Hole Cards...";
        
        SetRolesAndPayBlinds(); // 新增：每次發牌前先處理莊家輪替和盲注扣款

        // 1. 先發玩家的兩張底牌
        yield return StartCoroutine(MoveAndFlipCard(5)); 
        yield return StartCoroutine(MoveAndFlipCard(6)); 
        
        //  2. 動態發牌給 AI (資工系的迴圈魔法！)
        int aiCount = MainMenuController.aiCount; // 取得主選單設定的人數
        for (int i = 0; i < aiCount; i++)
        {
            // 新增這行防呆：如果這個 AI 已經破產 (沒錢了)，就直接跳過，不發牌給他！
            // (注意：陣列裡的 playerList，AI 是從 1 開始，所以是 i + 1)
            if (playerList[i + 1].chips <= 0) continue;
            
            // 算出這個 AI 的兩張牌在陣列裡的 Index
            // AI 1 (i=0) -> 7, 8
            // AI 2 (i=1) -> 9, 10 ...依此類推
            int cardOneIndex = 7 + (i * 2);
            int cardTwoIndex = 8 + (i * 2);

            yield return StartCoroutine(MoveAndFlipCard(cardOneIndex, true)); // 發第一張 (蓋牌)
            yield return StartCoroutine(MoveAndFlipCard(cardTwoIndex, true)); // 發第二張 (蓋牌)
        }
        
        currentState = GameState.PreFlop;
        resultText.text = "Waiting for bets...";
        StartBettingRound(); // 開始第一輪下注
    }
    IEnumerator DealFlop()
    {
        SetPlayerButtonsInteractable(false);

        resultText.text = "Dealing Flop...";
        yield return StartCoroutine(MoveAndFlipCard(0)); // 公牌 1
        yield return StartCoroutine(MoveAndFlipCard(1)); // 公牌 2
        yield return StartCoroutine(MoveAndFlipCard(2)); // 公牌 3
        
        currentState = GameState.Flop;
        resultText.text = "Waiting for bets...";
        SetPlayerButtonsInteractable(true);
    }

    IEnumerator DealTurn()
    {
        SetPlayerButtonsInteractable(false); 

        resultText.text = "Dealing Turn...";
        yield return StartCoroutine(MoveAndFlipCard(3)); // 公牌 4
        
        currentState = GameState.Turn;
        resultText.text = "Waiting for bets...";
        SetPlayerButtonsInteractable(true); 
    }

    IEnumerator DealRiver()
    {
        SetPlayerButtonsInteractable(false); 

        resultText.text = "Dealing River...";
        yield return StartCoroutine(MoveAndFlipCard(4)); // 發最後一張公牌
        
        // 🌟 新增：用迴圈把「有上桌的 AI」的底牌全部翻開
        int aiCount = MainMenuController.aiCount;
        for (int i = 0; i < aiCount; i++)
        {
            // 🛑 新增這行防呆：如果這個 AI 已經破產 (沒錢了)，就直接跳過，不發牌給他！
            if (playerList[i + 1].chips <= 0) continue;

            int cardOneIndex = 7 + (i * 2);
            int cardTwoIndex = 8 + (i * 2);
            
            // 翻開正面
            tableCards[cardOneIndex].sprite = cardSprites[deck[cardOneIndex]];
            tableCards[cardTwoIndex].sprite = cardSprites[deck[cardTwoIndex]];
        }

        CheckWinner(); 
        currentState = GameState.End;
        dealButtonObj.SetActive(true); 
    }
    IEnumerator MoveAndFlipCard(int targetIndex, bool keepFaceDown = false)
    {
        Image card = tableCards[targetIndex];
        Vector3 targetPosition = card.transform.position;
        
        card.transform.position = deckPosition.position;
        card.gameObject.SetActive(true);
        card.sprite = cardBackSprite;

        float elapsed = 0f;
        while (elapsed < dealSpeed)
        {
            card.transform.position = Vector3.Lerp(deckPosition.position, targetPosition, elapsed / dealSpeed);
            elapsed += Time.deltaTime;
            yield return null;
        }
        
        card.transform.position = targetPosition;
        if(!keepFaceDown)
        {
            card.sprite = cardSprites[deck[targetIndex]];
        }
       
    }

    void Shuffle()
    {
        for (int i = 0; i < deck.Length; i++)
        {
            int temp = deck[i];
            int randomIndex = Random.Range(i, deck.Length);
            deck[i] = deck[randomIndex];
            deck[randomIndex] = temp;
        }
    }


    // ==========================================
    // 5. 勝負判斷與解碼器 (Game Logic)
    // ==========================================

    void CheckWinner()
    {
        if (bettingButtonsGroup != null) bettingButtonsGroup.SetActive(false);

        int aiCount = MainMenuController.aiCount;
        int bestScore = -1;       // 記錄目前的最高分
        int winnerIndex = -1;     // 記錄最高分是誰 (0 是玩家，1~6 是 AI)

        // 🌟 1. 迴圈掃描所有上桌的人 (i=0 是你，i=1~aiCount 是 AI)
        for (int i = 0; i <= aiCount; i++)
        {
            if (playerList[i].chips <= 0 || playerList[i].isFolded) continue;
            // 稍後我們要寫一個 EvaluatePlayerHand 函式，專門用來打分數
            int currentScore = EvaluatePlayerHand(i); 

            Debug.Log(playerList[i].playerName + " 的牌型分數是: " + currentScore);

            // 如果這個人的分數比目前的最高分還高，他就暫時是贏家
            if (currentScore > bestScore)
            {
                bestScore = currentScore;
                winnerIndex = i;
            }
        }

        // 🌟 2. 宣布贏家並分發獎金
        string winnerName = playerList[winnerIndex].playerName;
        Debug.Log("🏆 贏家出爐：" + winnerName + " 贏得了 $" + pot);
        resultText.text = "Winner: " + winnerName + " (+$" + pot + ")";

        // 把底池的錢加給贏家
        playerList[winnerIndex].chips += pot;
        pot = 0; // 底池歸零

        // 🌟 3. 更新畫面上的錢包
        UpdateMoneyUI();

        // 🌟 分完錢更新完畫面後，立刻檢查有沒有人破產！
        CheckBankruptcy();
    }

void CheckBankruptcy()
    {
        // 1. 檢查玩家是否破產
        if (playerList[0].chips <= 0)
        {
            Debug.Log("Game Over! 玩家破產了！");
            // 顯示 Game Over UI
            if (gameOverPanel != null) 
            {
                gameOverPanel.SetActive(true);
            }
        }

        // 2. 檢查 AI 是否破產 (把它們踢出牌桌)
        int aiCount = MainMenuController.aiCount;
        for (int i = 1; i <= aiCount; i++)
        {
            if (playerList[i].chips <= 0)
            {
                Debug.Log(playerList[i].playerName + " 破產被踢出局了！");
                
                // 隱藏該 AI 的座位 (注意：名單上的 i=1，對應座位陣列是 0)
                if (aiSeatObjects[i - 1] != null)
                {
                    aiSeatObjects[i - 1].SetActive(false);
                }
            }
        }
    }
    int EvaluatePlayerHand(int playerIndex)
    {
        // === 1. 收集 7 張牌 ===
        int[] sevenCards = new int[7];
        for (int i = 0; i < 5; i++) sevenCards[i] = deck[i];

        int holeCard1Index = 5 + (playerIndex * 2);
        int holeCard2Index = 6 + (playerIndex * 2);
        sevenCards[5] = deck[holeCard1Index];
        sevenCards[6] = deck[holeCard2Index];

        // === 2. 直方圖統計 ===
        int[] rankCounts = new int[13]; 
        int[] suitCounts = new int[4];  
        
        for (int i = 0; i < 7; i++)
        {
            int cardID = sevenCards[i];
            rankCounts[cardID % 13]++; 
            suitCounts[cardID / 13]++; 
        }

        // === 3. 你的特徵判斷邏輯 (升級版：尋找最大特徵值 & 順子) ===
        int pairs = 0, threes = 0, fours = 0;
        
        // 🌟 新增的記憶體：用來記住是「誰」湊成對子/三條/鐵支的
        int pairRank = 0, threeRank = 0, fourRank = 0; 
        int highCard = 0; // 順便記住全場最大的一張牌

        for (int i = 0; i < 13; i++) // 從 0(數字2) 掃到 12(數字A)
        {
            if (rankCounts[i] > 0) 
            {
                highCard = i; // 因為是從小掃到大，最後留下來的一定是最大的牌
            }

            if (rankCounts[i] >= 2) { pairs++; pairRank = i; } // 記住最大對子的數字
            if (rankCounts[i] >= 3) { threes++; threeRank = i; } // 記住三條的數字
            if (rankCounts[i] >= 4) { fours++; fourRank = i; }   // 記住鐵支的數字
        }

        bool hasFlush = false;
        for (int i = 0; i < 4; i++) 
        {
            if (suitCounts[i] >= 5) hasFlush = true;
        }

        // 🌟 新增的順子判斷器：尋找連續的 5 個足跡
        bool hasStraight = false;
        int consecutive = 0;
        for (int i = 0; i < 13; i++)
        {
            if (rankCounts[i] > 0)
            {
                consecutive++; // 看到腳印，連續計數器 +1
                if (consecutive >= 5) hasStraight = true; // 連續 5 個，抓到順子！
            }
            else
            {
                consecutive = 0; // 腳印斷了，歸零重數
            }
        }

        // === 4. 🌟 終極打分系統 (基礎分 + 權重附加分！) ===
        // 加上權重後，同牌型的玩家就能分出高下了！
        
        if (fours > 0) return 8000 + fourRank;                       
        if (threes > 0 && pairs >= 2) return 7000 + threeRank;       // 葫蘆 
        if (hasFlush) return 6000 + highCard;                        
        if (hasStraight) return 5000 + highCard;                     
        if (threes > 0) return 4000 + threeRank;                     
        if (pairs >= 2) return 3000 + pairRank;                      
        if (pairs == 1) return 2000 + pairRank;                      
        
        return 1000 + highCard; // 什麼都沒有，比誰的高牌大
    }

public void CheckGameOver()
    {
        int aiCount = MainMenuController.aiCount;
        int activeAIs = 0;

        // 檢查還有多少 AI 有錢
        for (int i = 1; i <= aiCount; i++)
        {
            if (playerList[i].chips > 0)
            {
                activeAIs++;
            }
        }

        // 情況 A：所有 AI 都破產了 -> 玩家大獲全勝
        if (activeAIs == 0)
        {
            ShowEndScreen("CONGRATULATIONS!\nYou are the Champion!");
        }
        // 情況 B：玩家自己沒錢了 -> 遊戲結束
        else if (playerList[0].chips <= 0)
        {
            ShowEndScreen("GAME OVER\nYou ran out of chips!");
        }
    }

    // 顯示結算畫面
    void ShowEndScreen(string message)
    {
        if (gameEndPanel != null)
        {
            gameEndPanel.SetActive(true);
            gameEndText.text = message;
        }
    }

   

    // 🌟 給「回到主選單」按鈕用的功能
    public void ReturnToMainMenu()
    {
        // 括號裡面的字串必須跟你首頁場景的名稱一模一樣！
        SceneManager.LoadScene("MainMenu"); 
        // 或者如果你喜歡用編號的方式載入場景，也可以這樣寫：
        UnityEngine.SceneManagement.SceneManager.LoadScene("MainMenu");
    }
}