# 验证记录（Verification Records）

> 文档编号：**CYWS-VR-001** ｜ 更新：2026-11-29
> 格式说明：每条记录含 **ID / 方法 / 环境 / 命令或步骤 / 结果 / 证据摘录 / 结论**。
> 方法图例：T 单测 ｜ D 实机演示 ｜ R 审查 ｜ A 分析。需求映射见 `requirements.md`。

---

## 环境基线（所有实机演示共用）

| 项 | 值 |
|---|---|
| 游戏版本 | SCP:SL **14.2.9**（Build 2026-11-04，GUID de44eb87…） |
| LabAPI | **1.1.7**（`SCPSL_Data\Managed\LabApi.dll`） |
| Harmony | 0Harmony **2.2.2**（由框架随 `dependencies\global` 部署） |
| 服务端 | `E:\Steam\steamapps\common\SCP Secret Laboratory Dedicated Server`（Steam 安装） |
| 启动方式 | `LocalAdmin.exe 7777 --acceptEULA --useDefault --printStd` |
| 构建 | .NET SDK 10.0.302，Release，`SL_REFERENCES` → 服务端 Managed |
| 插件部署 | `LabAPI\plugins\global\0CywApi.dll` + `dependencies\global\{CywApi.Core.dll, 0Harmony.dll}` |

---

## VR-001 构建验证（T）

- **命令**：`dotnet build CywApi.slnx -c Release --no-incremental`
- **结果**：**0 警告 / 0 错误**（多次重复执行一致）
- **映射**：CYWS-BLD-001
- **结论**：✅ 通过

## VR-002 单元测试战役 #1（T）

- **命令**：`dotnet test tests\CywApi.Tests -c Release`
- **结果**：**23/23 通过**（AnsiColorParser 7 + CywPatchFilter 11 + VersionRange 5 + 基础设施 1）
- **映射**：LOG-002/004、PAT-003、CMP-002、HLR-007
- **结论**：✅ 通过（覆盖率测量见 VR-008）

## VR-003 实机演示 #1：加载与启用（D）— 2026-11-08 12:06

- **证据摘录**（真实服务器日志）：
  ```
  [LabApi] [LOADER] Successfully loaded 0Harmony, Version=2.2.2.0
  [LabApi] [LOADER] Successfully loaded CywApi.Core, Version=0.1.0.0
  [LabApi] [LOADER] Successfully loaded CywApi
  [0CywApi] CYW's API v0.1.0 starting (LabAPI 1.1.7)...
  [0CywApi] [compat] game version 14.2.9 is supported
  [DEBUG]   [modules] enabled: Compatibility（后接 Patching，顺序符合优先级）
  [0CywApi] [modules] 2/2 enabled
  [0CywApi] CYW's API v0.1.0 enabled.
  [LabApi] [LOADER] Successfully enabled 'CywApi', Version: 0.1.0, Author: 'CYW'
  ```
- **映射**：HLR-001/003/005/006、MOD-001、CMP-001、BLD-002/003、CFG-001
- **结论**：✅ 通过（服务器稳定运行 180s+，无异常）

## VR-004 实机演示 #2：坏配置容错 + 禁用开关（D）— 2026-11-08 15:58 / 16:01

- **步骤 A（损坏 YAML）**：将 config.yml 写入非法 YAML 后启动：
  ```
  [ERROR] [LabApi] [CONFIG_LOADER] Couldn't read the configuration ... YamlException (Line: 1 ...)
  [WARN]  [LabApi] Failed to load the configuration file, using default values.
  [0CywApi] CYW's API v0.1.0 starting ... [modules] 2/2 enabled ... enabled.
  ```
- **步骤 B（properties.yml `is_enabled: false`）**：插件被加载但**零运行时输出**（无 banner/模块/补丁/注入），禁用后恢复 `is_enabled: true`。
- **映射**：CFG-002、HLR-002；HLR-001（禁用边界）
- **结论**：✅ 通过

## VR-005 实机演示 #3：补充联测（故障注入）（D）— 2026-11-08 16:33

- **注入项**：① 抛异常模块（最高优先级）② 目标不存在的补丁类 ③ `MinGameVersion` 临时提升至 99.0.0 ④ BuildInfo 全文输出。
- **证据摘录**：
  ```
  [ERROR] [modules] 'TempThrowing' failed to enable: InvalidOperationException: temp exception module test
  [modules] 2/3 enabled
  [WARN]  [compat] game version 14.2.9 is outside the supported range (>= 99.0.0)...
  [DEBUG] [compat] buildinfo: Build info: ... CYW's API v0.1.0
  [ERROR] [patcher] failed to apply CywApi.Patching.TempFailingPatch: Patching exception in method null
  [cyw-selftest] good patch hit ×2
  [DEBUG] [patcher] applied 1 method(s) from CywApi.Patching.TempGoodPatch
  [patcher] 0CywApi: +1 applied, 1 failed, 0 skipped
  [0CywApi] CYW's API v0.1.0 enabled.
  ```
- **映射**：MOD-002（2/3 隔离）、PAT-002（+1/+1 隔离）、CMP-002（越界警告）、CMP-003（注入字面实锤）
- **观察项 OBS-001**（不影响本记录结论）：该次运行结束时进程早于测试脚本检查点自行结束（日志显示服务器已进入 idle 后）；证据窗口（启用后前 20 秒）完整。待后续运行复查，若无复现则关闭。
- **结论**：✅ 四项全部通过；注入代码已于测试后移除（工作区干净，见 VR-006 F-000）

## VR-006 审查记录：DO-178C 优化轮（R）— 2026-11-08

**审查范围**：Phase 0–1 全部产物（需求/代码/测试/脚本/文档），五轴（正确性/可读性/架构/安全/性能）。

| 发现 | 严重度 | 描述 | 处置 |
|---|---|---|---|
| F-000 | — | 验证用临时代码（3 个 Temp 文件 + 3 处临时修改）存在于工作区 | ✅ 已撤销（`git checkout` + 删除，工作区干净——注入/移除流程本身作为流程演练记录） |
| F-001 | Required | `CywConfig` 分区属性若被 YAML 显式置空（如 `log:`），后续访问可能空引用 | 🔧 修复：setter 空值防护（映射 CYWS-CFG-004） |
| F-002 | Required | `AnsiColorParser` 参数/返回对 null 的处理与可空性声明不符（可读性/正确性） | 🔧 修复：签名改可空 + 新增空值用例（映射 CYWS-LOG-004） |
| F-003 | Required | `CywPatcher.Apply` 对同一程序集重复调用可能重复打补丁（重载安全性） | 🔧 修复：已应用程序集集合守卫（映射 CYWS-PAT-006） |
| F-004 | Required | `CywModuleManager.Register` 在 `EnableAll` 之后调用会被静默忽略 | 🔧 修复：运行态守卫抛出异常（映射 CYWS-MOD-004） |
| F-005 | Nit | `CywModuleManager.EnabledCount` 未被使用 | ✅ 采纳：汇总日志改用该属性，消除未使用公开成员疑义 |
| F-006 | FYI | `CywPatchFilter` 对 `"*"` 模式（不匹配任何类型）不作为通配符 | 📄 已在需求 LLR CYWS-PAT-003 明示匹配语法；保持现状 |
| F-007 | Nit（流程） | 变异抽查恢复环节：增量构建因旧时间戳跳过重编译，复测跑在变异产物上（假红） | 🔧 流程加固：恢复后强制重建/touch；规则已写入 CONSTRAINTS.md 关键规则提醒 |
| F-008 | **Critical（构建阻断）** | 目录名含撇号（`CYW's.Plugins`）劈断 MSBuild item-transform（`@(DocFileItem->'$(OutDir)...')` 的单引号被展开路径中的撇号截断）→ `MSB3021` 构建失败 | ✅ 已修复：全仓库目录去撇号（`CYW.Plugins` / `CYW.NameTag`），品牌名仅保留在显示元数据；规则写入 CONSTRAINTS.md |
| F-009 | Required（脚本） | `deploy.ps1` 以数组 splat 传参，`-SkipBuild` 被位置绑定为 `Configuration` 值 → 打包失败 | ✅ 已修复：改为条件直接调用；执行演示复测（打包+解压落位）通过 |
| F-010 | Required（分发） | CI artifact 双层 zip：上传预打包 `CYW-Plugins.zip` 被 artifact 服务再包一层 → 用户下载后需解压两次（用户报告发现） | ✅ **已闭环**：CI 改上传 `dist/release` 目录；`packaging.ps1` 双形态输出；`deploy.ps1` 目录复制（提交 `daf5d04`）。**远端复核（2026-11-09）：run #5 artifact 下载解包 = 单层（根即 plugins/dependencies/README）** |

