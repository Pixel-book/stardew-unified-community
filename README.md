<div align="center">

# 🌱 Stardew Unified Community

**一个农场，轮流来玩。**<br>
在自己的电脑或服务器托管农场，朋友用自己的游戏加入。

[下载安装包](../../releases/latest) · [构建与联机](#从源码构建) · [报告问题](../../issues) · [English](#english)

</div>

## 先选一种玩法

| 我想做的事 | 需要的东西 |
| --- | --- |
| 朋友离线时也能进农场 | 一台一直开机的 Windows x64 或 Linux x64 主机，自己安装的游戏 |
| 继续已有存档 | 存档目录的完整副本，含与目录同名的主文件和 SaveGameInfo |
| 使用自己的模组 | Windows x64 或 Mac 客户端、Stardew Valley 1.6.15、SMAPI 4.5.2 |
| 让朋友同步一组模组 | 服主签名的整合包、可访问的 HTTPS 目录和另行核对的公钥指纹 |

这是非官方项目。仓库不包含游戏、地图、音乐、存档、第三方模组或任何现成服务器账号。客户端只在你选择农场后调用本机 SMAPI。**自己保管原档，只把副本交给服务器，避免两个进程同时保存同一农场。**

### 加入农场

1. 安装 [SMAPI](https://smapi.io/)，确认你本机可以独立启动游戏。
2. 解压客户端。首次运行在右上角设置中选择游戏文件夹。Mac 可选游戏应用。游戏和启动器分开安装。
3. 从「联机大厅」输入服主提供的地址，或用「私人托管」登录家庭网络内的面板。收到签名包邀请时，先通过另一条渠道向服主核对指纹。程序会校验清单、依赖、平台和每个 ZIP，再启动独立的模组目录。
4. 在原生选人界面选择自己的农民。想保留今天的进度，退出前请一起睡到次日。空服暂停不能代替过夜存档。

> 运行 DLL 相当于运行程序。签名可以确认分发者和文件是否变化，无法确保代码安全。服务器没有读取客户端进程的权限。

### 开一个测试农场

下载与你的主机匹配的 **Host** 包，在解压目录执行。首次只监听本机。客户端连接 `127.0.0.1:24642`。需要 .NET 8。Linux 还需本机的游戏程序集、Content 和图形/音频运行库。

**Windows · PowerShell**

```powershell
$game = Read-Host '请输入你自己的游戏目录'
.\Start-Vanilla.ps1 -GameDir $game -StateDir "$env:LOCALAPPDATA\Unified-Community\TestFarm"
```

**Linux x64 · Bash**

```bash
read -r -p "已安装的游戏目录（绝对路径） " GAME_DIR
export GAME_DIR STATE_DIR="$HOME/.local/share/unified-community/test-farm"
bash ./start.sh
```

需要远程联机时，在主机上单独配置允许访问的玩家地址和游戏 UDP 转发。管理面板只在本机或家庭网络使用。请勿把私有路由配置、证书私钥、真实 IP、SMAPI 日志或存档提交到 GitHub。

## 从源码构建

需要 .NET 8 SDK、Go 1.26、Python 3，以及对应平台的编译工具。启动器使用同一套 Vue 离线页面，Windows 使用 WebView2，Mac 使用系统 WKWebView。游戏保留 MonoGame DesktopGL。原生游戏逻辑由用户自己的游戏安装提供。服务端通过本地引擎托管，不包含独立重写的游戏本体。

```bash
dotnet test tests/Unified.Mods.Tests -c Release
dotnet test tests/Unified.Launcher.Tests -c Release
(cd src/vanilla-edge && go test ./...)
(cd src/vanilla-panel && go test ./...)
```

在 Mac 上运行 `bash scripts/build-mac.sh --check`，可在没有游戏时检查启动器窗口和显示设置。用 `bash scripts/build-mac.sh --game "/path/to/game/Contents/MacOS"` 构建带联机桥的应用。应用采用本机临时签名，未做 Apple 公证。Windows 客户端使用 WebView2 Evergreen 运行时。

## English

Host a shared farm on a machine you control. Bring a licensed installation of Stardew Valley 1.6.15 and install SMAPI 4.5.2 separately for the desktop launcher. The host loads your local game assemblies. Only use copies of your saves and keep one authoritative writer. The management panel is LAN-only. Never upload player data, game files or credentials. This community project is independent of ConcernedApe and the SMAPI team.

[MIT license](LICENSE) · [Third-party notices](THIRD_PARTY.md)
