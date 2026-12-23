# HaoNav

个人导航站——ASP.NET Core（NativeAOT）+ Vue 3 + SQLite。复刻自 OneNav/TwoNav（原 hao.haokaikai.cn 站），数据表结构与原站兼容。

## 快速开始

```bash
# 前端构建（已构建过可跳过）
cd web && npm install && npm run build && cd ..

# 开发运行
dotnet run --project src/HaoNav          # http://localhost:8600

# AOT 发布
dotnet publish src/HaoNav -c Release -r win-x64     # 或 linux-x64
```

- 前台：`/`　管理后台：`/admin.html`
- 默认账户 `admin / 123456`，**登录后请立即改密**
- 数据文件：`<程序目录>/App_Data/haonav.db`（备份=复制此文件）
- 端口：默认 8600，环境变量 `HAONAV_URL` 覆盖

## 结构

| 目录 | 说明 |
|---|---|
| `web/` | Vue 3 + Vite 前端（双入口：前台/后台） |
| `src/HaoNav/` | AOT 后端（Minimal API + Microsoft.Data.Sqlite） |
| `docs/` | 开发计划 / 开发文档 |
| `reference/` | 原站逆向参考材料（仅查阅） |

详见 `docs/开发文档.md`（API/数据模型/迁移/发布）。