- **审查者**：AI 优化轮（作者与审查者同源，独立性受限已声明；人工评审为最终把关）
- **结论**：4 项 Required 修复 + 1 项 Nit 采纳；修复均处于本优化轮内完成并回归（见 VR-007/VR-008/VR-009）。

## VR-007 变异抽查：验证的验证（T）— 2026-11-08 完成

- **方法**：将 `AnsiColorParser.ToAnsi` 的 `char.ToLowerInvariant(next)` 变异为 `next`（大小写敏感化），以 TRX 报告记录；恢复文件（内容比对确认）后**强制重建**复测。
- **结果（TRX 计数）**：
  - 变异版：`total=10 passed=9 failed=1`——失败项 = `CywApi.Tests.AnsiColorParserTests.ToAnsi_Is_Case_Insensitive` ✅ 测试有效捕获注入缺陷
  - 恢复版（强制重建后）：`total=26 passed=26 failed=0` ✅
- **过程发现 F-007（已登记于 VR-006）**：直接复制恢复后复测仍红——MSBuild 增量构建因恢复文件时间戳旧而跳过重编译（复测跑在变异产物上）。流程加固已写入 CONSTRAINTS.md。
- **映射**：LOG-002（测试有效性）、HLR-007
- **结论**：✅ 通过

## VR-008 覆盖率测量（T）— 2026-11-08 完成

- **命令**：`dotnet test tests\CywApi.Tests -c Release --collect:"XPlat Code Coverage" --results-directory tests\TestResults`（coverlet.collector 6.0.4，cobertura 输出）
- **结果（CywApi.Core 包）**：**行覆盖 81/81 = 100%**；**分支覆盖 66/68 = 97.05%**
- **说明**：插件程序集（0CywApi）不在离服测量范围——其覆盖由实机演示（VR-003/004/005/009）承担（生命周期 README §4）
- **棘轮**：数字已写入 CONSTRAINTS.md 实测记录表（只许升不许降）
- **映射**：HLR-007、BLD-004
- **结论**：✅ 通过（未覆盖 2 分支列入遗留项：空/边界路径补充用例）

## VR-009 实机演示 #4：稳健性（null 配置段 + 全量回归）（D）— 2026-11-08 17:54 完成

- **配置注入**：`debug: true` + `log:`（null）+ `patches: disabled: null` + `compatibility:`（null）——全部为空值形态。
- **证据摘录**：
  ```
  [0CywApi] CYW's API v0.1.0 starting (LabAPI 1.1.7)...          ← 启用正常（含颜色）
  [0CywApi] [compat] game version 14.2.9 is supported
  [DEBUG]   [compat] build info updated
  [0CywApi] [patcher] 0CywApi: +0 applied, 0 failed, 0 skipped   ← disabled:null 被安全处理
  [0CywApi] [modules] 2/2 enabled
  [0CywApi] CYW's API v0.1.0 enabled.
  ```
- **全程无 NullReferenceException**；服务器完整运行至 idle 模式；测试后配置已恢复。
- **回归**：同批执行全量构建（警告清零后复验 0/0）、26/26 单测、部署脚本。
- **映射**：CYWS-CFG-004（演示 ✅）、CYWS-PAT-006 / CYWS-MOD-004（实现 + 审查 + 本批回归）
- **结论**：✅ 通过

## VR-010 结构迁移（EXILED 对标整合）与打包链路（K2 执行演示）— 2026-11-08

- **变更范围**：仓库根上移（`.git` / `.github` / `CywApi.slnx` / README / AGENTS / CONSTRAINTS 位于根）；全部产品迁入 `CYW.Plugins/`（对标 EXILED 的 `EXILED/` 产品目录模式）；新增 `Directory.Build.props`（共享属性 + **统一输出 `bin/<Configuration>`**）、`build.ps1`、`packaging.ps1`；CI 改为全量构建 + **单包 artifact**。
- **命令与结果（本地实测）**：
  - `dotnet build CywApi.slnx -c Release --no-incremental`（警告即错误）→ **0 警告 / 0 错误**
  - `dotnet test CywApi.slnx -c Release --no-build` → **26/26 通过**（解决方案级运行 ✓）
  - 共享输出目录（构建产物全集）：`0CywApi.dll` / `0CywApi.xml` / `0Harmony.dll` / `CywApi.Core.dll` / `CywApi.Core.xml`——无构建工具泄漏；publicizer 照常运行（`obj/…/publicized` 已生成，`ExcludeAssets=runtime` 未破坏其功能）
  - `pwsh packaging.ps1 -SkipBuild` → `dist/CYW-Plugins.zip`（388 KB）：`plugins/global/0CywApi.dll` + `dependencies/global/{CywApi.Core.dll, 0Harmony.dll}` + `README-INSTALL.txt`
  - `deploy.ps1 -SkipBuild` → 解压落位 `LabAPI\plugins\global` + `dependencies\global` ✓
- **本批发现（执行演示捕获）**：F-008（撇号路径劈断 MSBuild，Critical，已修复）、F-009（deploy 参数绑定 bug，已修复）。
- **映射**：CYWS-BLD-001/002/003/004、HLR-008（可复现环境）。CI 远端的全量绿灯将作为推送后的补充证据。
- **结论**：✅ 通过（CI 远端复验后最终关闭）
- **补充：F-010 修复后复验（2026-11-08）——单层 artifact 链路**：
  - `pwsh packaging.ps1 -SkipBuild` → `dist/release/`（`README-INSTALL.txt` + `plugins/global/0CywApi.dll` + `dependencies/global/{CywApi.Core.dll, 0Harmony.dll}`）+ `dist/CYW-Plugins.zip`（同内容分发副本）
  - `deploy.ps1 -SkipBuild` → 目录复制落位 `LabAPI\{plugins\global, dependencies\global}` ✓（免解压往返）
  - CI：`upload-artifact` 改上传 `CYW.Plugins/dist/release` → 下载的 artifact 即单层（根为 `plugins/ + dependencies/`）
  - 修复提交 `daf5d04`；**远端复核（2026-11-09）**：run #5（`daf5d04`）/ run #6（`719a174`）全绿；下载 run #5 artifact 解包 → 根即 `plugins/` + `dependencies/` + `README-INSTALL.txt`（**单层确认**）——该发现闭环

