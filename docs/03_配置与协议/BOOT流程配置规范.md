# BOOT 流程配置规范

**DFT-BOOT-001　1.0　2026-12-22**　适用于两种桌面版本。对应 F14–F23、F30–F38。配置人员从[数据字典](数据字典与配置文件说明书.md)第 10 节获取可执行的最小 Mock 示例。

## 1. 新建、修改和发布

1. 在「系统设置」核对当前项目文件和 BOOT 目录。按解析后的文件路径查找所有引用方，备份项目清单和流程。多个项目共用一份文件时，若只有一个项目改动，先在副本中给它单独绑定文件。
2. 在通用版切换到系统管理员，进入「流程配置」。空白新建或从模板创建时形成项目草稿，名称须符合 F15。添加节点前主动选择模板。取消草稿不应留下新 BOOT。
3. 逐项核对协议文件、节点名称、顺序和参数。改用其他模板时，先添加新节点，核对算法、参数和块大小后再删除旧节点。新节点不继承旧节点的配置。排序后按 1 起连续编号。执行器按 `flow` 的数组位置运行，不能靠调整 `id` 改顺序。
4. 保存前处理错误和警告。已有文件只重写 `flow`，保留 `scripts` 和其余根字段的值。编辑步骤可能重写其扩展属性，JSON 格式和注释也可能变化。保存前后对照备份，重新载入每个引用项目并比对固件刷写总览中的步骤。
5. 开始刷写时会重读流程。若预览后文件发生变化，重新加载核对。将通过验证的项目清单、流程和适配记录一起发布。独立版从包内读取固定配置。

## 2. 内置模板对照

下表由当前[模板目录](../../src/DiagnosticFlashTool.Core/Flashing/BuiltInFlowStepTemplateCatalog.cs)提取，共 19 项。第四列中下载类型写入 `stepType`，普通节点写入 `service` 和 `subService`，后者不填 `stepType`。固定字节按表中顺序写成字符串数组。

| 分类 | templateId | JSON 的 name | 类型或服务 / 子服务 | extend |
| --- | --- | --- | --- | --- |
| 下载流程 | `download.driver` | 驱动下载 | DownloadDriver | 空 |
| 下载流程 | `download.application` | 应用下载 | DownloadApplication | 空 |
| 会话控制 | `session.default` | 进入默认会话 | 0x10 / 0x01 | 空 |
| 会话控制 | `session.programming` | 进入编程会话 | 0x10 / 0x02 | 空 |
| 会话控制 | `session.extended` | 进入扩展诊断会话 | 0x10 / 0x03 | 空 |
| ECU 复位 | `reset.hard` | 硬复位 | 0x11 / 0x01 | 空 |
| 安全访问 | `security.level1.seed` | 请求Seed(Level1) | 0x27 / 0x01 | 空 |
| 安全访问 | `security.level1.key` | 发送Key(Level1) | 0x27 / 0x02 | 空 |
| 安全访问 | `security.level3.seed` | 请求Seed(Level3) | 0x27 / 0x05 | 空 |
| 安全访问 | `security.level3.key` | 发送Key(Level3) | 0x27 / 0x06 | 空 |
| DTC 设置 | `dtc.disable` | 关闭DTC | 0x85 / 0x02 | 空 |
| DTC 设置 | `dtc.enable` | 开启DTC | 0x85 / 0x01 | 空 |
| 通信控制 | `communication.disable` | 关闭收发 | 0x28 / 0x03 | 0x03 |
| 通信控制 | `communication.enable` | 开启收发 | 0x28 / 0x00 | 0x03 |
| 例程控制 | `routine.start.ff01` | 启动例程 | 0x31 / 0x01 | 0xFF 0x01 |
| 例程控制 | `routine.start.aaaa` | 启动例程 | 0x31 / 0x01 | 0xAA 0xAA |
| 例程控制 | `routine.vendor.ff01` | 启动例程 | 0x31 / 0xFF | 0x01 |
| 例程控制 | `routine.crc.driver` | 驱动CRC校验 | 0x31 / 0x01 | 含 driver.crc 的例程参数 |
| 例程控制 | `routine.crc.application` | 应用CRC校验 | 0x31 / 0x01 | 含 application.crc 的例程参数 |

