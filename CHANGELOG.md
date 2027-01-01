# Changelog

## 1.23.4

- 修正星飾版 DeepSeek 娘在遠看、轉頭及說話時出現在鼻樑、嘴角、下巴及眼角的黑線。載入時先補齊臉部貼圖邊緣，再產生縮小用貼圖。保留原本的鼻尖陰影、唇形和睫毛。
- 已裝 1.23.3 星飾版的玩家可保留原有 Companion 資料夾，更新 MOD 即可。首次安裝可選完整包。模型、動作及存檔格式均未改動。
- Fixed dark seams on Tide Star’s nose, mouth, jaw and eye corners when viewed at a distance or in motion. The loader extends the edges of the facial texture before generating mipmaps. The painted nose shadow, lips and lashes are preserved.
- Upgrading from 1.23.3 with Tide Star already installed? Keep the Companion folder and install Mod-Only 1.23.4. New players can use the complete package. The VRM, animations and save format are unchanged.

## 1.23.3

- 新增含星飾模型的完整安裝包，解壓一次即可。另提供純 MOD 和單獨模型包。程式碼採 MIT，星飾模型採 CC BY-NC-SA 4.0。
- The new all-in-one ZIP includes the mod (MIT) and Tide Star (CC BY-NC-SA 4.0). Separate mod and model downloads remain available.
- DLL 檔案版本為 1.23.3.1，搭配 1.23.3 星飾模型。袖口加上內襯，遮住手腕切邊。行走與跑步依實際位移調整跨步、落腳和擺臂。吃白飯時三指握匙，另一手順著碗底托住。只調整 DeepSeek 娘的外觀動作。
- File build 1.23.3.1 uses the same Tide Star 1.23.3 model. Lined cuffs hide the open edges of the wrists. Step timing and arm swing track movement. The companion cradles the bowl and grips the spoon with three fingers, following the final head pose at each bite.

- 星飾模型和 MOD 請一起更新。圍裙左右側、下襬和摺痕可分開移動，輪廓線同步。整理時雙手隨當下布面調整。
- 待機會呼吸和換重心，行走和跑步時手臂漸進換姿。清理時右手握刷、左手扶起圍裙。端碗、握匙、擦汗、揉肩、揮手和維修都調整了手腕及手肘。
- 害羞、歪頭、傾聽、疲倦和放鬆各有專屬動作。調整說話和表情時下巴、嘴唇及臉頰的連動。原版舞步和倒地動作也會依星飾版的頭髮與髮箍調整手臂。
- 只有 DeepSeek 娘手上的托盤及雙手一起降低 36.5 公分。原生員工、機台、任務和存檔不受這項調整影響。
- Use the matching 1.23.3 mod and model. Both hands follow the apron as the panel lifts, smooths out and settles. The companion shifts her weight at rest and eases into running. The free hand gathers the apron while sweeping. Updated finger grips, wrist and elbow motion, facial shapes and five body reactions. Native emotes now accommodate the longer hair and headband. Lowered her handheld tray and grips by 36.5 cm without moving machine trays or other employees.

## 1.23.2

- 星飾模型和 MOD 請同時更新。重新綁定星飾、髮箍、長髮和裙腰，修正嘴部與服裝正面的重疊描邊。
- 放鬆雙臂時避開裙擺，跑步時抬膝帶動前裙。調整翻掌、拇指握刷、端碗和湯匙握點。保留原版搬運定位和員工移動。
- 睫毛跟隨左右眼閉合，修正眉毛連動與袖口穿出。讓雙手按原版貨箱和托盤握點分別調整掌心、拇指和指尖。
- 放下物品時，手腕從上一個握點移開，避免轉身時突然穿過圍裙。跨大步和深蹲時，裙側、雙臂和腰部一起調整。
- Pair this build with Tide Star 1.23.2. Reworked skin weights, hair and skirt dynamics, arm and hand poses, and the mouth outline. Eyelashes now follow each blink. Cuff coverage and grip poses were adjusted for boxes and trays. Wrists follow the previous grip through release, including turns. The optional model remains a separate download.

## 1.23.1

- 清理碎片時朝向目標、屈膝，用短刷掃過碎片再起身。改善頭部銜接和動態骨鏈穩定度。
- The companion bends and sweeps rubble with a short brush. Updated head tracking and spring motion.

## 1.23.0

- 獨立安裝包不含角色模型和 Harness 插件。同版提供星飾版 Tide Star 選用包，已移除舊模型設定。調整吃飯、打呵欠、擦汗和耳鰭動作。未安裝時保留原生外觀。
- 每店在 F7 確認後才連接 Harness，自主思考預設關閉。新設定預設只在房主端顯示同伴回覆。
- Separate, verified MOD and bridge archives. Bridge 0.7.0 includes the initiative module and tests. Added English and Traditional Chinese installation and removal guidance.

## 1.22.1

- 修正跟隨及陪伴時，停下來看著 DeepSeek 娘會讓她不斷側移的問題。她會根據店長的實際行走方向讓路。
- 空手呼叫優先到看得見的前方位置。開啟「看著我」後，跟隨停穩或原地等候時會自然轉身面向店長。