## VR-011 质量加固战役 QA 轮：构建 / 单测 / 覆盖率（T）— 2026-11-15 13:10

- **基线**：战役代码（`fc25d5a` + `90ae9c4` + `c7da147`）
- **命令与结果**：
  - `dotnet build CywApi.slnx -c Release --no-incremental` → **0 警告 / 0 错误**
  - `dotnet test CywApi.slnx -c Release --no-build` → **45/45 通过**（36 Fact + 1 Theory 含 9 InlineData，静态清点与运行时计数精确一致）
  - 覆盖率（coverlet/cobertura）→ **行 113/113 = 100%**；**分支 90/92 = 97.83%**（较基线提升；未覆盖 2 点 = `CywPatchFilter` 历史缺口，已登记 CONSTRAINTS）
  - 双次 `--no-incremental` 重建字节一致；最终工件 SHA256 `8C744868C0F2896C06641D843EF76852373AEB0F2D49B99D70C030D810965030`（bin=dist=部署=zip 条目）
- **补充（CI 外部证据）**：runs #11（`fc25d5a`）/ #13（`c7da147`，含全部战役代码）/ #14（`77d4d52`）/ #15（`045777c`）全绿
- **映射**：BLD-004、HLR-007、CONSTRAINTS 棘轮（45 / 113-113 / 90-92）
- **结论**：✅ 通过

## VR-012 实机演示 #5：S1 启动+启用+CMP-003 修复验证（D）— 2026-11-15 13:36

- **环境**：SCP:SL 14.2.9 专用服务器（LocalAdmin 7777，headless，0 玩家）
- **证据摘录**：
  - 加载链 `Successfully loaded 0Harmony / CywApi.Core / CywApi`
  - `Successfully enabled 'CywApi', Version: 0.1.0, Author: 'chuyuewei'`（身份变更实机可见）
  - `[compat] plugins enabled` 行后 **`build info updated` 出现 2 次** = CMP-003 后置重注入执行的双标记
  - 启动 Mod Description 块含 `- CywApi by chuyuewei [0.1.0]: ...` 与 `CYW's API v0.1.0`（最终输出含注入行，用户可见半达成）
  - `[modules] 2/2 enabled`；全日志零异常
- **映射**：CMP-003（修订后）、CMP-004（IsTransparent 现状符合裁决）、身份元数据
- **结论**：✅ 通过

## VR-013 实机演示 #6：S2 LOG-005 活体探针 + 清理证明（D）— 2026-11-15 17:14

- **方法**：`TEMP-VERIFY` 探针（ESC/CR/BEL/C1/LF 构造串）→ 构建/部署/启动捕获 → `git checkout` 移除 → 重建 → 清洁证明（依 A1-5 纪律）
- **证据摘录**：
  - 探针输出行（节选）：`TEMP-PROBE esc[?[31m] cr[?] bel[?] c1[\u009B] lf-ok`（第二行 `TEMP-PROBE line2`，LF 保留）
  - 归因裁决：C1 以字面 `\u009B` 呈现 = 插件层净化实锤；ESC/CR/BEL 显示为 `?`（内存为控制图形符 U+241B 等，单测证明；GB2312 控制台写出层对不可映射字形降级）。**安全属性达成**：零原始控制字节、零异常；"统一为 \uXXXX 字面表示"列为可选精化
  - 清理证明：树洁净；`TEMP-VERIFY`/`TEMP-PROBE` 在源码/部署/bin/dist/zip 全零；重建 SHA256 与 dist/部署/zip 条目字节一致
- **映射**：LOG-005（D 半）、CONSTRAINTS 临时代码纪律
- **结论**：✅ 通过

## VR-014 实机演示 #7：S3 禁用周期（D）— 2026-11-15 18:06 / 18:16

- **步骤 A（is_enabled: false）**：插件加载但零运行时输出（无 banner/modules/patcher/compat 行）、零异常
- **步骤 B（恢复 true）**：完整启用链回归（banner → compat 14.2.9 → modules 2/2 → enabled，Author: chuyuewei）；零异常；无 TEMP-PROBE 输出（清洁构建确认）
- **映射**：HLR-001（禁用边界）、G1 生命周期家族、MOD-005 禁用路径回归
- **备注**：LabAPI 1.1.7 无热重载，周期为跨两次启动语义
- **结论**：✅ 通过

## VR-015 独立复评：RV3（R）— 2026-11-15

- **范围**：批次 A+B 全部修复对照 requirements v1.1；历史发现 RV2-01 至 RV2-17 / SEC1 全项处置核对
- **结论摘要**：**Approve-with-fixes**；修复逐项 verify 通过；2 Minor（RV3-01 注释措辞，修复于 `cda3d58` 且重建字节恒等；RV3-02 措辞建议，免处理）；无 Blocker；生命周期对称判定通过
- **按设计保留开放**：RV2-07（配置文档以 XML 注释承担）、RV2-17（补丁层离服测试按 D14 不做）、SEC1-03（异常日志策略文档化，随文档轮）
- **UNVERIFIED 要点**：`example/` 为 master 线索 vs 发布版 1.1.7（由 VR-012 实机裁决）；Harmony API 形状以用法一致性核实
- **结论**：✅ 通过（含 RV3-01 修复闭环）

## VR-016 澄清记录：config.yml 注释机制 + 工件哈希基线（A）— 2026-11-15

- **S4 澄清（闭合 RV2 评审 UNVERIFIED#1）**：读取部署产物 `configs/7777/CywApi/config.yml`（134 字节）：LabAPI 1.1.7 生成的配置不含任何注释（XML 文档注释与 Description 均不渲染；纯键值序列化）。键说明职责改由 README 配置表承担（后续文档项）。
- **工件哈希基线澄清**：构建为同 HEAD 确定性（受控实验：同一 HEAD 下 csproj 注释变更前后字节恒等 `47144720...`）；哈希随提交变化系因 SDK 将 HEAD SHA 嵌入 `AssemblyInformationalVersion`。三个证据工件 `D7D621A1...`（HEAD `77d4d52`）/ `8C744868...`（HEAD `045777c`）/ `47144720A47D2824C153EAB235D88EA602ED1861EF8270B2CEFCB3B4D13792C3`（HEAD `5adb18a`）之间**零 .cs 变化**（git diff --name-status 逐段核实）→ 行为等价；发布候选将在 RM 阶段以最终 HEAD 重新构建并实机冒烟认证。
- **映射**：RV2 UNVERIFIED#1（闭合）、QA/CI 哈希一致性方法论
- **结论**：✅ 记录归档

## VR-017 最终候选 QA-A：保留证据、构建/覆盖率与 S1/S3（T/D/R）— 2026-11-22

- **候选基线**：HEAD / source baseline `8522c39bae624b3b413740f4a6e7afe7c9a7249a`。
- **最终候选 SHA256**：
  - `0CywApi.dll`：`71CEA7AE72322DCA1099DA6FEA7698AA79C84C65EBF9EBFF132BE9D50AC22A8E`
  - `CywApi.Core.dll`：`59F3E101B4AFA985EBB9D234B9F24C9D3E3764D7CFD92320E23D02EB6EF92FC3`
  - `0Harmony.dll`：`0DE0118C8F1D4408DE389CA33B46D2FF7778F3A8541B430CAE729EC913D899C7`
