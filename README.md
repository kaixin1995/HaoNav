# HaoNav

轻量、高性能、面向公网安全加固的个人多空间导航站 —— 基于 **ASP.NET Core (.NET 10)** + **Vue 3** + **SQLite** 构建。

## 核心特性

- **单人多空间（Spaces）**：一次登录即可管理多个独立导航空间（如主导航、GitHub、Docker），各自拥有独立访问路径 `/s/<slug>`、一/二级分类树、书签集及可选的独立布局主题，并支持跨空间搜索兜底与批量移动书签。
- **8 套差异化布局主题**：后台统一管理与切换（白素经典 / 暗夜指挥台 / 极光浮岛 / 极简新标签页 / 薄荷杂志流 / 暖阳画廊 / 樱花浮坞 / 赛博终端），桌面与移动端全自适应。
- **多线路书签与快捷交互**：单条书签最多支持 20 个访问地址（自动标注内网/公网），点击多线路卡片弹出自由选择窗；支持鼠标右键菜单、右下角快捷添加（带自动抓标题）与悬浮快编。
- **三层持久化图标缓存**：同源 `/api/icon/{host}` 磁盘 + 内存持久化缓存（30 天命中、7 天负缓存），内网与无图标站点自动生成低饱和莫兰迪名称徽标。
- **内置实用挂件**：实时时钟、农历干支与 Open-Meteo 天气实况（内置国内主要城市坐标与磁盘兜底缓存）。
- **公网级安全与高性能**：
  - 支持自定义管理员用户名与密码（PBKDF2-SHA256 × 10 万次加盐）、API Token 重置与强制全设备下线；
  - 同 IP 登录防爆破锁定（5 次失败锁 15 分钟）、分级限流、SSRF 内网/云元数据拦截、严格 HTTP/HTTPS 协议过滤、CSP 与安全响应头；
  - SQLite WAL + 内存映射调优、全内存读缓存 + ETag/304、点击计数异步批量落盘、Brotli/Gzip 压缩与 1 年静态强缓存。

## 快速开始

```bash
# 1. 构建前端（产物自动输出到 src/HaoNav/wwwroot）
cd web && npm install && npm run build && cd ..

# 2. 本地运行（默认监听 http://0.0.0.0:8600）
dotnet run --project src/HaoNav

# 3. 生产发布（自包含裁剪单文件）
dotnet publish src/HaoNav -c Release -r linux-x64 --self-contained true \
  -p:PublishAot=false -p:PublishSingleFile=true -p:PublishTrimmed=true
```

## 运维与配置

- **前台入口**：`/`（独立空间 `/s/<slug>`）
- **管理后台**：`/admin.html`（首次启动默认凭据 `admin / 123456`，**公网部署前请务必在后台「安全与密钥」修改自定义用户名与强密码**）
- **数据目录**：`<程序目录>/App_Data/`（包含 `haonav.db`、`favicons/` 与 `weather-cache.json`，备份即保留全部数据与缓存）
- **监听地址**：支持 `--urls http://127.0.0.1:8600` 启动参数或 `HAONAV_URL` 环境变量覆盖；前置 HTTPS 反向代理时若非本机回环可设置 `HAONAV_TRUST_PROXY=1`

## 目录结构

```text
HaoNav/
├── src/HaoNav/        # ASP.NET Core 后端（Minimal API + SQLite + 缓存与安全层）
└── web/               # Vue 3 + Vite 前端（前台与后台双入口）
```
