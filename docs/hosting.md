# 把农场开给朋友

[下载页面](https://github.com/Pixel-book/stardew-unified-community/releases/tag/v0.1.1) · [回到首页](../README.md) · [测试记录](testing.md)

## 先选网络和主机

| 用法 | 需要的设备 | 谁能访问 |
| --- | --- | --- |
| 在自己电脑上试用 | 一台 Windows x64 主机 + 客户端 | 默认只有本机 |
| 家中多台电脑联机 | 一台 Windows 或 Linux x64 主机 | 初始化时指定的局域网 |
| 朋友从外地加入 | 受控的游戏 UDP 入口，可再配 Relay | 只放行受信任玩家，面板留在内网 |

游戏主机需要本地安装《星露谷物语》1.6.15，目录里要有 `Stardew Valley.dll`、`Content` 和配套运行库。安装 .NET 8 运行时并用 `dotnet --list-runtimes` 检查。Linux 需要适配 Linux 的游戏运行库、SDL、OpenAL、EGL、Mesa 软件渲染和系统 LZ4。独立 Relay 只负责转发，不需要游戏或存档。

### 仅在本机试用

解压 Host 后进入解压目录。Windows 用 PowerShell 执行 `.\Start-Panel.ps1`。Linux 使用普通用户执行 `bash ./panel.sh`。按提示输入游戏目录，给面板的 `owner` 账号设置独立密码。首次运行默认监听 `https://127.0.0.2:8462`。此地址只能从同一台机器访问。

### 让局域网内其他设备加入

初次安装即可选择下面的方式。若已经用默认设置试过，下面的命令会创建**另一套**私有数据目录，不会重写原有农场。先关闭试用面板，再执行一次。请使用主机实际的内网 IPv4 地址，允许的网段按路由器配置填写，格式为网络地址加斜杠和前缀长度。建议在路由器上为主机保留内网地址。

**Windows**

```powershell
$game = Read-Host '游戏目录'
$lanIp = Read-Host '本机内网 IPv4'
$lanRange = Read-Host '受信任的局域网 CIDR'
$data = Join-Path $env:LOCALAPPDATA 'Unified-Community\Home'
.\Start-Panel.ps1 -DataDir $data -GameDir $game -Listen "$($lanIp):8462" -Lan $lanRange -FirstPort 24642
```

下次从同一个 Host 目录启动，执行 `.\Start-Panel.ps1 -DataDir "$env:LOCALAPPDATA\Unified-Community\Home"`。

**Linux**

```bash
read -r -p "游戏目录的绝对路径 " game
read -r -p "本机内网 IPv4 " lan_ip
read -r -p "受信任的局域网 CIDR " lan_range
PANEL_HOME="$HOME/.local/share/unified-community/home" GAME_DIR="$game" \
  PANEL_LISTEN="$lan_ip:8462" PANEL_LAN="$lan_range" FIRST_PORT=24642 bash ./panel.sh
```

下次执行 `PANEL_HOME="$HOME/.local/share/unified-community/home" bash ./panel.sh`。通过服务管理器长期开服时，指定同一个非 root 用户、配置目录、进程退出策略和日志轮转。只向受信任的内网开放面板 TCP 端口和面板分配的游戏 UDP 端口。

### 登录和开服

1. 终端会显示 HTTPS 地址、TLS 证书 SHA-256 和到期时间。默认证书由主机本地生成。浏览器使用前，请核对证书并在自己的设备配置可信证书。启动器首次连接也要独立核对指纹。切勿发布 `panel.key`。
2. 用 `owner` 登录面板，新建练习农场。后台会分配游戏端口。先给每位朋友建一个权限合适的账号，单独传递密码。
3. 在该农场的「托管扩展」中，停服后可以点击「设置加入方式和模组包」，选择账号加入、客户端包或原版加入。启动服务器，在「邀请朋友」里选择适合的网络。
4. 用客户端进入「联机大厅 → 私人托管」，输入面板地址，核对指纹、登录、选择农场。有签名包时还要确认模组发布者指纹。若选择原版直连，请使用游戏 UDP 地址，不要把面板端口填进游戏。
5. 过夜保存完成后再停服。返回面板查看备份。新玩家需要可用的农舍或小屋，空闲名额取决于存档的实际房屋与角色。

面板账号、存档里的农民和客户端的本地资料是不同对象。面板验证用来授权进入，无法证明玩家的游戏进程只加载了某些 DLL。请把游戏入口限制在可信网络及玩家范围内。

## 给一个农场配置模组

**先保证无模组能进服。** 只放入你有权分享、已在目标平台实际试过、可在原版主机上运行的客户端模组。依赖服务端代码或改变世界规则的内容请勿用于这套主机。不同平台的原生 DLL 要分别核验。

1. 在自己的电脑上解压 Publisher。准备一个干净目录，每个模组单独一个子目录，内含自己的 `manifest.json`。放齐确切版本的前置，不要复制配置、密钥、日志、历史存档或整个旧的 Mods 目录。
2. 在 Publisher 目录运行下列 PowerShell。Linux 或 Mac 也可以用相同的 `dotnet Unified.Publisher.dll` 子命令。密钥只生成一次，保存在个人受保护目录，不要放入面板或分发目录。

```powershell
$key = Join-Path $HOME 'my-farm-signing.pem'
dotnet .\Unified.Publisher.dll keygen $key
$clean = Read-Host '干净的模组目录'
$pack = Join-Path $HOME 'Harvest1'
dotnet .\Unified.Publisher.dll pack $key $clean $pack windows,macos
```

3. 最后一个参数只填写实际验证过的平台。只测过 Windows 就填 `windows`。使用新目录名生成更新，勿覆盖正在分发的文件。
4. 只复制生成的 `Harvest1` 目录到面板数据目录的 `client-packs` 下。选择「设置加入方式和模组包」中的本机包，保存后开服。主机通过已登录的局域网会话提供清单和文件。将发布者公钥指纹另行交给朋友核对。
5. 建议先在测试存档装载，查看 SMAPI 日志。回退时先停服，再选择旧包。遇到依赖冲突、下载失败或签名变化，先核查来源，避免用缺少必要内容的环境覆盖存档。

若使用独立 HTTPS 分发目录，按界面填写带末尾斜杠的 URL、公钥指纹和清单摘要。遵守作者的转载许可，地址内不要带账号、密码或令牌。

## 导入老存档与恢复

先停服并另存原件。通过面板导入副本，核对日期、农民、房屋和财物，再让朋友加入。需要保留原房主可玩时，先在副本试验对应选项。**不要让两个进程写同一座农场。** 导入含自定义世界内容的存档前，确认主机确实具有所需逻辑。无法确认时请留在原环境。

在 Windows 上可以对离线的单农场状态目录做恢复演练，输入包含 `Saves`、`Backups` 和农场标记的目录。请勿选整个面板目录。

```powershell
$source = Read-Host '已停服的单农场状态目录'
$next = Join-Path $HOME ("FarmTrial-" + [guid]::NewGuid().ToString('N'))
.\Start-Vanilla.ps1 -StateDir $next -RecoverFrom $source
if ($LASTEXITCODE -eq 0) { .\Start-Vanilla.ps1 -StateDir $next -ExportTo "$next.zip" }
```

恢复会检查备份摘要、存档名和原房主，尝试从最新有效备份恢复。导出 ZIP 仅包含当前已保存的原版文件对。另存面板配置、证书、账号数据和所用的模组包。Linux 单农场脚本对应的变量是 `STATE_DIR`、`RECOVER_FROM` 和 `EXPORT_TO`，恢复与导出分两次运行，路径均为绝对路径。

## 外网入口和隐私

- 无需公网时无需 Relay。要开放公网时，只转发游戏 UDP，独立管理 VPN 或使用受控内网访问面板。不要把面板登录页面和本机模组包直接放到公网。
- 公开包内的 `frpc.toml.example` 和 `frps.toml.example` 只含本机示例。复制到私有目录，再配置自己的转发主机、鉴权和端口。示例采用本机 UDP 上游 `127.0.0.1:24644`，请根据自己的实际路由调整。
- 在入口机器上运行 Relay，Windows 传入 `-BindAddress`、`-AllowIps` 和 `-RelayUpstream`，Linux 设置 `BIND_ADDR`、`ALLOW_IPS` 和 `RELAY_UPSTREAM`。限制允许的玩家地址，保护原始转发端口。公开 IP 白名单无法区分共用一个出口的用户。
- 所有真实配置只在部署机器上保存。后台读取本地 `config.json` 的 `publicIP`、`routes`、`domains` 等字段。自动申请公网入口还需要运营者提供独立路由控制器。项目不会为你购买域名、修改 DNS 或自动开通公网服务器。
- 桌面更新默认从本项目的 GitHub Releases 获取。模组包与应用更新使用各自的签名和信任设置，互不替代。自建分支应当使用自己的更新源和公钥。

## 构建服务端

在仓库根目录用 .NET 8 SDK、Go 1.26 和 Python 3 构建。Windows 的 Host 示例为 `python scripts/build_vanilla.py --target win-x64 --game "游戏目录" --output artifacts/win`。仅构建转发端可以使用 `--relay-only`。输出目录需全新。

Linux x64 需要用系统 LZ4 开发库编译适配层，再运行本地打包脚本。

```bash
cc -shared -fPIC -O2 -o liblwjgl_lz4.so src/Unified.Client.Mobile/Native/lwjgl_lz4_bridge.c -llz4
python3 scripts/check-lz4.py ./liblwjgl_lz4.so
read -r -p "游戏目录的绝对路径 " game
python3 scripts/build_vanilla.py --target linux-x64 --game "$game" --linux-bridge ./liblwjgl_lz4.so --output artifacts/linux
```

构建产物不应包含游戏程序集、私人配置、存档、测试模组或生产凭据。提供 issue 时只附上脱敏后的必要错误行。