- **保留证据复核**：Release 构建 **0 警告 / 0 错误**；单元测试 **45/45 通过**；Core 行覆盖 **113/113（100%）**、分支覆盖 **90/92（97.83%）**。`bin` / `release` / zip / 已部署载荷身份完全一致。
- **实机场景**：S1 启动/启用与 S3 禁用/恢复均通过，零非预期插件异常。S3 仅是跨启动禁用/恢复回归，不替代 MOD-005 未启用状态 `DisableAll` 的定向演示。
- **证据位置**：`%TEMP%\opencode\qa-a-8522c39`；后续干净安装补证见 `%TEMP%\opencode\qa-a2-8522c39`（VR-018）。
- **评审结论说明**：QA-A 保留证据评审原判 **PARTIAL**，唯一缺口是原始干净安装 transcript 缺失；该缺口已由 QA-A2 的 `00-clean-install-transcript.log` 闭合。QA-A + QA-A2 合并结论为 **PASS**。
- **映射**：BLD-001/004、HLR-007、CMP-003（S1）、HLR-001、MOD-005（仅 S3 回归，定向缺口保持开放）、最终候选身份核验。
- **结论**：✅ 保留证据范围内通过；与 VR-018 合并后 QA-A 干净安装证据链完整。

## VR-018 最终候选 QA-A2：Windows 干净服务器仅 zip 安装（D）— 2026-11-22

- **候选**：`0CywApi.dll` SHA256 `71CEA7AE72322DCA1099DA6FEA7698AA79C84C65EBF9EBFF132BE9D50AC22A8E`；发布 zip SHA256 `2C69FBD21F17799E10A480947421711BAE1CB10424F5EED3C9A720C3EA426834`。
- **方法**：备份并清空目标目录后，仅执行 `[System.IO.Compression.ZipFile]::ExtractToDirectory($zip, $labRoot)` 将 `CYW-Plugins.zip` 解压到 LabAPI 根目录；未使用 `deploy.ps1`，未从 `bin` 复制文件。随后启动服务器验证安装。
- **结果**：Windows 干净服务器仅 zip 安装与启动验证通过，零非预期插件异常；与 VR-017 合并关闭 QA-A 的原始 transcript 缺口。
- **证据位置**：`%TEMP%\opencode\qa-a2-8522c39`
  - `00-clean-install-transcript.log`：干净安装完整 transcript。
  - `01-extracted-files-and-hashes.txt`：解压文件与哈希。
  - `02-s1-stdout-gb2312.log`：S1 启动输出。
  - `03-verification-summary.txt`：验证摘要。
- **边界**：本记录仅证明 Windows 解压与干净安装；非 Windows 解压仍为 **UNVERIFIED**。
- **映射**：HLR-008、Windows 仅 zip 干净安装发布边界、QA-A 证据缺口闭合。
- **结论**：✅ 通过（verified-on-clean-server，Windows）。

## VR-019 最终候选 QA-B：第三方共存、LOG-005 与回合重启（D）— 2026-11-22

- **候选**：`0CywApi.dll` SHA256 `71CEA7AE72322DCA1099DA6FEA7698AA79C84C65EBF9EBFF132BE9D50AC22A8E`。
- **共存对象**：真实第三方 ServerQoL `1.0.0.0`，SHA256 `BA466B2ACDCD6EA883493745C6BF2817AA8355EE7F4BB7800200AE25F5E740A7`；仅引用 LabAPI 1.1.7，无 EXILED / Harmony 依赖。外部测试专用 CywQaProbe SHA256 `9DF595250DA1A5BE1FA10627C89A29C03BC5C309A7F9C19839150457BAAB1C96`，仅用于验证，**从未随发布包分发**。
- **场景结果**：QAB-BOOT-01、QAB-CMP003-01、QAB-COEX-01、QAB-LOG005-01、QAB-ROUND-01、QAB-CLEAN-01 全部 **PASS**。
- **LOG-005 原始载荷计数**：ESC=0、CR=0、BEL=0、C1=0；LF 保留。GB2312 控制台显示 `?` 替换及字面 `\u009B`，与既有控制台降级归因一致。
- **回合重启**：恰好一次 round-restart 请求与一次 `RoundRestarted` 观察；第二次 `WaitingForPlayers` 未产生新请求，ServerQoL 保持启用。
- **清理证明**：最终恢复为仅 CYW 的部署与配置；最终候选哈希不变；无测试插件、测试进程或测试标记残留；QA-B 清理时仓库干净。
- **证据位置**：`%TEMP%\opencode\qa-b-8522c39`
  - `QA-B-report.md`、`03-la-test-stdout.log`、`04-log-analysis.txt`、`05-probe-byte-proof.txt`、`06-cleanup-final.txt`。
- **范围排除**：多玩家与玩家进出、性能、ServerQoL 玩法规则、非 Windows 解压、交互式桌面渲染均未验证。此次使用 headless LocalAdmin、0 玩家，未使用可见窗口。
- **映射**：CMP-003、LOG-005、真实第三方共存、回合重启、最终候选清理与身份保持。
- **结论**：✅ 在上述范围内通过；零非预期插件异常。

## VR-020 v0.1.0 正式发布（R/G5）— 2026-11-22

- **发布基线**：release commit `3ecfe36332a899ae08aab16ed5bde4c9f9617e62`；发布说明 `releases/v0.1.0.md`。本次发布未重建、未修改产品文件或发布工件。
- **CI 证据**：Build & Package run #22，run ID `44991469250`，结果 **success**：https://github.com/NewChuyuewei/sl-api/actions/runs/44991469250
- **标签证据**：annotated tag `v0.1.0`，tag object `9ee15e5e761b90ddf431fd2f448726d9f5114a4d`，目标 commit `3ecfe36332a899ae08aab16ed5bde4c9f9617e62`；已推送至 origin。
- **GitHub Release**：release ID `454255335`，名称 `CYW's API v0.1.0`，`draft=false`、`prerelease=false`：https://github.com/NewChuyuewei/sl-api/releases/tag/v0.1.0
- **唯一发布资产**：`CYW-Plugins.zip`，asset ID `778160003`，大小 **390117 bytes**：https://github.com/NewChuyuewei/sl-api/releases/download/v0.1.0/CYW-Plugins.zip
- **哈希同一性**：远端 API 资产 digest 与下载文件实测 SHA256 均为 `2C69FBD21F17799E10A480947421711BAE1CB10424F5EED3C9A720C3EA426834`；与 VR-018 认证发布 zip 哈希一致。
- **zip 内容核对**：恰好四项：`README-INSTALL.txt`、`plugins/global/0CywApi.dll`、`dependencies/global/CywApi.Core.dll`、`dependencies/global/0Harmony.dll`。内嵌候选 `0CywApi.dll` SHA256 `71CEA7AE72322DCA1099DA6FEA7698AA79C84C65EBF9EBFF132BE9D50AC22A8E`；Core `59F3E101B4AFA985EBB9D234B9F24C9D3E3764D7CFD92320E23D02EB6EF92FC3`；Harmony `0DE0118C8F1D4408DE389CA33B46D2FF7778F3A8541B430CAE729EC913D899C7`，均与最终候选身份一致。
- **独立复核**：Publication RM 裁决 **COMPLETE**。Commander 独立查询 release `454255335`，确认 `draft=false` / `prerelease=false` 与远端 digest；本地标签及下载文件哈希亦相符。
- **证据位置**：`%TEMP%\opencode\release-v0.1.0`
  - `07-release.json`：release 创建结果。
  - `08-asset.json`：资产上传结果。
  - `09-release-and-assets.json`：release 与资产最终查询。
  - `10-download-verification.txt`：下载、内容条目与哈希核验。
  - `11-final-state.txt`：发布后最终状态。
