<div align="center">

# 🧭 HaoNav

**轻量 · 高性能 · 公网安全加固的个人多空间导航站**

基于 **ASP.NET Core (.NET 10)** + **Vue 3** + **SQLite** 构建，单文件即可部署，自带 8 套差异化布局架构与三层图标持久化缓存。

<p>
  <img src="https://img.shields.io/badge/.NET-10.0-512BD4?style=flat-square&logo=dotnet&logoColor=white" alt=".NET 10" />
  <img src="https://img.shields.io/badge/Vue-3.5_+_Vite_6-42B883?style=flat-square&logo=vuedotjs&logoColor=white" alt="Vue 3" />
  <img src="https://img.shields.io/badge/SQLite-WAL_Mode-003B57?style=flat-square&logo=sqlite&logoColor=white" alt="SQLite WAL" />
  <img src="https://img.shields.io/badge/Layouts-8_Architectures-4F6FD8?style=flat-square" alt="8 Layouts" />
  <img src="https://img.shields.io/badge/Deploy-Single_Binary-10B981?style=flat-square" alt="Single Binary" />
</p>

<p>
  <a href="#-核心特性">核心特性</a> ·
  <a href="#-8-套独立布局架构">八套布局</a> ·
  <a href="#-管理后台与高频交互">管理与交互</a> ·
  <a href="#-系统架构与性能优化">架构与性能</a> ·
  <a href="#-面向公网的安全加固">安全加固</a> ·
  <a href="#-快速开始与生产部署">部署指南</a>
</p>

</div>

<p align="center">
  <img src="./assets/readme/hero-preview.svg" alt="HaoNav 前台界面预览" width="100%" />
</p>

<p align="center">
  <sub>HaoNav 主界面预览：多空间分段切换 · 聚合搜索与时钟天气三联横幅 · 柔和莫兰迪徽标 · 桌面级鼠标右键菜单 · 悬浮快捷添加</sub>
</p>

---

## ✨ 核心特性

### 🗂️ 单人多空间架构（Spaces）
- **一次登录，多空间分治**：告别把成百上千条书签堆在同一页。你可以按场景划分独立空间（如 `主导航`、`GitHub`、`Docker`、`自建服务`），每个空间拥有独立路径 `/` 与 `/s/<slug>`、独立一/二级分类树、独立书签集与独立的可见性控制（公开 / 私有 / 隐藏）。
- **空间独立主题覆写**：每个空间既可跟随全局默认主题，也可在后台单独指定专属布局架构。
- **跨空间搜索兜底**：在当前空间搜索无结果时，自动检索其他可访问空间并高亮展示匹配项，一键直达。

### 🔀 多线路书签与自由选择
- **一卡多址**：单条书签支持配置最多 **20 个访问地址**（如公网反代域名、家庭局域网 IP、Tailscale / WireGuard 内网地址等），系统自动识别并标注「内网 / 公网」徽标。
- **智能线路弹窗**：单地址书签点击直达；多线路书签点击后弹出**多线路选择窗**，自由选择任意线路打开或一键复制地址，无需死绑主链。

### 🖱️ 桌面级高频交互体验
- **完整鼠标右键菜单**：登录后在任意书签卡片上右键，即可执行 **新标签打开 / 查看全部线路 / 复制主链接 / 快捷编辑 / 删除书签**，日常整理零跳转。
- **前台即添即改**：右下角悬浮 **`+`** 按钮直接向当前空间新增书签，内置 **✨ 自动抓取标题与简介**（后端安全代理，带 SSRF 防护）；悬停卡片支持一键快编。
- **克制的视觉细节**：私有书签仅在标题旁以柔和暖色 `*` 标记，兼顾辨识度与页面呼吸感。

### 🎨 三层持久化图标缓存 + 莫兰迪名称徽标
- **同源磁盘持久化缓存**：通过后端 `/api/icon/{host}` 同源代理抓取并持久化 Favicon（**内存 + `App_Data/favicons/` 磁盘**，30 天命中缓存、7 天负缓存），同时自动过滤第三方接口返回的默认灰色占位图与异常脚本。
- **内网与无图标站点优雅兜底**：配合前端 7 天本地负缓存，对局域网 IP 或无图标站点直接基于名称生成**低饱和度莫兰迪渐变字母/汉字徽标**，彻底消除破图与加载闪烁。

### 🕒 实用桌面挂件与零卡顿滚动
- **内置挂件**：独立渲染的实时时钟（秒级刷新不影响书签树重排）、中国农历干支纪年、以及基于 Open-Meteo 的实况天气（内置 35+ 国内主要城市坐标与磁盘兜底缓存，异常时支持点击无缓存即时重试）。
- **大书签量丝滑滚动**：前端采用 `content-visibility: auto` 动态高度预估、预计算视图模型与零响应式重绘图标挂载，单空间 500+ 书签滚动依旧稳定流畅。

