# AGENTS.md

本文件是本 Unity 德州撲克專案的代理開發規範。後續任何自動化代理或協作者在修改此專案前，應先閱讀並遵守本文件。

## 專案範圍

- 主要工作目錄是本資料夾：`My project/`。
- 外層 `Program.cs` 是早期 Console prototype，只作為歷史參考；除非使用者明確要求，後續開發不要修改外層 Console 專案。
- 本專案使用 Unity `6000.4.0f1`，並已使用 URP、Input System、UGUI/TMP、Unity Test Framework。
- 主要場景維持：
  - `Assets/Scenes/MainMenu.unity`
  - `Assets/Scenes/GameScene.unity`
- 不手動修改 Unity 產物資料夾：
  - `Library/`
  - `Temp/`
  - `Logs/`
  - `UserSettings/`
  - build output、cache、IDE 自動產物
- 新增、移動或刪除 Unity 資產時，必須保留並同步處理對應 `.meta` 檔。
- 不任意刪除場景、素材、`ProjectSettings/`、`Packages/` 或 `.asmdef`。若確實需要修改，先說明理由、影響範圍與驗證方式。

## 架構原則

本專案的長期方向是讓遊戲規則穩定可測，Unity 層只負責呈現與互動。

- `Assets/Scripts/PokerCore/` 是純 C# 核心邏輯層。
  - 不得依賴 `UnityEngine`。
  - 保持可用 EditMode tests 驗證。
  - 撲克規則、牌型比較、下注流程、底池、side pot、勝負結算、可測 AI 決策應優先放在這裡。
- `MonoBehaviour` 類別只負責 Unity 表現層。
  - 場景物件綁定
  - UI 更新
  - 動畫與協程
  - 音效
  - 使用者輸入
  - 場景切換
- `GameManager` 目前責任偏重，後續只做小修。
  - 不要把大型玩法規則或新系統繼續塞進 `GameManager`。
  - 新功能若包含規則、狀態轉移、籌碼計算或 AI 判斷，應先抽到 `PokerCore` 或獨立 service，再由 Unity 層呼叫。
- 新增公共型別時，命名需清楚表達用途，避免過度抽象。
- 避免全域 mutable static 狀態。若必須跨場景傳遞設定，限制在清楚的小型設定物件或現有流程中。

## 德州撲克規則與資料穩定性

以 Texas Hold'em 為基準，不要混入其他撲克規則，除非需求明確。

- 每位玩家 2 張手牌，桌面 5 張公牌。
- 基本流程包含：
  - 盲注
  - pre-flop / flop / turn / river 下注輪
  - fold / check / call / raise / all-in
  - showdown
  - split pot 與 side pot
- 籌碼與下注金額使用整數。
- 玩家籌碼、當輪下注、總貢獻、底池 payout 不得出現負數。
- 底池與每位玩家的總貢獻需可追蹤，避免 all-in 與 side pot 結算錯誤。
- 牌型比較需正確涵蓋：
  - Royal Flush
  - Straight Flush
  - Four of a Kind
  - Full House
  - Flush
  - Straight
  - Three of a Kind
  - Two Pair
  - Pair
  - High Card
  - kicker
  - A2345 wheel straight
  - 平手分池
- 隨機流程應可注入或隔離。
  - 核心測試不得依賴不可重現的 `UnityEngine.Random`。
  - 需要測試洗牌、發牌、AI 決策時，使用可控制的 seed 或 deterministic input。

## Unity 與像素美術規範

- 2D 像素資產應保持清楚、可讀、尺寸一致。
- 卡牌素材命名延續現有風格：`card_suit_rank`，例如 `card_spades_A`、`card_hearts_10`。
- 新增像素圖時，匯入設定偏好：
  - Point filter
  - 無壓縮或低失真壓縮
  - 合理的 Pixels Per Unit
  - 不產生模糊縮放
- UI 文字使用 TextMeshPro。
- 不引入大型套件、改動 URP 設定或更換 render pipeline，除非需求明確且先說明原因與風險。
- 修改場景、Prefab、Canvas、輸入設定或攝影機時，需在回覆中說明影響的物件與手動驗收步驟。
- 不要把暫時測試用物件留在正式場景中。

## 測試要求

修改核心規則時，優先新增或更新 EditMode tests。

- 核心測試位置：`Assets/Tests/EditMode/`。
- 核心 assembly：`Assets/Scripts/PokerCore/NCoinPoker.Core.asmdef`。
- 測試 assembly：`Assets/Tests/EditMode/NCoinPoker.Core.Tests.asmdef`。
- 必測情境包含：
  - 各牌型排序與比較
  - kicker 比較
  - A2345 straight
  - 平手 split pot
  - side pot
  - all-in
  - fold 後不得參與 showdown payout
  - 籌碼不得變負數
- UI、動畫或場景修改若不適合自動化測試，至少提供 Unity Editor 手動驗收步驟。
- 若無法執行測試，需明確說明原因，而不是假設已通過。

## 程式碼風格

- 使用 C# 與 Unity 既有慣例，不為單次需求引入大型架構。
- 核心邏輯使用清楚的小型型別與方法，避免隱藏副作用。
- 優先使用 `private` 欄位與明確方法；只有 Unity Inspector 需要綁定時才使用 `public` 或 `[SerializeField]`。
- 對外 API 改動要保守，避免破壞既有場景綁定。
- 註解應解釋不直覺的決策，不要重述程式碼本身。
- 不新增未使用的套件、命名空間、檔案或資產。
- 不把 debug log、測試按鈕、臨時 cheat code 留在正式流程，除非以清楚的開發旗標隔離。

## 安全與協作規則

- 不提交 secrets、token、帳號、機器專用路徑或個人 IDE 設定。
- 不使用 destructive git 指令，例如 `git reset --hard`、強制 checkout、強制刪除使用者變更。
- 工作樹若已有非本次修改的變更，不得覆蓋；需要相同檔案時先讀取並配合現況修改。
- 不隨意修改：
  - Unity 版本
  - `Packages/manifest.json`
  - `Packages/packages-lock.json`
  - `ProjectSettings/`
  - `.asmdef`
  - 場景與 Prefab YAML
- 若需求需要改上述檔案，先說明原因、風險與驗證方式。
- 執行可能產生大量檔案或修改資產匯入設定的操作前，先確認是否必要。

## 交付標準

每次完成修改後，回覆需包含：

- 修改了哪些重點行為或檔案。
- 執行了哪些測試或檢查。
- 若未測試，說明原因。
- 若有 Unity Editor 手動驗收需求，列出簡短步驟。

合格的變更應該讓核心規則更可測、Unity 表現層更薄、場景與資產更穩定，而不是只讓目前畫面剛好能跑。