- **最终状态**：发布时仓库干净，已部署候选不变；无测试插件或测试进程，证据中无凭据。VR-017～VR-019 已登记的范围排除与开放项保持不变，本记录不扩大实机验证范围。
- **结论**：✅ **v0.1.0 发布完成（publication-complete）**；CI、标签、Release、唯一资产及远端/下载哈希证据链闭合。

## VR-021 定向验证：MOD-005 / PAT-007 / PAT-008 / PAT-009（D）— 2026-11-22

- **冻结候选**：已发布候选 `0CywApi.dll` SHA256 `71CEA7AE72322DCA1099DA6FEA7698AA79C84C65EBF9EBFF132BE9D50AC22A8E`，验证前后保持不变；未重建任何 CYW 源码或二进制，未修改产品或发布工件。
- **环境**：SCP:SL **14.2.9**、LabAPI **1.1.7**、Harmony **2.2.2**；headless LocalAdmin、**0 玩家**。
- **场景结果**（行号均指 `10-final-server-stdout-gb2312.log`）：

  | 场景 | 需求 | 实测结果 | 日志行 | 结论 |
  |---|---|---|---|---|
  | D-MOD-005 | CYWS-MOD-005 | 使用全新隔离模块管理器；未启用状态 `DisableAll` 的警告已捕获，无异常，注册表保持 **1**；随后 enable/disable 生命周期完整完成 | 232 | ✅ PASS |
  | D-PAT-007 | CYWS-PAT-007 | 首次类型发现抛出 `InvalidOperationException`；程序集保持未标记且计数为零。重试应用 **1** 个补丁，目标计数变为 **2**；第三次调用无操作，发现计数为 **2** | 233–240 | ✅ PASS |
  | D-PAT-008 | CYWS-PAT-008 | 真实 missing-base 依赖触发 WARN，包含 `1 loader exception(s)` 与首条异常消息；可用补丁成功应用，目标计数变为 **4** | 241–246 | ✅ PASS |
  | D-PAT-009 | CYWS-PAT-009 | 数值序列 **`0 → 10 → 11 → 10 → 0`**；INFO 审计准确报告 **1** 个受影响方法；外部 owner 的补丁在 CYW 撤销后存活；最终 QA 注册计数为 **0** | 247–251 | ✅ PASS |

- **外部测试工程与汇总**：三个外部 harness 项目均构建 **0 警告 / 0 错误**；定向场景汇总 **`passed=4 failed=0`**。这些工程仅用于验证，不构成 CYW 产品重建。
- **清理证明**：LabAPI 备份已恢复；plugins / dependencies / configs 清单差异均为 **0**；仅保留原候选依赖；无 QA 工件或 QA 进程残留；仓库干净；无 release 或 tag 变更。
- **证据位置**：`%TEMP%\opencode\qa-directed-mod-pat`
  - `QA-directed-report.md`：完整定向验证报告。
  - `10-final-server-stdout-gb2312.log`：最终服务器输出及上述行号证据。
  - `11-cleanup-final.log`：清理结果。
  - `13-post-report-state.txt`：报告后的最终状态。
- **UNVERIFIED（Mono 归因）**：自定义 PAT-007 Assembly wrapper 附近出现一次非致命 Mono `gpath.c:115: assertion 'filename != NULL' failed`。其来源与根因未确定；该输出未阻止重试、未引发托管异常，也未影响任何场景断言。**不将其认定为 CYW 缺陷，也不视为已解释。**
- **范围边界**：可选非法标量配置强制转换未运行；本任务未执行无关重建或玩家场景。本记录仅关闭上述四项定向验证缺口，不扩大其他验证范围。
- **映射**：CYWS-MOD-005、CYWS-PAT-007、CYWS-PAT-008、CYWS-PAT-009。
- **结论**：✅ 四项定向实机演示全部通过，对应定向验证债务关闭；冻结候选与发布状态不变。

## VR-022 PRN-S2：LocalAdmin stdout/stderr 拓扑实测（D）— 2026-11-23

- **冻结候选与探针**：候选 `0CywApi.dll` SHA256 `71CEA7AE72322DCA1099DA6FEA7698AA79C84C65EBF9EBFF132BE9D50AC22A8E`，验证前后保持不变；探针 `PrnS2Probe.dll` SHA256 `6DAC0038AAB882D0520D623B8669064A114BB6BFDC0E9BC421D5F183BC6DFC7E`。探针构建 **0 警告 / 0 错误**；源码扫描未发现 Console writer 或 encoding 变更（`Console.SetOut`、`SetError`、`OutputEncoding`、`InputEncoding`）。
- **环境**：SCP:SL **14.2.9**、LabAPI **1.1.7**、LocalAdmin **2.5.16**；headless 端口 `7777`、**0 玩家**。两次主运行的有效配置均含 `la_show_stdout_and_stderr: false`、`la_log_stdout_and_stderr: true`。
- **启动模式与结果**：

  | 模式 | 实际参数 | 实测结果 |
  |---|---|---|
  | 可见 | `7777 --acceptEULA --useDefault --printStd` | 每个 direct 与 structured marker 均在外层输出中捕获。 |
  | 隐藏 | `7777 --acceptEULA --useDefault` | 所有 direct marker 均不见于外层 stdout/stderr；structured marker 仍可见；LocalAdmin 内部日志保留每个 direct marker。 |

- **输出拓扑事实**：
  - **多行**：每个源文本行分别获得时间戳与 `[STDOUT]` 前缀；不存在 continuation-block 格式。
  - **Flush**：部分写入后调用 `Console.Out.Flush()` 未产生独立行；该文本与后续 `WriteLine` 拼接后才出现。后续的换行结尾输出无需显式 flush 即可出现。
  - **stderr**：三个 `Console.Error` marker 全部转为 `[STDOUT]`；`[STDERR]` 标签为 **0**，外层 stderr 为空。输出被合并且未重复，但未保留为独立 stderr 通道。
  - **ANSI**：direct 原始 `ESC[31m` 与 `ESC[0m` 字节保留；普通 structured Logger 对照行没有 ESC 字节。这不证明交互式颜色保真。
  - **Unicode**：外层捕获保留中文、带重音的 `é` 与 emoji 的 UTF-8 字节；LocalAdmin 内部日志同一行出现 mojibake。仅证明两层结果不同，**未建立通用 Unicode 保真结论**。
  - **顺序**：direct 行先于更早发出的 structured Logger 行被转发；两类输出各自相对顺序保留，但跨通道发出顺序未保留，本运行结果不构成调度保证。
- **裁决**：**CONDITIONAL**。未来 `LabApiConsoleSink` 仅在操作者通过 `--printStd` 或 `la_show_stdout_and_stderr: true` 启用 LocalAdmin 子进程实时输出显示时，才可作为**显式 opt-in、best-effort 的展示 sink**。正常 LabAPI structured `Logger` 路径必须保持权威日志路径与 fallback；无条件 direct-console 实时展示为 **NO-GO**。
- **编码者约束**：
  1. 必须取得两项确认：Printer/展示功能 opt-in，以及 LocalAdmin 实时输出 opt-in（`--printStd` 或 `la_show_stdout_and_stderr: true`）。缺少任一确认时，保持 sink 禁用或明确告警并使用 structured Logger fallback；写入无异常不等于实时可见。
  2. `la_log_stdout_and_stderr` 仅控制文件日志，不启用实时可见性，不能替代实时显示 opt-in。
  3. 仅写入完整、换行结尾的记录。
  4. 有界 MEC drain 与 grace interval 不能确认 LocalAdmin 已显示，也不能保证相对 structured 日志的顺序；不得在主线程阻塞等待确认。
  5. 不得依赖 `Console.Error` 作为独立通道；必须保留编码不确定性告警，且不得声称交互式 SGR/颜色保真。
