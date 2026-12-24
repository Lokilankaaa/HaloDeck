# HaloDeck 官方插件商店提交流程（Decky 模式）

为最大程度降低恶意代码风险，HaloDeck 官方纯净商店采用与 **Decky Loader** 一致的 **「强制开源 + 锁定 Commit + GitHub Actions 干净环境重编译 + SHA-256 锁包 + ECDSA P-256 信任认证」** 审核机制：

## 准入规则
1. **必须开源**：插件源码托管在公开的 GitHub 仓库。
2. **禁止提交闭源黑盒二进制**：源码仓库内不得夹带预编译 `.exe` / `.dll` / `.sys` 等二进制文件；若插件包含 C# `.NET 8` 编译型后端，由 GitHub Actions 在干净环境直接从源码编译打包（注意：自 v0.8.5 起主程序已移除 `System.Windows.Forms`，C# 后端严禁启用 `<UseWindowsForms>true</UseWindowsForms>`）。
3. **锁定不可变 40 位 Commit SHA**：PR 中必须指定精确的 40 位 `commit` 哈希（禁止填 `main` / `latest`），防止过审后被事后替换投毒。
4. **声明精准权限与 AI 风险分级**：仅申请 11 项白名单中所需的最小权限；若在 `plugin.json` 中声明了 Halo AI `agentTools`，所有状态变更类工具必须如实标注 `"riskTier": "write"`。
5. **合规纯净**：官方商店不收录网游外挂、反作弊绕过或敏感修改器类插件（此类社区扩展请由作者自行维护第三方 `store.json` 分发，可向 [`plugins/COMMUNITY_STORES.md`](../COMMUNITY_STORES.md) 登记第三方导航目录，由用户按需自行订阅，官方不作纯净性担保）。

## 数字签名说明（ECDSA P-256）
- 社区开发者**无需也不持有**签名私钥，照常提交开源源码 PR 即可；
- 官方商店过审发布及经审核认证的社区锁版发行包，支持通过包内 `halodeck.sig.json` 或商店索引级分离签名（`detachedSignatures`）获得 **`verified`** 认证标识；未签名插件仍可本地/第三方安装使用，但会附带风险提示；任何篡改已签名文件的包将被客户端直接拦截。

## 如何提交新插件 / 更新版本
1. 先在本地运行官方校验与打包脚本自检（与 CI 规则 100% 一致）：
   ```powershell
   powershell -ExecutionPolicy Bypass -File .\scripts\pack-plugin.ps1 -PluginDir <你的插件目录> -AuditOnly
   ```
2. 在本目录下新增或更新 `<你的插件ID>.json`（例如 `author.my-plugin.json`）：
   ```json
   {
     "id": "author.my-plugin",
     "repo": "https://github.com/author/halodeck-my-plugin",
     "commit": "0123456789abcdef0123456789abcdef01234567",
     "subpath": ".",
     "category": "utility"
   }
   ```
3. 向 `Lokilankaaa/HaloDeck` 发起 Pull Request：
   - CI（`verify-plugin-store.yml`）会自动克隆你锁定的 `commit`、校验 `plugin.json`（含 11 项权限白名单与 `agentTools`/`agentSkill` 规则）、扫描黑盒二进制、无 WinForms 依赖检查与高危脚本检测、在干净环境编译生成 `.zip` 与 `sha256`，并自动在 PR 下发表结构化安全审核报告；
   - 维护者完成代码 diff 审查并合并至 `main` 后，`publish-plugin-store.yml` 将**全自动**在干净环境重编译、上传至 `plugin-store-builds` Release 并同步写入 `plugins/store.json`，通过 jsDelivr 推送到全球 HaloDeck 客户端。
