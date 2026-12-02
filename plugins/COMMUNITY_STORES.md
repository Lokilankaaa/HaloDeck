# HaloDeck 社区第三方插件商店源导航 / Community Third-Party Plugin Stores

> **完整插件生态导航（官方纯净 + 社区第三方 + 许愿池）**：[**`Lokilankaaa/awesome-halodeck-plugins`**](https://github.com/Lokilankaaa/awesome-halodeck-plugins)

> [!WARNING]
> **免责声明 / Disclaimer**
>
> 本目录仅用于登记由社区作者**自行维护与分发**的第三方 `store.json` 插件源，**不代表 HaloDeck 官方背书、安全审计或纯净性保证**。
> - 本目录中的插件源**未经过 HaloDeck 官方纯净商店 CI 洁净室编译与安全担保**，可能包含单机修改器等不在官方纯净商店收录范围内的工具；
> - HaloDeck 客户端**默认不会**自动拉取任何第三方源，仅在用户主动开启商店内的 **「包含社区第三方源（非官方）」** 开关或手动粘贴订阅地址后，才会在「插件商店」中展示与搜索；
> - 使用任何第三方源或第三方插件前，请**务必自行审查其源码、权限清单与反作弊风险**，切勿在含反作弊保护的联机/网游环境中使用修改器类工具，一切风险由使用者与插件作者自行承担。
>
> *This directory lists third-party `store.json` feeds maintained independently by community authors. HaloDeck does **not** audit, endorse, or guarantee the purity, safety, or availability of any third-party store or plugin listed here. HaloDeck never subscribes to third-party feeds by default — users must explicitly opt in via the in-app "Community Feeds (Unverified)" toggle or manually add a feed URL at their own risk.*

---

## 如何在 HaloDeck 中订阅第三方源 / How to Subscribe

### 方式一：应用内一键开启社区第三方源索引（推荐，免复制链接）
1. 打开 HaloDeck → **「插件扩展 (Plugins)」→「插件商店 (Store)」**；
2. 在商店顶部工具栏中打开 **「包含社区第三方源（非官方）」** (`Community Feeds (Unverified)`) 开关（**默认关闭**）；
3. 开启后客户端将自动加载本索引 [`plugins/community-stores.json`](community-stores.json) 中的社区源，你可以直接关键字搜索（如 `修改器` / `FLiNG`）并一键安装，所有社区源插件卡片均会显示醒目的琥珀色 **「社区第三方 · 非官方」** 风险标识。

### 方式二：手动粘贴单个第三方 `store.json` 订阅地址
1. 打开 HaloDeck → **「插件扩展 (Plugins)」→「插件商店 (Store)」**；
2. 在 **「添加第三方社区 `store.json` 源」** 输入框中粘贴下表中的 `store.json` 订阅地址并点击添加；
3. 订阅成功后，该源下的插件会自动出现在插件商店列表中，支持关键字搜索、一键安装与版本更新检测（卡片会标注第三方来源）。

*(也可在「插件扩展 → 链接直装」中直接输入仓库 `owner/repo` 进行单次安装。)*

---

## 已登记的社区第三方源 / Registered Third-Party Feeds

| 名称 / Name | 维护者 / Maintainer | 简介 / Description | 分类 / Notes | 第三方 `store.json` 订阅地址 / Feed URL | 开源仓库 / Repo |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **单机修改器中心 (`community.trainer-hub`)** | `@daxiwow` | 单机游戏 FLiNG 修改器中文搜索、下载与侧栏一键启停（含反作弊游戏二次确认） | 修改器类（非官方纯净商店收录范围，仅限单机，锁定 Commit `dc6253f`） | `https://cdn.jsdelivr.net/gh/daxiwow/halodeck-trainer-hub@dc6253f46b7dd5952d58261d9dcd98b9f26de1f2/store/store.json` | https://github.com/daxiwow/halodeck-trainer-hub |

---

## 社区作者登记方式 / Submit a Community Feed

如果你开发了开源 HaloDeck 插件，但其类型属于官方纯净商店准入规则第 4 条之外（例如单机修改器等），或你希望独立维护自己的多插件源：

1. 将插件源码与标准格式的 `store.json` 托管在公开 GitHub 仓库（格式参考 [`plugins/store.json`](store.json)）；
2. 向本仓库发起 PR，同时更新 [`plugins/community-stores.json`](community-stores.json)（供客户端应用内一键检索）与本文件 `plugins/COMMUNITY_STORES.md` 追加一行记录即可（请如实注明插件分类与 `warning` 风险提示）；
3. 若发现恶意代码、闭源投毒或失效长期无人维护，维护者保留随时从本导航移除条目的权利。