- **证据位置**：`%TEMP%\opencode\prn-s2`
  - `PRN-S2-report.md`：完整实测报告与裁决。
  - `06-byte-log-analysis.txt`：marker 计数、原始字节、编码与顺序分析。
  - `07-cleanup-final.log`：部署、配置、进程与仓库清理结果。
- **清理证明**：恢复为仅候选部署及原 LocalAdmin 配置；plugin/dependency/config manifest 差异均为 **0**；QA 工件在证据保存后移除；无 SCPSL/LocalAdmin 进程；仓库干净；未修改产品、发布工件或实现 Printer。
- **UNVERIFIED**：交互式终端渲染与实际字形显示；各运行层精确的 encoding 设置及 Unicode 分歧机制；隐藏模式且 `la_log_stdout_and_stderr: false` 的组合；能够产生真实 `[STDERR]` 记录的条件。
- **映射**：PRN-S2；本记录只归档 stdout/stderr 拓扑实测与后续编码约束，不表示 Printer 已实现或批准编码。
- **结论**：⚠ **CONDITIONAL**；可见输出前置条件与隐藏、stderr、编码、顺序边界已实测，无条件实时 direct sink 不获通过。

## VR-023 PRN-S1：ServerConsole IL 核验否决全局接管（R）— 2026-11-23

- **证据基线**：实际 DLL SHA256 `E098A8DDA09D6CE12C5D145B8CDFC6B50C4163463FED8E12100EA0512897D6C2`；ILSpy 证据根目录 `%TEMP%\opencode\prn-s1`。
- **精确签名**：`public static void AddLog(string q, ConsoleColor color = ConsoleColor.Gray, bool hideFromOutputs = false)`（`ServerConsole.il:3111-3136`）；`private static void PrintOnOutputs(string text, ConsoleColor color)`（`ServerConsole.il:4748-4756`）。
- **AddLog 调用顺序**：`IL_0000..0002` 首先调用 `PrintFormattedString`；随后仅在 `hideFromOutputs=false` 时由 `IL_000a..000c` 调用 `PrintOnOutputs`；`IL_0011` 返回（`ServerConsole.il:3125-3135`）。
- **正常输出路径**：`PrintFormattedString` 在 `PrintOnOutputs` 之前，将格式化记录经 `ServerStatic.ServerOutput` 送往 TCP、StandardOutput、NonDedicatedOutput 与 FileConsole。`TcpConsole.AddLog` 将 `TextOutputEntry` 入队并由自己的后台线程发送；FileConsole 写入其 mapi 路由；control entries 使用 `AddOutputEntry`，不依赖 `PrintOnOutputs`。
- **IOutput 路径**：`PrintOnOutputs` 另行枚举已注册的 `IOutput` listener，清理不可用 listener，并通过 `MainThreadDispatcher.Update` 调度其 `Print` 回调。跳过它**并不能**替代正常 console/TCP 展示，反而会抑制 listener 通知、清理与异常报告。
- **线程本地来源边界**：thread-local provenance 仅在同步 `PrintOnOutputs` prefix 可见，在已调度的 `IOutput` 回调内不能可靠获得。`NorthwoodLib.ActionDispatcher` 的 inline 细节仍为 **UNVERIFIED**，但不改变本次否决裁决。
- **最终评审裁决**：**NO-GO**。所检查目标中，没有任何一个既能接管正常管理展示，又能保留 TCP、LocalAdmin 日志、文件、control、RA 与无关 listener；全局 `AddLog` 替换同样没有依据。**不批准任何 Printer 实现。**
- **后续路线裁决**：用户随后选择有界的 **仅 CYW 自有输出** 路线；全局拦截方案放弃。未修改任何产品文件或 v0.1.0 发布工件。
- **证据位置**：`%TEMP%\opencode\prn-s1`
  - `ServerConsole.il`：AddLog、AddOutputEntry、PrintFormattedString 与 PrintOnOutputs 核验。
  - `ServerOutput.TcpConsole.il`、`ServerOutput.StandardOutput.il`、`ServerOutput.NonDedicatedOutput.il`、`ServerOutput.FileConsole.il`：正常输出与后台/文件路径核验。
  - `IOutput.il`、`MainThreadDispatcher.il`：listener 与主线程调度边界核验。
- **UNVERIFIED**：`NorthwoodLib.ActionDispatcher` 是否在特定条件下 inline 执行；该未决项不影响 NO-GO，因为正常输出分叉及 listener 调度边界已由上述 IL 证实。
- **映射**：PRN-S1；本记录仅归档 IL 评审及路线收窄，不表示 Printer 已实现、已登记需求或批准编码。
- **结论**：⛔ **NO-GO（全局接管/全局 AddLog 替换）**；后续仅允许沿 CYW 自有输出的有界路线继续需求与设计工作。

## VR-024 PRN-A：Printer Core/config 薄切片与独立复评（T/R）— 2026-11-29

- **范围**：PRN-A 仅实现 Core settings/validation/route/formatter、`CywConfig` 的 null-safe Printer 分区及对应测试。未实现运行时 adapter、module 或任何 `Console` 调用；未新增 Harmony、程序集、依赖、队列或协程。本记录不构成整个 Printer 特性的运行时验收。
- **最终构建与测试（PRNC-T-001，Commander 独立复跑）**：Release 强制重建 **0 警告 / 0 错误**；全量测试 **130/130 通过**，即原有 **45** 个测试加 PRN-A 新增 **85** 个测试。
- **最终候选 SHA256**：
  - `0CywApi.dll`：`057921C41C956190779D05544740DD61975627BE8DC7BF06A7FB177CAA0711E1`
  - `CywApi.Core.dll`：`5D0F4992644FB031F18F87858CA67EACEBA0801F7D63421E355DAF65D94D544B`
- **覆盖率（PRNC-T-007）**：Cobertura 证据 `%TEMP%\opencode\prn-a-review-coverage\cd6fb1bf-350d-4d85-b054-adc0ba09c2b7\coverage.cobertura.xml`；Core 行覆盖 **295/295 = 100%**，分支覆盖 **183/185 = 98.9189%**。新棘轮已写入 `CONSTRAINTS.md`，不得下降。
- **变异抽查（PRNC-T-008）**：对 continuation-prefix 注入临时变异后，测试结果为 **Failed 6 / Passed 119 / Total 125**，证明测试捕获目标缺陷。随后源码逐字节恢复，强制重建 **0 警告 / 0 错误**并全量复绿；复评修复新增五个回归用例后最终总数为 **130**。最终 `TEMP` 标记扫描为 **0**。
- **独立复评（R）**：初审裁决 **changes-required**：
  - **F-01**：`assemblyName` 可注入前缀/控制内容。最终 formatter 使用 `ControlCharFilter.EscapeData(assemblyName)` 净化来源；已闭环。
  - **F-02**：显式 null 分区的告警来源丢失。最终来源链为 `CywConfig.Printer -> PrinterSection.FromNullable -> ToSettings -> PrinterSettingsValidator -> NullSectionRestored`；`PrinterSection` 恰好有五个 public serialized properties，显式 null 标记仅为 internal；已闭环。
  - 编码者针对两项发现新增五个回归用例。后续独立复评裁决 **approve**，无剩余发现，F-01/F-02 均关闭，PRN-B 可以开始。
