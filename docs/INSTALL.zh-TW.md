# Better Supermarket Together 1.23.4

Windows 64 位元 · 單人或房主使用 · 繁體中文及英文 · 非官方 MOD

## 選擇下載檔

- **已裝 1.23.3 星飾模型**　保留原有的 `Companion` 資料夾，合併 `BetterSupermarketTogether-1.23.4-Mod-Only.zip` 的 BepInEx 資料夾並更新 DLL 和翻譯。只替換模型無法修正臉部黑線。

- **想看到 DeepSeek 娘**　只裝 `BetterSupermarketTogether-1.23.4-Nexus-With-Tide-Star.zip`。MOD、翻譯、模型和兩份授權已放在正確位置，無須再裝另外兩包。
- **想用原生外觀**　只裝 `BetterSupermarketTogether-1.23.4-Mod-Only.zip`。若先前裝過模型，請在安裝前把舊的 `Companion` 資料夾移到遊戲外。
- **已有 1.23.4 純 MOD**　只需補裝 `Tide-Star-1.23.4.zip`。模型包無法單獨啟動 MOD。

## 載入商店前

先把存檔和 BepInEx/config 備份到遊戲資料夾外，建議先用測試商店。房主的自動化會影響共享庫存、員工及店款。1 號位有員工時會自動綁定並改名為「DeepSeek 娘」，名字會寫入存檔。按 F7 可解除或改綁。開始營業前請用 F10 檢查採購和預留店款設定。

1. 關閉遊戲。在遊戲根目錄安裝 [BepInEx 5 Windows x64](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.2)，啟動一次再退出。已安裝可略過。
2. 從 Steam 瀏覽遊戲本機檔案，將 ZIP 裡的 BepInEx 合併到遊戲執行檔所在的資料夾。檢查 `BepInEx/plugins/BetterSupermarketTogether/BetterSupermarketTogether.dll` 和翻譯 TSV 是否在一起。避免多套一層 BepInEx。
3. 升級前先移走舊 AutoRestock2230.dll 或重複 DLL，保留設定。升級時一起更新 DLL 和 TSV，完整包也要一併取代舊的模型及署名文件。使用 Harness 時請檢查每家店的連線。
4. 以房主載入，按 F9 檢查版本、F10 調整設定、F7 管理同伴。其他玩家無須安裝。多人房請先與朋友確認自動化安排。

## 離線試用

點員工指派工作。空手時按左 Shift + F6 呼叫她，瞄準貨架或箱子按 F6 交代工作。F7 可查看工作計畫、自主調度及賣場規劃師。F8 切換資訊顯示。F11 會寫入詳細診斷到 BepInEx/LogOutput.log，分享前請檢查私人內容。

## 星飾外觀

完整包已含模型。分開安裝時請將兩包的 BepInEx 資料夾合併到遊戲根目錄。1.23.3 與 1.23.4 使用同一份 VRM。只有房主看得到星飾外觀。遊戲不會下載模型，缺檔或驗證失敗時會顯示原生員工。

載入商店後可在 `BepInEx/LogOutput.log` 搜尋 `Companion face atlas padded`，確認臉部貼圖已處理。按 F9 查看 MOD 版本。

若房主仍看到原生外觀，請先在 F7 確認綁定，再檢查下方路徑。升級會保留舊設定，請確認設定檔的 `[Companion]` 內為 `UseDeepSeekAvatar = true`。

`BepInEx/plugins/BetterSupermarketTogether/Companion/DeepSeek-chan.vrm`

38,503,676 bytes · SHA-256 `3706e15dd21d4ddb0f2f226675741466421f2e896d5c9f83443df4030fc5dc35`

[溟月 · 上善无形](https://www.bilibili.com/opus/1231977657712771073) · [Maid design · ZipZipPipe](https://t.bilibili.com/1231980045693616162) · [3D · xxxxxxur](https://github.com/xxxxxxur/deepseek-blender-model/tree/c6b79fcc3323fb7882ca00db67ca676098582115) · Tide Star adaptation by lolosiyue · [CC BY-NC-SA 4.0](https://creativecommons.org/licenses/by-nc-sa/4.0/)

## 選用 Harness 連線

另行在 DeepSeek Harness 安裝 [dsh-supermarket-bridge 0.7.0](https://github.com/lolosiyue/dsh-supermarket-bridge)，綁定超市專用對話。按 F7 → 連接 Harness，閱讀提示後在 15 秒內確認。按「中斷 Harness」會同時關閉自主思考，本機調度繼續運作。

- MOD 只連接本機橋接插件（HTTP 127.0.0.1，連接埠 18791），會交換商店識別碼、員工、存貨、事件、房主名稱及符合條件的房主 T 訊息。綁定的對話可使用工具派工。Harness 會在本機保存每店記憶，並可能把內容送交所選模型供應商及產生費用。
- T 仍是多人房公開聊天，請勿輸入私人資料。新安裝的同伴回覆預設只給房主看，升級保留舊設定。可在 `BepInEx/config/local.supermarkettogether.autorestock2230.cfg` 的 [Companion] 將 `GameChatBroadcast = false` 設為私人回覆，或用 `GameChat = false` 停止聊天轉送。停止分享店況請中斷連線，既有對話紀錄會保留。
- 「自主思考」每店另行開啟。配合自主調度、店長協作和主動幫忙，每小時最多新增 6 輪模型決策。一般對話與其他事件另計。

## 移除及回復

退出遊戲、備份後，把插件資料夾移到 BepInEx 外，保留設定以便復原。改名、採購和拆除等已存變更仍會保留。擴充過的員工陣列即使解僱後仍可能超過原版讀檔容量。使用過額外名額的商店，建議回復安裝前備份再用原版遊玩。若讀取失敗，請勿覆寫存檔，請還原對應 MOD、設定及備份。

程式碼採 MIT。星飾模型另採 CC BY-NC-SA 4.0，署名、修改說明和授權全文位於 `Companion/NOTICE.txt` 及 `Companion/LICENSE`。AI 工具參與程式、文字和模型調整。各包均未附遊戲組件、BepInEx 核心或 Harness 插件。[原始碼與問題回報](https://github.com/lolosiyue/better-supermarket-together)。
