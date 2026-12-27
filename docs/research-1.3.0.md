# 小巴 v1.3.0 · 写报告时，桌宠什么时候该出声？

假设你正写报告，后台接连跑完十次构建，其中一次失败。逐条弹窗会打断思路，彻底关掉提醒又容易漏掉那次失败。小巴的做法是让你先说要专注多久，期间把消息留在信封里，到点再告诉你有几条还没看、其中几条需要处理。

## 从五款 Steam 作品里选了什么

[《虚拟桌宠模拟器》](https://store.steampowered.com/app/1920960/?l=schinese)给摸头、提起等动作配了不同反馈，还允许通过创意工坊扩展互动。[Bongo Cat](https://store.steampowered.com/app/3419430/Bongo_Cat/)让角色跟着按键敲击任务栏。两者都让人一眼看出角色在回应什么。小巴沿用自己的摸头、拖动和挥手动画。点一下她的头顶就能看到回应，写报告时她不会监听其他窗口里的按键。

[Weyrdlets](https://store.steampowered.com/app/2366060/Weyrdlets?l=english)把番茄钟和待办清单放到桌面上。[Spirit City](https://store.steampowered.com/app/2113850/Spirit_City_Lofi_Sessions/?l=english)把专注计时、待办、习惯记录和日记放在同一个虚拟房间里。小巴选了能衔接现有消息中心的两项。计时决定何时汇总消息，待办用来记下看完消息后的下一步。房间装饰和养成奖励留在这次设计范围之外。以上比较依据开发者公开介绍，未使用这些作品的角色、音频或动画素材。

[《萌宠不摸鱼：Lofi猫》](https://store.steampowered.com/app/3714370/?l=schinese)也把专注和钓鱼放在一起。小巴给原来的钓鱼动作加了一个小玩法。看见浮漂旁的金色提示时点一下，鱼就会变成金色。每次启动重新计数，不设每日签到或连续使用要求。专注开始时写笔记、休息时喝茶，动作能让人看出小巴接到了哪条指令。

## 为什么还保留未读信封

[Iqbal 和 Bailey 的 CHI 2008 实验](https://experts.illinois.edu/en/publications/effects-of-intelligent-notification-management-on-users-and-their/)发现，等任务告一段落再送达通知，参与者的挫败感较低，回应也更快。合适的时机还与消息内容有关。[Iqbal 和 Horvitz 的两周邮件研究](https://www.microsoft.com/en-us/research/publication/notifications-and-awareness-a-field-study-of-alert-usage-and-preferences/)发现，关掉提醒后，有些人更专注，也有人更频繁地主动查收邮件。

[Pu 等人的编程助手实验](https://arxiv.org/html/2502.18658v4)也记录到主动建议打断工作。让参与者看清助手正在做什么、针对哪段代码提出建议，有助于减轻干扰。

小巴把[专注的起止](../desktop/FocusClock.cs)交给用户指定。输入 `陪我专注25分钟 写报告` 后，小巴静默收下已接入的消息，失败和待处理项也不弹窗。你随时可以点信封查看。暂停专注或单独计时休息时，消息照常提醒，手动免打扰仍然有效。专注自然结束时，[汇总](../desktop/Companion.cs)统计从开始到到期之间收到且仍未读的消息，单列失败和待处理数。已读的消息仍能搜索。这里的 25 分钟只是示例，研究没有给小巴确定最佳时长。

## 小巴能记住什么

[Zhang 等人的 2025 年预印本](https://arxiv.org/html/2508.07664v1)记录了 18 名中国受访者对 ChatGPT 记忆功能的看法。受访者希望知道系统记住了什么、如何使用，也希望能查看和删除记录。小巴借鉴了这种控制方式。清单只收用户明确添加的内容，不从聊天或消息正文推断偏好。

在 Windows 独立版输入 `记住 明天交图` 会增加一条待办。需要到点提醒，可以输入 `明天早上9点提醒我交图`。两种记录都能查看和移除。提醒到期后转为消息，清单和消息历史分开保存。输入 `搜 昨天未读的` 可以再查记录。[指令按本机规则解析](../desktop/CompanionCommand.cs)，无需模型密钥。遇到 `过会儿提醒我` 这类时间不明的句子，小巴会提示补全。

记录位于 `%LOCALAPPDATA%\XiaobaDesktop`。清单文件 `companion.json` 最多保存 32 项，计时和统计保存在 `focus.json`。这些文件可在本机读取，请避免写入敏感内容。提醒可设在 1 分钟到 7 天后，指定时刻按本机时区换算。小巴退出或电脑睡眠时无法准时弹窗。

## 怎样验证

在仓库根目录运行以下命令可以用真实的一分钟测试跨进程收件。测试使用临时目录，Codex 回调由测试数据模拟。它检查消息是否进入正确的队列，不向你的桌面发送通知。

```powershell
$env:XIAOBA_WALL_CLOCK = '1'
python tests/test_runtime.py RuntimeTests.test_focus_real_senders -v
Remove-Item Env:XIAOBA_WALL_CLOCK
```

通过设置 `XIAOBA_RENDER_DIR`，再运行 `python tests/test_runtime.py -v` 可以取到面板和动作图。预览使用 [WPF 渲染](../tests/RuntimeChecks.cs)，与真实显示器的帧率可能不同。[面板预览](companion.png)用的是演示消息。

1. 在隔离的测试目录里开始一分钟专注，送入八条完成、一条失败和一条待处理消息。读掉一条完成消息，核对期间没有气泡，到点汇总为九条未读，其中各有一条失败和待处理。
2. 建两个定时提醒，删除其中一个，重启后核对只剩另一项。等它到期，再重启一次，检查消息中心仅出现一条对应记录。
3. 若要判断是否真的更少分心，可请参与者交替使用即时提醒与专注汇总，比较主动查信次数、发现失败的用时和主观打扰程度。前两项只能验证程序行为，用户体验仍需实测。