- **运行时排除 / UNVERIFIED**：PRN-A **未执行目标服务器演示**。YAML 运行时 round-trip、Logger 实际告警发射、module/sink 生命周期、终端渲染及**全部 PRNC-D 场景**均未验证；不得把 Core 返回的告警类别/文本当作 Logger 已输出，也不得把 formatter 结果当作终端已正确显示。
- **映射**：CYWS-PRN-018（PRNC-T-001..008 离服门禁）；其余 PRN 需求仅按 `requirements.md` 登记部分 Core 证据，整体继续等待运行时接入与验收。
- **结论**：✅ **PRN-A 离服构建、测试、覆盖率、变异门禁及独立复评通过**；Printer 运行时特性与发布仍未验收。

## VR-025 PRN-C2：聚合提示重证 + FAIL-01 故障注入（D）— 2026-12-13

- **候选与环境**：候选 HEAD `d08ce8245470de9bd3dc451e67528c716257a1bd`；`0CywApi.dll` SHA256 `A5A5193FCAEE7CD9A81DE55F7D45992BEDF4A1349AC18EDA90D6C19A715CFE23`；`CywApi.Core.dll` SHA256 `E2B966F2F0C0DBA1CF798AE1FA8A7595B2F8951D2274AAF660ABE56E1D11A01F`；QA 探针 round-2 SHA256 `010545DF5D1525CF01CC7A952ABD9091D3632F16260CE7C7B0F17E2D3981D944`。环境：SCP:SL **14.2.9**、LabAPI **1.1.7**、LocalAdmin **2.5.16**；headless、**0 玩家**、`--printStd`。
- **证据持久性说明**：原始临时证据可能被环境清理；**本记录即持久归档**，下列精确日志行与哈希为可复核对证据。round 1 的 PASS 曾先行报告，但其临时证据已被清理；round 2 独立重建了持久证据。

- **PRN-C2 聚合绕过提示（D）**：✅ **PASS**（round 1 与 round 2 独立重建）。round 2 精确提示行：
  ```
  [2026-12-13 19:41:09.598 +08:00] [WARN] [0CywApi] [printer] direct stdout eligibility bypass aggregate: message_too_long=2, too_many_lines=1. Complete records used LabAPI Logger; record contents are omitted.
  ```
  - 配置间隔 **1 s**；实测提示延迟 **4.733194 s**；后一条记录之前提示数 **0**；提示总数 **1**；提示不含 run tag、载荷或密钥内容；提示后立即再次绕过**未产生第二条提示**。
  - round-2 聚合日志 SHA256：`202D7660823F60E0C228CCB9331C2644860AD7D67C9A2D8236A4F733A7B10799`。

- **PRNC-D-FAIL-01 direct sink 故障注入（D）**：✅ **PASS**。
  - **方法**：QA 探针仅在 `try/finally` 内以 `Console.SetOut` 临时安装会抛 `IOException` 的 `TextWriter`；每个用例均按引用恢复原始 writer；未调用 `Console.SetError`、未改 `OutputEncoding`；**无产品代码改动**。
  - **每个失败用例恰好一次的共同警告**：
    ```
    [printer] direct stdout write failed (IOException). A partial write may have occurred, so the Logger copy may duplicate output. The complete record was returned to Logger; direct sink is disabled for the rest of this enable cycle.
    ```
  - **(a) 首行失败**：失败载荷 Logger **×1**、direct **×0**；闩锁后记录 Logger **×1**；writer 恢复 **True**。
  - **(b) 后段多行失败**：Logger 恰好各含 LINE1/LINE2/LINE3 **一次**；LINE1 另有 direct 部分写入 **一次**（预期）；警告 **×1**；**无递归**。
  - **(c) 并发生产者**：A Logger **×1**、B Logger **×1**、direct **×0**；警告合计 **×1**；两个 join 均成功。
  - **闩锁行为**：闩锁后进一步 direct 尝试 **0**（已计数）；回合重启**未**重置（重启后记录 Logger **×1**、重启后 direct 尝试 **0**）；全新服务器启用恢复 direct（`[STDOUT]` **×1**、Logger 镜像 **×0**），零失败警告。
  - **异常扫描**：五次运行共 **0** 个探针异常/未处理插件堆栈签名。
  - **日志 SHA256**：
    - 首轮/round：`CB490097C4C74BEC74B0545BD28C92DA88DA8D264EF9584355948F6EBA84E0CA`
    - 后段多行：`6015AE4ADE7FC6DE641B56DC574E59A1E7AC7AEAABFCBA7B7A60F5CDCDEEBDA2`
    - 并发：`8FA5D578C4DA600006F7EAA6F165A7B4FA696CC315AE490020F1B5ED1762E4D4`
    - 全新启用：`592F53E75434114CFBCFED10B741FF55A28ECF19BEE70C1B6A8F8FD9B6CAAB80`
  - **UNVERIFIED（已披露）**：未能在不进行高风险系统改动的情况下令 `Console.Out` getter 本身失败；所有注入失败均发生在至少一次 `WriteLine` 尝试之后，并正确携带“可能部分写入”警告。
  - **未包含**：10,000 条高容量测试（PRNC-D-VOLUME-01）是独立进行中的轮次，**本记录不声明其通过**。
  - **清理证明**：本轮结束时仅启用候选；Printer 保持默认禁用；无 QA/第三方插件、配置或进程残留；仓库干净。

- **映射**：CYWS-PRN-007（聚合绕过提示）、CYWS-PRN-008/014（失败回退与“部分写入可能重复”警告）、PRNC-D-FAIL-01。
- **结论**：✅ 聚合提示重证与 FAIL-01 故障注入均通过；PRNC-D-VOLUME-01 仍未验证，本记录不构成 PRN-C 或 Printer 0.2.0 的完整验收。

## VR-026 PRN-C2：10,000 条高容量（D）— 2026-12-13

- **候选与环境**：HEAD `8acc813`；`0CywApi.dll` SHA256 `A5A5193FCAEE7CD9A81DE55F7D45992BEDF4A1349AC18EDA90D6C19A715CFE23`；`CywApi.Core.dll` SHA256 `E2B966F2F0C0DBA1CF798AE1FA8A7595B2F8951D2274AAF660ABE56E1D11A01F`；QA 探针 SHA256 `6EBA29A8197B1B87C195FE84D0D8CFDC1E659B094064CD88835DEBB8AB9F73DF`。环境：SCP:SL **14.2.9**、LabAPI **1.1.7**、LocalAdmin **2.5.16**；headless、**0 玩家**、`--printStd`、颜色关闭。
- **场景**：PRNC-D-VOLUME-01（10,000 条唯一记录的高容量轮）。Run A = direct stdout；Run B = Logger 路线（`printer.mode: disabled`，未注册 Printer 模块）。

