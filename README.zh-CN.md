# 小巴桌宠 · Xiaoba Desktop Pet

[**English**](README.md) · **中文**

**[下载 Windows 2.0 预览版 v2.0.0-preview.10（ZIP）](https://github.com/cwrt310/xiaoba-desktop-pet/releases/download/v2.0.0-preview.10/Xiaoba-v2.0.0-preview.10-Windows-Codex.zip)** · [预览版 SHA-256](https://github.com/cwrt310/xiaoba-desktop-pet/releases/download/v2.0.0-preview.10/Xiaoba-v2.0.0-preview.10-Windows-Codex.zip.sha256) · [看看小巴的小屋](#小屋预览版)

**[下载 Windows 最新正式版（ZIP）](https://github.com/cwrt310/xiaoba-desktop-pet/releases/latest/download/Xiaoba-Windows-Codex.zip)** · [SHA-256 校验文件](https://github.com/cwrt310/xiaoba-desktop-pet/releases/latest/download/Xiaoba-Windows-Codex.zip.sha256) · [正式版发布页](https://github.com/cwrt310/xiaoba-desktop-pet/releases/latest)

想用小屋、换装和小巴助手，请选上面的 **2.0 预览版**。GitHub 的 Latest 标签和程序内的「检查更新」只跟踪正式版。安装 2.0 预览版后，更新检查会跳过较低版本。

<img align="right" width="144" src="outputs/xiaoba/idle-preview.gif" alt="小巴歪头眨眼的待机动画">

摸摸小巴的头，和她一起去星湖夜钓。下次专注时，就能看着钓到的鱼在水族箱里游来游去。小巴可以离线陪你。接入 Codex 后，她会在回复完成时弹出气泡，点一下就能回到原对话。

**完整解压后，双击 `Windows/XiaobaDesktop.exe` 即可启动。** Windows 独立版使用 .NET Framework 4.8，无需安装 Codex。界面和指令均为简体中文，下面的示例可以直接复制到面板中使用。更多操作见 [Windows 版完整指南](desktop/README.md)。

[快速开始](#快速开始) · [一起玩](#一起玩) · [接入其他软件](#接入其他软件) · [构建和测试](#构建和测试) · [更新记录](CHANGELOG.md)

## 快速开始

点头顶，小巴会歪头冒出一颗心。点身体，她会挥手，双击就会跳起来。按住拖动，松手时她会顺势晃一下站稳，下次启动还记得这个位置。找不到她时，双击托盘图标就能找回。

![小巴和桌面快捷菜单](docs/quick-desktop.png)

- **右键点小巴或托盘图标**打开快捷菜单。点「全部动作」查看 20 个桌面动作（正式版 15 个）。右上角的「偏好设置」可以调整提醒和主动互动。
- **按住 Ctrl 在小巴身上滚动滚轮**，或点菜单底部的 − / +，可在 100% 到 200% 之间调整大小。点百分比恢复默认的 125%。
- **中键点小巴**打开陪伴面板。正式版有四个页面，预览版在同一窗口增加了第五页「小屋」。关闭窗口后，小巴和计时器仍会继续运行。

| 面板快捷键 | 页面 | 可以做什么 |
| --- | --- | --- |
| `Ctrl+1` | 陪伴面板 | 开始专注、设置提醒、管理待办 |
| `Ctrl+2` | 消息中心 | 搜索消息、把消息转为待办 |
| `Ctrl+3` | 感知与记忆 | 查看静默原因、编辑已保存的记忆 |
| `Ctrl+4` | 一起玩 | 消除鱼群、去星湖夜钓或看水族箱 |
| `Ctrl+5` | 小屋（预览版） | 陪小巴玩、布置小屋、翻看日记 |

[未读卡片](docs/recent-4.png) · [消息中心](docs/center.png) · [全部动作](docs/quick-actions.png) · [偏好设置](docs/quick-settings.png)

[2.0 分阶段计划](docs/roadmap-2.0.md) · [助手权限](docs/assistant-access.png) · [成长相册与换电脑](#成长相册与换电脑)

## 小巴助手（Windows 预览版）

中键点小巴，在陪伴面板点「小巴助手」查看今日简报。第一次用时，按 `Ctrl+3`，点「小巴助手」进入[权限管理](docs/assistant-access.png)。五项新功能默认关闭，按需开启，都可以离线用。

[<img src="docs/assistant-today.png" width="320" alt="今日简报显示构建失败和两条待处理消息">](docs/assistant-today.png) [<img src="docs/assistant-diary.png" width="320" alt="用一条选中的长期记忆和今日专注轮数写成的陪伴日记">](docs/assistant-diary.png)

- **今日简报**只汇总小巴收到的未读消息。今天需要处理的最多显示三条，失败优先，点标题可查看原文。更早的积压单独计数。看简报不会标为已读。
- **构建结果提醒**开启后会显示一段可复制到 PowerShell 构建脚本的代码。只接收退出码和可选项目名，不读取构建日志。[构建接入示例](desktop/README.md#让构建脚本报告结果)
- **学习专注习惯**按时长和时段累计完成次数。三轮后可以一键按习惯开始下一轮。手动保存的偏好优先，例如 `默认专注40分钟`。统计和长期记忆可分别查看和删除。
- **工作日会议静默**按你设定的时段收起提醒。Windows 报告的演示和全屏游戏状态由「环境感知」单独控制。两者都不需要麦克风或日历。
- **陪伴日记**用你勾选的一至三条长期记忆和今天的专注统计在本机写成。离开助手就清除这一页，小屋原有的到访记录单独保留。

**模型问答**每次打开助手都要单独授权。可以接入本机的 [Ollama](https://docs.ollama.com/api/openai-compatibility) 或自选兼容 Chat Completions 的 HTTPS 服务。先预览地址、模型和正文，再确认发送。不会自动附加消息或记忆。外部服务可能收费，离开助手会清除密钥和问答。[模型设置说明](desktop/README.md#可选的模型问答)

## 成长相册与换电脑

在预览版按 `Ctrl+5` 进小屋，点屋名旁的「相伴 N 天」。已有到访日期都会计入，每天最多一次，中断不清零。第 1、3、7、14、30、100、365 天各有一张不同的湖畔来信。点「保存图片」可导出含昵称、日期和累计数字的 PNG。

[<img src="docs/album-greeting.png" width="320" alt="戴桃花结的小巴送心心，书架下挂着小鲸">](docs/album-greeting.png) [<img src="docs/album-year.png" width="320" alt="模拟存档第 365 天的纪念照和回忆录">](docs/album-year.png)

第 3 天会「送心心」，第 7 天能戴上或摘下桃花结，第 14 天书架下会多一只小鲸。百日来信和第 365 天的回忆录会用到已经存下的互动次数。上图使用模拟存档。

**换电脑前**在「小屋 → 日记 → 换电脑」定位迁移工具，从托盘退出小巴。右键解压后的 `Windows/Transfer-Xiaoba.ps1`，选择「使用 PowerShell 运行」。原电脑选「是」导出，新电脑选「否」恢复自己的 `.xiaoba` 文件。恢复前会备份已有进度。文件含昵称、小屋日记、发带偏好、衣服、家具布置、钓鱼、鱼群派对和传星记录，请妥善保管。「心事」里的性格、偏爱、回忆和画夹（`room-sketches.txt`）只保存在本机。消息、待办、长期记忆、助手权限、密钥和专注习惯也不随包迁移。[完整迁移说明](desktop/README.md#换电脑与备份)

## 小屋预览版

[看小巴找灵感、画一张小画](docs/xiaoba-sketch.mp4) · [同一段回忆，三种选择 · 17 秒性格对照演示](docs/xiaoba-nature.mp4)（模拟存档，略去空闲等待）

先从托盘退出小巴，把预览包解压到单独的文件夹，再双击里面的 `Windows/XiaobaDesktop.exe`。右键小巴选「小屋」，在面板按 `Ctrl+5`，或运行 `XiaobaDesktop.exe --room`。两个版本共用本机数据。想换回正式版时，退出预览版，再启动原来的程序即可。

**和小巴一起画画。** 没有计时时，点「小屋 → 心事 → 让小巴画一张」。空闲时她也可能自己找灵感，观察一会儿再去书桌作画。七种手绘风小画里有小鱼、月亮、杯口的云、星星书签、花朵、雨点和鲸鱼。画完前可以点「添颗星」，也可以静静看她画完。

[<img src="docs/sketch-complete.png" width="320" alt="小巴展示刚画好的作品">](docs/sketch-complete.png) [<img src="docs/sketch-shelf.png" width="320" alt="在心事里翻看画夹">](docs/sketch-shelf.png)

回到「心事」翻画夹。每天只收好第一幅完成的画，保留最近七幅。当天点「再画一张预览」不会替换原画。画画、心情和桌面回应都在本机离线完成，无需大模型。

**小巴的性格从相处中慢慢养成。** 在不同的日子点书桌陪她读书，或完成专注，她可能更常安静陪读。摸摸头、请她喝茶，她可能更喜欢亲近。挪动家具并保存、传星接球，或给收进画夹的画添星，都可能让她更爱探索。每类经历每天只记一次。最近 14 个互动日影响更大，隔多久再来都不会退步。

[<img src="docs/room-thoughts.png" width="320" alt="小屋里的心事和相处记录">](docs/room-thoughts.png) [<img src="docs/room-wing.png" width="320" alt="蝴蝶绕着小巴飞舞">](docs/room-wing.png)

**看看她现在的心情。** 摸头后，「心事」旁可能显示「害羞」，看过鱼后又变成「好奇」。心情也会影响她接下来想做什么。在桌面开启「空闲时自己玩」，摸头或完成专注后，过一会儿她可能按自己的性格写几笔、探头看你，或把钓到的小鱼带回来给你看。

**打开「心事」**，看看她喜欢哪个角落。昨天你请她喝茶，今天她可能想给你泡一杯。看鱼时被叫走，她也可能回来接着数。白天空闲时偶尔会飞来一只蝴蝶，也可以点「一起看蝴蝶」。展开「记忆设置」能核对相处天数。暂停记忆时保留旧画，暂时不画新画。「清除这份记忆」也会清空画夹，保留布置、日记和相册。[操作指南](desktop/README.md#小巴的心事) · [性格如何养成](docs/personality.md)

**忙完了，收下一颗星星。** 新建待办满 24 小时，或为它完成累计 50 分钟专注，点「完成」时小巴会庆祝。独立专注满 50 分钟自然结束时也能看到。免打扰时不会播放庆祝或主动招来蝴蝶。

[看 23 秒演示，拖动鱼缸和盆栽后小巴会走过去](docs/xiaoba-layout.mp4)

**在完整小屋里按住家具直接拖动**。书桌、小床、盆栽、鱼缸、吊灯、地毯和茶杯都能移动。松开进入预览，绿圈标出小巴会站的位置。点「试互动」看她走过去，满意再「保存」，也可以「取消」还原。

物品叠在一起时，进「装扮 → 布置」点物件名选中，用方向键微调，按住 Shift 可以大步移动。按 `Ctrl+Z` 撤销一步，「归位」还原选中的物件，「全部归位」重置七件物品的位置。悬浮时请先展开小屋再布置。移动过家具的存档请用 Preview 7 或更新的换机工具迁移。

[<img src="docs/room-layout.png" width="320" alt="把鱼缸拖到窗边">](docs/room-layout.png) [<img src="docs/room-watch.png" width="320" alt="小巴走到移动后的鱼缸旁看鱼">](docs/room-watch.png)

走到近处时，小巴会正面挪几小步。走远些时，她会转身迈步，到家具旁再减速站稳，发饰也会跟着动。小巴会去看鱼、给盆栽浇水、抬头赏灯，还会坐在地毯上休息。点场景里的鱼缸让她过去看鱼，操作栏的「鱼缸」按钮仍能打开水族箱。

[七日试用手记与反馈入口](docs/preview-feedback.md) · 自愿填写，小屋不自动收集反馈。

- **日常**　点「读书小憩」让小巴去书桌边，读完这一页、合上书、伸个懒腰，再走到窗边喝茶。还可以点播晨起梳妆、窗边听雨、湖边钓鱼和夜读入眠。点「结束这段」或叫她过来即可打断。[看 23 秒演示](docs/xiaoba-reading.mp4)
- **装扮**　衣橱里有原装、樱花裙、薄荷水手服和星夜礼裙。你可以试摆书桌、鱼缸、灯光，换一块地毯，再给窗外添点雨。点「撤销」回退一步，「取消」放弃修改。「保存」后，桌面上的小巴也会穿上新衣。
- **安静陪伴**　打开「空闲时自己玩」，小巴会参考本机时段和互动习惯安排活动。专注时只会安静地读书、写字和喝茶。听雨不需要定位，自主钓鱼不会计入图鉴。打开「装扮 → 收藏」查看已点亮的物件。

[<img src="docs/room-daily.png" width="258" alt="点播窗边听雨">](docs/room-daily.png) [<img src="docs/room-closet.png" width="258" alt="试穿薄荷水手服">](docs/room-closet.png) [<img src="docs/room-decor.png" width="258" alt="书桌、鱼缸和灯光位置预览">](docs/room-decor.png)

[<img src="docs/room.png" width="320" alt="小巴的小屋里有书桌、床和水族箱">](docs/room.png) [<img src="docs/room-diary.png" width="320" alt="小屋日记中的到访日期和当天互动">](docs/room-diary.png)

**和小巴传星。** 点「传星」或书架上的金色星星。光圈亮起时，点星星或在游戏区域按空格接住。试试把它拖到另一边再松手，小巴会跑过去跳起来接。没接住也没关系，点地上的星星就能继续，下一次她会抛得慢些。切出窗口暂停，按 `Esc` 结束。日记里可以看到最高连击。

[<img src="docs/room-star.png" width="320" alt="点亮着光圈的星星接球">](docs/room-star.png) [<img src="docs/room-chase.png" width="320" alt="小巴跑向你抛出星星的位置">](docs/room-chase.png)

**叫小巴过来。** 点地毯的空处，她会走过去冲你挥手。手动互动后，她会多歇一会儿，夜里不主动招手。

**想一边工作一边看小巴？** 点「悬浮」，原面板就会缩成置顶小窗。拖动昵称可以挪位置，点重叠方框切换三档大小，下次悬浮会记住位置和尺寸。双击昵称回到完整面板。

**让小巴陪你专注。** 点计时器开始、暂停或继续，点旁边的箭头选时长或休息。到点后在屋里选「休息」或「再专注」，不选就保持空闲。提示两分钟后收起，简报保留在消息中心。

![带有专注计时器的悬浮小屋](docs/room-float.png) ![专注结束后，可休息或再来一轮](docs/room-done-small.png)

**和小巴一起养花。** 完成一轮专注，当天回小屋看看，累计三天就能盛开。之前的小屋专注日也算，隔几天没来也不会掉进度。点[花盆或「浇花」](docs/room-water.png)。等水落进花盆，窗边花会预览下一阶段 15 秒，点 **×** 或按 **Esc** 可提前收起。鼠标停在花期进度上，可以并排看四个阶段。浇花不增加专注天数。[看 16 秒演示，小巴放下茶杯，走到窗边浇花](docs/xiaoba-water.mp4)。

点窗户，小巴会慢慢挥手。点床，她会走过去[盖好星星被](docs/room-bed.png)。再摸摸头，爱心就会冒出来。窗外的小船也会随水波轻轻晃动，夜晚偶尔能看见流星。

**每天最多攒 5 颗星光。** 进小屋、点小巴摸摸头、点茶杯陪她喝茶，各得 1 颗。完成一轮专注，或在鱼群派对赢得海星，当天再回小屋，每项可再得 1 颗。累计 **3、8、18 颗**时，窗边灯串、星星灯和纸鹤会依次出现。隔几天再来也不会扣星光。

点「日记」查看最近 30 个到访日的摘要。日记保存在本机 `%LOCALAPPDATA%\XiaobaDesktop\room.json`，更早的记录只保留日期和已获得的星光标记，用来避免重复计分。小屋可以离线使用，不上传使用统计。

## 一起玩

从 v1.7.0 起，右键菜单里的「一起钓鱼」改为「一起玩」，也可以用启动参数 `--playroom` 打开。首次进入默认显示「鱼群派对」，点页内的三个按钮可以切换玩法。在同一面板按 `Ctrl+4` 会回到上次玩的项目。三项都可以离线使用，无需额外权限。

[<img src="docs/shoal.png" width="320" alt="鱼群派对的 6 × 6 棋盘，右侧显示小巴、得分和剩余步数">](docs/shoal.png) [<img src="docs/garden.png" width="320" alt="水族箱里的鱼、喂食按钮和专注计时器">](docs/garden.png)

### 鱼群派对

在 6 × 6 棋盘上找到上下左右相连的两条或更多同类鱼，点其中一条就能一起消除。连成五条或更多时，全盘同类鱼一起消失。**每局 10 步，不限时**。达到 300、500、700 分分别获得一、二、三星。可以点「小巴提示」找鱼群，每局在走完最后一步前可撤销一次。

「每日挑战」当天开局相同，按本机时间在午夜换题。「自由玩」每局随机。两种进度分别保存在本机 `shoal.json`，关窗后可以接着玩。

### 水族箱

星湖里钓到过的鱼每种会游来一条，还没钓到鱼时有小金鱼作客。点水面可以投喂。水族箱与陪伴面板共用一个计时器，可以直接开始、暂停、继续或结束专注。

在鱼群派对任一模式走完 10 步并获得至少一星，就会有粉色海星来作伴。完成一整轮专注，还能看到珍珠贝。两种装饰都会留到当天午夜。

[操作和存档](desktop/README.md#一起玩) · [「一起玩」设计参考](docs/playroom-notes.md)

### 星湖夜钓

在「一起玩」中选「星湖夜钓」，也可以用启动参数 `--lake` 直达星湖。

<img src="docs/lake.png" width="520" alt="小巴站在星湖边的木栈桥上，迎着月光钓鱼">

1. **抛竿**　点画面、点「抛竿」或按空格。
2. **提竿**　看到金色感叹号时再点一下或按一次空格。错过了就再等等，鱼还会咬钩。
3. **收线**　按住鼠标左键或空格，白点往右走，松开往左走。尽量让白点留在绿色区域。想轻松点，可以打开「小巴帮忙」，让她来收线。

切到其他页面或窗口时钓鱼会暂停，关掉面板就结束本局。本机 `fishing.json` 记录 6 种鱼各自的数量和最大体长（厘米），关窗后仍保留。

[收线画面](docs/lake-reel.png) · [看看钓上来的鱼](docs/lake-catch.png) · [星湖图鉴](docs/lake-book.png) · [玩法与存档](desktop/README.md#星湖夜钓) · [设计参考](docs/lake-notes.md)

原来的桌面钓鱼保留在「全部动作 → 钓鱼」。浮漂旁出现金色感叹号时点一下小巴，就有机会钓到小金鱼。金鱼单独计数，退出程序后清零。

![小巴写笔记、喝茶和钓起金鱼的 Windows 动画](docs/xiaoba-activities.gif)

## 专注、待办和提醒

在「陪伴面板」输入一条指令，按回车或点「发送」。指令识别、搜索和排序都在本机完成，无需模型密钥。

| 输入 | 小巴会做什么 |
| --- | --- |
| `长期记住 默认专注40分钟` | 把默认专注时长改成 40 分钟 |
| `开始专注` | 按刚保存的默认时长开始计时 |
| `陪我专注25分钟 写报告` | 本次按 25 分钟计时，保留默认设置 |
| `10分钟后提醒我喝水` | 10 分钟后提醒你喝水 |
| `记住 明天交图` | 在清单里加一条待办 |
| `一起玩`、`鱼群派对` 或 `消除` | 打开鱼群派对 |
| `一起钓鱼` | 打开星湖夜钓 |
| `看鱼` 或 `水族箱` | 打开水族箱 |
| `小屋` 或 `回家` | 进入小屋（预览版） |

点小巴旁边的倒计时回到面板，再点「暂停」或「继续」。专注时小巴会静默收件，点信封仍可看未读。点「下一步」可以看一条基于计时、未读和待办的建议。

<img src="docs/companion.png" width="320" alt="陪伴面板中的专注计时、演示消息和待办清单"> <img src="docs/mind.png" width="320" alt="环境感知、聊天通知和本机记忆">

### 找消息、转为待办

点信封 →「搜索全部消息」，试试输入 `今天失败的`、`昨天未读的` 或 `来自 Codex 的未读消息`。

- 「近期消息」显示最近 7 天的记录，并保留更早的未读、失败和待处理项。查找旧消息可以直接搜索或选「全部历史」。
- 「需关注」列出未读的失败与待处理任务。右下角「全部已读」一次处理所有来源，点「撤销」可以恢复上一次批量操作改动的未读状态。
- 选中一条消息，点「转为待办」，在陪伴面板改好标题。按 `Ctrl+2` 回到原来的搜索结果和消息详情，再按 `Ctrl+1` 继续编辑草稿，点「发送」才会保存待办。

### 静默收件与本机数据

默认情况下，Windows 报告不宜打扰或电脑空闲 5 分钟后，小巴会暂停主动动作，静默收件。在系统支持时，她也会跟随 Windows 专注和通知限制。系统无法识别所有共享屏幕场景，重要演示前可以手动打开「免打扰 1 小时」。回来后，[简报](docs/return-digest.png)会按来源汇总未读提醒，点「查看需关注」就能找到失败和待处理的任务。

在「感知与记忆」中可以查看静默原因、编辑或删除[长期记忆](docs/mind-focus.png)。小巴只把你明确保存的内容记入长期记忆。消息、偏好和游戏记录保存在 `%LOCALAPPDATA%\XiaobaDesktop`。待办和记忆使用明文文件，请避免写入敏感信息。

**QQ 和微信** 在「感知与记忆 → 聊天通知」中分别开启，默认关闭。Windows 的授权覆盖全部系统通知。小巴在本机筛选进入系统通知中心的提醒，每个应用合并为一条，不保存联系人和聊天正文。如果客户端只弹自己的窗口，可试试微软「手机连接」转发。[接入步骤、权限和兼容性](desktop/README.md#qq-和微信通知)

## 接入其他软件

在解压后的 `Windows` 文件夹中打开 PowerShell，试试点播动作、去星湖钓鱼或推送一条消息。

```powershell
.\XiaobaDesktop.exe --play waving
.\XiaobaDesktop.exe --playroom
.\XiaobaDesktop.exe --lake
.\XiaobaDesktop.exe --notify "构建工具" "测试通过" "报告已生成。" review
```

脚本也可以通过 `--notify-json` 从标准输入传入 UTF-8 JSON 对象。必填字段为 `source` 和 `title`，可选字段为 `text`、`state`、`url`。[动作指令](desktop/README.md#让其他软件点播动作) · [消息示例](desktop/README.md#让其他软件发消息)

**Codex 回复完成提醒** 由 `Stop` 钩子调用 `XiaobaDesktop.exe --codex-stop` 触发。先将 EXE 放在固定位置，再配置钩子。收到有效会话编号时，可从提醒回到原对话。同一会话的普通回复完成提醒只显示最新一条。[配置示例](desktop/README.md#codex-回答完成提醒) · [联动 Codex 和 GitHub 的已读状态](desktop/README.md#联动来源的已读状态)

### 可选的 Codex 本地外观

如果只想在 Codex 里用小巴，阅读包内 `README.txt` 后，在解压目录打开 PowerShell，运行以下命令。

```powershell
& '.\Codex\安装小巴.ps1'
```

脚本会将小巴复制到当前用户的 `%USERPROFILE%\.codex\pets\xiaoba`，并在 `config.toml` 中选中、显示小巴。设置了 `CODEX_HOME` 时使用该目录作为根目录。首次实际修改已有配置时，脚本会将原配置备份到 `config.before-xiaoba.toml`，后续不会覆盖这份备份。安装后如未立即显示，在 Codex 的 **Settings → Mini & Pets** 中刷新。

Codex 决定动作触发时机和播放速度。安装本地外观不会注册消息钩子或更新账号同步的宠物。小游戏、专注计时和消息中心由 Windows 独立版提供。

## 更新和卸载

程序只检查正式版更新，试用预览版需要手动下载。等 v2.0.0 正式版发布后，可以在预览版里点「检查更新」升级到正式版。

从 v1.5.0 开始，小巴会自动检查 GitHub 上的新版本。收到提醒后，点「更新并重启」即可升级。右键小巴进入「偏好设置」，可点「检查更新」或关闭「自动检查更新」。更新只替换原位置的 Windows 程序，保留本机数据。[检查频率、更新范围和失败处理](desktop/README.md#检查更新)

从 v1.4.3 或更早版本升级时，需要手动更新一次。从托盘退出小巴，用解压后的新 EXE 替换原文件并启动。给朋友分享时请使用发行包。仓库的 **Code → Download ZIP** 下载的是工程源码，历史素材 ZIP 也不包含当前 Windows 程序。

卸载时，退出程序并移除自己配置的消息回调，再删除程序文件即可。需要保留记录时请保留 `%LOCALAPPDATA%\XiaobaDesktop`。

## 构建和测试

在 64 位 Windows 上使用 .NET Framework 4.8 和 PowerShell。从仓库根目录运行[构建脚本](desktop/build.ps1)，即可将 WPF 程序和动画资源打包为单文件 `outputs/xiaoba/desktop/XiaobaDesktop.exe`。

```powershell
.\desktop\build.ps1
```

测试和打包需要 Python 3.11 或更高版本。

```powershell
python -m unittest discover -s tests -v
python work/release.py
```

安装回归测试使用临时目录和 Python 的 `tomllib` 检查配置、首次备份和重复安装行为。默认使用 Windows PowerShell 5.1，设置 `$env:XIAOBA_TEST_POWERSHELL = 'pwsh'` 可切换到 PowerShell 7。测试进程单独使用 `-ExecutionPolicy Bypass`，不修改系统执行策略。安装本身不依赖 Python。

### 本地图集和安装脚本

[Codex 本地图集](work/xiaoba/native)包含 `pet.json` 和 `spritesheet.webp`。v2 图集为 8 列 × 11 行，单格 192 × 208 像素，包含歪头眨眼待机等九种动画状态和十六个注视方向。装好 Pillow 后，可以用下面的命令重新生成[动作总览](outputs/xiaoba/completed-contact.png)。

```powershell
python work/render_xiaoba_contact.py work/xiaoba/native/spritesheet.webp outputs/xiaoba/completed-contact.png
```

更换图集时，先校验动作图，再更新[安装脚本](work/安装小巴.ps1)中的 SHA-256。从源码安装 Codex 本地外观时，保留 `work/Update-XiaobaConfig.ps1`、安装脚本和 `work/xiaoba/native/` 的相对位置，在仓库根目录运行 `& '.\work\安装小巴.ps1'`。

安装脚本支持带注释或引号的 `[desktop]` 表、缩进和带引号的设置项，以及没有末尾换行的配置。脚本会保留其他设置和多行字符串，重复安装不会重写相同配置。配置通过同目录临时文件替换。如果配置使用根级 `desktop.xxx` 或内联表写法，脚本会在复制宠物前提示改为 `[desktop]` 表。重复表、重复设置项和不支持的多行目标值也会停止安装。

### 准备发版

1. 将 [Program.cs](desktop/Program.cs) 的 `AssemblyVersion` 和 `AssemblyFileVersion` 设为相同的四段版本号 `X.Y.Z.0`，将 `AssemblyInformationalVersion` 设为 `X.Y.Z` 或 `X.Y.Z-preview.N`。在 [CHANGELOG.md](CHANGELOG.md) 顶部写入完整版本号，例如 `## v2.0.0-preview.10`。
2. 运行 `python work/release.py`。打包程序会检查版本号、图集尺寸、注视方向、SHA-256、ZIP 文件清单和内容，再解压同一个 ZIP，运行其中的 EXE 查询版本，并在临时 `CODEX_HOME` 中试装 Codex 本地外观。验证通过后输出到 `dist/`。
3. [GitHub Actions](.github/workflows/windows.yml) 在分支推送、PR 和手动运行时测试并上传构建产物。推送与版本一致的 `vX.Y.Z` 标签后，正式版会同时上传带版本号的 ZIP 和固定文件名 `Xiaoba-Windows-Codex.zip`，各附一份 SHA-256 校验文件。推送 `vX.Y.Z-preview.N` 标签时，仅作为预览版发布带版本号的 ZIP 和校验文件，正式版下载链接保持不变。

[桌面感知、记忆与设计依据](docs/desktop-intelligence.md) · [调研与验证方法](docs/research-1.3.0.md) · [工程检查记录](docs/review-1.2.0.md)