## 1.22.0

- 支援 Harness 插件 0.7.0 自主值班決策與房主專屬搭話。F7 可關閉，未連線時繼續本機值班。
- 限定即時候選、每輪一次、跨店與期限核對。保留手動指令與收銀、維修優先權。

## 1.21.0

- 主動巡查全店、提前補貨、清潔和維修，無需房主指令或 Harness 連線。
- 無人值守的收銀台和到貨區提前安排短期支援。既有玩家指令、持箱和安全交接優先。
- 分開顯示巡查、實際處理和支援進度。加入零指令值班、遠端貨架、重複派工和跨日測試。

## 1.20.0

- 加入預設開啟的店長協作、分店習慣學習、派工進度、重複卡路提示和打烊採購建議。
- 新品由店長選位。一般商品支援接手補貨、預備下一箱、接空箱，生產部成品依配方調度。
- 跟隨時讓開建造位置，手動拆除可觸發免費清碎片。保留關閉、自主調度暫停和付費拆除確認。
- F7 與 Harness 可查詢協作狀態。加入工作驗證、存檔隔離、混架改標籤、原版掛接點測試。

## 1.19.0

- DeepSeek 娘專屬七項職能經驗與金星，每日結算，出勤滿 7、14、30、60、100 天提升每日和實戰獎勵。
- 房主原版員工面板顯示實際生效的等級與星數。F7 顯示實戰、觀摩和下一顆星進度，Harness 可用 training_status 查詢。
- 加成跟隨商店的同伴設定。原版日結儲存、解除綁定及換人時卸下加成，保留原生工作經驗。
- 新增同名員工、換綁、讀檔、365 日成長上限與本機遊戲組件檢查。

## 1.18.0

- 房主可在 F7 委託同伴清除原版建築碎片，設定限本次進店。Harness 可開關清理和查詢進度。
- 經典和廣場地圖新增柱樑拆除報價。只接受房主在 F7 確認的目標和費用，逐件按原版價格施工。核對拆除狀態，避免原版延遲期間重複收費。
- 補上模擬施工、碎片、交接與本機遊戲組件檢查。成就由原版判定。

## 1.17.0

- 每間商店獨立記錄出勤天數，F7 和 Harness 可查詢成長及常忙時段。
- 第 3 天起可按近期收銀、補貨及網購尖峰提早支援。第 7 天起，附近主動補貨優先照顧常缺商品，避開店長手上的貨品。
- 房主回來時可收到即時摘要。拿著一般貨箱找位置時，可收到相符貨架的方向、距離及空位提示。F7 可獨立關閉貼心提醒。
- 新增跨日、重載、換箱、提醒上限及長時間模擬測試。

## 1.16.0

- 新增房主本機自主調度。持續有需求才派人，同時最多兩人，每種職務限一名支援。忙碌、手持物品、唯一專員及收銀員不外借。
- F7 可切換本店設定及查看最近決策。「停止計畫」暫停本日調度。Harness 可查詢及開關調度，手動改職和套用預設優先。
- 自動支援結束後安全交接。原版自動存檔、職務預設及同伴儲存預設時，還原仍在自動支援者的原職快照。
- 加入 25 人排班、借調、復職、手動覆寫與原版存檔指令測試。

## 1.15.4

- Schedule up to 50 eligible recipes every three seconds independently of the purchasing interval. Fill idle machines first and send the backlog to the central desk.
- Feed up to three ingredients per eligible table, protect worker-owned trays and verify server queue acceptance.
- Include idle machines, outstanding desk jobs and production limits in F11 diagnostics. Add multi-machine scheduling tests.

## 1.15.3

- Check shelf quantities against native row capacity before allocating one task per box. Preserve actual removal counts if a rack breaks during pickup.
- Skip broken racks, incomplete slot pairs and dismissed workers during deliveries. Count experience and extend placement time only when stock actually moves.
- Reject incomplete delivery lists as a whole and use 64-bit arithmetic for procurement shortages.
- Require a valid store clock and native closure at or after 22:30 for Harness day changes. Keep UTF-16 pairs intact when shortening names and chat.
- Exercise preset sizes, malformed staff data, stock extremes, stale shelf previews, rollback and interrupted deliveries. Report test failures on stderr with a nonzero exit code.

## 1.15.2

- Prune destroyed shelf references, keep live shelf numbers stable, and release orphaned avatar resources and UI references.
- Reuse native navigation paths per employee and reduce repeated allocations from employee parsing, model path creation and the status overlay.
- Add periodic host memory counters and include them in F11 diagnostics without triggering garbage collection.

## 1.15.1

- Fix the employee panel preview when a shared priority preset contains more entries than the current store's roster. Preserve native save, load and role assignment behavior.
- Add an offline compatibility test against the installed game and Harmony assemblies. Run dotnet run --project tests/PriorityLayoutTests -c Release with SUPERMARKET_TOGETHER_DIR set.

## 1.15.0

- Group individual retail rows by product department across compatible racks. Preserve quantities, labels, and fixture positions.
- Preview all affected rows and remaining mixed racks, validate on the host and support undo. Keep whole-rack swaps separate.
- Include bridge 0.6.1 with Traditional Chinese product names and conversion of game-bound replies.

