# 小巴 v1.2.0 工程检查记录

检查以 v1.1.0（`f4aff42`）为基准。Windows 独立程序、Codex 本地安装包和账号外观是三个独立环节。本轮只更新前两项的工程代码，账号图集和现有 Hook 定义保持原样。

## 实现与取舍

| 环节 | 发现 | 已做的修改与验证 |
| --- | --- | --- |
| 启动和窗口 | 原窗口固定为 100 × 108。拖到屏幕边缘后可能只剩半个角色。 | 默认 125 × 135，提供五档并记忆。缩放时尽量锁住脚底，松手或改变屏幕配置后收回到可用区域。负坐标屏幕和角落气泡有几何回归。 |
| 动作素材 | 直接放大原有 88 × 95 帧会让边缘发糊。 | 用同一批原始姿势和时序重新采样九组动画，单帧 132 × 143。先复现旧预览并核对数据一致，再导出新版。安装包相应增大，约 16.8 MiB。 |
| 动画时钟 | 持续订阅渲染事件会在同一张贴图上做重复判断。脚底像素取整会导致跳跃途中回抖。 | 连续静止帧使用定时唤醒，密集帧回到渲染时钟，按已过时间选帧。用透明度加权重心平滑跳跃，复用跑步图像转换缓冲区。 |
| 手势 | 小幅慢拖反向会丢失方向。按住时通知也会改写跑步姿态。 | 累计位移，超过 3 个逻辑像素才切换方向。捕获丢失时结束拖动。拖动和站稳期间保留通知气泡，延后外部点播。 |
| 通知与查找 | 队列中普通消息会压住失败提醒。临时文件锁可能导致列表漏项。 | 在前 12 条有效消息中优先展示失败或待处理事项，连续两次优先后取最早一条。文件解锁后补读。批量已读锁定点击时的 ID 集合，确认期间到达的消息保持未读。 |
| 外部调用 | 部分地址能通过 URI 解析，在显示域名时仍会抛异常。 | 验证规范化主机名，新推送拒绝异常网址，旧记录只停用链接。Codex 完成提醒只保留固定文案和合法会话编号。 |
| 安装和发布 | 同名数组表、点键、嵌套表可能与目标设置冲突。校验压缩包本身无法确认解压后脚本能运行。 | 冲突时在复制前停止。保留 BOM 和原行尾，备份失败回滚。校验 WebP 尺寸、方向表、版本及文件清单，再实际解压、运行版本命令并试装到临时目录。 |

## 结果与边界

- 基线 24 项测试通过。新版本共 42 项通过，另用 PowerShell 7 复跑 21 项安装测试。包括 12 条并发推送、24 轮归档与已读竞态、批量已读、时间边界和安装回滚。
- WPF 离屏测试在 100%、125%、150%、200% 渲染倍率下测量了跳跃。新版在中段的最大单帧反向位移均小于 0.01 个逻辑像素。100% 下原版约为 0.956 个逻辑像素，最终版四舍五入到三位小数为 0.000。最高点的可见面积约为起跳时的 99.4%。此项衡量轮廓运动，不能替代真实显示器上的帧率测试。
- 真实 Windows 窗口已检查可见性和响应。多屏热插拔只验证了几何算法，未做物理插拔测试。未做长时间耗电、内存或高刷新率显示器实测。高分辨率贴图增加了解码负担，不能仅凭回调次数推算 CPU 降幅。
- “智能”部分在本机按日期、状态、来源和关键词执行规则，不联网推理。小巴只接收已对接的消息。Codex 内置版的动画时机、账号图集和窗口大小由宿主管理。

## 参考与复查

- [VPet 的动作处理](https://github.com/LorisYounger/VPet/blob/main/VPet-Simulator.Core/Display/MainDisplay.cs) 和 [VS Code Pets 的状态定义](https://github.com/tonybaloney/vscode-pets/blob/main/src/panel/states.ts) 把触摸、移动、休息等行为分开处理。本项目沿用自己的角色与动作，优先解决手势和通知之间的冲突。
- 对照 [WPF 渲染回调](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/graphics-multimedia/how-to-render-on-a-per-frame-interval-using-compositiontarget)、[定时器调度](https://learn.microsoft.com/en-us/dotnet/api/system.windows.threading.dispatchertimer)和[列表容器回收](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/advanced/optimizing-performance-controls)，分别处理动作计时、静止帧和长列表。
- 依据 [Windows 文件事件说明](https://learn.microsoft.com/en-us/dotnet/api/system.io.filesystemwatcher.created)合并重复通知并保留补读。对照 [Codex Hooks](https://learn.chatgpt.com/docs/hooks)、[TOML 规范](https://toml.io/en/v1.0.0)和 [WebP 规范](https://developers.google.com/speed/webp/docs/riff_container)核查输入、键冲突和图集格式。

在 Windows 仓库根目录复查时使用以下命令。最后一行只验证本地版本和生成安装包，不创建 Git 标签。

```powershell
python -m unittest discover -s tests -v
$env:XIAOBA_TEST_POWERSHELL = 'pwsh'
python tests/test_install.py -v
python work/release.py --tag v1.2.0
```
