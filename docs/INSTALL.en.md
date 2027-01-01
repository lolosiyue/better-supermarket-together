# Better Supermarket Together 1.23.4

Windows x64 · Host or solo · English and Traditional Chinese · Unofficial community mod

## Choose your download

- **Upgrading from 1.23.3 with Tide Star installed?** Keep the existing `Companion` folder and merge the BepInEx folder from `BetterSupermarketTogether-1.23.4-Mod-Only.zip` to update the DLL and translation. Replacing only the model will not fix facial seams.

- **For the companion appearance**, install `BetterSupermarketTogether-1.23.4-Nexus-With-Tide-Star.zip` once. It includes the mod, translation, model and both licenses. Skip the other two downloads.
- **For native visuals**, install `BetterSupermarketTogether-1.23.4-Mod-Only.zip` alone. If you previously installed a model, move the old `Companion` folder outside the game first.
- **Already using Mod-Only 1.23.4?** Add `Tide-Star-1.23.4.zip` to get the appearance. The model cannot run the mod on its own.

## Before you load a store

Back up your store and BepInEx/config outside the game directory. Try a spare store first. The host can change shared stock, staffing and store funds. The first occupied slot at position 1 is automatically assigned and renamed DeepSeek 娘. Use F7 to unbind or choose another employee. The name is saved. Check purchasing and spending limits in F10 before you let the shop run.

1. Exit the game. Install [BepInEx 5 x64 for Windows](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.2) in the game folder. Start once and exit. Skip this step if BepInEx 5 already works.
2. In Steam, browse the game's local files. Merge the ZIP's BepInEx folder into the folder containing the game executable. Check for a single `BepInEx/plugins/BetterSupermarketTogether/BetterSupermarketTogether.dll` next to the translation TSV. Avoid nesting BepInEx twice.
3. Before upgrading, remove old copies of AutoRestock2230.dll and duplicate mod DLLs. Keep your config. Replace the DLL and TSV together, including the model and its credits when upgrading the complete package. Check your Harness connection for each shop if you use it.
4. Host a store. Press F9 for the status report, F10 for settings and F7 for staff. Guests do not need the mod. Agree on automation with other players before hosting.

## Try it offline

Click the employee to assign a job. With empty hands, Left Shift + F6 calls her over. Use F6 while pointing at a shelf or box. F7 also shows work plans, dispatch and the store planner. F8 toggles the overlay. F11 writes detailed diagnostics to BepInEx/LogOutput.log. Review logs for private data before sharing.

## Tide Star appearance

The complete package already includes Tide Star. When installing separately, merge both BepInEx folders into the game root. Releases 1.23.3 and 1.23.4 use the same VRM. Only the host sees this appearance. The mod never downloads a model and uses native visuals if the file is missing or fails validation.

After loading the store, look for `Companion face atlas padded` in `BepInEx/LogOutput.log` to confirm the face texture was processed. Press F9 to check your mod version.

If you still see the native employee as host, confirm the assignment in F7 and check the path below. Upgrades preserve your settings. Check for `UseDeepSeekAvatar = true` under `[Companion]` in your config.

`BepInEx/plugins/BetterSupermarketTogether/Companion/DeepSeek-chan.vrm`

38,503,676 bytes · SHA-256 `3706e15dd21d4ddb0f2f226675741466421f2e896d5c9f83443df4030fc5dc35`

[溟月 · 上善无形](https://www.bilibili.com/opus/1231977657712771073) · [Maid design · ZipZipPipe](https://t.bilibili.com/1231980045693616162) · [3D · xxxxxxur](https://github.com/xxxxxxur/deepseek-blender-model/tree/c6b79fcc3323fb7882ca00db67ca676098582115) · Tide Star adaptation by lolosiyue · [CC BY-NC-SA 4.0](https://creativecommons.org/licenses/by-nc-sa/4.0/)

## Optional Harness connection

Install [dsh-supermarket-bridge 0.7.0](https://github.com/lolosiyue/dsh-supermarket-bridge) separately in DeepSeek Harness. Bind a dedicated session. In F7 press **Connect Harness**, read the prompt and confirm within 15 seconds. Use **Disconnect** to stop the link and reset Think. Local dispatch continues independently.

- The game connects only to the local bridge (HTTP 127.0.0.1 port 18791). It exchanges a store identifier, employee and stock data, events, host name and eligible host T chat. A bound session can use game tools to direct work. Harness stores per-shop memories locally and may send context to your configured model provider. Usage fees may apply.
- T is still regular multiplayer chat. Keep sensitive information out. Fresh installs show companion replies only to the host. Upgrades keep the existing broadcast preference. In `BepInEx/config/local.supermarkettogether.autorestock2230.cfg` under [Companion] set `GameChatBroadcast = false` for private replies or `GameChat = false` to stop chat forwarding. Disconnect to stop store sharing. This does not erase earlier conversations.
- **Think** is a separate per-store opt-in. With dispatch, manager assistance and proactive help enabled, it can request up to six additional model decisions per hour. Chat and other events are counted separately.

## Removing the mod

Exit, back up, then move the plugin folder outside BepInEx. Keep your config for rollback. Changes already saved, including names, purchases and demolition, persist. Expanded staff arrays can exceed the base game's load capacity even after dismissals. For a store that used extra slots, restore a pre-mod backup before playing without the mod. If loading fails, do not overwrite the store. Restore the matching mod, config and backup.

Code is under MIT. Tide Star is licensed separately under CC BY-NC-SA 4.0. See `Companion/NOTICE.txt` and `Companion/LICENSE` for attribution, modifications and terms. AI tools contributed to code, text and model adaptation. All downloads exclude game assemblies, BepInEx core and the Harness plugin. [Source and issues](https://github.com/lolosiyue/better-supermarket-together).