## 1.14.0

- Add the host store planner to F7 and Departments with new product, expansion, order and production reminders.
- Survey labelled, flexible and crafted storage and map 378 product homes across the phased Plaza plan.
- Account for outstanding online items, tray contents and recipe alternatives when proposing deliveries. Recheck each confirmed job.
- Expose read-only planner lookup to Harness.

## 1.13.0

- Add a read-only Plaza survey with switchable expansion shading, 42 retail cells, 11 warehouse cells and four departments. Inspect door settings and current locks with pan, zoom and area shortcuts.
- Preserve the existing shelf editor and other layouts. The overview has no purchase or door-control actions.

## 1.12.0

- Project navigation coverage and retail, crafted, storage and checkout locations onto a host floor plan.
- Preview one automatic or manually selected matching shelf exchange at a time. Allow individual zero-stock label changes and a verified single-step undo while closed with no customers.
- Keep Harness department inspection read-only.

## 1.11.0

- Add a host-only F10 department planner with 20 sales departments, separate production supplies, fixture counts, current labels, and compatible empty-row suggestions.
- Identify departments on F6 retail shelves and offer read-only inspect_zones to Harness. No changes to purchases, stock thresholds, item labels, or unlocks.

## 1.10.2

- Count paid MOD slots independently of native hires, perks and saved array lengths. Display the native and paid portions separately.
- Ignore the old estimated count and save confirmed purchases under a separate key. Preserve the existing employee roster.

## 1.10.1

- Save purchased employee slots with the active store, including autosaves. A new shop starts at its configured base cost.
- Show the current store’s purchase count and next price in F10. Native capacity upgrades do not change that price.

## 1.10.0

- Track multi-step progress, step aside while following and show a frequently fetched SKU in F6.
- Add area patrols, targeted repairs and cleanup, staffing advice and recent sales to buying estimates.
- Add optional per-shop daily routines through bridge 0.5.0. A change of day no longer requests a fixed 28-person roster or store opening.
- Add name and praise reactions, fatigue and service gestures and short visits after work.

## 1.9.0

- Added F6 context orders, Left Shift + F6 recall, two-way host handoffs, loose box pickup, waiting and floor deliveries.
- Move labeled stock between shelves, clear shelves, deliver a list of up to 24 boxes and group partial boxes in storage.
- Added short shelf patrols, opt-in alerts, sales summaries and purchasing suggestions. Bridge 0.4.0 can remember one morning route per shop.
- Blend carrying and waiting poses over native movement, preserving the in-game grip targets.

## 1.8.0

- Fetch a single warehouse box by name or ID, follow the host and wait for a shelf selection via F7 or Harness chat.
- Recheck stock and shelf identity on arrival. Stock matching rows on that shelf only and hand leftovers back to the game.

## 1.7.8

- Start a fresh game or shop at the current end of the Harness queue. Never replay earlier chat lines or tool calls. Use bridge 0.3.2 for immediate startup.

## 1.7.7

- Only wave after a full second at rest. Moving or busy staff smile instead, without saving a wave for later.
- Stop the wave when work or navigation resumes. Give held items immediate priority.

## 1.7.6

- Smooth head and neck motion across task changes and brief breaks in eye contact.
- Separate visual gestures from job availability. Allow light reactions while working and full poses during quiet breaks.
- Add four direct gesture buttons to the companion's social menu.

## 1.7.5

- Coordinate torso, shoulders, face and skirt motion with companion gestures. Add small alternating ear flicks to idle moments.
- Support the rice bowl with the left palm, curl the right fingers around the spoon and time three bites to the face. Adjust stretching and yawning wrists.

## 1.7.4

- Lower the fixed ingredient tray to 90 cm on the host's screen when the companion works at her assigned production machine. Restore the original surface when she leaves or the machine changes hands.
- Keep carried trays, other employees, output spawns and navigation points unchanged.

## 1.7.3

- Keep the companion's idle head aligned with her upper body. Limit passive glances and ease back to centre as the player moves to the side.
- Preserve intentional gestures during visits and clear the previous employee's gaze on rebind.

## 1.7.2

- Animate open-palm waves and a closing high five on the companion model. The wrist tracks the viewer, with a short reach and recoil on contact.
- Keep the player's camera and hands unchanged. Pickups immediately return control of the arms to the employee animation.

## 1.7.1

- Put job buttons on the first page when the host clicks the companion. Assign a native cycle, deliver a research sample, rest, follow or return to work directly in game.
- Show the pending job during handoff. Returning the companion to her role leaves other employees’ assignments in place.
- Keep social actions on a separate page.

## 1.7.0

- Replace the host's primary employee interaction with a visit menu for the companion and a name and role display for other employees.
- Add facial reactions, a closing reminder, a high five and a next-day greeting for a kept promise.
- Harness bridge 0.3.0 saves visits by shop, restores same-day promises and sends the bound session an event for each first interaction of the day.

## 1.6.1

- Remove early closure from the Harness tools. The native game closes the store and stops the clock at 22:30. Reject late reopen requests, and wait for a status check before reporting that an opening request succeeded.

