# Unified.Mods

可独立运行的 .NET 8 MOD 包签名、下载和安装库。它不执行 DLL，不实现游戏网络协议，也不把代码哈希当成安全沙箱。

## 发布格式

HTTP release 目录固定提供：

- `manifest.json`：UTF-8 JSON，属性采用 camelCase。
- `manifest.sig`：ECDSA NIST P-256 / SHA-256 对 **manifest.json 原始字节** 的签名，64 字节 IEEE P1363 格式。
- `manifest.pub`：DER 编码的 SubjectPublicKeyInfo。
- 各 MOD ZIP，使用清单中锁定的同源相对 URI。

```json
{
  "schemaVersion": 1,
  "mods": [
    {
      "id": "Example.Mod",
      "version": "1.0.0",
      "dependencies": {},
      "platforms": ["windows", "macos"],
      "packagePath": "packages/Example.Mod-1.0.0.zip",
      "sha256": "replace-with-64-hex-characters",
      "size": 12345
    }
  ]
}
```

`dependencies` 是 MOD ID 到精确版本的映射，非版本范围；清单中所有包都是当前 release 必需包。某包不支持当前平台则整个 release 拒绝安装，不会静默跳过。为不同能力集合发布独立 release URL。

## 发布 API

```csharp
string pem = ManifestSigning.CreatePrivateKeyPem(); // 写入自己的受保护密钥存储，勿写入日志或仓库
byte[] spki = ManifestSigning.ExportPublicKey(pem);
string fingerprint = ManifestSigning.Fingerprint(spki); // 通过独立可信渠道提供给玩家
PackageDigest zip = await ModPackageBuilder.CreateZipAsync(modSourceDirectory, newZipPath);
var package = new ModPackage("Example.Mod", "1.0.0", new Dictionary<string, string>(),
    new[] { "windows", "macos" }, "packages/Example.Mod-1.0.0.zip", zip.Sha256, zip.Size);
await ManifestSigning.WriteSignedManifestAsync(new ModManifest(1, new[] { package }), pem, releaseDirectory);
```

ZIP 应直接包含单个 MOD 的内容，SMAPI `manifest.json` 位于 ZIP 根。发布者只打包拥有分发权限的 MOD。先构建新的 release 目录，再切换 HTTP 服务根；库拒绝覆盖既有签名清单，避免多个文件更新期间提供互不匹配的版本。

## 同步 API

```csharp
using var sync = new ModSyncClient();
ModSyncResult result = await sync.SyncAsync(
    new Uri("https://server.example/mods/releases/20261030/"),
    profileDirectory, "windows", fingerprint, cancellationToken: cancellationToken);
string modsPath = result.ModsDirectory;
// 停止旧客户端后，用 --mods-path modsPath 启动受支持的 SMAPI 客户端。
```

默认只允许 HTTPS、不跟随重定向、拒绝 HTTP Content-Encoding。开发环境 HTTP 必须同时满足回环 URL 与 `new ModSyncOptions { AllowHttpLoopback = true }`。密钥指纹须预先取得并确认，不能自动相信同一下载连接上返回的公钥。生产不传入自定义 `HttpMessageHandler`；该参数仅用于可控测试传输。

安装目录必须为空或已带 `.unified-profile` 标记；不得使用游戏安装目录。每次安装直接写入唯一且尚未被选中的 `generations/<guid>/Mods/<id>`，完成全部 ZIP 校验与元数据写入后，才原子替换唯一提交点 `current.json`。这样不需要重命名已含文件的目录，允许 Windows 扫描器或其它只读进程持有不共享删除的子文件句柄。失败不会切换当前 generation；无法立即清理的失败目录保持未选中，原始拒绝或取消异常保留清理失败信息。已提交及旧 generation 都保留，不能在仍有客户端运行时清理。

限制检查包含签名、SHA-256、下载尺寸、文件数、展开总量、压缩比例、循环/缺失/版本冲突依赖、路径穿越、跨平台设备名、大小写冲突及 ZIP 链接。安装和选择指针的原子性针对进程异常；突然断电后的目录元数据持久性仍取决于文件系统，调用方应在启动时校验和重同步。

API 的 `RequiresRestart` 始终为 true。此库不承诺 iOS 可执行下载 DLL 或运行 Harmony；实际能力由平台探针决定。签名验证只证明包来自已信任的发布者，DLL 仍拥有宿主进程权限。

## 验证

```powershell
dotnet test tests/Unified.Mods.Tests/Unified.Mods.Tests.csproj
```

测试覆盖正常安装、签名及 pin 破坏、篡改包、失败保留上个 generation、依赖图、路径/链接/设备名/大小写冲突、解压炸弹、传输限制和发布工具。Windows 文件句柄用例真实复现旧目录重命名被拒，并在相同读锁下验证新指针提交；另测锁定 current、取消和清理受阻时保留原提交点。单元测试使用受控 HTTP handler，不代表游戏联机或移动端已通过。
