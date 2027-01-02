# Xiaoba Desktop Pet · 小巴桌宠

**English** · [**中文**](README.zh-CN.md)

**[Download the 2.0 preview · v2.0.0-preview.12 for Windows (ZIP)](https://github.com/cwrt310/xiaoba-desktop-pet/releases/download/v2.0.0-preview.12/Xiaoba-v2.0.0-preview.12-Windows-Codex.zip)** · [Preview SHA-256](https://github.com/cwrt310/xiaoba-desktop-pet/releases/download/v2.0.0-preview.12/Xiaoba-v2.0.0-preview.12-Windows-Codex.zip.sha256) · [Visit Xiaoba’s room](#room-preview)

**[Download the latest stable version for Windows (ZIP)](https://github.com/cwrt310/xiaoba-desktop-pet/releases/latest/download/Xiaoba-Windows-Codex.zip)** · [SHA-256](https://github.com/cwrt310/xiaoba-desktop-pet/releases/latest/download/Xiaoba-Windows-Codex.zip.sha256) · [Stable release](https://github.com/cwrt310/xiaoba-desktop-pet/releases/latest)

Use the **2.0 preview** for the new desktop stories, room, bilingual controls and local developer tools. The in-app updater and GitHub’s Latest button follow stable releases. They will skip older stable builds when you run a preview.

**Building from source?** [Preview 13](#preview-13-in-the-source-tree) is in the working tree. The preview download above still points to Preview 12.

<img align="right" width="144" src="outputs/xiaoba/idle-preview.gif" alt="Xiaoba blinking and tilting her head">

Pat Xiaoba on the head, take her fishing under the stars, then watch your catch swim by while you focus. She lives on your Windows desktop and works offline. Connect Codex if you’d like her to tell you when a reply is ready and take you back to the conversation.

**To start, extract the entire ZIP and double-click `Windows/XiaobaDesktop.exe`.** The app uses .NET Framework 4.8. You can skip the `Codex` folder.

Open **设置 → English** to switch the main interface and quick menu. The pet speaks Chinese. Some game prompts and the [Windows manual](desktop/README.md) are also in Chinese.

[Quick start](#quick-start) · [Play with Xiaoba](#play-with-xiaoba) · [Integrations](#connect-other-apps) · [Build and test](#build-and-test) · [Changelog](CHANGELOG.md)

## Quick start

Click Xiaoba’s head for a heart, click her body for a wave, or double-click to make her jump. Drag her to a new spot and she’ll remember it next time. Double-click the tray icon to bring her back into view.

<img src="docs/p12-quick-menu-dark.png" alt="Desktop shortcuts" width="250">

- **Right-click** Xiaoba or the tray icon to open the quick menu. Choose **全部动作** for 20 desktop actions in the preview (15 in stable) or the top-right **偏好设置** button for preferences.
- **Middle-click** for one window with Focus, Inbox and Xiaoba. Settings opens as a drawer. Closing the window leaves your pet and timer running.
- **Hold Ctrl and scroll** over Xiaoba to resize her from 100% to 200%. Click the percentage in the quick menu to restore 125%.

| Shortcut in the panel | Tab | What you can do |
| --- | --- | --- |
| `Ctrl+1` | 陪伴面板 · Companion | Start a timer, set reminders and manage tasks |
| `Ctrl+2` | 消息中心 · Messages | Search notifications and turn one into a task |
| `Ctrl+3` | 小巴 · Xiaoba | Open the room, wardrobe, journal or games |
| `Ctrl+,` | 设置 · Settings | Connect tools, manage memory, choose a language and theme |
| `Ctrl+4` | 一起玩 · Play | Return to the puzzle, fishing or your aquarium |
| `Ctrl+5` | Room shortcut | Still available for existing users |

[Unread messages](docs/recent-4.png) · [Message center](docs/p12-panel-inbox-dark.png) · [All actions](docs/quick-actions.png) · [Preferences](docs/quick-settings.png)

[Development plan](docs/roadmap-2.0.md) · [Connection settings](docs/p12-panel-access.png) · [Milestones](#milestone-album-and-moving-to-another-pc)

## Desktop stories

Leave Xiaoba on the desktop while you work. She might watch a fish turn, sketch its tail and hold up the drawing for you. If you added a star to the latest sketch in her room, she might show it to you again. With no interruptions, the first story can start within about half a minute of launch.

[Watch a day on the desktop (MP4)](docs/xiaoba-desktop-day.mp4) · The scripted demo uses the app’s WPF animations and a simulated history. It skips the waits between stories.

[<img src="docs/desktop-day.png" width="600" alt="Xiaoba sharing a short thought during a desktop story">](docs/desktop-day.png)

Right-click Xiaoba and open **偏好设置** (Preferences). **空闲时自己玩** (Play when idle) is on by default. Turn it off to stop the stories. To keep the animations and adjust the text bubbles, use **主动搭话**.

- With **偶尔** (Occasionally, the default), Xiaoba waits 35–65 minutes after the first line before she can start another conversation. **常聊** (Often) shortens the wait to 12–22 minutes. She may add a second line as the current story ends.
- Choose **关闭** (Off) for silent stories. Click **×** to dismiss the lines for just this story or **今天不闲聊** to pause them until local midnight, even after a restart. Select either frequency to resume early.

Timers, Do Not Disturb and incoming alerts take priority. Interrupted lines never queue up. The bubbles leave no unread messages, and muting them keeps task alerts on.

Xiaoba chooses from built-in lines offline, without using a model or reading your messages. When room memory is enabled, her personality, favorite spot and saved sketches can shape a story. Xiaoba saves the frequency and mute date in `preferences.txt` on your PC. She keeps no transcript. [Timing, controls and local data (中文)](desktop/README.md#桌面日常与主动搭话)

## A quiet desktop while you work

<img src="docs/p12-panel-home-dark.png" width="46%" alt="Focus panel in dark mode"> <img src="docs/p12-panel-room-dark.png" width="46%" alt="Xiaoba in the room with her fish and desk">

- **Focus** shows timers, tasks and an optional daily brief. Enable the brief, recurring meeting hours, build alerts or aggregate focus habits separately in Settings.
- **Inbox** keeps unread items and recent history together. Search older items, open the source, or mark the entire inbox as read and undo the batch.
- **Xiaoba** uses the same local personality and short-term mood on the desktop and in the room. A real catch, a pat and a completed focus session can lead to different choices. The desktop can earn the same daily visit after 90 seconds when room memory is on and the desktop is available. There is no double credit.
- **Connections & desktop** offers a preview before changing your own Codex or Claude Code hook configuration. Reload the tool and review Codex commands in `/hooks`. Startup, rain and message sounds are optional. You can turn off always-on-top, gaze tracking and motion effects.

The preview removes the separate assistant overlay, temporary generated diary and model client. Room history and your saved notes remain available. No language model runs. With room memory enabled, `room-rhythm.txt` keeps a cooldown, six story IDs and the last sketch date mentioned, never a transcript. From 19:00 to 06:00 the minimum waits rise to 50 and 17 minutes respectively. A new alert or a focus session always takes priority.
## Preview 13 in the source tree

[Watch Xiaoba turn, jump and have tea](docs/p13-motion.mp4) · [Motion frames](docs/p13-motion.png). The 12.5-second video uses the Windows renderer, a scripted drag and a room backdrop. The screenshots use test profiles.

[<img src="docs/p13-inbox-en.png" width="48%" alt="Mark a failed build unread from the message header">](docs/p13-inbox-en.png) [<img src="docs/p13-souvenirs.png" width="45%" alt="Wind chime, moon boat and star crown in the room preview">](docs/p13-souvenirs.png)

- **Keep a build in view.** Open a failure, then choose **Mark unread** to put it back in Priority without another popup. When a filter hides a match, **Search all history** keeps your search terms.
- **Learn a routine locally.** In the room, open the mood button, then **Memory → Enable routine**. The [optional routine](docs/p13-routine-en.png) keeps nine scores for study, closeness and exploration across morning, afternoon and night. It starts off. Pause or clear it at any time. The scores stay on this PC.
- **Make the room yours.** In the album, choose **Souvenirs** to preview the wind chime, moon boat and star crown. Display them after 30, 60 and 100 days together. Use **Next memory** on those cards to revisit an activity recorded by that day. Use Preview 13 or later to transfer souvenir settings.

## Milestone album and moving to another PC

Press `Ctrl+3` and click **相伴 N 天** beside the room name. Your existing visits count. Each date counts once and gaps never reset progress. Open a postcard for days 1, 3, 7, 14, 30, 100 or 365. Preview 13 adds a [day 60 postcard](docs/p13-album.png). Use **保存图片** to save a PNG with your nickname, dates and activity totals.

[<img src="docs/album-greeting.png" width="320" alt="Xiaoba wearing a pink ribbon and sending hearts beside the whale ornament">](docs/album-greeting.png) [<img src="docs/album-year.png" width="320" alt="A test profile’s 365th visit postcard and memories">](docs/album-year.png)

Your third visit unlocks a heart wave. The seventh adds an optional blossom bow. A whale appears below the bookshelf on day 14. The 100th and 365th visits include a letter based on your actual activity counts. The examples above use simulated data.

**Switching PCs?** Quit from the tray and run `Windows/Transfer-Xiaoba.ps1` with PowerShell. Choose Yes on the old PC to export, No on the new PC to import. Both ends ask separately about personality, furniture history and sketches. These are off by default. Messages, tasks, private notes, integration permissions and focus habits are excluded. The file is unencrypted. Keep it private. Restore makes a backup first and keeps items absent from an older file. [Transfer guide](desktop/README.md#换电脑与备份)

## Room preview

[Watch Xiaoba choose a subject and draw it](docs/xiaoba-sketch.mp4) · [One memory, three choices in 17 seconds](docs/xiaoba-nature.mp4) (simulated histories, idle waits skipped)

Quit Xiaoba from the tray, extract the preview ZIP to a separate folder and run its `Windows/XiaobaDesktop.exe`. Right-click Xiaoba and choose **小屋** (Room), press `Ctrl+5` in the panel or run `XiaobaDesktop.exe --room`. Both builds share your local data. To switch back, quit the preview and launch your stable copy.

**Draw together.** With no timer active, choose **小屋 → 心事 → 让小巴画一张**. Xiaoba may also start a sketch on her own when idle. She studies a subject, then heads to her desk. Her seven subjects are a fish, the moon, a cloud of steam, a star bookmark, a flower, raindrops and a whale. Click **添颗星** before she finishes to add a gold star, or just watch.

[<img src="docs/sketch-complete.png" width="320" alt="Xiaoba showing her finished sketch in the room">](docs/sketch-complete.png) [<img src="docs/sketch-shelf.png" width="320" alt="A saved sketch in Xiaoba’s sketchbook">](docs/sketch-shelf.png)

Xiaoba saves the first drawing she finishes each day. Open **心事** to browse the seven most recent pages. **再画一张预览** lets you see another without replacing today’s page. Sketches, moods and desktop reactions work offline without an AI model.

**Xiaoba’s personality grows out of what you do together.** Click the desk to read with her or finish focus sessions on different days, and she may spend more time quietly reading beside you. Pats and tea breaks encourage her to sit close. Rearranging furniture and saving it, catching a star or adding a star to a saved sketch can encourage her to explore. Each kind of experience counts once a day. The last 14 days you interacted carry more weight, and time away never sets her back.

[<img src="docs/room-thoughts.png" width="320" alt="Xiaoba’s thoughts and shared activity counts">](docs/room-thoughts.png) [<img src="docs/room-wing.png" width="320" alt="A butterfly flying around Xiaoba">](docs/room-wing.png)

**Watch her mood change.** A pat may leave her shy (害羞). Watching fish may spark her curiosity (好奇). The mood beside **心事** can influence what she does next. On the desktop, with **空闲时自己玩** enabled, she may wait a little after a pat or a completed focus session, then jot down a thought, peek out to say hello or go fishing and show you her catch.

**Open 心事 (Thoughts)** to see her favorite spot. If you called her over for tea yesterday, she may offer to make it today. If you interrupt her while she’s counting fish, she may come back to finish. A butterfly sometimes visits during daylight. Choose **一起看蝴蝶** to watch it together. Under **记忆设置**, you can check the day counts or pause learning and new sketches. **清除这份记忆** clears these memories and the sketchbook while keeping your room, diary and album. [Controls](desktop/README.md#小巴的心事) · [How personality develops (中文)](docs/personality.md)

**A star for finishing a long task.** For tasks created in this preview, click **完成** after 24 hours or after completing 50 minutes of focus on that task. Xiaoba also celebrates when a standalone focus session of at least 50 minutes ends naturally. Do Not Disturb silences celebrations and automatic butterfly visits.

[Watch Xiaoba follow the furniture in a 23-second demo](docs/xiaoba-layout.mp4)

**Drag furniture in the full room.** Hold the left mouse button on the desk, bed, plant, aquarium, lamp, rug or cup. Drag it to a new spot and release to preview. The green oval shows where Xiaoba will stand. Choose **试互动** to try it, then **保存** to keep your layout or **取消** to discard it.

If objects overlap, choose one by name under **装扮 → 布置**. Use the arrow keys for fine adjustments or hold Shift for larger steps. **Ctrl+Z** undoes one change. **归位** restores one position and **全部归位** restores all seven. Expand a floating room before rearranging. After you move furniture, use the Preview 7 transfer tool or later when moving to another PC.

[<img src="docs/room-layout.png" width="320" alt="Drag the aquarium, preview the destination, then save">](docs/room-layout.png) [<img src="docs/room-watch.png" width="320" alt="Xiaoba watching fish at the new spot">](docs/room-watch.png)

Xiaoba can now watch fish, water a plant, look up at the light or sit on the rug. Click the tank in the scene to watch the fish together. The **鱼缸** button still opens the full aquarium.

[Optional seven-day feedback guide (中文)](docs/preview-feedback.md)

- **日常 · Routines**. Choose 读书小憩 and watch Xiaoba finish a page, close her book, stretch and walk over for tea. Try a morning stretch, a rainy window, a fishing trip or a bedtime story. Call her over or click 结束这段 to stop. [Watch the 23-second demo](docs/xiaoba-reading.mp4)
- **装扮 · Decorate**. Try a cherry blossom dress, mint sailor outfit or starry gown. Preview desk, aquarium and lighting arrangements, choose a rug and set the weather. Undo one change with 撤销 or discard the draft with 取消. Click 保存 to save and wear the outfit on your desktop.
- **Quiet company**. With 空闲时自己玩 enabled, Xiaoba picks activities based on the local time and past interactions. During focus she sticks to reading, writing and tea. Rain is a local effect that needs no location data. Automatic fishing leaves your collection unchanged.

[<img src="docs/room-daily.png" width="258" alt="Rainy window routine">](docs/room-daily.png) [<img src="docs/room-closet.png" width="258" alt="Mint sailor outfit preview">](docs/room-closet.png) [<img src="docs/room-decor.png" width="258" alt="Desk, tank and light arrangements">](docs/room-decor.png)

[<img src="docs/room.png" width="320" alt="Xiaoba in her room with a desk, a bed and an aquarium">](docs/room.png) [<img src="docs/room-diary.png" width="320" alt="Room diary with daily visits and milestones">](docs/room-diary.png)

**Play catch with a little star.** Choose **传星** or click the gold star on the bookshelf. Click the star while its ring is lit or press `Space` with the playfield focused. Try dragging it across the room and releasing it. Xiaoba runs over and jumps to catch it. A dropped star waits for a click, and the next toss is slower. Switch apps to pause or press `Esc` to finish. The diary shows your best streak.

[<img src="docs/room-star.png" width="320" alt="A glowing star arcs across the room. Click it to catch.">](docs/room-star.png) [<img src="docs/room-chase.png" width="320" alt="Xiaoba runs across the rug to catch your throw">](docs/room-chase.png)

**Call her over.** Click an open spot on the rug and Xiaoba will walk there and wave. For a short move she shuffles forward. For a longer walk she turns, picks up speed and slows to a stop, her ribbon moving with each step. She gives you more quiet time after you interact and skips spontaneous greetings at night.

**Keep the room beside your work.** Choose **悬浮** to pin the room above other windows. Drag the name to move it. The overlapping squares cycle through three sizes. Xiaoba remembers your choice and where you put the room. Double-click the name to return to the full panel.

**Work at your own pace.** Click the timer to start, pause or resume. Use the arrow beside it for a shorter session, a longer one or a break. When time is up, choose what comes next right in the room. The prompt closes after two minutes and never starts a new timer on its own. The report stays in the message center.

![Floating room with a focus timer](docs/room-float.png) ![A completed focus session with options to rest or focus again](docs/room-done-small.png)

**Grow a flower by the window.** Finish a focus session and visit the room that day. Do this on three different days to see it in full bloom. Earlier focus days in the room diary count too. Click the [pot or 浇花](docs/room-water.png). When the water reaches the soil, the next stage unfolds for 15 seconds. Close the preview with **×** or **Esc**. Hover over the flower progress to compare all four stages. Watering leaves your focus record intact, and missed days never set you back. [Watch Xiaoba put down the cup, fetch the watering can and tend the flowers](docs/xiaoba-water.mp4).

Click the window for a slower wave, the teacup for a drink, or the bed to tuck Xiaoba in. You can pat her again while the hearts are still rising. The [night scene](docs/room-bed.png) has a drifting sailboat and occasional shooting stars.

Earn up to **five starlight points (星光) per day**. Visit the room, click Xiaoba for a pat and click the cup for tea. Each earns one point. Finish a focus session or earn a starfish in Shoal Party, then return that day for one more point per activity. At **3, 8 and 18 points**, a string of lights, a star lamp and a paper crane appear in turn. You can skip days without losing progress.

Choose **日记** (Diary) to revisit the last 30 days you stopped by. The summaries stay in `%LOCALAPPDATA%\XiaobaDesktop\room.json`. Older entries keep only the date and earned credits to prevent duplicates. The room works offline and sends no analytics.

## Play with Xiaoba

Right-click Xiaoba and choose **一起玩** (Play), or launch with `--playroom`. In v1.7.0, Play replaces the fishing shortcut and opens with Shoal Party. Use the three buttons at the top to switch activities. Press `Ctrl+4` to return to your last activity in this window. All three work offline without extra permissions.

[<img src="docs/shoal.png" width="320" alt="Shoal Party’s 6 × 6 fish puzzle with Xiaoba beside the score and remaining moves">](docs/shoal.png) [<img src="docs/garden.png" width="320" alt="The aquarium with feeding and focus timer controls">](docs/garden.png)

### Shoal Party · 鱼群派对

On the 6 × 6 board, click a group of two or more matching fish connected horizontally or vertically. A group of five or more clears that species across the whole board. You have **10 moves and no time limit**. Score 300, 500 or 700 points for one, two or three stars. Choose **小巴提示** for a hint. You can use **撤销** (Undo) once per round before your final move.

**每日挑战** (Daily) keeps the same opening board until local midnight. **自由玩** (Free play) gives you a random board each round. Both save separately in `shoal.json` so you can close the panel and pick up where you left off.

### Aquarium · 水族箱

One fish of each species you’ve caught lives in the aquarium. A goldfish visits until your first catch. Click the water to feed them, or start, pause, resume or end the same focus timer you use in the Companion panel.

Finish all 10 moves in either puzzle mode with at least one star to earn a pink starfish. Complete a focus session to earn a pearl shell. Both decorations stay until local midnight.

[Controls and saves](desktop/README.md#一起玩) · [Play design notes](docs/playroom-notes.md)

### Night fishing at Star Lake

Choose **星湖夜钓** in Play or use `--lake` to go straight to the dock.

<img src="docs/lake.png" width="520" alt="Xiaoba fishing from a wooden dock at Star Lake under a crescent moon">

1. Click the water, click **抛竿** (Cast), or press `Space`.
2. When a gold exclamation mark appears, click or press `Space` again to set the hook. If you miss, wait for another bite.
3. Hold the left mouse button or `Space` to move the white dot right. Release to move it left. Keep it in the green zone to reel in your catch. Turn on **小巴帮忙** if you’d like Xiaoba to reel it in for you.

Switching tabs or windows pauses fishing. Closing the panel ends the round. Your catch count and longest fish in centimeters for each of six species stay in `fishing.json` on this PC.

[Reeling in](docs/lake-reel.png) · [A catch](docs/lake-catch.png) · [Fish collection](docs/lake-book.png) · [Rules and saves](desktop/README.md#星湖夜钓) · [Design notes](docs/lake-notes.md)

For a quick game on the desktop, choose **全部动作 → 钓鱼** and click Xiaoba when the gold exclamation mark appears. Those goldfish have their own counter that resets when you quit.

![Xiaoba writing, sipping tea and catching a goldfish on the desktop](docs/xiaoba-activities.gif)

## Focus, tasks and reminders

On **陪伴面板**, paste one command at a time and press `Enter` or click **发送** (Send). Xiaoba processes commands and searches locally without an API key.

| Paste this | What happens |
| --- | --- |
| `长期记住 默认专注40分钟` | Save 40 minutes as your default focus time |
| `开始专注` | Start a session using the default you saved |
| `陪我专注25分钟 写报告` | Focus on writing a report for 25 minutes, overriding the default for this session |
| `10分钟后提醒我喝水` | Get a reminder to drink water in 10 minutes |
| `记住 明天交图` | Add a task to submit the artwork tomorrow |
| `一起玩`, `鱼群派对` or `消除` | Open Shoal Party |
| `一起钓鱼` | Open Star Lake |
| `看鱼` or `水族箱` | Open the aquarium |
| `小屋` or `回家` | Visit Xiaoba’s room (preview) |

Click the countdown beside Xiaoba to return to the panel, then choose **暂停** (Pause) or **继续** (Resume). During focus, messages arrive quietly. Click **下一步** (Next step) for a suggestion based on your timer, unread messages and tasks.

<img src="docs/companion.png" width="320" alt="Companion panel with a focus timer, sample notifications and a task list"> <img src="docs/mind.png" width="320" alt="Quiet mode, chat notification controls and editable local memory">

### Find a message or turn it into a task

Click the envelope and choose **搜索全部消息** (Search all messages). Try `今天失败的` for today’s failures, `昨天未读的` for yesterday’s unread items or `来自 Codex 的未读消息` for unread Codex replies.

- **近期消息** (Recent) covers the last seven days plus older unread, failed or pending items. Search or choose **全部历史** (All history) for older records.
- **需关注** (Needs attention) shows unread failed or pending tasks. **全部已读** (Mark all as read) applies across sources. Click **撤销** (Undo) to reverse the last batch.
- Select a message and click **转为待办** (Make a task). Edit the title, press `Ctrl+2` to check the message, then press `Ctrl+1` to return to your draft. Click **发送** to save it.

### Quiet mode and local data

By default, Xiaoba pauses spontaneous actions and collects messages quietly after five minutes of inactivity or when Windows asks apps to hold notifications. She also follows Windows focus and notification restrictions where supported. Some screen-sharing sessions go undetected, so choose **免打扰 1 小时** before a presentation. On your return, the [digest](docs/return-digest.png) groups unread alerts by source. **查看需关注** opens the tasks that need attention.

**感知与记忆** shows why Xiaoba is quiet and lets you edit or delete [saved memories](docs/mind-focus.png). Only notes you explicitly save become long-term memories. Xiaoba keeps messages, preferences and game records under `%LOCALAPPDATA%\XiaobaDesktop`. Tasks and memories are plain text, so leave out sensitive details.

**QQ and WeChat** are opt-in under **感知与记忆 → 聊天通知**. Windows grants access to system notifications as a whole. Xiaoba filters them locally, groups alerts by app and saves no contacts or chat text. If a client uses its own pop-ups, try forwarding notifications with Phone Link (**手机连接**). [Setup and compatibility](desktop/README.md#qq-和微信通知)

## Connect other apps

Open PowerShell in the extracted `Windows` folder to try these commands.

```powershell
.\XiaobaDesktop.exe --play waving
.\XiaobaDesktop.exe --playroom
.\XiaobaDesktop.exe --lake
.\XiaobaDesktop.exe --notify "Build" "Tests passed" "The report is ready." review
```

Scripts can also send a UTF-8 JSON object to `--notify-json` on standard input. Include `source` and `title`. The optional fields are `text`, `state` and `url`. [Actions](desktop/README.md#让其他软件点播动作) · [Notification examples](desktop/README.md#让其他软件发消息)

**Codex reply alerts** work through a `Stop` hook that calls `XiaobaDesktop.exe --codex-stop`. Put the EXE in a permanent location before registering it. When a session ID is available, use the alert to reopen the conversation. Xiaoba keeps only the latest standard completion alert per conversation. [Hook configuration](desktop/README.md#codex-回答完成提醒) · [Optional read status from Codex and GitHub](desktop/README.md#联动来源的已读状态)

### Optional Codex pet

If you only want Xiaoba in Codex, read `README.txt` in the extracted ZIP and run the following from that folder in PowerShell.

```powershell
& '.\Codex\安装小巴.ps1'
```

The installer copies the local pet to `%USERPROFILE%\.codex\pets\xiaoba` and selects it in `config.toml`. If you set `CODEX_HOME`, it uses that directory as the root. The first time it changes an existing configuration it saves `config.before-xiaoba.toml` and preserves that backup on subsequent runs. Refresh **Settings → Mini & Pets** if needed.

Codex controls animation timing. The local installer leaves notification hooks and account-synced pets untouched. The games, focus timer and message center run in the Windows app.

## Updates and removal

The updater checks stable releases only. Download previews manually. When stable v2.0.0 is available, you can install it from the preview using **检查更新** (Check for updates).

Since v1.5.0, Xiaoba checks GitHub for releases automatically. Choose **更新并重启** (Update and restart) to install one. In **偏好设置**, use **检查更新** to check manually or turn off **自动检查更新**. Updates replace the Windows EXE in place and preserve your local data. [Update behavior and recovery](desktop/README.md#检查更新)

For v1.4.3 or earlier, quit from the tray and replace the old EXE once with the new one from the extracted ZIP. Use the release ZIP when sharing Xiaoba. GitHub’s **Code → Download ZIP** contains source files.

To remove the Windows app, quit Xiaoba, remove any hooks you configured and delete the app files. Keep `%LOCALAPPDATA%\XiaobaDesktop` if you want your history.

## Build and test

Use 64-bit Windows, .NET Framework 4.8 and PowerShell. The [script](desktop/build.ps1) validates sprite sizes and frame indexes, then builds the single-file WPF application via [MSBuild](desktop/XiaobaDesktop.csproj). The checked-in PNGs need no Python packages. Re-exporting them with `python desktop/export_art.py` requires Pillow, NumPy and OpenCV.

```powershell
.\desktop\build.ps1
```

Tests and packaging require Python 3.11 or later.

```powershell
python -m unittest discover -s tests -v
python work/release.py
```

The installer tests use temporary homes and Python’s `tomllib` to check configuration, first backups and repeat installs. They use Windows PowerShell 5.1 by default. Set `$env:XIAOBA_TEST_POWERSHELL = 'pwsh'` to test with PowerShell 7. The test processes use `-ExecutionPolicy Bypass` without changing system policy. Installing the pet requires no Python.

### Local pet assets and installer

The [v2 sprite sheet and metadata](work/xiaoba/native) contain nine animation states and 16 gaze directions in an 8-column, 11-row grid of 192 × 208 pixel cells. To regenerate the [animation overview](outputs/xiaoba/completed-contact.png) with Pillow, run the following command.

```powershell
python work/render_xiaoba_contact.py work/xiaoba/native/spritesheet.webp outputs/xiaoba/completed-contact.png
```

After replacing the artwork, review the animation frames and update the SHA-256 in [the installer](work/安装小巴.ps1). To install from source, run `& '.\work\安装小巴.ps1'` from the repository root. Keep `Update-XiaobaConfig.ps1` and `xiaoba/native/` alongside the installer.

The installer handles quoted keys and table names, indentation and files without a final newline. It preserves comments and unrelated multiline strings, uses temporary files in the same directory and skips unchanged configuration. Convert root-level `desktop.xxx` keys or inline tables to a `[desktop]` table before installing. Duplicate desktop tables, repeated pet settings and unsupported multiline values for those settings stop installation.

### Prepare a release

1. In [Program.cs](desktop/Program.cs), set `AssemblyVersion` and `AssemblyFileVersion` to the same `X.Y.Z.0`. Set `AssemblyInformationalVersion` to `X.Y.Z` or `X.Y.Z-preview.N`. Start [CHANGELOG.md](CHANGELOG.md) with the full release name, for example `## v2.0.0-preview.12`.
2. Run `python work/release.py`. It checks versions, sprite dimensions, gaze mappings, checksums and the archive’s exact contents. It extracts the ZIP, checks the packaged EXE’s version and installs the pet into a temporary `CODEX_HOME`. Verified files land in `dist/`.
3. [GitHub Actions](.github/workflows/windows.yml) runs tests and uploads artifacts on branch pushes, pull requests and manual runs. A matching `vX.Y.Z` tag publishes the verified ZIP under both a versioned name and `Xiaoba-Windows-Codex.zip`, each with a SHA-256 file. A `vX.Y.Z-preview.N` tag publishes the versioned ZIP and checksum as a prerelease, leaving the stable download links unchanged.

[Desktop context and memory](docs/desktop-intelligence.md) · [Research and validation](docs/research-1.3.0.md) · [Engineering review](docs/review-1.2.0.md)
