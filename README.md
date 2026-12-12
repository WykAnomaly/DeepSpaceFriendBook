# 深空友人帐（Deep Space Friend Book）

《深空当铺：可能是偷的》熟客系统模组，基于 Steam 创意工坊 `3843481240`《真正的回头客 / Real regulars》重构。

本仓库只包含 `DeepSpaceFriendBook` 单个模组，不包含 `PhoneDTMF` 依赖的源码或构建产物。

```text
Mod ID      deep_space_friend_book
DLL         DeepSpaceFriendBook.dll
命名空间    DeepSpaceFriendBook
安装目录    Mods/DeepSpaceFriendBook
```

## 工坊与演示

- Steam 创意工坊：https://steamcommunity.com/sharedfiles/filedetails/?id=3854719666
- 前置 PhoneDTMF：https://steamcommunity.com/sharedfiles/filedetails/?id=3854719387
- 演示视频：https://www.bilibili.com/video/BV1zDyczAEPS

## 仓库结构

```text
DeepSpaceFriendBook/
  src/                    C# 源码
  DeepSpaceFriendBook.csproj
  manifest.xml
  dist/                   可直接安装的构建产物
    DeepSpaceFriendBook.dll
    manifest.xml
    CustomerRules.json
    JobPrototypes.json
    PrototypeJobs.json
    CustomPrototypes.json
    NamePools.json
    GiftPools.json
    Localization/
      DialogueLines.json
      TraitLines.json
      UI.json
      Settings.json
      Items.json
      Names.json

docs/
  Mod说明.md              当前实际机制说明
  职业-原型映射.md
```

## 安装

将 `DeepSpaceFriendBook/dist/` 内全部文件放入：

```text
<游戏目录>\Mods\DeepSpaceFriendBook\
```

`manifest.xml` 声明了 `phone_dtmf` 前置依赖。`PhoneDTMF` 是独立的模组，需要另行安装，不在本仓库内。

## 构建

需要 .NET SDK 与游戏 Managed 目录。项目默认引用：

```text
D:\Steam\steamapps\common\Probably Stolen\Probably Stolen_Data\Managed
```

其他路径可覆盖 `ManagedDir`：

```powershell
dotnet build .\DeepSpaceFriendBook\DeepSpaceFriendBook.csproj -c Release -p:SkipInstall=true -p:ManagedDir="<游戏目录>\Probably Stolen_Data\Managed"
```

构建产物位于 `DeepSpaceFriendBook/bin/Release/`；仓库中的 `dist/` 是最近一次内部测试构建。

## 内部测试注意

- 旧 `real_regulars` 存档数据、旧 `regular_archive_book` / `rr_business_card` 物品不会迁移到新身份。
- 首次进入测试存档时，每日构建队列会检查并补发 `dsfb_business_card`、`dsfb_archive_book`。
- 映射 JSON 在启动时加载，修改后需重启游戏；`GiftPools.json` 和 `Localization/` 下的 JSON 支持按文件/目录 mtime 热更新。
- 当前不包含原版成瘾复购系统；仅保留原版化学品回访队列与熟客绑定补丁。

## 授权范围

- `DeepSpaceFriendBook/src/` 下由 WykAnomaly 原创的源代码：MIT。
- `DeepSpaceFriendBook/dist/` 下由 WykAnomaly 原创的 JSON 配置与本地化数据，以及由其源代码编译的 `DeepSpaceFriendBook.dll`：MIT。
- 文档、原模组、游戏本体、第三方素材与依赖：不在 MIT 授权范围内。
- 原模组《真正的回头客 / Real regulars》未声明开源许可，其代码与素材版权归原作者；本仓库不包含原模组的代码或素材。

## 来源与致谢

- 原模组：VPINE8，《真正的回头客 / Real regulars》，Steam 创意工坊 `3843481240`。
- 电话按键能力依赖独立的 `PhoneDTMF` 模组。