- **实测对比**：

  | 指标 | Run A：direct stdout | Run B：Logger 路线（`printer.mode: disabled`） |
  |---|---|---|
  | 唯一记录数 | 10,000 | 10,000 |
  | 生产者耗时（producer wall） | 21.898286 s | 0.253238 s |
  | 首条记录 → VOLUME-COMPLETE | 22.198 s | 243.334 s |
  | GC | 0/0/0 | 0/0/0 |
  | retained delta | −12,288 bytes | +2,916,352 bytes |
  | bypass | 0 | 0 |
  | direct failures | 0 | 0 |
  | 探针异常 | 0 | 0 |
  | heartbeat-stall 警告 | 0 | **1** |
  | first heartbeat | 22.958 s | 243.398 s |
  | 排空后状态 | — | 服务器进入 idle |

- **Exactly-once（两份被接受的捕获：direct 与 Logger）**：**10,000 IDs**，**0 missing / 0 duplicate / 0 malformed**；排序 ID 集 SHA256 `1899EC16689E0477AC35484F5CACEFC22E284A929C103400EF4F1638739ABA08`。
- **日志捕获 SHA256**：
  - direct：`F5B6D020B342CBBDC54AF0D7954C7667A447D8165E54AAA694715560EA58CC11`
  - 被接受的 Logger：`AF3E9074910B9F7E33ACDC8CBCD0A0257F8FFC1A6260C6CFFE0FBE4BCF15306A`
  - 被拒绝的初步 Logger 捕获：`F92CE1CC85AE4F409272EECA3EFE785A26D01D9A590C087FFB3425C43C74CCCD`（异步排空在 **9,868 IDs** 处截断；**不是**产品记录丢失）

- **>25% 门限裁决**：端到端（A vs B，按 output-complete 口径）direct 比 Logger **低 90.88%**；因此“direct 路线慢 >25%”门限**未触发**（CYWS-PRN-019 的退化条款不适用）。
- **allocations：UNVERIFIED**。Mono `GC.GetAllocatedBytesForCurrentThread` 返回零；**零不解释为无分配**。因此 PRN-019 要求的 Logger/stdout 分配对比尚不可用，不能写成零分配。

- **heartbeat 观察与指挥官裁决**：
  - **观察**：Run B 出现 **1** 次 heartbeat-stall 警告（first heartbeat 243.398 s）；Run A 为 **0** 次（22.958 s）。
  - **初报历史**：tester 曾将该提示报告为待所有者裁决的容量阻塞项。
  - **指挥官裁决（triage）**，原文：
    > Run B registers no Printer module (mode disabled); the heartbeat delay therefore cannot be attributed to Printer code and is classified as an observation of the existing LabAPI/LocalAdmin output pipeline under a 10,000-record burst, not a Printer regression. PRNC-D-VOLUME-01 is PASS for the direct route on exactly-once, contiguity, memory, responsiveness (no stall in run A) and the 25% gate. The baseline Logger burst behavior is recorded as a separate non-blocking observation for future triage; it is not silently waived, and no product change is made in this round.
  - **边界**：以上是**裁决**，不是已查明的根因。Run B 未注册 Printer 模块，使该延迟无法归因于 Printer 代码；但底层原因仍未确定，该基线观察项保留待后续 triage，**不得写成已解决**。裁决的 PASS 依据不含 allocations（见上）。

- **证据位置**：`%TEMP%\opencode\prn-c2c`（可能被清理）；`analysis\BUG-PRNC2C-LOGGER-HEARTBEAT.md`；`analysis\results.json`。
- **映射**：PRNC-D-VOLUME-01；CYWS-PRN-007/013/019。`requirements.md` 中对应证据状态列未在本轮更新（文件所有权限制），需由指挥官后续核对。
- **结论**：✅ **PRNC-D-VOLUME-01 在 direct stdout 路线 PASS**（按指挥官裁决）；Logger 基线 heartbeat 观察已记录、非阻塞、未静默豁免。allocations 为 **UNVERIFIED**；本记录不表示 PRN-C 或 Printer 0.2.0 已完成验收。

## VR-027 PRNC-D-CLEAN-01：仅 zip 净安装与双启动（D）— 2026-12-13

- **候选与基线**：HEAD `c1ac3b2`（相对 QA 基线 `d08ce82` 仅文档增量）。认证二进制：`0CywApi.dll` SHA256 `A5A5193FCAEE7CD9A81DE55F7D45992BEDF4A1349AC18EDA90D6C19A715CFE23`；`CywApi.Core.dll` SHA256 `E2B966F2F0C0DBA1CF798AE1FA8A7595B2F8951D2274AAF660ABE56E1D11A01F`；`0Harmony.dll` 2.2.2。环境：SCP:SL **14.2.9** 专用服务器、LabAPI **1.1.7**。
- **构建身份不匹配（方法论教训）**：在另一 HEAD 或另一目录重建得到不同字节（即使在同一提交的工作树中亦为 `0BC78980...` / `3DEEF49E...`），与“嵌入构建身份 + 路径相关的确定性”一致。**跨位置重建的字节同一性不可复现；只有已认证的部署二进制是权威。** 因此本轮不进入“重建→比对”循环：将已认证的部署 DLL 放入 `bin/Release`，运行官方 `packaging.ps1 -SkipBuild` 生成包（非手工拼装目录布局）。
- **打包结果**：zip SHA256 `AA9F053DFC30C379FEEFE9D9C6E7388819A1AD100D01B8D8740E398045E08929`；条目恰好为 `plugins/global/0CywApi.dll`、`dependencies/global/CywApi.Core.dll`、`dependencies/global/0Harmony.dll`、`README-INSTALL.txt`；解压后三个 DLL 的哈希与认证值一致。
- **仅 zip 净安装**：备份 LabAPI 状态；清空 `plugins/global` 与 `dependencies/global`；解压 zip。根目录已存在 `README-INSTALL.txt`，该单一条目在三个 DLL 写入后报“文件已存在”的 IOException（已披露；DLL 解压哈希已核验，不受影响）。
- **启动 1（默认配置）**：候选正常加载；`[modules] 2/2 enabled`；`[printer]` 行 **0**；异常/ERROR 匹配 **0**。
- **启动 2（`printer.mode: stdout` + 显示确认键 + `--printStd`）**：`[modules] 3/3 enabled`，含 `enabled: Printer`；捕获两条不同的诊断（节选，原文以日志为准）：
  ```
  CYW stdout route active.
  [WARN] [printer] direct stdout is active: ordinary CywLog records are not mirrored ... To restore Logger-only output, set printer.mode: disabled ...
  ```
  异常/ERROR 匹配 **0**。
- **恢复与清理**：重新部署认证候选（`A5A5193F...`，Core `E2B966F2...`）；Printer `mode: disabled`、确认键 false；工作树已移除；仓库干净；遗留服务器进程已终止（最终计数 **0**）。
- **证据位置**：`%TEMP%\opencode\prn-clean-final2`（`01-default.log`、`02-stdout.log`、备份）。原始临时证据可能被清理；**本记录为持久归档**。
- **诚实注记**：本轮净安装验证由指挥官在多次子代理基础设施失败后执行；是真实执行，但**不是独立 tester 的签署**。更早一次的失败尝试（压缩程序集加载缺失、插件未加载）**不构成证据**，未记为通过。
- **映射**：PRNC-D-CLEAN-01；Windows 仅 zip 干净安装发布边界（同 VR-018）。`requirements.md` 证据状态列未在本轮更新（文件所有权限制），需由指挥官后续核对。
- **结论**：✅ **通过**（附注：README 条目冲突 IOException 已披露；指挥官执行）。本记录不表示 PRN-C 或 Printer 0.2.0 已完成验收。
