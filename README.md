# 深空友人帐（Deep Space Friend Book）

**顾客会记住你。**

《深空当铺：可能是偷的》熟客系统模组，基于 Steam 创意工坊 `3843481240`《真正的回头客 / Real regulars》重构。

当前版本：**0.8.0**（2026-12-22）  
更新说明：[docs/更新说明-0.8.0.md](docs/更新说明-0.8.0.md)

![工坊封面](DeepSpaceFriendBook/preview.png)

## 工坊与相关链接

- Steam 创意工坊：https://steamcommunity.com/sharedfiles/filedetails/?id=3854719666
- 前置 PhoneDTMF：https://steamcommunity.com/sharedfiles/filedetails/?id=3854719387
- 扩展模组 Probably Thief：https://steamcommunity.com/sharedfiles/filedetails/?id=3856075518
- 演示视频：https://www.bilibili.com/video/BV1zDyczAEPS
- 本仓库只包含 `DeepSpaceFriendBook` 单个模组，不包含 `PhoneDTMF` 或 `ProbablyThief` 的源码与构建产物。

## 主要玩法

- **熟客档案**：向原版客人发放名片。熟客拥有职业、副业和经历，在档案簿中记录好感、到访、交易与恩惠，并解锁专属特质。
- **恩惠与回礼**：打折、加价收购、抹零与赠送会被熟客记住，熟客会赠送不同的回礼；免费打标机与展示窗也提供了更多互动方式。
- **电话扩展**：需要前置 PhoneDTMF。通过数字键菜单选择服务、输入编号与数量，可以订货或邀请熟客做客。
- **夜间外出**：与熟客一起夜间外出；搭配 Probably Thief 可解锁拾荒、零元购等扩展内容，并让夜间特质产生效果。
- **0.8.0 新增内容**：可叠加的熟客特质与可分配给熟客的自由特质经验；串门（夜间逛熟客店铺、拜访住宅）；库房会客室；熟客委托；每周一次、可准备餐食与话题的沙龙。

## 仓库结构

```text
DeepSpaceFriendBook/
  src/                    C# 源码
  dist/                   可直接安装的构建产物
  DeepSpaceFriendBook.csproj
  manifest.xml
  preview.png
docs/
  Mod说明.md              当前实际机制说明
  更新说明-0.8.0.md       0.8.0 更新说明
  职业-原型映射.md
  ProbablyThiefApi.md
```

## 安装

推荐直接通过 Steam 创意工坊订阅并启用：

1. 订阅前置模组 [PhoneDTMF](https://steamcommunity.com/sharedfiles/filedetails/?id=3854719387)。
2. 订阅本模组 [DeepSpace Friend Book](https://steamcommunity.com/sharedfiles/filedetails/?id=3854719666) 并启用。
3. 需要夜间外出扩展时，另行订阅 [Probably Thief](https://steamcommunity.com/sharedfiles/filedetails/?id=3856075518)。

手动安装：将 `DeepSpaceFriendBook/dist/` 内全部文件放入 `<游戏目录>\Mods\DeepSpaceFriendBook\`，并另行安装 `PhoneDTMF`。

```text
Mod ID      deep_space_friend_book
DLL         DeepSpaceFriendBook.dll
命名空间    DeepSpaceFriendBook
安装目录    Mods/DeepSpaceFriendBook
```

`manifest.xml` 声明了 `phone_dtmf` 前置依赖；`ProbablyThief` 是可选的扩展模组，不在本仓库内。

## 构建

需要 .NET SDK 与游戏 Managed 目录。项目默认引用：

```text
D:\Steam\steamapps\common\Probably Stolen\Probably Stolen_Data\Managed
```

其他路径可覆盖 `ManagedDir`：

```powershell
dotnet build .\DeepSpaceFriendBook\DeepSpaceFriendBook.csproj -c Release -p:SkipInstall=true -p:ManagedDir="<游戏目录>\Probably Stolen_Data\Managed"
```

构建产物位于 `DeepSpaceFriendBook/bin/Release/`；仓库中的 `dist/` 为发布构建。

## 兼容性与数据更新

- 旧 `real_regulars` 存档数据、旧 `regular_archive_book` / `rr_business_card` 物品不会迁移到新身份。
- 首次进入旧存档时，每日构建队列会检查并补发 `dsfb_business_card`、`dsfb_archive_book`。
- 映射 JSON 在启动时加载，修改后需重启游戏；`GiftPools.json` 按文件/目录 mtime 热更新，`Localization/` 下的 JSON 在启动和每次读档时重新扫描（运行中修改需读档或重启游戏）。
- 仓库沙龙的话题与条件读取 `SalonTopics.json`，谈话分支与三阶段台词读取 `SalonDialogues.json`，修改后需重启游戏；每周次数与共享特质机会保存在 Mod 数据 `salon_v1`，各熟客的特质点保存在档案中。
- 当前不包含原版成瘾复购系统；仅保留原版化学品回访队列与熟客绑定补丁。

## 授权范围

- `DeepSpaceFriendBook/src/` 下由 WykAnomaly 原创的源代码：MIT。
- `DeepSpaceFriendBook/dist/` 下由 WykAnomaly 原创的 JSON 配置与本地化数据，以及由其源代码编译的 `DeepSpaceFriendBook.dll`：MIT。
- 文档、原模组、游戏本体、第三方素材与依赖：不在 MIT 授权范围内。
- 原模组《真正的回头客 / Real regulars》未声明开源许可，其代码与素材版权归原作者；本仓库不包含原模组的代码或素材。

## 来源与致谢

- 原模组：VPINE8，《真正的回头客 / Real regulars》，Steam 创意工坊 `3843481240`。
- 电话按键能力依赖独立的 `PhoneDTMF` 模组。
- 完整更新记录见 [docs/更新说明-0.8.0.md](docs/更新说明-0.8.0.md)。
