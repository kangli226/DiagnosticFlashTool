# ECU-X 构建与配置说明

`DiagnosticFlashTool.Product.EcuX` 是解决方案中面向固定 ECU 的 WPF 构建目标，通过 Application 会话层复用 CAN、ISO-TP、UDS、固件解析和刷写能力。[ECU-X 构建配置与行为](软件功能说明.md#7-ecu-x-构建配置与行为)

## 发布配置

发布包中的产品默认值由下列文件提供。

- 设备、CAN 地址、帧格式、UDS 时间、Seed&Key DLL ABI 和固件槽位。[ecu-profile.json](../src/DiagnosticFlashTool.Product.EcuX/resources/product/ecu-profile.json)
- 固定 ECU 的 UDS 刷写步骤。[ECU-X.json](../src/DiagnosticFlashTool.Product.EcuX/resources/product/BOOT/ECU-X.json)

当前 CAN 地址、帧格式、波特率和 BIN 回退地址是示例值。接入真实 ECU 前必须按通信矩阵和 Bootloader 规范确认并替换。产品 JSON 随发布包管理。用户选择的固件、DLL 和时间参数写入 `%LocalAppData%\DiagnosticFlashTool\EcuX\settings.json`。

从仓库根目录生成 ECU-X 构建的发布包。

```powershell
dotnet publish src/DiagnosticFlashTool.Product.EcuX/DiagnosticFlashTool.Product.EcuX.csproj -c Release -p:PublishProfile=Folder-win-x64
```

交付完整的 `artifacts/publish/DiagnosticFlashTool.Product.EcuX/` 目录，保留 `resources/product/`、`resources/native/`、Worker 的 EXE、DLL、依赖清单、运行时清单与共享程序集。

该构建需要 x64 .NET 10 Desktop Runtime，调用算法 Worker 时还需 x86 .NET 10 Runtime。x64 发布配置与 Worker 的 x86 配置隔离，缺少必需的 Worker 文件时构建或发布会失败。免安装运行时的交付需要分别提供相应位数的 self-contained 发布物。[ECU-X 发布配置](../src/DiagnosticFlashTool.Product.EcuX/Properties/PublishProfiles/Folder-win-x64.pubxml)

## Seed&Key DLL

独立的 x86 `DiagnosticFlashTool.SeedKeyWorker.exe` 支持以下入口与调用约定。

- `GenerateKeyEx(seed, seedSize, level, variant, key, maxKeySize, actualKeySize)`
- `GenerateKeyExOpt(seed, seedSize, level, variant, options, key, maxKeySize, actualKeySize)`
- `cdecl` 和 `stdcall`

选择 x64 DLL 时，工具在调用前报告位数不匹配。对接仅提供 x64 的供应商 DLL 需要相应架构的 Worker 发布变体。

## 实车接入检查

1. 确认目标总线与 ECU-X 使用的经典 CAN/ISO-TP 一致。
2. 确认物理请求 ID、功能请求 ID、响应 ID 和标准帧或扩展帧。
3. 确认 P2、P2*、S3 和 ResponsePending 总超时。
4. 确认 0x27 子功能与传给 DLL 的 security level、variant、options。
5. 确认擦除、校验、CRC 例程及固件地址。当前示例流程只包含会话、安全访问、下载和复位。
6. 使用 Mock 跑通配置和文件解析后，再以台架电源和目标 ECU 做异常断电、NRC、超时及重复刷写验证。
7. 调用供应商算法时，在目标机上验证 x86 Worker 可启动，并核对正式算法 DLL 的调用结果。
