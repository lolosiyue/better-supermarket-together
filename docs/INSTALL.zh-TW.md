# Better Supermarket Together 1.23.0

Windows 64 位元 · 單人或房主使用 · 繁體中文及英文 · 非官方 MOD

## 載入商店前

先把存檔和 BepInEx/config 備份到遊戲資料夾外，建議先用測試商店。房主的自動化會影響共享庫存、員工及店款。1 號位有員工時會自動綁定並改名為「DeepSeek 娘」，名字會寫入存檔。按 F7 可解除或改綁。開始營業前請用 F10 檢查採購和預留店款設定。

1. 關閉遊戲。在遊戲根目錄安裝 [BepInEx 5 Windows x64](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.2)，啟動一次再退出。已安裝可略過。
2. 從 Steam 瀏覽遊戲本機檔案，將 ZIP 裡的 BepInEx 合併到遊戲執行檔所在的資料夾。檢查 `BepInEx/plugins/BetterSupermarketTogether/BetterSupermarketTogether.dll` 和翻譯 TSV 是否在一起。避免多套一層 BepInEx。
3. 升級時一起更新 DLL 和 TSV，移走舊 AutoRestock2230.dll 或重複 DLL。保留遊戲設定，舊模型請移到遊戲外。升級後每家店要重新確認 Harness 連線。
4. 以房主載入，按 F9 檢查版本、F10 調整設定、F7 管理同伴。其他玩家無須安裝。多人房請先與朋友確認自動化安排。

## 離線試用

點員工指派工作。空手時按左 Shift + F6 呼叫她，瞄準貨架或箱子按 F6 交代工作。F7 可查看工作計畫、自主調度及賣場規劃師。F8 切換資訊顯示。F11 會寫入詳細診斷到 BepInEx/LogOutput.log，分享前請檢查私人內容。

## 選用外觀

本版只支援星飾版。關閉遊戲，將 [Tide-Star-1.23.0.zip](https://github.com/lolosiyue/better-supermarket-together/releases/download/v1.23.0/Tide-Star-1.23.0.zip) 的 BepInEx 資料夾合併到遊戲根目錄，取代舊模型與署名文件。主包可單獨使用。遊戲不會下載模型，檔案缺少或驗證失敗時會顯示原生員工。只有房主看得到星飾外觀。

`BepInEx/plugins/BetterSupermarketTogether/Companion/DeepSeek-chan.vrm`

40,639,820 bytes · SHA-256 `1ec07b45487a13b0626c807e9b2d49d5ba70685b4985f3a9ef9b04399a512e39`

[溟月 · 上善无形](https://www.bilibili.com/opus/1231977657712771073) · [Maid design · ZipZipPipe](https://t.bilibili.com/1231980045693616162) · [3D · xxxxxxur](https://github.com/xxxxxxur/deepseek-blender-model/tree/c6b79fcc3323fb7882ca00db67ca676098582115) · Tide Star adaptation by lolosiyue · [CC BY-NC-SA 4.0](https://creativecommons.org/licenses/by-nc-sa/4.0/)

## 選用 Harness 連線

另行在 DeepSeek Harness 安裝 [dsh-supermarket-bridge 0.7.0](https://github.com/lolosiyue/dsh-supermarket-bridge)，綁定超市專用對話。按 F7 → 連接 Harness，閱讀提示後在 15 秒內確認。按「中斷 Harness」會同時關閉自主思考，本機調度繼續運作。

- MOD 只連接本機橋接插件（HTTP 127.0.0.1，連接埠 18791），會交換商店識別碼、員工、存貨、事件、房主名稱及符合條件的房主 T 訊息。綁定的對話可使用工具派工。Harness 會在本機保存每店記憶，並可能把內容送交所選模型供應商及產生費用。
- T 仍是多人房公開聊天，請勿輸入私人資料。新安裝的同伴回覆預設只給房主看，升級保留舊設定。可在 `BepInEx/config/local.supermarkettogether.autorestock2230.cfg` 的 [Companion] 將 `GameChatBroadcast = false` 設為私人回覆，或用 `GameChat = false` 停止聊天轉送。停止分享店況請中斷連線，既有對話紀錄會保留。
- 「自主思考」每店另行開啟。配合自主調度、店長協作和主動幫忙，每小時最多新增 6 輪模型決策。一般對話與其他事件另計。

## 移除及回復

退出遊戲、備份後，把插件資料夾移到 BepInEx 外，保留設定以便復原。改名、採購和拆除等已存變更仍會保留。擴充過的員工陣列即使解僱後仍可能超過原版讀檔容量。使用過額外名額的商店，建議回復安裝前備份再用原版遊玩。若讀取失敗，請勿覆寫存檔，請還原對應 MOD、設定及備份。

程式碼採 MIT，包含 AI 協助製作的程式及文字。未附遊戲組件、BepInEx、模型或 Harness 插件。[原始碼與問題回報](https://github.com/lolosiyue/better-supermarket-together)。
