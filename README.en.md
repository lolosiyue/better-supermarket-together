# Better Supermarket Together

**1.23.4 | Tide Star**

**[Download the mod with Tide Star](https://github.com/lolosiyue/better-supermarket-together/releases/download/v1.23.4/BetterSupermarketTogether-1.23.4-Nexus-With-Tide-Star.zip)** · [Mod only](https://github.com/lolosiyue/better-supermarket-together/releases/download/v1.23.4/BetterSupermarketTogether-1.23.4-Mod-Only.zip) · [Model only](https://github.com/lolosiyue/better-supermarket-together/releases/download/v1.23.4/Tide-Star-1.23.4.zip)

**1.23.4 fixes dark seams on Tide Star’s face.** If you have the 1.23.3 model, keep your `Companion` folder and install Mod-Only 1.23.4. For a first installation with Tide Star, choose the complete package.

![Tide Star facial seams before the fix at left and after the fix at right](docs/images/tide-star-face-1.23.4.png)

Offline renders using the same model and camera. Left is 1.23.3 and right is 1.23.4. [Model credits](assets/companion/NOTICE.txt) · [CC BY-NC-SA 4.0](https://creativecommons.org/licenses/by-nc-sa/4.0/)

Her steps and arm swing follow her speed. On a rice break she cradles the bowl in her left hand and holds the spoon with three fingers.

Both hands follow the moving apron as she lifts and smooths it. Watch for a shy smile, a curious tilt and a cupped ear. When tired she alternates rubbing her eyes with yawning. After work she exhales or rolls her shoulders. Existing gesture preferences still apply. Only the companion’s carried tray sits 36.5 cm lower.

[Installation, backups and optional appearance](docs/INSTALL.en.md) · [繁體中文](docs/INSTALL.zh-TW.md)

Both the complete and mod-only packages work offline. Confirm Harness separately for each shop in F7. Think requires a second opt-in. Read the removal notes before using an expanded staff save without the mod.

**1.22.1 | Face-to-face visits**

Turning the camera in place no longer makes the companion dodge. Use Left Shift + F6 when she is empty-handed to call her to a visible spot in front of you.

**1.22.0 | Harness initiative**

With bridge 0.7.0 and a bound session, the companion can choose a short-term priority or a specific stocked product and optionally speak to the host. F7 toggles initiative. Off by default since 1.23.0. When enabled, up to six additional model turns per hour. Local shifts continue offline.

**1.21.0 | Independent shifts**

With manager assist active, the companion checks the entire store, tops up labeled stock, repairs equipment, clears litter and arranges relief without waiting for orders. F7 shows verified outcomes.

**1.20.0 | Manager assist**

F7 shows requests, verified work progress, problems and arrivals waiting for your first display. The companion learns from up to 14 game days per store. She leaves placement to you and helps refill matching rows. Manager assist requires automatic dispatch and proactive help. Purchases, layout edits and paid demolition remain under player control.

**1.19.0 | Companion skills and gold stars**

Only the host's bound companion receives training bonuses for attendance, hands-on practice and verified delegated work. The seven skills settle at closing, up to level 100 and ten gold stars each. The host sees effective stats in employee panels and progress in F7. Bonuses follow the companion per store and are removed from a former binding.

**1.18.0 | Demolition and rubble cleanup**

Enable **Auto rubble cleanup** in F7 to have the companion clear demolition debris as you work. This is free and never removes structures. On Classic or Plaza, use **Get quote** to review available pillars, beams and cost. Only **Pay and demolish** starts paid work. This permanently changes the store and charges native prices. **Stop plan** cancels remaining work. Completed removals cannot be undone. Achievement checks stay with the game.

**1.17.0 | Growing together**

Your companion gains experience separately in each shop. After three shifts she can recognize recurring rush hours and suggest shelf locations for a box you are carrying. After seven shifts she prioritizes recurring shortages when restocking nearby. F7 shows progress and lets you mute personal tips independently of staffing.

**1.16.0 | Automatic staff relief**

During business hours, the companion can cover a busy department or ask an available coworker to help with checkout, repairs, online orders, production, shelf restocking or receiving. Enabled per store by default. Use F7 to see the latest decision or turn it off. The host runs these rules locally without a Harness connection. Staff return to their previous jobs after a safe handoff.

**1.15.4 | Parallel production**

Automatic production checks reserves every three seconds independently of purchasing. Each pass can queue up to 50 recipes. Idle machines receive a job first, then the central desk takes the backlog. With automatic feeding enabled, each eligible tray can receive three ingredients per pass. Workers retain control of their assigned machines.

Press F11 for the PRODUCTION log. Check idle and deskWaiting alongside each machine's queued and readyOrProducing values. Jobs already sent to machines no longer appear on the desk.

**Deliveries and day changes**

The companion skips broken racks and incomplete slot data. If placement fails, select another shelf for the remaining goods. Only successful placements grant restocking experience. Harness can advance the day once the game has closed the store at or after 22:30.

**Long sessions and memory diagnostics**

Removed shelves are pruned without recycling other IDs. Navigation reuses scratch paths per employee. The companion releases model resources when its native object disappears.

On the host, look for MemoryMiB in BepInEx/LogOutput.log about 30 seconds after loading a store and every five minutes thereafter, or press F11. Process private memory, managed memory and Unity reservations overlap. None measure MOD memory alone. Compare similar shop activity across garbage collections. Unavailable metrics show n/a. Other counters include registered shelf IDs, avatar resources, queued events and pending requests.

The employee panel skips saved positions beyond the current roster when previewing a shared duty preset. Existing presets remain available for larger stores. No migration is required.

Open **F7 → Store planner → Group rows** or **F10 → Departments → Floor plan → Group product rows**. Preview all pages before confirming. Each row moves with its SKU, quantity and label. Fixtures stay put. Where space is limited, the remaining mixed racks use consecutive rows per department. Confirm only after closing and after customers have left. Undo is available while the changed racks still match the preview.

Open **F7 → Store planner** or **F10 → Departments → Planner** as host. Inspect labelled and flexible racks, sales zones, online orders and production needs. Plaza has a phased warehouse blueprint. New unlocks, expansions and queue increases can trigger a chat suggestion when the companion is available. Review a task and confirm to start one delivery, transfer or native cycle. The planner does not buy or move fixtures, change labels or reserve physical stock. Harness can query the read-only **inspect_planner** tool.

In the Plaza layout, open **F10 → Departments → Floor plan → Plaza** to inspect the store, warehouse, production rooms and surrounding ground. Drag to pan, scroll to zoom and select a gate or expansion cell for details. Preview all changes only the map colours. The map does not purchase upgrades or change door settings.

Hosts can use **F10 → Departments → Floor plan** to see navigation areas and shelf locations, then preview a suggested swap or pick two matching retail racks. Select a zero-stock row to choose an unlocked compatible label or remove the existing one. Changes require explicit confirmation while closed with no customers. One undo is available within the same shop session, subject to a fresh state check. Storage, crafted fixtures and checkouts are display only. The map shows navigation coverage, not architectural boundaries.

Hosts can open **F10 → Departments** before unlocking everything. Browse 20 departments by use, check required fixtures and find unlocked products without labels. F6 identifies an ordinary shelf and its departments. The plan only suggests vacant rows. It leaves layout, labels, inventory and progress intact. Shelf IDs are session-local. S is retail, P is crafted, and the number after the dot is the row. Allow one row per product as a starting point. Use Refresh after making changes.

Use F6 on the floor to set an idle-time patrol within 12 metres until closing. A service round can cover up to four shelves, one repair, two litter stops and one restock trip. F7 shows progress. Click the companion to demonstrate the new brow and shoulder gestures. With bridge 0.5.0 the host can request daily warehouse tidying, shift alerts and a closing report independently of morning shelf inspections.

As host, aim at a shelf, loose box or walkable floor and press **F6**. **Left Shift + F6** calls her over. Hand over an ordinary stocked box or free your hands to receive one. Mark the source shelf before choosing a destination. Enter a floor delivery list such as Milk*2,Eggs*3 (up to 24 boxes). Shift alerts are optional. Purchase estimates never place orders. Use bridge 0.5.0 for an opt-in morning patrol per shop.

As host, open F7, enter a product name or ID and choose “Fetch a box and follow”. Once she has it, aim at a matching labeled retail shelf and use F7 → “Stock selected shelf”. You can also give the two instructions separately through T chat.

As host, click your companion and select a job. Native jobs run for one cycle, then resume the previous duty. Research sends one sample to the recipe station. Dispatch works offline. Open Greetings & high fives for the social menu.

The host's first employee slot is bound and renamed to DeepSeek 娘 once occupied. Use F7 to enable automatic research for this session or T to request one sample delivery. Each accepted sample uses one warehouse item. The game controls research time and unlocks.

The MOD includes the local HTTP client. The optional [DeepSeek Harness plugin](https://github.com/lolosiyue/dsh-supermarket-bridge) registers the game tools, routes chat and stores shop memories. The two communicate over loopback HTTP on port 18791. No separate MCP server is needed.

Harness bridge 0.5.0 stores per-shop affinity and notes. See the [migration guide](https://github.com/lolosiyue/dsh-supermarket-bridge#readme) before upgrading.

After F7 consent, eligible host T messages go to the bound Harness session. No @ or employee binding is required for chat. T stays public in multiplayer. Fresh installs show companion replies only to the host. Upgrades retain GameChatBroadcast.

The bundled Tide Star model is licensed under [CC BY-NC-SA 4.0](https://creativecommons.org/licenses/by-nc-sa/4.0/). Only the host sees it. Mod 1.23.4 also accepts the 1.23.3 Tide Star VRM. See [installation and credits](docs/INSTALL.en.md).

English · [繁體中文](README.md)

A **BepInEx 5** quality-of-life mod for **Supermarket Together**, combining restocking, production, warehouse organization, pricing, promotions, cleaning, and employee management. Previously named **AutoRestock2230**.

This mod is **host-only**, including single-player hosting. Other players do not need it. If installed on a joining client, automation, mod UI, hotkeys, and translation overrides remain inactive. Host changes to game state still use the game's native multiplayer synchronization.

## Features

| Feature | What it does |
| --- | --- |
| Daytime and nighttime purchasing | Checks stock during configurable in-game hours and orders products that fall below their thresholds. Default daytime hours are 08:00–22:00; nighttime hours are 22:30–23:54. Daytime ordering can optionally require the store to be open. |
| Stock thresholds by category | Separate minimum-stock settings for general products, production ingredients, hygiene products, and cleaning supplies. Page 2 of the settings panel provides category controls. |
| Purchasing conditions | Configurable cash reserve, boxes per order, daily/nightly order limits, and cooldowns. By default, only products seen during the current day are considered, with repeated stock checks to reduce false shortages during handling. |
| Idle-employee gate | Can wait for an idle storage or restocking employee before placing orders. Uses a separate minimum reorder interval when enabled. |
| Smarter restocking | Assigns one restocking employee per whole shelf for both ordinary and manufactured products, covering pickup, travel, placement pauses, and retargeting leftover goods. Completion/cancellation releases the shelf; employees wait when no unclaimed task is available. Preserves low-stock shelf priority and selection of smaller remaining boxes. |
| Grouped warehouse placement | Employees prefer shelves already holding the same product, reducing scattered storage. |
| Nightly warehouse consolidation | Moves matching products toward their main storage shelf after closing. Defaults to 23:00 with a maximum of 30 box moves per night. |
| Automatic production queues | Compares reserve stock in manufacturing storage and ground/held finished boxes; sales-shelf stock is excluded. Fills idle workbenches before sending remaining jobs to the central desk. Without a desk, each machine can queue up to three jobs. By default, replenishes only recipes assigned to sales shelves, including sold-out shelves retaining their labels. Stock is counted separately for each custom variant. Historical recipes and leftover boxes alone do not create production targets. |
| Automatic ingredient feeding | Transfers required base and optional ingredients from ordinary warehouse storage onto production trays. Production itself uses the game's employees and workbenches. |
| Automatic pricing | Requires **MART OS 2.0**. Until unlocked, the toggle is locked and enabled configuration values cannot change prices. Updates unlocked products at a scheduled time using current purchase costs, and reevaluates after product unlocks. The default selling price is 200% of cost, with configurable percentage and rounding. |
| Automatic promotions | Selects an eligible stocked product each day. Can estimate slow-moving stock from inventory and recent sales, falling back to inventory ranking when sales data is unavailable. Default discount: 15%. |
| Automatic order-department activation | Activates the unlocked order department when the supermarket opens. |
| Extra employee capacity | Buy additional hiring slots with in-game money. Default costs increase as $5,000, $10,000, $15,000, and so on. Slots are applied after employees finish loading. |
| Employee naming | Enter a name, randomize one employee, or randomize everyone. Both Chinese and English use male/female pools matched to the NPC; unidentified models use neutral names. Names have a 25-character limit; choosing a name stops the load-time default list from replacing it. |
| Cleaner robot patrol | Patrols while idle and looks for nearby unclaimed trash. Patrol radius is configurable. |
| Traditional Chinese text corrections | Includes an override table for selected in-game translations, applied when the game language is Chinese. |
| In-game controls and status | Manager-board plugin button, F10 settings, F8 status overlay, F9 report, and F11 diagnostic logging. |
| English and Chinese interface | Settings, buttons, stock categories, employee and production messages support English and Traditional Chinese. Follows the game language by default, with an immediate manual switch in F10. |

## Separate ordinary and manufacturing workflows

| Flow | Behavior |
| --- | --- |
| Ordinary goods | Purchase → ordinary delivery boxes → storage employees → ordinary warehouse → restock employees → ordinary sales shelves. Matches ordinary product IDs. |
| Production ingredients | Uses ordinary inventory, but retains every required recipe group and retries reachable alternatives when ingredients are missing. Employee collection and automatic tray feeding claim workbenches separately. |
| Manufactured goods | Matches manufactured product ID plus the full recipe. Workbench → finished box → manufacturing employees → manufacturing storage/sales shelves. Carried finished goods and active production batches suppress duplicate production. |

With `Restock.SmartRestock` enabled, employees read live shelf data and require complete NavMesh paths for pickup, shelf replenishment, and storage. Tasks are revalidated after shelves move, disappear, or change recipes. Invalid paths and prolonged lack of movement trigger recovery and temporary avoidance. Cancelling an employee's uncommitted ingredient-collection job returns collected ingredients as ordinary boxes. Completely obstructed areas still require moving the obstruction in the store.

Automatic purchasing waits for an existing shopping cart to be cleared. Rejected orders or concurrent player edits remove only entries added by that automatic attempt. F11 includes each employee's workflow, path status, remaining distance, wait target, and per-product purchasing skip reasons. Empty labeled rows count as products used by the store.

See the [restocking and navigation audit](docs/RESTOCK-NAVIGATION-AUDIT-2026-11-01.md) for the reviewed flows and validation limits.

## Installation

Requirements: the Windows version of Supermarket Together and **BepInEx 5 x64** installed in the game directory. The local build uses BepInEx 5.4.23.2 and game assemblies from Unity 2023.2.22f1. Other versions have not been fully validated.

1. Close the game. If needed, install BepInEx 5 according to its instructions and launch the game once.
2. Extract the mod package and merge its `BepInEx` directory into the game installation.
3. Keep these two files together:

   ```text
   BepInEx/plugins/BetterSupermarketTogether/
   ├── BetterSupermarketTogether.dll
   └── BetterSupermarketTogether_i18n_zhTW.tsv
   ```

4. The complete package also includes `Companion/DeepSeek-chan.vrm` and the model license in the folder above. Restart, host a store, press F9 to check the version and F7 to manage your companion.

When upgrading from AutoRestock2230, remove or disable the old `AutoRestock2230.dll` first to avoid loading both copies. The new version retains the existing plugin identifier and configuration file, preserving settings, learned recipes, and purchased employee slots. Keep your original configuration file.

## Controls

Use **F10 → UI language** to cycle through `Auto`, `English`, and `TraditionalChinese`. Auto uses Traditional Chinese for a Chinese game and English for other game languages. UI language and random-name style are independent. Switching the interface preserves employee names, chat history, and saved memories.

| Control | Action |
| --- | --- |
| Manager board → Mods, or F10 | Open/close settings. Page 1 contains the main options; page 2 contains category stock thresholds. |
| F10 → Employee names → Name style | Switch between Chinese and English, then use an individual random-name button or randomize everyone. Switching the style alone does not rename anyone. |
| T | Send host chat to the bound Harness session. |
| F7 | Manage binding, automatic research, shelf selection and work plans. |
| F8 | Toggle the top-left status overlay. |
| F9 | Show the full status report. |
| F11 | Write employee, capacity, recipe, per-product stock, and purchase-skip diagnostics to `BepInEx/LogOutput.log`. |

Open the manager board before using the F10 panel so the cursor is available. Keyboard shortcuts are configurable.

## When a product is not automatically purchased

Purchasing compares the minimum against reserve stock: ordinary warehouse goods, ordinary boxes on the ground or held by employees/players, ingredients on workbench trays (when `IncludeProductionStock` is enabled), and purchased goods awaiting delivery. Sales-shelf stock is excluded from this reserve. Manufactured goods use a separate product-ID range and are never counted as ordinary goods. Products already awaiting delivery are evaluated again after delivery.

Press F11 and search the log for `RESTOCK #productID` or the product name. Each entry shows shelf, warehouse, ground, held, tray, pending-delivery and reserve quantities, the minimum, and the first current blocking condition: time window, sufficient reserve, shelf threshold, unseen product, shortage confirmation, daily/nightly order limit, idle employee, or cooldown. `lastOrder` records the most recent purchase success or failure. F11 does not purchase anything or advance confirmation counters.

Order limits and cooldowns still apply. The idle gate uses the employee's current action and wait target, avoiding stale data left by completed tasks. Restart the game after replacing the DLL; F9 shows the loaded version.

For example, cookies with 36 units on sales shelves and zero warehouse/ground/held units have **0 reserve stock**. A threshold of 30 triggers production unless that recipe is already pending. The desk's right pane shows jobs awaiting workbench assignment; jobs leave that pane after dispatch. F11 `PRODUCTION` diagnostics separate stock sources and explain each skipped recipe. See the [1.2.9 production fix](docs/PRODUCTION-QUEUE-FIX-2026-11-01.md) for its cause and validation scope.

## Configuration

For compatibility with the previous mod name, the configuration file remains:

```text
BepInEx/config/local.supermarkettogether.autorestock2230.cfg
```

Common options can be changed in-game. Close the game before editing the file manually.

Configuration descriptions are provided in English and Chinese. To force the English interface:

```ini
[Localization]
UILanguage = English
```

To use English random names and customize their pool:

```ini
[Naming]
RandomNameStyle = English
MaleEnglishNames = James Parker,Daniel Brooks,Oliver Hayes
FemaleEnglishNames = Emma Wilson,Olivia Bennett,Sophia Turner
NeutralEnglishNames = Alex Morgan,Taylor Reed,Jordan Parker
```

Unmodified legacy pools (20 male/female names and 10 neutral names per language) automatically use the expanded built-in combinations. Thousands of combinations are generated in memory rather than written into the configuration file. Custom lists remain the first choice; once exhausted, the same language/gender built-in pool supplies unused names. Both saved and currently displayed employee names are checked during individual and bulk renaming.

| Built-in combinations | Male | Female | Neutral |
| --- | ---: | ---: | ---: |
| Chinese | 9,693 | 9,615 | 7,201 |
| English | 16,522 | 19,461 | 12,040 |

Updating preserves existing employee names. After restarting, use **F10 → 員工改名 → 全部隨機改名** to replace existing duplicates in one batch.

Use `RandomNameStyle = Chinese` with `MaleChineseNames`, `FemaleChineseNames`, and `NeutralChineseNames` for Chinese names. A new installation defaults to Chinese. Legacy mixed lists (`RandomNames` and `EnglishRandomNames`) are retained as data but no longer select random names; move custom entries into the appropriate male/female/neutral lists. Updating does not rename existing employees. Use individual or bulk randomization to replace previously assigned names.

| Setting | Fresh-install default | Purpose |
| --- | --- | --- |
| `General.OnlyHost` (legacy) | Always host-only | Retained for compatibility; `false` cannot bypass host authority. The in-game toggle has been removed. |
| `Daytime.OnlyWhenOpen` | `false` | Allow daytime restocking before opening the store. |
| `Safety.CheckIntervalSeconds` | `10` | Stock-scan interval in real seconds. |
| `Restock.GateOnIdleEmployee` | `true` | Wait for an idle storage/restocking employee. |
| `Restock.MinTotalStockDefault` | `0` | Baseline minimum stock for ordinary products. |
| `Restock.MinTotalStockProduction` | `100` | Ingredient restock threshold. Adjust the last item on F10 page 2 (生產原料最低庫存) in steps of 10. The higher of this and the product category threshold applies. |
| `Restock.GroupMinStock` | `4:100,5:100` | Category thresholds; 4 is hygiene and 5 is cleaning supplies. |
| `Production.AutoQueueThreshold` | `0` | Queue one batch when same-recipe reserve stock (warehouse + ground/held finished boxes, excluding sales shelves) is at or below this value; pending recipes are not queued again. |
| `Production.OnlyShelfRecipes` | `true` | Replenish recipes assigned to sales shelves; `false` restores all historical recipes as targets. |
| `Pricing.Percentage` | `200` | Selling price as a percentage of current cost. |
| `Promo.Discount` | `15` | Promotion discount percentage. |
| `Staff.ExtraSlotBaseCost` | `5000` | Base cost for additional hiring slots, increasing with each purchase. |
| `Naming.RandomNameStyle` | `Chinese` | Random-name style: `Chinese` or `English`. |

Hiring limit = native limit + paid MOD slots. Only purchases in this shop advance the price. Hires, array size and native perks do not count as purchases. Regular saves and autosaves retain paid progress. Older global counters and 1.10.1 roster estimates are ignored. Shops without a separate purchase record start at zero. Existing employees load even if the roster exceeds the hiring limit.

## Build and package

Requires a .NET SDK (the local build uses .NET 10), plus your installed game and BepInEx assemblies. Game and BepInEx DLLs are not included in this source repository.

```powershell
./build.ps1 -GameDir 'D:\SteamLibrary\steamapps\common\Supermarket Together'
./package.ps1 -GameDir 'D:\SteamLibrary\steamapps\common\Supermarket Together'
```

Use PowerShell 7. The command above produces `BetterSupermarketTogether-1.23.4-Mod-Only.zip` and its SHA-256 file under `artifacts/` without requiring the model or bridge.

To build the complete package, use a matching local model or run `./download-model.ps1` to obtain it from the release. You can also import a matching complete or model-only ZIP with `./download-model.ps1 -ArchivePath <path>`. Add `-WithTideStar` to the packaging command above to also build `BetterSupermarketTogether-1.23.4-Nexus-With-Tide-Star.zip` and `Tide-Star-1.23.4.zip` with checksums.

For a separate bridge archive run `git submodule update --init -- harness-bridge` and add `-WithSeparateBridge`.

## Scope and current status

- Purchasing spends in-game money. Adjust stock thresholds and the cash reserve as needed. Production requires recipes, ingredients, workbenches, and production employees.
- Only the host can use this mod. Native server authority is required and cannot be disabled through configuration. Leaving a room clears mod UI and pending session state.
- Facial seam checks for 1.23.4 used offline renders of the bundled model and Blender expression tests. In-game visual verification is pending. Updating does not remove existing products or cancel existing or manual production queues.
- Switch between English and Traditional Chinese in F10.
- When reporting an issue, include the game version, mod version, and relevant log excerpts.

This is an unofficial mod and is not affiliated with the game's developer. Code is available under the [MIT License](LICENSE). See [CHANGELOG.md](CHANGELOG.md) for version history.
