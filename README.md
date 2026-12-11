# DSH Floating Chat v0.3.5 · 输入文字遮挡修复版

## v0.3.5 更新

- 将编辑区与附件／发送／停止按钮分成独立的两列，右侧为按钮预留至少 88 CSS px 的布局空间，并根据按钮实际宽度扩展。左侧输入宽度自动收缩，列间保留 6 px，避免文字伸入按钮区域。
- 修正原生工具栏可能存在的绝对定位、固定宽度及内部容器溢出问题；仅作用于悬浮模式中识别的输入区与操作按钮。长文本自动换行，达到高度上限后可继续垂直滚动；原生输入法及按钮处理逻辑保持不变。
- 在 Chromium 的模拟 DSH DOM 中验证 300、361、436、600 px 宽度，中文及长连续文本均不进入附件按钮区域；同时通过原有横排按钮、审批控件、运行/统计栏和重复 UI 切换测试。
- 本版只调整前端布局，不改变 v0.3.4 的原生窗口控制与已保存设置。真实 DSH 客户端仍需验证。

## v0.3.4 更新（保留）

- 悬浮模式隐藏会话底部的「深度求索中」运行计时行，以及输入框下方的轮次、步骤、速度、Token 和上下文占用统计栏。兼容新旧 `data-composer-stat` / `data-composer-stats` 标记及 `data-composer-dock`。恢复正常界面即恢复展示。
- 压缩输入卡片和原生 composer seat 的上下内边距，移除原生渐变遮罩留下的视觉空间。保留输入框自适应高度，附件与发送／停止按钮保持横排。
- 隐藏的只是展示信息，不中断生成，不影响统计记账；工具审批、提问和计划审核等独立原生交互保留。
- 修复正常模式恢复后丢失已识别窗口的问题：在本次 Host 生命周期内记住已验证的 HWND、进程 ID、线程 ID、进程启动时间及窗口类；再次进入优先校验并复用。若窗口重建，则从仍存活的已验证 DSH 进程或原来的严格进程祖先范围内重新查找。不按任意应用的窗口标题匹配；多窗口不明确时拒绝操作。没有把 HWND 写入磁盘。
- 恢复时检查窗口可见性，重新进入时短暂重试窗口发现，适配 Electron 异步窗口恢复。已保存的尺寸、透明度、快捷键及吸附行为沿用 v0.3.3。

## 安装

先恢复正常界面，禁用或卸载旧版，安装 `dsh-floating-chat-0.3.5.tgz`（无需解压），完全退出 DSH（包括托盘）后重新启动。旧偏好设置保留。

## 验收步骤

1. 打开聊天页面，进入悬浮。
2. 点击右下角恢复，再点进入悬浮，连续测试至少 3 次。
3. 再用自定义切换快捷键重复进入和恢复；测试隐藏后恢复。
4. 在生成过程中确认输入区无额外运行状态/统计栏，停止按钮及附件可用。恢复正常界面后确认统计栏和运行状态正常显示。
5. 如果再次进入失败，记录 DSH 版本、完整报错以及正常界面是否可见、有无多个 DSH 主窗口；不要强杀正在执行任务的客户端。

## 测试及限制

已通过 Node 语法、插件注册和原生窗口缓存代码结构检查；真实 Chromium 模拟 DSH DOM 的输入自适应、横排按钮、运行状态和新旧统计栏隐藏、审批按钮可用、三次 UI 切换恢复测试全部通过。

没有真实 Windows 客户端，本版 C# 未在此环境编译或实机运行，不能宣称 Windows 的重复进入问题已实测解决。源码附 `test-native.ps1`，可在 Windows PowerShell 5.1 运行 35 项纯几何、快捷键及窗口身份判断测试（不会修改窗口）；实际 HWND 生命周期仍需要上述实机验收。

插件不修改 DSH 安装文件、不注入其他进程、不开放调试端口，不改变模型请求或会话数据。目标最小尺寸仍为 300×300 DIP，受 Electron 原生限制影响。偏好文件为 `%LOCALAPPDATA%\\dsh-floating-chat\\settings.json`。

参考：
- https://github.com/deepseek-ai/deepseek-harness/blob/master/packages/client/ui-chat/README.md
- https://github.com/deepseek-ai/deepseek-harness/blob/master/packages/client/ui-conversation/src/client/skeleton/ConversationRoot.module.css
- https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-iswindow
- https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-getwindowtextw

License: MIT
