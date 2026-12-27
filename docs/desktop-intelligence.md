# 小巴什么时候该安静，哪些事值得记住？

Windows v1.4.0 在原有的专注计时、免打扰和未读信封之外，加入了环境感知、长期记忆和按需建议。[感知与记忆面板](mind.png)和[关联记忆提示](mind-focus.png)均使用模拟状态及演示数据。以下区分已实现的行为、设计依据和仍需要真实使用验证的部分。

想象你正投屏讲方案，一条构建失败的消息到了。小巴可以先收好消息，等你点开信封再看详情。第二天你想查“投影接口”，她可以找出你亲手保存的“会议室投影接口是 HDMI”。这两个场景需要不同的信息。前者只需判断当下是否适合提醒，后者只需检索你选择留下的文字。

## 让 Windows 帮忙判断提醒时机

[Iqbal 和 Bailey 的 Oasis 研究](https://www.microsoft.com/en-us/research/publication/oasis-a-framework-for-linking-notification-delivery-to-the-perceptual-structure-of-goal-directed-tasks/)把任务阶段识别与通知调度分开。小巴也可以先读取系统状态，再结合用户设置决定要不要弹气泡。读长文时，手可能几分钟没碰键鼠，思路却还在继续。单凭空闲时长，无法确认任务已经告一段落。

v1.4.0 默认开启感知，只在内存中保留本次运行所需的信号。右键进入「感知与记忆」即可关闭。关闭后停止查询并清除当前采样，不采集键鼠输入内容、窗口标题、截图或剪贴板，不保存活动时间线。

- **长时间无输入时**，让小巴少跑跳，安静待机。[GetLastInputInfo](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-getlastinputinfo) 只提供当前会话最近一次输入的时间，数值还可能倒退。[ActivityWatch 的 Windows 实现](https://github.com/ActivityWatch/aw-watcher-afk/blob/f8224774c11e52e71dc59b4cf202d8b60a71dfc4/aw_watcher_afk/windows.py#L104-L134)处理了计数回绕和时间戳异常。可据此设计测试，避免一次异常就让小巴误以为用户离开了很久。
- **准备弹气泡时**，复查 [SHQueryUserNotificationState](https://learn.microsoft.com/en-us/windows/win32/api/shellapi/nf-shellapi-shqueryusernotificationstate)。全屏切换没有专门的通知事件。建议仅在系统明确允许、手动免打扰和专注静默均已解除时弹出。其他时候保留未读，收起主动动作。恢复后避免逐条补弹。

[微软的状态定义](https://learn.microsoft.com/en-us/windows/win32/api/shellapi/ne-shellapi-query_user_notification_state)里，“忙碌”可能表示全屏或演示，“演示模式”指用户开启了 Windows 演示设置。共享普通窗口时，系统仍可能允许通知。建议面板显示静默原因，并保留一键免打扰，方便投屏前手动确认。

## 让记忆原文可见、可查、可删

[Memory Sandbox](https://arxiv.org/abs/2308.01542) 把会话记忆做成可逐条查看和修改的对象。这个交互原型提供了界面思路，尚不能说明自动提取偏好适合桌宠。建议保留原有待办指令，为长期记忆单设保存入口。只在用户主动保存时把原文写入本机，不从消息或桌面活动推断喜好。

[开源笔记应用 Joplin](https://github.com/laurent22/joplin/blob/b976a52a673b1a5820c663558ae8cb6364fefc32/readme/apps/search.md#L3-L9) 为中文等语言提供专门的检索方式。小规模记录可先用连续字串查找，搜“投影接口”就列出包含这四个字的原文。搜“投影插口”可能查不到，此时提示换词。若多条记录相似，让用户看清全文再选中删除。写入失败时保留原记录，明确提示删除未完成。

## 从系统信号到桌宠行为

[微软的 HAX 交互指南](https://www.microsoft.com/en-us/haxtoolkit/guideline/time-services-based-on-context/)建议权衡服务时机与隐私，并提供全局控制。小巴把采样、决策和展示拆开，环境感知不直接读写用户的记忆。

| 模块 | 输入与输出 | 保留内容 |
| --- | --- | --- |
| [Windows 采样](../desktop/DesktopSignals.cs) | 约 1.5 秒一次，弹窗前复查。仅返回本会话通知状态和空闲时长 | 不写磁盘 |
| [环境决策](../desktop/DesktopContext.cs) | 系统不宜打扰、通知状态未知或超过空闲阈值时静默。恢复后再确认 4 秒，期间再次忙碌就重新等待 | 开关、空闲阈值、是否显示返回简报 |
| [消息收取](../desktop/Messages.cs)与[桌面窗口](../desktop/PetWindow.cs) | 静默时归档未读。恢复后根据实际收下的记录重新排除已读项，临时气泡只给数量 | 消息照常保存在本机，临时汇总不写入消息历史 |
| [指令](../desktop/CompanionCommand.cs)与[记忆](../desktop/MemoryBook.cs) | `记住` 加待办，`长期记住` 保存原文，`回忆` 只查已保存的记忆 | 记忆文件只含标识、原文、最后新增或修改时间 |
| [面板与建议](../desktop/MindPane.cs) | 有计时先处理计时，静默时不给新任务。随后考虑十分钟内的提醒、需关注消息、最早待办与普通未读。接受建议才启动计时或打开列表 | 建议本身不写入记忆 |

当专注和全屏重叠，仍在专注时先保留返回简报。专注结束或暂停后，若不再处于免打扰状态，再检查实际收下的未读。手动免打扰优先。Windows 返回的“可提醒”不能保证此时没有在共享屏幕。

[Park 等人对代理记忆的研究](https://arxiv.org/abs/2304.03442)讨论了相关性、近期性和重要性。小巴的本机检索先比较原文相关度，同分时才选较新的记录。指令不执行记忆文本。只有整条匹配「默认专注40分钟」或「默认休息8分钟」这类固定格式的声明会调整预设，范围为 1 到 120 分钟。同类取最新一条，本轮明确指定时长优先。修改或删除旧偏好不会打断已开始的计时。

检索使用部分中文问法归一化、英文整词和相邻汉字对，没有接入云模型。只能给出本机已有的匹配原文，不能跨软件获取未接入的消息，也无法可靠理解任意同义句。记忆以明文保存在本机，避免输入口令。删除一条记忆不会删掉其他位置原本就有的待办或消息。

## 怎样判断改动有用

1. **验证提醒行为。** 用模拟状态依次覆盖全屏、退出全屏但仍在专注、恢复正常和关闭感知。核对静默期间弹窗数、丢失消息数、关闭后环境查询次数，目标均为零。再用真实投影和窗口共享检查系统状态与实际场景是否一致。
2. **验证记忆更新。** 借鉴 [LongMemEval](https://arxiv.org/abs/2410.10813) 对信息更新和无依据回答的考查，删除旧接口记录，保存新记录，重启后再查。分别统计新记录命中率、旧记录重现次数和无匹配时的误报数。该论文评估对话助手，其分数无法直接衡量中文检索质量。
3. **验证打扰成本。** [Iqbal 和 Horvitz 的两周邮件研究](https://www.microsoft.com/en-us/research/publication/notifications-and-awareness-a-field-study-of-alert-usage-and-preferences/)发现，关闭通知后，有人更专注，也有人更频繁地主动查信。可让参与者交替开关感知，比较阅读和演示时的打扰评分、主动查信次数及发现失败消息的用时，看看少弹窗是否也减少了分心。

本次 Windows 回归共 52 项通过。复现命令为 `python -m unittest discover -s tests -v`。[系统采样测试](../tests/SignalChecks.cs)会调用真实接口并模拟计时回绕。[状态与队列测试](../tests/ContextChecks.cs)覆盖恢复前后的消息、文件占用、免打扰覆盖、偏好回退和关闭后停止采样。[记忆测试](../tests/MemoryChecks.cs)覆盖更新、删除、重启和无匹配。[面板测试](../tests/RuntimeChecks.cs)检查界面布局、关联入口和建议需要用户确认。演示、全屏、锁屏均使用模拟信号，尚未做实机投屏对照或长期用户研究。
