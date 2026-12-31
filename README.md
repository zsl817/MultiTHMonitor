# MultiTHMonitor — 多路温湿度采集监控系统

一套基于 **WPF (.NET 8) + Modbus TCP + EF Core (SQLite)** 的工业上位机软件，支持多路温湿度采集模块的实时监控、阈值报警、配方下发、历史趋势与多角色用户管理。**开箱即用**：首次启动自动建库并生成默认设备、通信组与 86 个监控变量。

| | |
|---|---|
| 🎬 **演示视频** | [`docs/demo/MultiTHMonitor-Demo.mp4`](docs/demo/MultiTHMonitor-Demo.mp4)（约 4 分半，含每个页面功能讲解 + 代码结构 + 技术路线） |
| 🖼️ **视频封面** | ![演示视频](docs/demo/poster.png) |
| 📋 **测试报告** | [`docs/test/系统整体测试报告与测试案例.html`](docs/test/系统整体测试报告与测试案例.html)（47 项整体测试） |

## 功能一览

- **集中监控首页**：12 路温湿度仪表实时刷新，超限变色告警
- **参数设置**：通信参数配置、逐点高低限设置（弹窗校验）、报警启停
- **配方管理**：四季种子配方（春/夏/秋/冬）一键启用并批量下发到 PLC
- **报警查询**：报警日志分页浏览、按类型/时间筛选
- **历史趋势**：10 秒采样后台落盘，按时间跨度自适应分桶（原始/5min/15min/1h），Canvas 自绘曲线 + 限值虚线 + 报警时段阴影 + 十字光标，CSV 导出
- **用户管理**：多角色（管理员/操作员/查看员）+ 菜单级权限，PBKDF2-SHA256 密码存储

## 界面截图

| 登录 | 集中监控 |
|---|---|
| ![登录](docs/screenshots/00-login.png) | ![监控](docs/screenshots/01-monitor.png) |
| **参数设置** | **限值设置** |
| ![参数设置](docs/screenshots/02-config.png) | ![限值弹窗](docs/screenshots/03-limit-dialog.png) |
| **配方管理** | **报警查询** |
| ![配方](docs/screenshots/04-recipe.png) | ![报警](docs/screenshots/05-alarm.png) |
| **历史趋势** | **用户管理** |
| ![趋势](docs/screenshots/06-trend.png) | ![用户](docs/screenshots/07-user.png) |

## 技术架构

![架构图](docs/images/architecture.png)

五层架构，职责单向依赖，全部通过 .NET Generic Host 依赖注入组装：

```
MultiTHMonitor.Wpf            页面、自绘控件（仪表/趋势图）、弹窗
MultiTHMonitor.ViewModel      CommunityToolkit.Mvvm（[ObservableProperty] / [RelayCommand]）
MultiTHMonitor.BLL            认证、采集调度、历史采样落盘、配方下发
MultiTHMonitor.DAL            EF Core 8 + SQLite、仓储、DbAccessGate
MultiTHMonitor.Communication  自封装 ModbusTCP（FC03/FC06/FC16，帧事务锁）
```

## 关键技术点

| 类别 | 方案 |
|---|---|
| 并发控制 | `DbAccessGate`（全局 SemaphoreSlim）串行化数据库访问；`PlcWriteGate` 防止配方批量写与单点写交错 |
| 数据库 | EF Core 8 + SQLite，`WAL` 日志模式、`busy_timeout=5000`，`CREATE TABLE IF NOT EXISTS` 启动补丁平滑升级旧库 |
| Modbus | 自封装 TCP 协议栈，`_ioLock` 帧事务锁保证请求-响应一一对应，`volatile` socket 状态 |
| 密码安全 | PBKDF2-SHA256（10 万次迭代 + 16 字节随机盐 + 固定时间比较） |
| 历史存储 | `ConcurrentQueue` 缓冲 + 5 秒批量落盘（失败自动重新入队），三层数据分桶降采样 |
| 开箱初始化 | 首次启动自动种子：默认设备（127.0.0.10:502）、通信组与 86 个变量 |
| SQL 安全 | 全参数化查询，无字符串拼接 |

## 快速开始

```bash
# 环境要求：.NET 8 SDK
git clone <本仓库地址>
cd MultiTHMonitor
dotnet build MultiTHMonitor.sln -c Release

# 运行（默认账号见下表）
dotnet run --project MultiTHMonitor.Wpf
```

1. 启动前建议先用 Modbus 模拟工具加载 [`docs/modbus/模拟环境.mbs`](docs/modbus/模拟环境.mbs) 与 [Modbus 地址表](docs/modbus/多路温湿度采集模块Modbus地址表_V1.1.xlsx)（寄存器 0~119，端口 502）。
2. 首次启动自动创建数据库与默认采集配置，无需手工建库。

## 测试结论

完整 47 项整体测试（功能、并发、异常恢复、安全）见
[`docs/test/系统整体测试报告与测试案例.html`](docs/test/系统整体测试报告与测试案例.html)，
覆盖：采集掉线重连、批量写入并发、数据库损坏恢复、越权访问拦截等场景。

## 目录说明

```
docs/
├── demo/       演示视频 + 封面
├── images/     架构图、代码结构图
├── modbus/     设备地址表 + 模拟环境文件
├── screenshots/ 各页面截图
└── test/       整体测试报告
```
