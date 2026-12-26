<div align="center">

# 🌱 Stardew Unified Community

**今天你浇水，明天朋友来收菜。**
在自己管理的电脑上托管同一座农场，大家可以一起玩，也可以轮流上线。

[下载 0.1.1](https://github.com/Pixel-book/stardew-unified-community/releases/tag/v0.1.1) · [服主手册](https://github.com/Pixel-book/stardew-unified-community/blob/main/docs/hosting.md) · [实测范围](https://github.com/Pixel-book/stardew-unified-community/blob/main/docs/testing.md) · [English](#english)

![启动器的像素农场首页，包含新建农场、我的存档和联机大厅](docs/launcher.png)

*桌面启动器界面实拍 · macOS 布局 · 演示资料*

</div>

## 先选你的角色

| 想做什么 | 下载哪个包 | 接下来做什么 |
| --- | --- | --- |
| 在 Mac 上加入 | [Apple 芯片](https://github.com/Pixel-book/stardew-unified-community/releases/download/v0.1.1/StardewUnified-0.1.1-macos-arm64.zip) · [Intel](https://github.com/Pixel-book/stardew-unified-community/releases/download/v0.1.1/StardewUnified-0.1.1-macos-x64.zip) | 看「关于本机」里的芯片或处理器 |
| 在 PC 上加入 | [Windows x64](https://github.com/Pixel-book/stardew-unified-community/releases/download/v0.1.1/StardewUnified-0.1.1-windows-x64.zip) | 解压后运行 `StardewUnified.exe` |
| 给朋友开服 | [Windows x64 Host](https://github.com/Pixel-book/stardew-unified-community/releases/download/v0.1.1/vanilla-host-win-x64.zip) · [Linux x64 Host](https://github.com/Pixel-book/stardew-unified-community/releases/download/v0.1.1/vanilla-host-linux-x64.tar.gz) | 主机带管理面板和游戏入口 |
| 准备客户端模组包 | [Publisher](https://github.com/Pixel-book/stardew-unified-community/releases/download/v0.1.1/Unified.Publisher-0.1.0.zip) | 在自己的电脑上打包、签名 |
| 单独转发游戏流量 | [Windows x64 Relay](https://github.com/Pixel-book/stardew-unified-community/releases/download/v0.1.1/vanilla-relay-win-x64.zip) · [Linux x64 Relay](https://github.com/Pixel-book/stardew-unified-community/releases/download/v0.1.1/vanilla-relay-linux-x64.tar.gz) | 已有主机才需要，转发端不存档 |

**开始前**　每位玩家准备自己的《星露谷物语》1.6.15 和 [SMAPI](https://smapi.io/) 4.5.2。主机也要有自己的游戏文件。下载包不含游戏、存档、第三方模组或预设的私人服务器。所有下载均可用 [SHA256SUMS](https://github.com/Pixel-book/stardew-unified-community/releases/download/v0.1.1/SHA256SUMS) 核对。

## 🍃 玩家用三步进农场

1. **先在本机单独运行一次 SMAPI。** 然后解压启动器，打开右上角的设置。如未自动找到游戏，选中安装目录或 Mac 上的游戏 App。Windows 需要 WebView2。
2. **打开「联机大厅」。** 家庭网络用「私人托管」，输入服主提供的面板地址，向服主核对证书指纹，再登录、选农场。只有游戏地址时，使用直接加入。
3. **确认模组再出发。** 收到签名包时，先独立核对发布者指纹。启动器按农场准备目录，核验依赖和文件，再启动游戏。在选人界面选择自己的农民。离开前一起睡到次日，确认保存完成。

> **Mac 玩家请留意**　两种架构均提供原生启动器。首版使用本地签名，尚未通过 Apple 公证，系统可能拦截。可按下方说明本机编译。若显示与点击错位，在「Mac 显示」改为「兼容模式 · 标准分辨率」，下次启动游戏生效。Mac 的完整游戏联机仍待玩家环境验证。

## 🏡 第一次当服主

在 **Host 解压目录** 打开终端。需要 .NET 8 运行时。首次会询问游戏目录和至少 12 个字符的管理员密码。先使用默认的本机模式，不需要域名或端口转发。

**Windows · PowerShell**

```powershell
.\Start-Panel.ps1
```

**Linux x64 · Bash · 普通用户**

```bash
bash ./panel.sh
```

打开终端显示的本机 HTTPS 地址。核对并信任你自己生成的证书，用 `owner` 登录。先新建一座练习农场，给朋友创建独立的玩家账号。需要让其他设备连接、导入旧档或启用客户端模组包时，按 [服主手册](https://github.com/Pixel-book/stardew-unified-community/blob/main/docs/hosting.md) 配置。

**请先备份老农场。** 只导入副本。同一份农场始终只允许一个主机写入。空服暂停无法代替过夜保存。游戏主机按需调用本地游戏引擎，面板负责账号、进程、端口、备份和客户端包。首版不提供服务端 SMAPI 插件运行环境。

## 🎵 果园晨光

打开启动器就能听到这首 48 秒的原创器乐曲。点首页右上角的喇叭即可静音，再点一次恢复之前的音量。也可以打开「启动设置 → 启动器音乐」选择音量，默认为 35%。

音乐随客户端离线提供。进入游戏或最小化启动器窗口时停止，回到启动器时按本机设置恢复。游戏内音乐、农民绑定和服务器模组都不受影响。

## 🧰 更新和数据

- 桌面端可自动检查并下载本项目的签名更新。在设置中选择「显示更新包」，退出程序后解压到新目录，保留旧版本以便退回。安装游戏、SMAPI 和更新启动器是三个独立操作。
- 存档、模组配置和服务器数据放在程序目录之外。私人地址、转发参数和密钥由服主本地管理。不要将面板暴露到公网。
- 模组可以执行代码。签名核对来源和文件完整性，安装前仍需了解作者和内容。联机包需要服主确认平台兼容性和分发权限。

## 从源码构建

使用 .NET 8 SDK、Go 1.26、Python 3 和目标平台工具链。Windows 使用 WebView2，Mac 使用 WKWebView，二者加载同一套离线界面。游戏画面保留 MonoGame DesktopGL。

```sh
dotnet test tests/Unified.Mods.Tests -c Release
dotnet test tests/Unified.Launcher.Tests -c Release
(cd src/vanilla-edge && go test ./...)
(cd src/vanilla-panel && go test ./...)
```

- Windows 运行 `python scripts/build-windows.py --game "游戏安装目录" --check`。
- Mac 安装 Xcode 命令行工具后，运行 `bash scripts/build-mac.sh --game "/游戏路径/Contents/MacOS"`。仅检查启动器可用 `bash scripts/build-mac.sh --check`。用 `dotnet run --project tests/Unified.Graphics.Probe -c Release` 检查渲染读回。
- 服务端从 `python scripts/build_vanilla.py --help` 开始。见 [构建与数据边界](https://github.com/Pixel-book/stardew-unified-community/blob/main/docs/hosting.md#构建服务端)。构建时只在本机引用游戏程序集。

## English

Host a farm on your own machine and take turns playing. Mute the offline launcher track with the speaker at the top right, or set its volume in Settings. Bring a licensed copy of Stardew Valley 1.6.15 and install SMAPI 4.5.2 separately for the desktop launcher. Choose the Windows x64, Apple Silicon or Intel Mac client above. Hosting requires the original engine on a Windows or Linux x64 computer with .NET 8. Keep the management panel private. Back up your saves before importing a copy. Mac builds are ad-hoc signed and have not been notarized. See the [test notes](https://github.com/Pixel-book/stardew-unified-community/blob/main/docs/testing.md) for coverage.

[MIT](LICENSE) · [第三方声明](THIRD_PARTY.md) · [反馈问题](https://github.com/Pixel-book/stardew-unified-community/issues)
独立的社区项目，与游戏作者及 SMAPI 团队无隶属关系。反馈前请移除个人资料、连接地址与令牌。
