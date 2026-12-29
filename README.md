# 小巴桌宠 · Xiaoba Desktop Pet

**[⬇ 直接下载 Windows 最新版（ZIP）](https://github.com/cwrt310/xiaoba-desktop-pet/releases/latest/download/Xiaoba-Windows-Codex.zip)** · [SHA-256 校验文件](https://github.com/cwrt310/xiaoba-desktop-pet/releases/latest/download/Xiaoba-Windows-Codex.zip.sha256) · [最新版发布页](https://github.com/cwrt310/xiaoba-desktop-pet/releases/latest)

完整解压后，双击 `Windows/XiaobaDesktop.exe` 即可启动，无需安装 Codex。

从 v1.5.0 开始，小巴会自动检查新版本。收到提醒后，点 **更新并重启** 即可完成升级，也可以右键小巴，在「偏好设置」中手动检查或关闭自动检查。

<img align="right" width="144" src="outputs/xiaoba/idle-preview.gif" alt="小巴桌宠 Xiaoba Desktop Pet 的待机动画">

**小巴是一只可以独立运行的 Windows 桌面宠物。** 点点头、拖着她跑两步，或和她去星湖钓鱼。接入 Codex 后，她会用气泡提醒你回复已完成，点一下就能回到原对话。消息中心支持中文搜索，记录保存在本机。

Xiaoba is an open-source Windows desktop pet with interactive animations, a fishing minigame, context-aware notifications, editable local memory, a focus timer, reminders and optional Codex integration. It runs offline without Codex. A separate Codex pet sprite sheet is included.

[快速开始](#快速开始) · [消息接入和动作指令](desktop/README.md) · [动作总览](outputs/xiaoba/completed-contact.png) · [更新记录](CHANGELOG.md)

## 和小巴一起去星湖夜钓

右键小巴选「一起钓鱼」，或在面板按 `Ctrl+4` 打开「一起玩」。点画面、点按钮或按空格抛竿，看到金色感叹号再按一下提竿。

<img src="docs/lake.png" width="520" alt="Windows 独立版「一起玩」里的星湖夜钓">

收线时，按住让白点往右走，松开往左走，尽量让它留在绿色区域。想轻松点，就点「小巴帮忙」让她收线。湖里有 6 种鱼，图鉴会在本机记下每种鱼钓了多少条、最长有多少厘米。

[看看钓上来的鱼](docs/lake-catch.png) · [玩法与存档](desktop/README.md#星湖夜钓) · [Steam 和 GitHub 上的设计参考](docs/lake-notes.md)

## 快速开始

Windows 独立版与 Codex 外观可以分开用。摸头、拖动松手、探头、犯困和消息中心均由 Windows 独立版提供。仅需 Codex 外观时，阅读包内 `README.txt` 后运行 `Codex/安装小巴.ps1`。

**Windows 快捷操作** 右键小巴或托盘图标打开快捷菜单。中键点小巴直达陪伴面板，按住 Ctrl 滚动滚轮调整大小。右上角的设置按钮可以修改提醒和主动互动偏好。

![小巴旁边的快捷菜单](docs/quick-desktop.png)

[未读卡片](docs/recent-4.png) · [消息中心](docs/center.png) · [全部动作](docs/quick-actions.png) · [偏好设置](docs/quick-settings.png)

**四个页面共用一个窗口。** 点顶部导航或按 `Ctrl+1` 到 `Ctrl+4`，依次切到「陪伴面板」「消息中心」「感知与记忆」「一起玩」。用右键菜单选页或点消息气泡正文，也会在这个窗口打开相应内容。关闭窗口后，小巴仍在桌面，右键即可重新打开。

试试在消息中心选中一条消息，点「转为待办」，在陪伴面板改好标题。按 `Ctrl+2` 可回到原来的搜索结果和消息详情，再按 `Ctrl+1` 继续编辑草稿，点「发送」才会保存待办。

**清理消息**　右下角「全部已读」一次处理所有来源，支持撤销。相同 Codex 对话的标准回复提醒只显示最新一条。「近期消息」显示最近 7 天的记录，并保留更早的未读、失败和待处理项。查找旧消息可直接搜索或选「全部历史」。[了解如何接入外部已读信号](desktop/README.md#联动来源的已读状态)。

<img src="docs/companion.png" width="320" alt="专注、指令、消息简报和待办清单"> <img src="docs/mind.png" width="320" alt="桌面感知和本机记忆">

进入「感知与记忆」可以查看静默原因。Windows 报告不宜打扰或电脑空闲 5 分钟后，小巴停止主动动作，静默收件。在系统支持时也跟随 Windows 专注和通知限制。回来后，[简报](docs/return-digest.png)按来源汇总未读提醒，点击「查看需关注」就能找到失败和待处理的任务。系统无法识别所有共享屏幕场景，重要演示前请开启手动免打扰。

**QQ 和微信**　在「感知与记忆 → 聊天通知」中单独开启，默认关闭。需要 Windows 通知访问权限。只有进入系统通知中心的提醒才可接入，每个应用合并为一条。若客户端只弹自己的窗口，可试试微软「手机连接」转发。小巴不保存联系人或聊天正文。[接入步骤、权限和兼容性](desktop/README.md#qq-和微信通知)

右键「陪伴面板」，输入 `长期记住 默认专注40分钟`，再试试 `开始专注`。明确指定 `陪我专注25分钟 写报告` 时会按这次的时长执行。点「下一步」可以看一条基于计时、未读和待办的建议。点击倒计时可暂停或继续，点信封仍可看未读。原来的桌面钓鱼保留在「全部动作 → 钓鱼」，钓到的金鱼单独计数，不进星湖图鉴。

默认大小为 125%，用快捷菜单底部的 − / + 在 100% 到 200% 间调节，点百分比恢复默认。点信封 →「搜索全部消息」，输入「今天失败的」「昨天未读的」或「来自 Codex 的未读消息」。筛选「需关注」可找出未读的失败与待处理任务。中文指令、检索和排序在本机完成，不需要模型密钥。

![小巴写笔记、喝茶和钓起金鱼的 Windows 动画](docs/xiaoba-activities.gif)

[感知与记忆预览](docs/mind.png) · [专注时查看相关记忆](docs/mind-focus.png) · [陪伴面板预览（演示消息）](docs/companion.png) · [五款 Steam 作品和通知、可控记忆研究给小巴的启发](docs/research-1.3.0.md)

**从 v1.4.3 或更早版本升级** 需要手动更新一次。从托盘退出小巴，用解压后的新 EXE 替换原文件并启动。此后可直接在桌宠内升级。[查看检查频率、更新范围和失败处理](desktop/README.md#检查更新)。

卸载时退出程序并移除自己配置的消息回调，再删除程序文件即可。需要保留记录时请保留 `%LOCALAPPDATA%\XiaobaDesktop` 中的消息目录。

## 接入 Codex 和其他软件

Windows 独立版支持用 `--play` 点播动作，用 `--notify-json` 推送消息，用 `--codex-stop` 接收 Codex 回复完成提醒。[查看配置示例](desktop/README.md)。

**Codex 本地图集**位于 [`work/xiaoba/native`](work/xiaoba/native)，包含 `pet.json` 和 `spritesheet.webp`。v2 图集为 8 列 × 11 行，单格 192×208，包含歪头眨眼待机等九种动画状态及十六个注视方向。宿主决定动作触发时机和播放速度。使用账号同步的宠物时，本地安装和账号更新是两步独立操作。

Windows 上运行 `work/安装小巴.ps1`，会将小巴复制到当前用户的 `.codex/pets/xiaoba`（设置了 `CODEX_HOME` 时使用该目录），并在 `config.toml` 中选中、显示小巴。首次实际修改已有配置时，脚本会将原配置备份到 `config.before-xiaoba.toml`，后续不会覆盖这份备份。安装后如未立即显示，在 Codex 的 Settings > Mini & Pets 中刷新。

从源码安装 Codex 本地外观时，保留 `work/Update-XiaobaConfig.ps1`、安装脚本和 `work/xiaoba/native/` 的相对位置。然后在仓库根目录运行下面的命令。

```powershell
& '.\work\安装小巴.ps1'
```

仓库的 **Code → Download ZIP** 下载的是工程源码。历史素材 ZIP 也不包含当前 Windows 程序。给朋友分享时请使用发行包。

## 构建、验证和发版

[v1.4.0 桌面感知、记忆与设计依据](docs/desktop-intelligence.md) · [v1.3.0 调研与验证方法](docs/research-1.3.0.md) · [v1.2.0 工程检查记录](docs/review-1.2.0.md)

在 Windows 上使用 Python 3.11 以上版本。构建 Windows 单文件只需运行 `./desktop/build.ps1`。打包程序会检查版本号、图集尺寸、十六个注视方向、SHA-256、ZIP 文件清单和内容。它还会解压同一个 ZIP，运行其中的 EXE 查询版本，并在临时 CODEX_HOME 试装 Codex 本地外观。验证通过后输出到 `dist`。

```powershell
python -m unittest discover -s tests -v
python work/release.py
```

以 [Program.cs](desktop/Program.cs) 的 AssemblyVersion 为版本来源，AssemblyFileVersion 与之保持一致。两处均填写四段版本号，末段为 0。在 [CHANGELOG.md](CHANGELOG.md) 顶部填写相同版本的三段式标题，例如 `## v1.1.0`。更换原生图集时，先校验动作图，再同步更新安装脚本中的 SHA-256。

[GitHub Actions](.github/workflows/windows.yml) 在分支推送、PR 和手动运行时测试并上传构建产物。只有向远端推送与版本一致的 `vX.Y.Z` 标签才会触发正式发布。发布任务复核 SHA-256 后，将同一个安装包分别以带版本号的文件名和固定文件名 `Xiaoba-Windows-Codex.zip` 上传，并为两者附上各自的校验文件。GitHub 将新版本标记为 Latest 后，本页顶部的下载和校验链接会自动指向该版本。

安装脚本支持带注释或引号的 `[desktop]` 表、缩进和带引号的设置项，以及没有末尾换行的配置。其他设置和多行字符串会保留；重复安装不会重写相同配置。配置通过同目录临时文件替换，首次备份仍保留。如果配置使用根级 `desktop.xxx` 或内联表写法，脚本会在复制宠物前提示改为 `[desktop]` 表；重复表、重复设置项及不支持的多行目标值也会停止安装。

开发者可用 Python 3.11+ 运行安装回归测试：`python -m unittest discover -s tests -v`。测试只操作临时目录，用 `tomllib` 检查配置结果，并检查首次备份与重复安装行为。默认使用 Windows PowerShell 5.1；设置 `XIAOBA_TEST_POWERSHELL=pwsh` 可切换 PowerShell 7。测试进程单独使用 `-ExecutionPolicy Bypass` 来执行临时复制的本项目脚本，不修改系统执行策略。安装本身不依赖 Python。

[`outputs/xiaoba/completed-contact.png`](outputs/xiaoba/completed-contact.png) 是九种动作的总览，可用 `python work/render_xiaoba_contact.py work/xiaoba/native/spritesheet.webp outputs/xiaoba/completed-contact.png` 重新生成。
