# DeepChat

一个轻量的 Windows 桌面「AI 聊天网页」多标签外壳：用系统自带的 WebView2（Edge 内核）打开 DeepSeek / 豆包等对话网页。

比起在 Chrome 里常驻若干聊天标签，它省掉了浏览器扩展、同步/预加载等各种常驻开销，并且把**没在看的标签挂起**，所以在常开 2~3 个 AI 网页的场景下内存 / CPU 占用更低。

## 特性

- **多标签**：顶部标签栏切换、`×` 关闭；`＋` 从常用站点新建标签；右键标签可刷新 / 关闭
- **按需加载**：没被点开过的标签不创建 WebView2（不占渲染进程），第一次切过去才加载
- **后台挂起**：切走的标签自动 `TrySuspendAsync()` 释放内存，切回来 `Resume()`（比 Chrome 默认行为更省）
- **常用站点管理**：设置里增删改「显示名称 + 网址」，启动后不用输入地址栏
- **记住上次标签**：退出时记下打开的标签和当前激活项，下次启动恢复
- **记住登录态**：数据目录固定（默认 `%appdata%\deepchat\WebView2`），cookie 不会丢；设置里可改数据目录（重启生效）
- **文件下载 + 通知**：网页里点下载 → 保存到系统「下载」文件夹（重名自动加 ` (1)`），窗口右下角弹提示条、并弹托盘气泡通知；点提示条 / 双击托盘图标可打开下载文件夹
- **浅色界面**：跟随 Windows 的浅色 / 深色设置（默认浅色）
- **单 Environment**：所有标签共用一个 `CoreWebView2Environment`，共享浏览器进程 / GPU / 网络进程

## 下载

不想自己编译可以直接下预编译包：

**[DeepChat-v1.0.0-win-x64.zip](https://github.com/icefairy/deepchat/releases/download/v1.0.0/DeepChat-v1.0.0-win-x64.zip)**（自包含单文件，解压双击 `DeepChat.exe` 即可，无需安装 .NET）

> 需要 WebView2 Runtime：Win11 自带；Win10 装了新版 Edge 就有。

## 环境要求

- Windows 10 / 11（x64）
- 构建需要 **.NET 10 SDK**
- 运行需要 WebView2 Runtime（Win11 自带；Win10 装了新版 Edge 就有）
- 非自包含发布时还需 .NET 10 Desktop Runtime

## 构建 / 运行

```powershell
cd DeepChat
dotnet run

# Release 发布（依赖目标机的 .NET 10 Desktop Runtime）
dotnet publish -c Release -o publish

# 自包含发布（目标机不需要装 .NET）
dotnet publish -c Release -r win-x64 --self-contained true -o publish

# 自包含单文件（发布用的就是这个）
dotnet publish -c Release -r win-x64 --self-contained true ^
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true ^
  -p:EnableCompressionInSingleFile=true -p:DebugType=None -p:DebugSymbols=false -o dist
```

## 使用

| 操作 | 说明 |
| --- | --- |
| 点标签 | 切换标签（被挂起的标签会自动恢复） |
| 标签上的 `×` / 右键 → 关闭标签页 | 关闭当前标签 |
| 右键标签 → 刷新 | 重新加载 |
| `＋` | 弹出常用站点菜单：新建标签 / 打开下载文件夹 / 设置 |
| `⚙` | 设置：常用站点（名称 + 网址）、数据目录 |

## 数据 & 配置

| 路径 | 说明 |
| --- | --- |
| `%appdata%\deepchat\config.json` | 配置（常用站点、上次标签、窗口大小、数据目录等） |
| `%appdata%\deepchat\WebView2\` | 默认数据目录：WebView2 缓存 + 登录态（cookie） |
| `%appdata%\deepchat\app.log` | 运行日志（数据目录、加载、挂起/恢复、下载） |

`config.json` 字段：

| 字段 | 类型 | 说明 |
| --- | --- | --- |
| `Sites` | 数组 | 常用站点：`{ "Name": "DeepSeek", "Url": "https://chat.deepseek.com/" }` |
| `LastTabs` | 字符串数组 | 上次退出时打开的标签（URL），启动时恢复 |
| `ActiveTab` | 数字 | 上次激活标签的下标（从 0 开始） |
| `WindowWidth` / `WindowHeight` | 数字 | 上次窗口大小 |
| `DataDir` | 字符串 | 数据目录。**留空 = 默认** `%appdata%\deepchat\WebView2`；支持环境变量；相对路径按 `%appdata%\deepchat` 解析。修改后重启生效 |

> 换数据目录 ≈ 换一个浏览器账号：登录态、缓存都在那个目录里。

## 目录结构

```
DeepChat/
├─ DeepChat.csproj      # 项目文件（net10.0-windows + WebView2 包 + 应用图标）
├─ Program.cs           # 入口 + 图标加载
├─ MainForm.cs          # 主窗口：标签管理、WebView2 生命周期、下载/通知、设置入口
├─ TabButton.cs         # 标签按钮控件（标题 + 关闭）
├─ SettingsForm.cs      # 设置窗口：常用站点、数据目录
├─ AppConfig.cs         # 配置读写（%appdata%\deepchat\config.json）、下载目录解析
├─ Theme.cs             # 浅色/深色配色（跟随系统，默认浅色）
├─ app.ico              # 应用图标（exe 图标 + 窗口图标）
└─ tools/printwin.ps1   # 调试小工具：PrintWindow 截取窗口（可选）
```

## 为什么能省资源

- 只运行这一个应用的页面，没有 Chrome 的扩展进程、同步/更新/预加载等常驻服务
- 未激活的标签被**挂起**（WebView2 `TrySuspendAsync`），渲染进程内存会被回收
- 未点击过的标签**根本不加载**页面
- 所有标签共享同一个 WebView2 环境：一个浏览器进程、一个 GPU 进程、一个网络进程
- 应用宿主本身很小（.NET WinForms，几十 MB）

> 注意：网页自身的渲染开销和 Chrome 里是一样的（同一个 Chromium 内核）。如果你日常 Chrome 本来就很干净，省的幅度有限；用上挂起后才会明显。

## 已知限制

- Google 账号登录会被内嵌 WebView 拒绝（提示「此浏览器可能不安全」），请用手机号 / 邮箱 / 微信登录
- 仅支持 Windows（WebView2）
- 下载走系统「下载」文件夹（读注册表 `User Shell Folders`，支持被重定向的路径）
- 站点页面改版可能影响登录/下载等行为，请自行遵守各站点的服务条款

## License

MIT