---

## 🎨 8 套独立布局架构

> **设计原则**：不是“只换主题色”，而是 **8 套完全不同的信息层级与页面骨架**；所有主题均支持桌面端与移动端自适应，并**仅在管理后台统一配置（支持全局默认 + 空间独立覆写）**，前台保持纯粹浏览体验。

<p align="center">
  <img src="./assets/readme/themes-showcase.svg" alt="HaoNav 8 套差异化布局架构预览" width="100%" />
</p>

| 主题标识 | 名称 | 布局架构 | 视觉与结构特点 |
| :--- | :--- | :--- | :--- |
| `baisu` | **白素经典** | `left-side` | 经典固定左侧栏 · 顶栏搜索/时钟/天气三联横幅 · 清爽多列信息卡 |
| `dark` | **暗夜指挥台** | `top-bento` | 无侧栏顶栏导航 · 横向分类胶囊条 · 深空暗夜 Bento 网格 |
| `aurora` | **极光浮岛** | `float-island` | 悬浮圆角磨砂侧栏 · 柔和极光渐变底色 · 玻璃拟态大圆角卡片 |
| `sou` | **极简新标签页** | `zen-tiles` | 无侧栏居中大搜索 · 极简顶栏状态条 · 方形图标快捷磁贴 |
| `mint` | **薄荷杂志流** | `right-rail` | 顶部通栏搜索 · 右侧挂件与目录栏 · 左侧双列宽幅详情卡 |
| `sunset` | **暖阳画廊** | `hero-overlap` | 全幅暖橘 Hero 横幅 · 跨界悬浮时钟天气挂件 · 横向画廊分区 |
| `sakura` | **樱花浮坞** | `dock-asym` | 顶部居中圆角浮坞 · 不对称双栏 Hero · 柔粉轻盈胶囊卡 |
| `cyber` | **赛博终端** | `hud-terminal` | 顶部 HUD 遥测状态栏 · 命令行风格搜索栏 · 锐角霓虹网格 |

---

## 🛠️ 管理后台与高频交互

<p align="center">
  <img src="./assets/readme/admin-preview.svg" alt="HaoNav 管理后台、多线路弹窗与前台快捷新增预览" width="100%" />
</p>

- **空间全生命周期管理**：随时新增/排序/隐藏空间，按空间维度过滤书签，支持勾选多条书签**跨空间批量迁移**至目标空间与分类。
- **可视化主题画廊**：在后台直观预览 8 套布局结构线框图，一键切换全局主题或为单个空间指定专属布局。
- **书签维护工具箱**：
  - 兼容标准 **Netscape HTML 书签**导入与导出，无缝衔接 Chrome / Edge / Firefox；
  - 内置并发**死链批量检测任务**（实时进度条 + 状态码统计 + SSRF 安全过滤），快速清理失效书签。
- **安全与密钥中心**：实时展示登录防爆破、限流与代理信任状态；支持随时修改自定义管理员用户名与密码、轮换 API Token（`X-HaoNav-Token`），或一键撤销其他设备的登录会话。

---

## ⚡ 系统架构与性能优化

```mermaid
flowchart LR
    Client["浏览器 / 移动端<br/>Vue 3 SPA + 图标负缓存"]
    Proxy["HTTPS 反向代理<br/>Caddy / Nginx"]

    subgraph App["HaoNav 单文件服务 (.NET 10 Minimal API)"]
        MW["安全与传输中间件<br/>Brotli/Gzip · CSP · 分级限流 · 防爆破"]
        NavCache["NavCache 全内存缓存<br/>ETag/304 · 5s 异步点击聚合"]
        IconCache["IconCache 图标代理<br/>单飞锁 · 30d 磁盘 · 7d 负缓存 · SSRF 拦截"]
        Weather["WeatherService<br/>30m 内存 · 磁盘兜底 · 内置城市坐标"]
    end

    subgraph Data["App_Data 单目录持久化"]
        DB[("SQLite (WAL)<br/>mmap 64MB · 16MB Cache")]
        Disk["favicons/ + weather-cache.json"]
    end

    Client -->|HTTPS| Proxy --> MW
    MW --> NavCache
    MW --> IconCache
    MW --> Weather
    NavCache <-->|写穿刷新 / 批量落盘| DB
    IconCache <--> Disk
    Weather <--> Disk
```

