# KeePass Fluent Theme

**中文** · [Deutsch](README.md) · [English](README.en.md)

<table>
  <tr>
    <td><img src="Screenshots/hell.png" alt="主窗口，浅色"></td>
    <td><img src="Screenshots/dunkel.png" alt="主窗口，深色"></td>
  </tr>
  <tr>
    <td align="center">浅色</td>
    <td align="center">深色</td>
  </tr>
</table>

作者：Günther Schoder · [www.westmc002.de](https://www.westmc002.de)

为 [KeePass 2.x](https://keepass.info/) 打造的现代 Windows 11 设计——浅色/深色、Windows 强调色、卡片式详情视图、TOTP 一次性验证码与到期提示。熟悉的 KeePass 布局保持不变：左侧分组树、右侧条目列表、下方详情视图。

插件支持**德语、英语和中文**：可像 KeePass 一样自动切换，也可在 **工具 › Fluent 设计 › 语言** 中固定设置。

## 功能

- **Windows 11 配色**，支持浅色和深色模式——跟随 Windows 或固定设置
- 使用 **Windows 强调色**或自定义强调色
- **现代化界面：** 圆角菜单、工具栏彩色 Fluent 图标、标签页、细滚动条、带放大镜的现代搜索框，消息框和工具提示采用同一设计
- **分组树和条目列表：** 圆角选中效果、强调色竖条和悬停效果；行高可调
- **在现代详情视图中双击某个值即可就地编辑**（标题、用户名、密码、URL、备注、自定义字段）：Enter 保存、Esc 取消；KeePass 自带的条目列表保持原样
- **到期提示：** 红色徽标"已过期"，橙色徽标"还有 x 天"（时间范围可调）；可关闭过期条目的删除线
- **卡片式详情视图**
  - 登录信息，带复制、显示和打开按钮以及密码强度
  - **显示一次性验证码（TOTP）**，带倒计时和复制按钮——读取 KeePass 的 `TimeOtp-*` 字段、KeePassXC/KeeOtp 格式的 `otp` 字段，以及 KeeTrayTOTP 的 `TOTP Seed` / `TOTP Settings` 字段（含 Steam Guard 验证码）。双因素登录仍照旧在 KeePass 或 TOTP 插件中配置；Fluent Theme 只负责显示验证码
  - 其他字段（例如"URL 2"），链接可点击
  - 备注带复制按钮，长备注可展开
  - **文本可选中并单独复制**（Ctrl+C 或右键），适用于标题、备注、用户名和其他字段——密码和受保护字段除外
  - 附件点击即可打开或保存
  - 可选显示更多属性：最近使用时间、使用次数、历史版本、UUID（可复制）以及分组备注
  - 标签可点击（显示所有带该标签的条目）
- **"已复制"提示**，并显示 KeePass 清空剪贴板的时间
- 显示的密码会在可设置的时间后**自动隐藏**
- 详情视图高度**自动**适应条目内容
- **卡片宽度可调：** 用鼠标拖动卡片之间的间隙；双击恢复等宽
- **美化的 KeePass 对话框：** 标题区、标签页、卡片式内容区、带强调色线条的统一输入框、交通灯配色的质量条、按钮——适用于所有 KeePass 对话框（条目、分组、选项、密码生成器……），窗口边框与主窗口一致；其他插件的标签页也会被美化

所有设置：**工具 › Fluent 设计**。也可在那里关闭主题（恢复 KeePass 默认外观，需重启 KeePass）。

## 安装

1. 退出 KeePass。
2. 将 [Releases](https://github.com/WestMc002/KeePass-Fluent-Theme/releases) 中的 `FluentTheme.dll` 复制到 KeePass 的 `Plugins` 目录，例如 `C:\Program Files (x86)\KeePass\Plugins`（需要管理员权限）。
3. 启动 KeePass。

前提条件：Windows 10 或 Windows 11 上的 KeePass 2.62 或更高版本（圆角和部分细节仅在 Windows 11 下可用）。

更新：KeePass 会在 **帮助 › 检查更新** 中提示新版本（文件 `keepass.version`）。

## 自行编译

运行项目目录中的 `Erstellen.bat`。它会：

- 使用 .NET Framework 4 的 C# 编译器编译（无需其他软件），
- 自动生成版本号（主版本.次版本.年.月日），
- 将项目备份到 `Backup`，
- 把 DLL 复制到 Plugins 目录并重启 KeePass。

KeePass 路径在 `Erstellen.bat` 的"Einstellungen"（设置）块中配置（`KPDIR`）。编译针对最早支持的 KeePass 版本（`REFVER`，目前为 2.62），因为 KeePass 只加载针对相同或更旧版本构建的插件。为此需将对应 KeePass 版本的便携 ZIP 解压到 `Design\KeePass-Portable`（`REFDIR`）；同一份副本也用于生成截图。

## 截图

<table>
  <tr>
    <td><img src="Screenshots/details-hell.png" alt="详情视图，浅色"></td>
    <td><img src="Screenshots/details-dunkel.png" alt="详情视图，深色"></td>
  </tr>
  <tr><td colspan="2" align="center">详情视图：一次性验证码与"已复制"提示</td></tr>
  <tr>
    <td><img src="Screenshots/ablauf-hell.png" alt="到期提示，浅色"></td>
    <td><img src="Screenshots/ablauf-dunkel.png" alt="到期提示，深色"></td>
  </tr>
  <tr><td colspan="2" align="center">到期提示</td></tr>
  <tr>
    <td><img src="Screenshots/dialog-hell.png" alt="编辑条目，浅色"></td>
    <td><img src="Screenshots/dialog-dunkel.png" alt="编辑条目，深色"></td>
  </tr>
  <tr><td colspan="2" align="center">美化的对话框</td></tr>
  <tr>
    <td><img src="Screenshots/menue-hell.png" alt="Fluent 设计菜单，浅色"></td>
    <td><img src="Screenshots/menue-dunkel.png" alt="Fluent 设计菜单，深色"></td>
  </tr>
  <tr><td colspan="2" align="center">设置（工具 › Fluent 设计）</td></tr>
</table>

图片展示的是德语界面和演示数据库。

## 项目结构

| 目录 / 文件 | 内容 |
|---|---|
| `Quellcode` | C# 源代码 |
| `Resources` | 内嵌资源（Logo、插件图标） |
| `Screenshots` | 本页使用的图片（演示数据库） |
| `Erstellen.bat` | 构建脚本 |
| `Liesmich.txt` / `ReadMe.txt` | 说明文档（德语 / 英语） |
| `keepass.version` | KeePass 更新检查用的版本文件 |

## 许可

GNU 通用公共许可证第 3 版或更高版本——[LICENSE](LICENSE)。

© 2026 Günther Schoder

**例外：** GS 徽标（`Resources/GS-Logo.png`）不在 GPL 范围内。保留所有权利；仅可随本插件以未修改的形式分发。

KeePass 是 Dominik Reichl 的项目。本插件是独立项目，与 KeePass 无隶属关系。

"Fluent"指 Windows 11 的设计风格。本项目与 Microsoft 无关，也未获 Microsoft 支持；Windows 是 Microsoft Corporation 的商标。
