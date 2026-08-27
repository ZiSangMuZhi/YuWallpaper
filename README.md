# 宇芒壁纸 / YuWallpaper

宇芒壁纸是一款面向 Windows 桌面的动态 HUD 壁纸应用。它使用 WPF 承载 WebView2 渲染前端界面，将复古显示器质感、系统遥测、媒体信息、联网天文信息和可编辑装饰模块组合成一个可长期运行的桌面壁纸。

项目视觉方向为深灰、浅灰和白色为主的低饱和 HUD 风格，并带有纵向像素条纹、轻微泛光、暗角、可调滤镜和可选 OLED 防烧屏位移。

> 本项目仅允许个人、学习和非商业用途使用。详细限制见 [TERMS_OF_USE.md](TERMS_OF_USE.md)。

## 功能概览

- 桌面壁纸模式：支持标准模式和纯净模式，可在托盘和设置窗口中切换。
- 多显示器配置：可按显示器分别配置，也可让相同长宽比的显示器共用布局。
- 实时系统遥测：CPU、GPU、内存、网络、存储、温度、传感器矩阵、进程占用等模块。
- 媒体信息：读取 Windows 当前媒体会话中的标题、作者、播放状态，并显示专辑封面和音频分析器。
- 可编辑模块：多行便签、倒计时、点阵标题、设备铭牌、本地事件轴、终端队列效果等。
- 装饰模块：3D 粒子模型、二维粒子图标、线框地形、信号日志、数据链路等。
- 联网模块：天气、日落时间、昼夜周期、月相、空气质量、星图天球、空间天气、天文事件、ISS 位置等。
- 在线更新：基于 Velopack 与 GitHub Releases，支持手动检查更新和启动时检查更新。
- 设置界面：支持中英文切换、模块添加、编辑模式、预制布局、背景图片、滤镜、画质、帧率限制和启动项配置。

联网模块只会在对应模块被添加到壁纸后请求网络数据。

## 下载与安装

从 GitHub Releases 下载最新版本：

[https://github.com/ZiSangMuZhi/YuWallpaper/releases/latest](https://github.com/ZiSangMuZhi/YuWallpaper/releases/latest)

推荐使用完整安装器安装。安装器包含：

- 安装路径选择；
- 使用条款确认；
- 可选开机自启；
- 应用卸载工具；
- 后续在线更新支持。

当前构建未进行正式代码签名，Windows 可能会显示 SmartScreen 或未知发布者提示。

## 使用方式

启动后，应用会在系统托盘显示图标。可通过托盘菜单或双击托盘图标打开设置窗口。

常用操作：

- `进入编辑模式`：选择、移动、删除或添加桌面模块。
- `恢复默认位置`：恢复当前布局的默认摆放。
- `预制布局`：快速切换全部显示、仅左侧或仅右侧布局。
- `模块`：按系统遥测、用户自定义、装饰性、需联网和全部分类添加模块。
- `画质`：调整 HUD 帧率、视觉效果、背景滤镜、OLED 防烧屏模式等。
- `更新`：手动检查在线更新，或配置启动时是否自动检查。

壁纸本体始终使用英文 HUD 文案；设置窗口和编辑菜单会跟随设置语言切换。

## 数据来源与隐私

本地硬件数据来自 Windows 系统接口、性能计数器、LibreHardwareMonitor 和 WebView2 通信桥。媒体信息来自 Windows Global System Media Transport Controls，并在可用时使用播放器窗口标题作为补充。

联网模块可能会请求天气、地理位置、NOAA 空间天气、天文事件、ISS 轨道或共享留言相关接口。未添加对应模块时，不会主动请求这些模块的数据。

项目不会主动上传本地硬件遥测、媒体标题、背景图片或用户自定义便签内容。

## 构建要求

- Windows 10/11
- .NET 8 SDK
- Microsoft Edge WebView2 Runtime
- PowerShell
- GitHub CLI，仅发布 GitHub Release 时需要

还原工具：

```powershell
dotnet tool restore
```

构建应用：

```powershell
dotnet build src\HudWallpaper.App\HudWallpaper.App.csproj --configuration Release --runtime win-x64 --self-contained false
```

生成本地安装包：

```powershell
.\package.ps1 -Version 0.2.x
```

生成并发布 GitHub Release：

```powershell
.\package.ps1 -Version 0.2.x -PublishGitHub
```

发布前请确认版本号、变更内容和安装包行为已经本地验证。

## 项目结构

```text
.
├─ index.html                         # 壁纸 WebView 页面结构
├─ styles.css                         # HUD 视觉样式
├─ app.js                             # 壁纸前端交互、渲染和模块逻辑
├─ assets/                            # 图标、天气、月相和粒子图片等资源
├─ fonts/                             # HUD 字体资源
├─ vendor/                            # 前端第三方运行资源
├─ 3d model/                          # 默认 3D 模型资源
├─ src/HudWallpaper.App/              # WPF/WebView2 主程序
├─ src/HudWallpaper.Installer/        # 自定义安装器
├─ src/HudWallpaper.Uninstaller/      # 卸载工具
├─ package.ps1                        # 打包和发布脚本
└─ TERMS_OF_USE.md                    # 使用条款
```

## 已知限制

- 媒体标题和作者取决于播放器是否正确暴露 Windows 媒体会话。
- 硬件传感器读数受主板、驱动、权限和传感器库支持范围影响。
- 部分在线模块可能受第三方接口可用性、网络超时或区域数据覆盖影响。
- 未签名安装包在部分系统上可能需要用户手动允许运行。

## 使用许可

宇芒壁纸仅限个人、私人、学习和非商业用途。禁止将应用、修改版本、内置资源、视觉设计、截图、视频、模板、安装包或衍生内容用于商业盈利，除非获得项目所有者事先书面许可。

完整条款见 [TERMS_OF_USE.md](TERMS_OF_USE.md)。
