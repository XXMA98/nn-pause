# NN Pause · NN 退游助手

A Windows tray helper for PUBG players who use NN. It waits for a reconnect and an idle desktop before trying to pause the NN timer. This source preview includes an offline test. Live automation needs local UI templates, which are not distributed here.

退出《绝地求生》后，按时计费的加速器可能还在运行。助手监测 TslGame 进程，默认给重连留出 15 秒，同时要求桌面连续空闲 5 秒。处理时会恢复 NN 窗口并移动鼠标。重新开局或按住 Esc 可取消本轮。

**目前是源码预览版。** 公开代码基于个人版 1.0.3，未附带客户端界面模板、图标、个人配置或安装器。没有本地模板时，常规启动会提前退出。请勿用模拟数据驱动真实点击。项目独立开发，与 NN 和 PUBG 官方无关联。

## 离线检查

在带有 .NET Framework 4.x 编译器的 64 位 Windows 上，用 PowerShell 在仓库根目录运行以下命令。

```powershell
Clear-Host
.\check.ps1
```

脚本在临时目录编译 Watch.cs，使用合成的暂停符号验证红底白色图案能通过，黑色和纯红色样本会被拒绝。检查结束后清理临时目录。此模式不会打开 NN、启动游戏或移动鼠标。它不能证明真实客户端兼容性或计费状态。

## 本机模板

已有控件小图的开发者可以按[本机模板指南](LOCAL_TEMPLATES.md)生成候选文件。只想体验识别流程时，可以直接运行合成测试，无须 NN 截图。生成器不会覆盖现用模板或启用自动点击。

常规启动会先检查 23 个模板的名称、坐标、尺寸、阈值、位串和对比度。遇到缺项、重复、格式错误或关键状态掩码完全相同，助手会在打开客户端前退出。通过检查仍需人工确认每张图的真实含义。

## 用静态图片检查识别结果

[只读回放](LOCAL_TEMPLATES.md#replay)可以从本机候选模板和另一张游戏管理面板 PNG 中识别“暂停时长”或“开启时长”的外观。它不连接客户端，也不会移动鼠标。缺少必要控件、检测到其他游戏行的红色按钮或暂停按钮边框异常时，工具会给出无法判断的原因。

## 怎样判断能否点击

代码检查目标窗口、遮挡、按钮边缘颜色与文字匹配度。多游戏加速、桌面锁定、混合缩放或客户端改版都可能导致判断失败。请以客户端实际状态和余额为准。

如果发现误判，请提交 Windows 版本、显示缩放、NN 版本、窗口状态和复现步骤。请勿公开账号、余额、完整日志、个人路径或桌面截图。

## 开发方向

优先补充重连取消和窗口遮挡测试。欢迎提交使用合成图案的测试用例。代码使用 MIT 许可，详见 LICENSE。