| 维度 | 核心优化手段 | 收益 |
| :--- | :--- | :--- |
| **后端零查询开销** | 站点配置、空间、分类、书签全量驻留 `NavCache` 内存并附带全局版本 `ETag` | 常规读取直出内存或返回 `304 Not Modified`，毫秒级响应 |
| **写并发与点击统计** | 点击计数在内存中原子聚合，每 5 秒（及停机前）单事务批量落盘 | 点击接口 `< 1ms` 返回，彻底消除高频写锁抖动 |
| **SQLite 深度调优** | `WAL` 日志 + `synchronous=NORMAL` + `temp_store=MEMORY` + `16MB` 缓存 + `64MB mmap` | 兼顾低内存占用、高读并发与断电数据一致性 |
| **传输与缓存** | 全链路 Brotli / Gzip 压缩；`/assets/` 与 `/static/` 1 年 `immutable` 强缓存 | 首屏与二次访问流量极小，静态资源零重复下载 |
| **前端大列表渲染** | 独立时钟子组件、原生 DOM 图标挂载、`content-visibility: auto` 与动态高度预估 | 500+ 卡片长页面滚动无掉帧、无批量 VNode 重绘风暴 |

---

## 🔒 面向公网的安全加固

HaoNav 从底层即按**公网裸奔可安心托管**的标准设计：

- **可自定义登录身份**：摆脱固定 `admin` 账号被定向扫描的风险，支持自定义管理员用户名与强密码（强制 ≥ 8 位）；密码采用 **PBKDF2-SHA256 × 100,000 次加盐迭代** + **恒定时间比较（防时序攻击）**。
- **会话与令牌治理**：`HttpOnly` + `SameSite=Strict` + HTTPS 自动 `Secure` Cookie；修改凭据自动轮换会话密钥，支持一键强制其他设备下线与重置 API Token；登出仅接受 `POST /api/logout` 防止跨站 CSRF 强制登出。
- **防爆破与分级限流**：同 IP 连续登录失败 5 次自动锁定 15 分钟；内置滑动窗口分级限流（普通 API `240/min`、图标代理 `1200/min`、搜索 `60/min`、点击 `40/min`、登录 `12/min`），正确识别反向代理真实客户端 IP（支持 `HAONAV_TRUST_PROXY=1` 与本机回环代理）。
- **SSRF 全链路防线**：死链巡检、自动抓取页面标题、同源 Favicon 代理全部强制通过底层 `SafeConnectAsync` IP 校验，拦截所有 IPv4/IPv6 回环、私网（RFC1918）、CGNAT、链路本地与云厂商元数据地址（`169.254.169.254`），且对每一次 3xx 重定向逐跳复验。
- **安全响应头与输入约束**：严格限制书签与资源 URL 仅允许 `http/https` 或站内路径；隐藏 Kestrel `Server` 指纹，请求体上限 `5MB`，默认注入 `CSP`、`X-Frame-Options: DENY`、`X-Content-Type-Options: nosniff`、`Referrer-Policy` 与 `Permissions-Policy`。

---

## 🚀 快速开始与生产部署

