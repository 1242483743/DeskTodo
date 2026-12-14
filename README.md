<p align="center"><img src="图标/待办软件内图标.png" width="76" alt="DeskTodo 图标"></p>
<h1 align="center">DeskTodo</h1>

<p align="center"><img src="docs/media/v1.82/main-light.png" width="225" alt="DeskTodo v1.82 浅色主页：按工作和生活分组"> <img src="docs/media/v1.82/main-dark.png" width="225" alt="DeskTodo v1.82 深色主页：同一份演示清单"></p>

<p align="center">一张安静留在桌面上的待办卡片。把事情记下来，按自己的节奏完成。</p>
<p align="center"><a href="https://github.com/1242483743/DeskTodo/releases/tag/v1.82">GitHub 下载版 v1.82</a> · Windows 10 / 11 x64 · <a href="LICENSE">MIT 开源</a> · 默认本地保存，无需账号</p>
<p align="center"><a href="https://github.com/1242483743/DeskTodo/releases/download/v1.82/DeskTodo-Setup-v1.82.exe">下载安装版</a> · <a href="https://github.com/1242483743/DeskTodo/releases/download/v1.82/DeskTodo-v1.82.zip">下载免安装版</a> · <a href="https://github.com/1242483743/DeskTodo/releases/latest">最新发布</a> · <a href="使用说明.md">使用说明</a></p>

## 界面实拍 · v1.82

[查看新版设置界面](docs/media/v1.82/settings-overview.png) · [查看 v1.82 改动](docs/releases/v1.82.md)

DeskTodo 是一款 Windows 桌面待办工具。把今天的事留在桌面上，不用先打开一个大窗口：直接新增、按组整理、勾选完成，也可以给单条待办设提醒。

### 以 v1.78 为例，新增待办 → 勾选完成 → 查看已完成

<p align="center"><img src="docs/media/v1.78/quick-demo.gif" width="330" alt="录屏：新增一条待办，勾选另一条待办，再展开已完成列表"></p>

<p align="center"><a href="docs/media/v1.78/completed.png">查看完成状态截图</a> · <a href="docs/media/v1.78/settings.png">查看设置界面截图</a></p>

