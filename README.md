# Floating Basket for Windows

一个运行在 Windows 桌面上的悬浮篮球小游戏。使用 .NET 8 和 WPF 编写，无网络请求、遥测或第三方运行库。

> 本项目是受 [NotchBasket / notch-games](https://github.com/ikucukkaya/notch-games) 启发的非官方 Windows 实现。原项目由 [İbrahim Küçükkaya（@ikucukkaya）](https://github.com/ikucukkaya) 创建。本项目与原作者没有隶属或官方合作关系。

## 下载与运行

从 GitHub 的 [Releases](../../releases) 页面下载最新版 `FloatingBasket-Windows-x64.zip`，解压后运行 `FloatingBasket.App.exe`。

系统要求：Windows 10/11 x64。

## 操作方式

- 按住篮球，向投篮方向拖动，松手投篮。
- 拖动时会显示一小段抛物线轨迹；拖动距离决定力度。
- 拖动篮架可以调整篮筐高度。
- 按 `Ctrl + Alt + B` 显示或隐藏游戏。
- 双击系统托盘图标也可以显示或隐藏；右键菜单可以重新开始、打开设置或退出。
- 空白区域允许鼠标穿透，不影响桌面上的其他应用。

## 功能

- 透明、置顶、可穿透点击的桌面悬浮窗口
- 篮球、篮板、篮筐和 63 节点动态篮网物理模拟
- 连续轨迹计分检测，支持高速穿框及碰撞后重新入框
- 自由投篮与无声 24 秒模式
- 两分、三分计分和命中统计
- 多显示器及 Per-Monitor V2 DPI 支持
- 投篮灵敏度、重力和计分板显示设置
- 可选开机启动、本地设置和本地诊断日志
- 完全离线，无音效、无遥测、无数据上传

## 从源码构建

需要 .NET 8 SDK：

```powershell
dotnet build FloatingBasket.sln
dotnet run --project src/FloatingBasket.App/FloatingBasket.App.csproj
```

运行测试：

```powershell
dotnet run --project tests/FloatingBasket.Tests/FloatingBasket.Tests.csproj
```

## 致谢与许可证

设计概念和原始项目归功于 [İbrahim Küçükkaya](https://github.com/ikucukkaya) 的 [notch-games](https://github.com/ikucukkaya/notch-games)。原项目使用 MIT License。

本 Windows 实现同样以 [MIT License](LICENSE) 发布。许可证文件保留了原作者的版权声明，并注明了本 Windows 实现的维护者。