## 1.6.0

- Automatically bind and name the host's first employee slot. Persist manual overrides per shop.
- Add the research station tool for inspection, one sample delivery and ongoing research. F7 also controls automatic research. The game handles the timer and recipe unlocks.

## 1.5.1

- Harness bridge 0.2.0 owns shop memories and affinity. The bound session can inspect five relationship stages, recent days, shop notes and migrated records with supermarket_memory.
- Game observations drive progression with duplicate protection and a daily limit. Local tools only change physical behavior settings.
- The offline importer backs up legacy data before transferring it to the plugin.

## 1.5.0

- Forward native T chat to the bound DeepSeek Harness session, including ordinary messages without @. Explicit mentions of other players stay in the game. Employee binding is required for game tools only.
- Remove direct model requests, the fallback provider, local conversation tracking and the F7 chat and API controls. F7 retains companion management. Legacy shop data is preserved when saving body settings.
- Use the local dsh-supermarket-bridge Cordis plugin for replies, game events, mood, store context and validated game tools.

### Earlier development notes
- Add facial expressions: the loader now imports the face mesh's 23 morph targets (115 blend shapes across 5 primitives) with a fast dense reader and maps the VRM 1.0 preset expressions onto them. A face layer blends a mood/energy resting face, short event reactions (requested work done/failed, rice snack, strike, greeting wave, stare reactions, relationship stage up), natural blinking (2-6s, occasional double, slower when tired, damped by strong emotions per the VRM blend override) and talking mouth shapes timed to each chat line she sends. Replies may start with a hidden [happy]/[sad]/[angry]/[surprised]/[relaxed] tag that sets her expression. Eye bones are not used (only 42 vertices are weighted to them). Eating keeps a neutral face. 15 new checks (434 total); in-game appearance is unverified.
- Add relationship and daily diary, stored in the existing per-shop companion memory (older files load with empty data; damaged values are repaired). Affinity 0-1000 in five stages grows only from observed interaction with a 60-point daily cap (first chat, chats, new game day, requested work done, answering her greeting, company walks); stage shapes tone via context, follow/company distance shrinks to 2.2m from close friend, and at the top stage she comes over when the host is AFK for 5 minutes. She notices real-day absences. At closing a tool-free API call writes a one-to-two sentence first-person diary entry from the day's notes; 14 days are kept and older weeks are condensed into a long-term memory. Recent entries are sent as shared_memories and shown in F7. Remark replies are no longer labelled as autonomous decisions. 28 new checks (419 total); live diary text and tone are unverified.
- Talk to the companion from the native game chat: host messages starting with `@` (or full-width `＠`) are sent to the companion, with an optional leading alias (`DS`, `AI`, `DeepSeek`, the bound employee's name) stripped; `@<other player>` stays a normal mention. Replies appear in the game chat under the employee's name, split into at most 8 lines of 200 characters with rich-text markers neutralised. Errors and busy notices are shown only to the host. `[Companion] GameChat` turns it off; `GameChatBroadcast = false` keeps replies host-only. 14 new chat parsing checks pass; in-game chat delivery is unverified.
- Make the companion feel more human: a fixed VOICE section asks for short, casual, in-character chat lines with feelings and opinions (no lists, no AI self-reference, no unconfirmed work claims). A local inner state tracks energy (drains while working, recovers at rest and each game day) and mood (requested work done/failed, rice snack, strike, being talked to, loneliness after 20 minutes) and is sent as coarse words in `inner_state`. Replies are sent line by line with a length-based typing pause (`GameChatTyping`). Up to `ChatRemarksPerHour` (default 6, minimum 3-minute gap) tool-free unprompted chat lines react to those events; the model may answer SKIP. 16 new checks (367 total); live tone and remark frequency are unverified in game.
- Companionship behaviors, all local: natural eye contact (neck/head look-at toward the host camera within 5m, holding then glancing away; brief glances while working); after-hours or resting company walks to within ~3.5m for 60 seconds at a time without notices; a wave when the host arrives or returns from 3+ minutes AFK; a curious tilt or shy look-away after being stared at for 2 seconds (60-second cooldown); yawning when energy is low. New on/off preferences 看著我, 下班陪我, 迎接我, 被注視反應, 打哈欠; the gesture master switch silences greet/stare/yawn. 24 new checks (391 total); poses and navigation are unverified in game.
- Free the cursor and pause first-person look/movement whenever the mod panel is open, not only in F7. Opening from F10 or the manager board now behaves like the companion page, returning from F7 to settings keeps the cursor, and the previous cursor/player state is restored on close. Game actions stay captured while any panel page is open; F10 still closes the panel.
- Scale the panel with resolution: unchanged up to 1080p, larger on 1440p/4K, smaller only when the screen cannot fit it.
- Close the panel with Escape (the first press leaves a focused text field), by clicking outside it, or with a shared X button visible on every page. Escape is kept from reaching the game while it is held.
- "Randomize all names" requires a second press on the same page. Employee paging disables Previous/Next at the ends and shows "page x / y".
- Companion chat: Enter sends and Shift+Enter inserts a newline; pasted newlines and IME commits do not send. The message box shows a hint placeholder. The clear-memory confirmation resets on close and after four seconds.
- 337 companion checks and 18 input-capture checks passed; release compiled against installed game assemblies. Cursor capture on F10 confirmed in game. Escape versus the game's pause menu and IME Enter behavior remain unverified in game.

## 1.4.9 — 2026-11-02

- Add player-only assistant_task tools for persistent follow, personal targeted restocking, exact-shelf coworker delegation, product/shelf guidance, local inspection and return-to-job. Preserve the original job throughout assistant errands; finite outcomes resume follow with bounded retry delay. Explicit return, manual job changes, plugin disable or scene reset exit assistant mode.
- Capture the crosshair shelf when F7 opens. Product/name lookup reports ambiguity instead of choosing a random location. Inspection reports observed shelf/warehouse quantities, companion path reachability and other employee claims.
- Delegation chooses a reachable, idle resting coworker without an existing temporary assignment, targets the exact shelf and restores that worker's role safely. Reject duplicate shelf dispatches. Guide waits if the player falls behind, finishes when the player arrives nearby, and gives up after 180 seconds before resuming follow.
- Follow targets a side/rear offset. Local proactive help, idle routines and rice behavior yield to assistant mode. No approach-player completion reports.
- 337 companion checks passed, including assistant schema, authority and tool budget tests. Release compiled against installed game assemblies. Live API interpretation, navigation and multi-worker handoff remain unverified.

## 1.4.8 — 2026-11-02

- Add a short nearby nod on entering a visible 3.5m encounter, with a 90-second cooldown; head-only overlay does not stop navigation or work. No repeat while standing beside the player.
- Add a brief shoulder/arm release after at least 30 seconds of work-state activity with confirmed experience progress, followed by three seconds of genuine idle. Five-minute cooldown; no approaching the player or reports.
- Remember a preferred reachable native rest-area position per shop. Override only the bound companion's native rest destination while no explicit plan, API autonomy or snack owns the employee. Fall back when occupied, unreachable or the rest area moved; do not change job or force an off-duty worker to rest. Clear-all memory also clears the spot.
- Add on/off behavior preferences for nodding, post-work relaxation and fixed rest position. Gesture master-off also suppresses nodding and relaxation.
- 322 companion checks passed including 14 new encounter/work-evidence/cooldown/preference/rest-coordinate checks. Runtime pose appearance, line-of-sight and native destination integration remain unverified.

## 1.4.7 — 2026-11-02

- Connect explicit saved behavior preferences to local proactive help, rice snacking, gesture frequency and individual stretch/look/skirt gestures. Recognize a bounded canonical vocabulary and exact legacy phrases; arbitrary prose remains conversational memory.
- Replace conflicting versions of the same setting on remember; forget removes all recognized versions of that setting so older values cannot silently return. Existing per-shop memory format is unchanged. Config disable remains a master switch.
- Show effective behavior settings in F7 and current model context. Disabling local help requests safe handoff of an active local help task. Fewer gestures use 3–6 minute opportunities instead of 1–2 minutes; existing random chance and idle requirements remain.
- 308 companion checks passed, including 15 new preference/forget/config/persistence/schema checks. Live model interpretation and in-game acceptance remain pending.

## 1.4.6 — 2026-11-02

- Add local proactive help: after at least 15 seconds of confirmed idle time, select one ordinary shelf row within 12 metres with reachable unreserved warehouse stock. Attempt at most every three minutes. Stop selecting new targets after confirmed delivery; finish safe stock handoff and restore the original role. Abandon empty/contested targets or a 90-second unsuccessful attempt. Manual role changes take precedence.
- Add occasional local idle stretching, looking around and skirt-smoothing hand gestures. Each lasts about 3–5 seconds, with 60–120 second opportunity intervals and a 65% chance. Blend out on native activity or player intervention; never take over navigation or change jobs for a gesture.
- Dedicated checkout staff, security and production are not borrowed. Storage, repair and order staff require conservative no-work checks; restock staff retain native restocking. Disable local help/gestures with Companion.ProactiveHelp / Companion.IdleGestures. Both default on and require no API call; existing API autonomy takes precedence.
- No approach-player reporting. Existing F7 plan outcomes remain available. No changes to preference-memory semantics.
- Release build and 293 companion checks passed, including 18 new eligibility/cooldown/schema checks. Unity animation and live gameplay acceptance remain pending.

## 1.4.5 — 2026-11-02

- Show a DeepSeek model portrait for the bound employee in native assignment, dismissal list and employee detail panels. Match the live employee object and slot, never replace shared prefab sprites or applicant portraits.
- Render one 256px portrait from the authored model during avatar loading. Restore native icons on unbind, disable or employee replacement; preserve native icons if portrait generation fails. Temporary camera/clone/render target are cleaned up.
- Release build verified against installed game assemblies. In-game framing and UI appearance remain unverified; portrait becomes available after the companion avatar loads.

## 1.4.4 — 2026-11-02

- Clarify the supermarket-assistant prompt: current player work/delegation requests already authorize supported finite actions. Inspect then execute without redundant approval; retain clarification for ambiguous targets and unsupported actions.
- Capture Rewired button and axis reads while F7 is open or a mod text field has focus. Preserve Unity text/mouse events, suppress mod shortcuts, and wait for held keyboard/mouse input plus its release frame before restoring gameplay input.
- Restore panel/player state when the plugin is destroyed. No live game or live API acceptance yet.

## 1.4.3 — 2026-11-02

- Default staff dispatch to one confirmed work cycle followed by safe restoration of the original role. Add optional duration and explicit permanent continuous assignments; temporary rest defaults to 120 seconds. Preserve the initial role across replacement temporary orders, respect manual overrides, bound restoration retries, and time out no-progress cycles after 15 minutes.
- Finite personal companion plans also return to the original role instead of always resting; assign_work defaults to one cycle (rest/autonomy use 120 seconds). Cancelling temporary duties schedules safe restoration.
- Add a rare idle-only rice break: choose uniformly among reachable, stocked Rice/Basmati Rice/Long Grain Rice, walk to the shelf, consume one unit through native NPCGetsItemFromRow, and play a local eight-second procedural bowl/spoon animation. First and subsequent opportunities are 20–40 minutes apart, at most once per game day. Missing stock/path/visuals do not debit inventory.
- Add RiceEasterEgg configuration (enabled by default), interruption cleanup and localized F7 consumption notices. Model context receives the latest rice event. This is a stylized visual gag using a rice product unit; it does not model cooking.
- Pass 275 checks and Release build against local game assemblies. New coverage includes original-role restoration, delayed handoff, explicit durations, cancellation/manual overrides, rare-event gating, native rest state 1 and exact one-unit consumption. No live API, game stock or save was used for these tests. Live animation/network acceptance remains pending.

## 1.4.2 — 2026-11-02

- Add inspect_staff, assign_staff and cancel_staff: player-directed, host-only assignments to other hired employees, using non-recycled session IDs tied to employee objects and UI slots. Validate the whole batch before queueing; exclude customers and the bound companion.
- Queue up to 64 role changes, wait for safe handoff, expire after 180 game seconds, and verify the native role/priority after invocation. Manual overrides, dismissal/replacement, rebind, shop reset and disable cancel stale work. Native autonomous mode retains its existing bound-employee scope.
- Show pending counts and localized outcomes in F7; include recent dispatch outcomes in the next model context. Applied roles remain in effect after pending commands are cancelled.
- Include foot/grip IK and authored VRM secondary-motion preview from this session. Runtime animation and staff-command acceptance are still pending.
- Pass 244 checks and Release build against local game assemblies. Catch test-runner failures, print diagnostics and return exit code 1 instead of allowing Windows crash dialogs; controlled failure-path probe passed. No live API requests or game-save changes.

## 1.4.1 — 2026-11-02

- Centralize companion plan labels, progress, errors, autonomy and cache captions in the shared 252-entry `ModText.Catalog.cs`. Remove whole-summary substring replacement and inline bilingual work messages.
- Separate explicit plan phases/event revisions from localized messages. Changing language between completion and handoff cannot change execution or duplicate an event.
- Persist optional keys/arguments for new execution notices and render them in the selected UI language after reload. Keep player/model dialogue verbatim, localize the autonomous marker independently, and retain raw fallback for legacy or invalid notices.
- Use canonical English tool/history text independently of UI language; keep full inspection JSON on the API side and show a localized inspection summary in chat.
- Pass 207 checks, including catalog coverage/formatting, language switching, memory compatibility, protected text, bounded notice parsing and the existing functional regressions. Build against the installed game assemblies; live UI acceptance remains pending. No real API was called for this release.

## 1.4.0 — 2026-11-02

- Add session-scoped autonomous work, changed-state gating, a default 120-second decision interval, a rolling 20-decision/hour cap, and exponential API-error backoff. Player messages preempt in-flight autonomous decisions. Autonomous tools cannot follow the host, alter memories, change modes or create indefinite plans.
- Add ordered plans of up to six steps, finite native work cycles/timers, ordinary retail product/shelf targets and NavMesh following of the host. Complete or fail a step before handing over safely; failure clears subsequent steps. Finite final steps rest instead of continuing unrelated work.
- Bind shelf IDs to object identity for each shop session. Retain native warehouse pickup, placement, box return and animation. Constrain both initial selection and retargeting to active goals, including when general smart restocking is disabled. Missing/relabelled targets fail without switching to an unrelated shelf.
- Add paginated shop inspection and up to three tool rounds plus a final reply, with at most eight accepted calls, one control action and one format correction. Keep the cache-friendly schema/choice stable across rounds.
- Add F7 autonomy, stop-plan and crosshair shelf selection, plus scrollable plan/memory readouts. Autonomy and plans are not resumed from disk after loading a shop.
- Validate with 176 automated checks, a build against the installed game assemblies, and four official-API synthetic scenarios (eight requests in the successful run). Native in-game movement, inventory and UI acceptance remain pending; no game window was controlled.

## 1.3.2 — 2026-11-02

- Keep a stable companion system prefix and append fresh memory/shop/language context at the end of previous exact conversation turns. Preserve raw tool calls, results and final-only instructions in a bounded session ledger.
- Rotate complete history batches at 20 retained turns or 32,000 serialized history characters; retain up to 16,000 characters of legacy chat when starting a session. No synthetic padding or background cache-warming requests are added to gameplay.
- Keep identical tools and `tool_choice=auto` during result summaries. Add a turn-scoped final-only instruction and reject additional tool calls client-side, then allow newly authorized tools on the next user turn; the measured `tool_choice=none` variant lost prefix reuse on this API.
- Show last/room cache rates, hit/miss tokens, input/output tokens and response latency in F7. Use provider usage data, compatible cached_tokens fallback, token-weighted totals and explicit unknown status when cache usage is absent. Log numeric usage only.
- Keep API configuration, long-term memory and employee binding. Reset session context on shop/binding/provider changes and safely close cancelled tool exchanges.
- Pass 100 automated checks. Four synthetic official-API requests in the final probe reported 60.8% aggregate cached input, including a cold first request; subsequent requests reported 72.6%, 77.1% and 79.7%. The next turn successfully requested a newly authorized tool. This is a small synthetic sample, not a production-game hit-rate or speed guarantee.

## 1.3.1 — 2026-11-02

- Fix the avatar gate that rejected all seven native employee models: their assets use Generic Bip01 rigs, not Humanoid avatars.
- Select URP-compatible materials for the game's render pipeline, including alpha clipping/blending, and avoid assigning nonexistent color properties on unlit shaders.
- Map native body bones to VRM humanoid metadata and transfer evaluated poses using mesh bind matrices. Preserve the original Animator and hand-IK evaluation instead of assigning Generic animation paths to unrelated VRM paths.
- Derive scale and floor alignment from the two skeletons; transfer hip motion, keep hidden native animation active, and restore original rendering/culling on unload or failure.
- Retry unavailable models/rigs without rebinding; back off heavy failures and retry again when the source character changes. Include diagnostic reasons in the log and update Chinese/English statuses.
- Pass 74 automated checks, including the seven asset-derived employee bone-name fixtures, retarget rotation and retry regressions. The separate engine probe could not run because the installed Unity editor lacks an activated license; in-game appearance/animation acceptance remains pending.

## 1.3.0 — 2026-11-02

- Add a host-only DeepSeek employee companion: F7 chat, one explicitly bound employee, per-shop local conversation and preference memory, and natural-language native-job assignment through validated tool calls.
- Use background, cancellable HTTP with bounded responses; keep API keys outside normal configuration/logs/packages, reject stale responses across shop/employee/authority changes, and report native task outcomes independently of model narration.
- Include the pinned DeepSeek-chan VRM under its separate CC BY-NC-SA 4.0 license and full credits. Add a minimal host-local base-texture/skinned humanoid loader using employee animations, with native visual fallback; MToon, springs and expressions are not implemented.
- Prepare expanded employee arrays during local save loading before host networking starts, preserving the active-client guard.
- Add 47 automated checks. The initial DLL loaded in-game; GUI/model/live-API acceptance remains incomplete after capture timeouts and the user's Computer Use stop.

## Unreleased

- Expand employee data, job-priority and NPC arrays before native save loading even when the local client is already active but the host server has not started. Prevent the load-time IndexOutOfRangeException that hides extra employees; connected remote clients remain excluded.

- Add English and Traditional Chinese mod UI with an immediate F10 language switch and persistent `Localization.UILanguage` setting; Auto follows Chinese game text and uses English otherwise.
- Translate settings, stock categories, employee naming controls, production summaries, status reports and companion UI messages while preserving employee names and existing chat/memory content.
- Add bilingual configuration descriptions and document UI language separately from random-name style.
- Fit longer English labels within existing controls and display the current plugin version in the status report.

## 1.2.10 — 2026-11-01

- Expand Chinese/English male, female and neutral name pools into thousands of given-name/surname combinations per group.
- Recognize unmodified legacy defaults automatically without expanding the configuration file; prioritize custom names and use the matching built-in pool after custom names run out.
- Exclude saved and currently displayed full names case-insensitively, including the employee being rerolled, and prefer unused given names.
- Never fall back to an already-used full name when a small pool is exhausted; retain the 25-character limit and the existing NPC-gender/style selection.
- Preserve all existing employee names until individual or bulk randomization is requested.

## 1.2.9 — 2026-11-01

- Trigger automatic production from same-recipe reserve stock (manufacturing warehouse plus ground/held finished boxes), excluding sales-shelf quantities.
- Keep sales-shelf labels as production targets, including empty labeled shelves, and prioritize recipes with the lowest reserve/shelf quantities.
- Submit jobs through the native central manufacturing desk so pending work appears in its queue; retain direct-workbench fallback for stores without a desk.
- Dispatch desk jobs into workbenches synchronously on the host, preserving already prepared ingredients when appending later jobs.
- Prevent duplicate recipes across the central queue, workbench queues and active production.
- Add per-recipe stock components and skip reasons to F11, plus an in-game production summary with target, shortage, pending and newly queued counts.

## 1.2.8 — 2026-11-01

- Enforce native host authority for the entire mod; the legacy `OnlyHost` value can no longer enable client-side operation.
- Hide mod controls and overlays, ignore mod hotkeys, and leave localization and employee hooks inactive on joining clients.
- Remove the optional host-only toggle while retaining its configuration key for upgrades.
- Clear injected UI and session state when leaving/changing rooms, and recheck authority before pending purchases or production cleanup.
- Preserve native multiplayer synchronization of game state changed by the host.

## 1.2.7 — 2026-11-01

- Require the native MART OS 2.0 unlock (`softwareUpgradePerk`, perk 29) before automatic pricing can run, including when configuration enables it.
- Lock the in-game pricing toggle and show the unlock requirement in settings and status reports; refresh availability after unlocking.
- Reset pricing schedule state when leaving a store so another store is evaluated independently.

## 1.2.6 — 2026-11-01

- Audit ordinary purchasing, ordinary box storage/restocking, production ingredient collection, and manufactured box storage/restocking as distinct flows.
- Select tasks from live shelves instead of partial/stale native lists; exclude full rows and require complete pickup-to-shelf routes.
- Preserve physical container references across index changes, validate labels/recipes before placement, and recover from removed targets or stalled paths while retaining carried goods.
- Release stale ground-box claims, check routes for both box types, and recognize compatible merge space when storage is full.
- Select reachable storage and ingredient sources; walk to a newly selected return rack before depositing.
- Keep every required ingredient group during employee collection, retry reachable alternatives, use existing tray ingredients, and return collected ingredients when a job is cancelled.
- Apply production commands on the host synchronously and acknowledge accepted tray additions even when the final ingredient is consumed immediately.
- Avoid employee/automatic feeding races and stale workbench ownership; include carried finished boxes and active production in duplicate-queue prevention.
- Preserve labeled warehouse rows when their last ingredient/box is removed and avoid active ingredient-pickup slots during consolidation.
- Recognize empty labeled ordinary rows for purchasing; preserve manual shopping carts and clean up rejected automatic entries.
- Extend F11 employee navigation diagnostics and both READMEs.

## 1.2.5 — 2026-11-01

- Separate ordinary purchasing inventory from manufactured-product IDs, including carried boxes; count actual tray ingredients instead of finished goods.
- Use the same corrected on-hand counts for promotion ranking.
- Detect idle restock/storage employees from current actions and wait targets, ignoring stale completed-task fields.
- Count pending cargo and wait for delivery before purchasing the same product again.
- Charge order limits and cooldowns only after the game accepts a purchase.
- Retry ingredient classification after production data loads, and recognize known optional ingredients.
- Add bilingual per-product F11 stock and skip-reason diagnostics, including the last purchase outcome.

## 1.2.4 — 2026-11-01

- Reserve whole destination shelves for ordinary and manufactured-product restocking, rather than individual rows.
- Return an empty task when all eligible work is occupied instead of falling through to vanilla assignment.
- Check shelf ownership again when an employee redirects leftover goods to another shelf.
- Retain ownership during placement pauses and release it after completion, cancellation, or failed pickup.
- Keep warehouse source slots reserved only while the assigned employee is collecting that box.

## 1.2.3 — 2026-11-01

- Add the production-ingredient minimum-stock control to the end of settings page 2, bound directly to `Restock.MinTotalStockProduction` in steps of 10.
- Explain that ingredient and category thresholds use the higher value.

## 1.2.2 — 2026-11-01

- Match both Chinese and English random employee names to the NPC model's male/female metadata.
- Add separate configurable male, female, and neutral pools for both naming styles.
- Use neutral names when a model cannot be identified; never fall back to the old mixed pool.
- Apply the same selection to individual and bulk random naming, avoiding duplicates while unused names remain.
- Preserve existing chosen names and legacy configuration data.

## 1.2.1 — 2026-11-01

- Replenish only recipes assigned to sales shelves by default, including empty labeled shelves.
- Keep historical recipes and leftover boxes as stock information without automatically replenishing obsolete variants.
- Include the exact recipe and target source in automatic-production logs.
- Preserve existing inventory and queued jobs; `Production.OnlyShelfRecipes = false` restores historical-target behavior.

## 1.2.0 — 2026-11-01

- Rename the mod and its assembly to Better Supermarket Together.
- Add Chinese/English random employee-name styles and a configurable English name pool.
- Add a saved style selector to the employee-naming page; individual and bulk randomization use the selected style.
- Preserve the existing plugin identifier and configuration for upgrades from AutoRestock2230.
- Add Traditional Chinese and English documentation, portable build configuration, and a package script.

## 1.1.1 — 2026-11-01

- Correct random-name buttons after employee UI rows are rebuilt.
- Add a dedicated naming page with manual and random naming.
- Preserve chosen names in employee save records.
- Apply purchased slots after employee loading and maintain employee-array capacity.
- Restore legacy production recipes, preserve variants, honor stock thresholds, and feed optional ingredients.

## 1.1.0

- Earlier local AutoRestock2230 version with purchasing, production, pricing, promotions, warehouse, employee, cleaner, and localization features.