### 环境要求
- **源码构建**：[.NET 10 SDK](https://dotnet.microsoft.com/) + [Node.js 18+](https://nodejs.org/)
- **生产运行**：使用自包含单文件发布后，目标服务器**无需安装 .NET 运行时或 Node.js**，开箱即跑。

### 1. 构建前端并本地运行

```bash
# 1. 安装依赖并构建前端（产物自动输出至 src/HaoNav/wwwroot）
cd web && npm install && npm run build && cd ..

# 2. 启动服务（默认监听 http://0.0.0.0:8600）
dotnet run --project src/HaoNav
```

### 2. 发布生产单文件（推荐）

先执行一次 `cd web && npm install && npm run build && cd ..`，再按目标平台发布：

```bash
# Linux x64 自包含裁剪单文件（可从 Windows / macOS 直接交叉发布）
dotnet publish src/HaoNav -c Release -r linux-x64 --self-contained true \
  -p:PublishAot=false -p:PublishSingleFile=true -p:PublishTrimmed=true \
  -o ./publish-linux

# Windows x64 自包含裁剪单文件
dotnet publish src/HaoNav -c Release -r win-x64 --self-contained true \
  -p:PublishAot=false -p:PublishSingleFile=true -p:PublishTrimmed=true \
  -o ./publish-win

# 若在目标同平台已安装原生 AOT 编译工具链，也可直接编译 NativeAOT
dotnet publish src/HaoNav -c Release -r linux-x64 -o ./publish-aot
```

> ⚠️ **注意**：发布时 `wwwroot/` 静态资源会随产物输出，部署到服务器时请确保可执行文件与 `wwwroot/` 位于同一目录；运行后数据将自动创建于同级 `App_Data/` 目录下。

### 3. 启动参数与环境变量

| 配置项 | 示例 | 说明 |
| :--- | :--- | :--- |
| `--urls` 启动参数 | `./HaoNav --urls http://127.0.0.1:8600` | 指定监听地址（优先级最高，推荐反代场景仅监听本机回环） |
| `HAONAV_URL` | `http://127.0.0.1:8600` | 环境变量方式指定监听地址，默认 `http://0.0.0.0:8600` |
| `HAONAV_TRUST_PROXY` | `1` | 前置反向代理位于非本机回环 IP 时设为 `1`，用于安全读取 `X-Forwarded-For` / `X-Forwarded-Proto` |

<details>
<summary><b>📦 点击展开：systemd 守护进程 + Caddy / Nginx 生产反代示例</b></summary>

#### systemd 服务（`/etc/systemd/system/haonav.service`）

```ini
[Unit]
Description=HaoNav Personal Bookmark Navigation
After=network.target

[Service]
Type=simple
WorkingDirectory=/opt/haonav
ExecStart=/opt/haonav/HaoNav --urls http://127.0.0.1:8600
Restart=always
RestartSec=3
Environment=ASPNETCORE_ENVIRONMENT=Production

[Install]
WantedBy=multi-user.target
```

```bash
sudo systemctl daemon-reload
sudo systemctl enable --now haonav
```

#### Caddy 反代（自动 HTTPS）

```caddyfile
nav.example.com {
    reverse_proxy 127.0.0.1:8600
}
```

#### Nginx 反代

```nginx
server {
    listen 443 ssl http2;
    server_name nav.example.com;

    location / {
        proxy_pass http://127.0.0.1:8600;
        proxy_set_header Host $host;
        proxy_set_header X-Real-IP $remote_addr;
        proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
        proxy_set_header X-Forwarded-Proto $scheme;
    }
}
```

</details>

---

## ⌨️ 快捷键与日常运维

| 入口 / 快捷键 | 作用 |
| :--- | :--- |
| `/`（前台首页） | 立即聚焦搜索框，回车直接检索或跳转搜索引擎 |
| `Esc` | 关闭多线路弹窗、快捷添加/编辑弹窗或右键菜单 |
| 卡片 **鼠标右键** | 登录后打开快捷操作菜单（打开 / 全部线路 / 复制 / 编辑 / 删除） |
| `/s/<slug>` | 直接访问指定导航空间（可单独收藏到浏览器书签栏） |
| `/admin.html` | 进入后台管理面板 |

> [!IMPORTANT]
> **首次启动安全提醒**：初始管理员凭据为 `admin` / `123456`。部署到公网后，请第一时间访问 `/admin.html` → **安全与密钥**，修改为**自定义管理员用户名 + 至少 8 位强密码**。

> [!TIP]
> **一键备份与迁移**：所有数据库与缓存均集中在程序目录下的 `App_Data/`（含 `haonav.db`、`favicons/`、`weather-cache.json`）。升级版本时只需保留 `App_Data/` 目录并替换程序与 `wwwroot/` 即可零停机迁移。

---

## 📁 目录结构

```text
HaoNav/
├── assets/readme/          # README 矢量预览插图
├── src/HaoNav/             # ASP.NET Core (.NET 10) 后端
│   ├── Program.cs          # Minimal API 路由、中间件与安全头
│   ├── Database.cs         # SQLite WAL 存储、多空间模型与事务封装
│   ├── Cache.cs            # 全内存读缓存、ETag 与异步点击批量落盘
│   ├── Security.cs         # 登录防爆破、分级限流与 SSRF 防护
│   ├── IconCache.cs        # 同源 Favicon 三层持久化缓存代理
│   ├── LinkChecker.cs      # SSRF 安全死链巡检与网页元信息抓取
│   ├── WeatherService.cs   # Open-Meteo 天气与磁盘兜底缓存
│   ├── Auth.cs             # PBKDF2-SHA256 与恒定时间令牌签验
│   ├── Lunar.cs            # 中国农历干支计算
│   ├── Models.cs & Json.cs # 数据模型与 Source-Gen JSON 上下文
│   └── wwwroot/            # 前端构建产物输出目录
└── web/                    # Vue 3 + Vite 6 前端源码
    └── src/
        ├── App.vue         # 前台多空间主页、多线路弹窗与右键菜单
        ├── AdminApp.vue    # 后台管理、主题画廊与安全态势中心
        ├── ClockWidget.vue # 独立实时时钟挂件
        ├── themes.js       # 8 套差异化布局架构定义
        ├── icons.js        # 同源图标解析与莫兰迪徽标生成器
        ├── api.js          # 前后端接口封装
        └── style.css       # 8 套布局样式与响应式规则
```