`templateId` 去除首尾空白后忽略大小写。`name` 去除首尾空白后精确匹配，`stepType` 忽略大小写。服务、子服务按字节比对，固定扩展数据按展开后的字节序列比对。所有模板都使用 `physical`。历史步骤没有模板 ID 时可按固定字段反查，显式填写错误 ID 时需按正确模板重建节点。显示标题与 JSON 名称可有差异。

## 3. 校验规则和执行边界

| 阶段 | 检查 | 结果 |
| --- | --- | --- |
| 加载 | 文件有效、flow 非 null、元素非 null | 损坏时无法形成可执行预览。空数组只能继续编辑 |
| 模板核对 | 已知模板、固定字段、物理寻址、专用字段归属 | 未匹配、非下载声明 CRC、非发送 Key 节点填算法或参数均阻断 |
| 顺序校验 | 发送 Key 前存在请求 Seed，名称已注册。按项目规范成对选择级别 | 缺前序或算法无效会失败。孤立 Seed 可产生警告，工程人员还须核对级别配对 |
| 兼容字段 | `receive`、`verify`、`testerPresentIntervalMs` 仅提示。`eraseRoutine` 非空阻断 | 不依赖自定义响应匹配、脚本执行或周期保活。擦除要求由项目协议评审 |
| 文件与运行 | 按下载类型准备镜像。块大小是正整数，缺省 `0xF0` | 执行时解析并限制实际分块。仅通过静态校验不足以证明块大小、镜像地址和 ECU 适配性 |

## 4. 显式 CRC 校验

下载节点可选 `CRC16_DNP`、`CRC32` 或「算法管理」中的项目 CRC。计算范围为连续固件数据，单次 `0x36` 分块大小不改变校验值。声明 `crcAlgorithm` 后，后续必须有对应校验例程，例程 `extend` 至少引用本类 CRC。仅有固定例程号或引用长度不会完成 CRC 校验。下载产生一组起址、有效字节数和校验值。多段不连续数据不满足这一约束。应按项目要求复核镜像布局，不自行填补空洞。

| 部分 | 允许值 | 含义 |
| --- | --- | --- |
| 前缀 | `driver`、`application` | 两类固件分开，先声明再引用 |
| 字段 | `start`、`length`、`crc` | 装载起址、数据字节数、计算值 |
| 格式 | `u16be`、`u16le`、`u32be`、`u32le` | 无符号 16/32 位，大端或小端。超出所选位宽时失败 |

以下仅为 Mock 测试片段。示例例程号和参数顺序沿用原有刷写会话测试。请按目标规范确认实际例程号、参数、校验范围、字节序和结果判据。

```json
{
  "name": "Mock_CRC",
  "flow": [
    { "id": 1, "templateId": "download.application", "name": "应用下载",
      "stepType": "DownloadApplication", "crcAlgorithm": "CRC32", "blockSize": "0x20" },
    { "id": 2, "templateId": "routine.crc.application", "name": "应用CRC校验",
      "service": "0x31", "subService": "0x01", "addressing": "physical",
      "extend": ["0xF2","0x04","${application.start:u32be}","${application.length:u32be}","${application.crc:u32be}"] }
  ],
  "scripts": []
}
```

反例可在隔离副本中验证。删除第二步应报告未使用应用 CRC。调换两步应报告变量提前使用。把第二步改用驱动 CRC 应报告类别不符。多次声明同一类下载时逐次安排相应校验，避免用最后一次计算值代替前一次。

当前随包配置的阻断项见[随包项目适配记录](../06_项目交付/随包项目适配记录.md)。禁止通过删掉校验声明来获得放行。按项目要求补全配置后，重新执行模板校验、[离线回归](../04_测试文档/软件测试计划.md)和授权台架验证。
