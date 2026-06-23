using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro; // 🌟 記得加上這行，才能控制 TextMeshPro 字體
using NCoinPoker.Core;

public class MainMenuController : MonoBehaviour
{
    // 這是給 GameScene 讀取的全域變數，預設為 3 個人
    public static int aiCount = 3; 
    public static GameMode selectedGameMode = GameMode.PlayerVsAI;
    public static int localPlayerCount = 2;

    // 🌟 綁定畫面上的數字文字
    public TextMeshProUGUI countDisplayText; 

    void Start()
    {
        // 遊戲一開始，確保畫面上的數字跟變數同步
        UpdateDisplay();
    }

    // 🌟 給 [+] 按鈕呼叫的函式
    public void IncreaseAI()
    {
        if (aiCount < 6) // 限制最多只能有 6 個 AI (配合你的座位數)
        {
            aiCount++;
            UpdateDisplay();
        }
    }

    // 🌟 給 [-] 按鈕呼叫的函式
    public void DecreaseAI()
    {
        if (aiCount > 1) // 限制最少要有 1 個 AI 陪你玩
        {
            aiCount--;
            UpdateDisplay();
        }
    }

    // 更新畫面文字的工具
    void UpdateDisplay()
    {
        if (countDisplayText != null)
        {
            countDisplayText.text = aiCount.ToString();
        }
    }

    // 按下單人遊戲按鈕
    public void PlaySinglePlayer()
    {
        selectedGameMode = GameMode.PlayerVsAI;
        // 載入遊戲場景 (記得確認 Build Settings 裡的編號)
        SceneManager.LoadScene("GameScene"); 
    }

    public void PlayLocalMultiplayer()
    {
        selectedGameMode = GameMode.LocalMultiplayer;
        localPlayerCount = Mathf.Clamp(aiCount, 2, 6);
        SceneManager.LoadScene("GameScene");
    }

    [Header("Guide UI")]
    public GameObject guidePanel; // 牌型教學面板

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
}