> 上方动图和完成状态示例来自 **v1.78**，页首深浅色主页和新版设置截图来自 **v1.82**，使用独立演示数据，不含个人待办。当前 [GitHub 安装版和便携版](https://github.com/1242483743/DeskTodo/releases/tag/v1.82)均为 **v1.82**。

[查看 v1.83 源码更新说明](docs/releases/v1.83.md)

## 能做什么

- **桌面上的待办卡片**：可嵌入桌面，也可作为独立窗口；支持拖动、八方向调整大小、锁定，以及可贴边半隐藏的悬浮入口。
- **把事情分好组**：创建、重命名、置顶、折叠分组；在主页直接将事项拖到其他组，拖动整组调整顺序，也可关闭分组后自由排序。
- **清单操作顺手**：勾选完成、双击编辑、点击编辑框外确认；支持置顶、时间升降序、手动排序、删除撤销与二次确认清空已完成。
- **每件事独立提醒**：为单条待办设置间隔提醒或每天指定时间提醒，支持稍后提醒；提醒需软件持续运行。
- **外观随你调整**：石墨、森屿、海盐等七套低饱和主题，均支持浅色与深色；可修改透明度、名称、界面按钮以及事项时间、月日显示。
- **双屏使用更协调**：处理不同缩放比例的跨屏移动；可选“仅连接副屏时自启”，在所选副屏恢复上次位置，此选项默认关闭。
- **本地保存与备份**：自动保存、导入导出 JSON 备份、托盘与开机自启、可自定义全局快捷键。
- **少停顿、少打扰**：普通待办操作合并到后台保存，已完成历史每批加载 50 条，搜索仍覆盖完整数据；成功短提示不打断操作，手动清空最近删除前生成完整备份。
- **可选局域网管理**：同一可信局域网内，管理员可通过管理口令查看和维护多个用户的共享待办、分组和提醒；共享默认关闭，无需公网服务器。

<p align="center"><img src="docs/images/groups.png" width="330" alt="v1.50 分组管理与拖动把手"> <img src="docs/images/reminder.png" width="330" alt="v1.50 单条事项的独立提醒设置"></p>
<p align="center">分组管理与独立提醒</p>

<p align="center"><img src="docs/images/settings-overview.png" width="330" alt="v1.50 设置分类总览"> <img src="docs/images/settings-theme.png" width="330" alt="v1.50 外观、主题颜色和透明度设置"></p>
<p align="center">设置分类与主题偏好</p>

## 历史版本：v1.50 更新记录

- **TUN 与局域网共存**：按每个可用局域网网卡分别发送搜索并重试，不再依赖默认广播路由；发现回复及后续连接使用匹配的局域网接口。
- **不改代理或系统配置**：过滤常见 fake-IP/未连接地址，保留原有管理口令和协议。若代理严格路由阻止局域网，仍需在代理中允许局域网直连，软件不会绕过其拦截策略。
- **包含 v1.49 体验改进**：普通操作后台保存、已完成历史分页、完整数据搜索、非阻塞成功提示及清空最近删除前备份。
- **包含 v1.47–v1.48 修复**：搜索、最近删除、历史备份，以及移动闪烁、按钮间距和 TLS 更新连接修复。

应用与安装器均进行隔离回归，包含多网卡路由绑定、UDP 丢包重试、保存竞态、跨屏、拖动、提醒和安装回滚。启用 TUN 的实机环境已通过真实 WLAN 发现另一台电脑；没有读取对方待办，不代表已完成双方授权后的全部联机操作验证。实际表现仍取决于网络、代理策略与设备配置。

从 v1.22 升级还包含新的视觉配色、分组拖放、局域网管理、全局快捷键、副屏启动条件及混合 DPI 修复等后续改进，详见[使用说明](使用说明.md)。

## 下载与安装

| 下载文件 | 用途 |
| --- | --- |
| [DeskTodo-Setup-v1.82.exe](https://github.com/1242483743/DeskTodo/releases/download/v1.82/DeskTodo-Setup-v1.82.exe) | 推荐：带安装向导、开始菜单及可选桌面快捷方式 |
| [DeskTodo-v1.82.zip](https://github.com/1242483743/DeskTodo/releases/download/v1.82/DeskTodo-v1.82.zip) | 免安装：完整解压后运行 `DeskTodo.exe`，保留旁边的配置文件 |
| [SHA256SUMS.txt](https://github.com/1242483743/DeskTodo/releases/download/v1.82/SHA256SUMS.txt) | 核对安装包和免安装包是否下载完整 |

系统要求：Windows 10 / 11 **64 位**，.NET Framework **4.8**。

首次安装可选择路径，默认 `C:\Program Files\DeskTodo`；下一页选择开始菜单和桌面快捷方式。写入受保护目录时，Windows 会请求管理员权限。

**覆盖更新前，请先保存正在编辑的内容并退出旧版，再安装到原位置。** 安装器会检测已有安装并保留本机待办数据。建议先从软件设置中导出一份备份。

GitHub 自动生成的 `Source code (zip)` / `Source code (tar.gz)` 是源码归档，**不是可直接运行的软件**。完整新版源码见 `main` 分支和对应版本标签。安装包未提供数字签名，文件哈希用于一致性校验，不代表数字签名。

## 数据与使用边界

- 默认无需账号，待办只保存在本机；本地使用不依赖公网服务器。
- 只有主动启用局域网共享，持有本机管理口令的管理员才能在同一局域网内读取或修改共享待办。请仅在可信网络使用，不要将端口映射到公网，也不要向无关人员分享管理口令。
- 关闭共享不影响本地待办。新旧版本协同使用时，建议管理员端与用户端均升级到最新版。
- 隐藏到托盘仍可提醒；完全退出、电脑关机时无法提醒。删除、导入和升级前，建议定期导出备份。

## 从源码构建

在 Windows PowerShell 5.1 和 .NET Framework 4.8 环境下运行，使用系统 C# 编译器，无需下载第三方依赖包。

```powershell
git clone https://github.com/1242483743/DeskTodo.git
cd DeskTodo
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build-setup.ps1 -AppDirectory dist
```

应用输出到 `dist\DeskTodo.exe`；安装包按当前源码版本命名，输出到 `release\`。也可用 Visual Studio 打开 `src\DesktopTodo.csproj`，需要 .NET Framework 4.8 开发工具。

运行自检：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Test
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build-setup.ps1 -AppDirectory dist -Test
```

自检创建独立数据与临时窗口，结果写入 `qa`。请在有可交互桌面的 Windows 会话中运行；显示器组合不同，部分实机检查范围也不同。真实受保护目录安装及 UAC 仍需实际验证。不要将测试输出或个人待办文件提交到仓库。

```text
src/                    应用源码、WPF 界面与自检
installer/              安装器源码与界面
图标/                   程序和软件内图标资源
docs/images/            v1.50 演示截图
docs/media/v1.82/       v1.82 主页和设置实拍
docs/media/v1.78/       v1.78 操作演示
build.ps1               编译应用
build-setup.ps1         构建安装包
build-icon.ps1          导出多尺寸透明 ICO
organize-versions.ps1   整理本地当前版本和历史成品
publish-github.ps1      校验和准备 GitHub 成品；已有 CLI 登录时发布并核对摘要
使用说明.md              完整使用说明
LICENSE                 MIT 许可证
```

成品放在 Releases，不把安装包、备份、测试数据或个人待办纳入源码管理。

## 反馈与许可证

欢迎通过 [Issues](https://github.com/1242483743/DeskTodo/issues) 反馈问题。请附软件版本、Windows 版本及复现步骤；跨屏问题请同时说明显示器分辨率与缩放比例。截图前请遮挡个人信息。

源码采用 [MIT 许可证](LICENSE)，版权署名 `1242483743`；使用、修改或分发时请保留版权声明和许可证。
