# 深空友人帐——熟客系统说明

> 按当前 `DeepSpaceFriendBook` 代码整理。默认值来自 `Const.cs` / `Settings.cs` 与 `Mods/DeepSpaceFriendBook/*.json`；可配置项会标出配置名。

## 1. 基本概念

- **生客**：原版普通顾客，或已建档但未成交的“潜力熟客”。
- **熟客**：`trades >= 1`。
- **职业**：主业，决定主动到店时使用的原版顾客原型。
- **副业**：最多 1 个；好感 40 揭示。
- **经历**：最多 1 个；好感 60 揭示。
- **朋友**：好感 80 后自动成为朋友，可邀请做客。
- **电话**：好感 30 后分配号码，从 900001 起。

---

## 2. 生客转化为熟客

### 2.1 认识：普通顾客生成时的潜力档案

原版普通顾客进入 `HandleNormalClient`、由 `PickClient` 选出时：

- 只对白名单内的原版普通顾客生效；
- 其他模组顾客、剧情/事件/通缉/供应商/检查/信息商等特殊客户不改写；
- 以 **5%**（`PotentialChance`）创建一个“潜力熟客”档案；
- 玩家能看见这个生客，完成第一笔交易后 `trades++`，正式成为熟客。

潜力档案有名字、立绘、阵营，但 `trades = 0`。没有“主动补新面孔”的实现。

生成或替换时，先用原版工厂创建/取得原型，再由 `Adopt` / `AdoptReplacement` 覆盖 identifier、姓名、立绘、阵营。

熟客阵营只由 `jobId` 决定，与初次相遇时的阵营无关。职业确定或变化时立即刷新 `Profile.faction`；只有职业的 `faction` 为空（`unemployed`）时才回退到 `Profile.initialFaction`。`Profile.spriteName` 保留初次到店时记录的立绘，不因阵营变化重新生成。

### 2.2 名片

对当前顾客使用名片：

- 好感设 **10**；
- `visits = 1`，`trades = 1`；
- 立刻成为熟客；
- 不受使用次数或冷却限制；
- 每次成功使用消耗 `card_use_cost` 信用点，默认 **5**，范围 0–999；
- 物品名称为“名片（乔·王尔德）”，使用乔·王尔德原版名片的贴图与尺寸；
- 描述中显示“每张名片成本 x 元”；
- 修改设置后，现有名片会立即刷新描述。

### 2.3 特殊原型的职业转换

创建档案/补职业时：

| 原版原型 | 转换结果 |
|---|---|
| `scavBarter` / `normalFoodBarter` / `addictBarter` | 50% 拾荒者 / 50% 贫困潦倒 |
| `scavWaterShopper` / `scavWaterMinor` / `waterScavenger` | 固定拾荒者 |
| `iceMiner` / `material_surplus_client` | 固定矿工 |
| `upperLevelServantHoboParty` | 固定富家子弟 |
| `waterStockpiler` | 固定公司狗（囤水者） |
| `brokeUpperLevel` | 拾荒者 / 贫困潦倒 / 矿工 / 工匠（农场主）/ 公司狗（药商）/ 公司狗（私人厨师）/ 小偷 / 扒手·食物窃贼，等概率 |
| `shadyFarmer` | 工匠（农场主）/ 工匠（化学家），等概率 |
| `scavStamp` | 固定拾荒者 |
| `spacerFoodVariety` / `foodBuyer` | 下层区职业等概率 |
| `lowerLevelChemist` | 固定工匠（化学家） |
| 其他职业原型 | 按该原型在 `PrototypeJobs.json` 中的职业列表等概率 |
| 治安部 / 反抗军 | 职业 `security` / `revolution`，主业原型为空 |

### 2.4 准入总表

熟客原型总表来自 `PrototypeCatalog` 与 `JobPrototypes.json` 的动态职业原型；`CustomerRules.json` 只保存开关状态。

所有新建熟客档案/转正路径统一经过 `RegularAdmission`：

- 普通潜力顾客；
- 名片转化；
- 免费赠送转化；
- 生客“记住商品”机制在 roll 之前也要先通过这一步。

`RegularAdmission` 检查：

- 原型在总表内；
- `CustomerRules` 未禁用；
- 不是已有正式熟客；
- 不是 `rr_` 临时客户、`dsfb_c_` 熟客实例或 `DSFB_` 自定义原型。

旧的 `IsEligiblePrototype` 通用过滤已删除。替换刷新不创建新档案，因此不走这一入口；它由职业替换表控制。

档案簿里的“顾客规则”页已移除，规则改到 Mod 设置的“顾客规则”分区。

### 2.5 名片与档案簿补发

每天首次构建顾客队列时检查：

- `dsfb_business_card`
- `dsfb_archive_book`

缺哪件就当场补发一件到柜台/库存/地面；不依赖剧情 NPC，也不要求存在熟客。柜台、库存和地面都满时，当天跳过，次日再次尝试。玩家主动丢弃或销毁后，也会在下一次每日队列构建时补回。

### 2.6 免费打标机

物品 ID：`dsfb_free_labeler`。

- 复用原版打标机贴图 `Items/items_tool` / `labeler`；
- 带有原版打标机同款 `MAGNIFYING_GLASS` 标签，可放入档案柜/文件柜；
- 不可出售：`NOT_FOR_RESALE`，`unitValue = 0`；
- 不修改原版 `LabelerHelper` / `LabelerUIManager`，不再给所有物品追加临时标签；
- 使用 / 装备：`maySelectSlotItemFunc` / `canSelectSlotItemFunc`，与原版打标机一致；
- 切换：`mayToggleSlotItemFunc` / `canToggleSlotItemFunc` / `onToggleSlotItemFunc`，可直接切换模式；
- 右键物品菜单的“使用 / 装备 / 切换”全部由原版 `ItemContextHandler` 提供，不自行检测输入；
- 选中/装备后点击已拥有的目标物品应用当前模式；不能把打标机用在自己身上；
- 物品描述显示当前模式；
- 免费模式添加标准 `CATEGORY_FREE` / `freeFree`；正常模式移除该特性；
- 目标已是同一状态时不重复添加或删除；
- 每天首次构建队列时检查 `dsfb_free_labeler`，缺失则补发；存放空间满时次日再试。

---

## 3. 职业

职业由 `JobPrototypes.json` 定义。每个职业包含：

- `prototypes`：主动主业到店可选原型；
- `replacementPrototypes`：只用于替换刷新的目标；
- `faction`：熟客阵营；
- 可选 `canActiveRefresh`，默认 `true`；设为 `false` 会关闭该职业的全部主动到店与电话预约（副业/经历也不再生效）；
- 可选 `inherits`：继承父职业并做并集。

主动主业刷新不再查阵营随机池，而是从 `prototypes` 等概率选 id，直接调用 `StoreClientListDict.CreateStoreClient(id)` 创建原版原型。创建失败会 warning 并取消本次生成，不回退到其他原型。

职业的 `faction` 非空时，职业分配/变化会立即改写 `Profile.faction`；为空（如 `unemployed`）时回退 `Profile.initialFaction`。

当前用继承去重：`lower_common` 统一下层替换水客列表，并额外包含 `scavStamp`、`spacerFoodVariety`、`foodBuyer`，`upper_common` 统一上层替换电池买家，`retired_common` 统一退休职业的 `unemployed` 继承；各具体职业只保留自己的 `prototypes` 和必要字段。

| 职业 | 阵营 | 原版原型 |
|---|---|---|
| 拾荒者 | 下层 | `scavGeneral` `scavHaul` `scavCrate` `scavInspectable` `scavengerHousehold` `junker` `junker2` |
| 贫困潦倒 | 下层 | `scavBlood` |
| 矿工 | 下层 | `miner` |
| 工匠（化学家） | 下层 | `rareLowerLevelChemist` |
| 工匠（发明家） | 下层 | `lowerInventor` |
| 工匠（农场主） | 下层 | `farmer_standard` `farmerMinor` |
| 职员（诊所护士） | 下层 | `clinicNurse` |
| 职员（医生） | 下层 | `lowLevelDoctor` `nurseMinor2` |
| 雇佣兵 | 下层 | `mercenaryBuyer` |
| 职员（药剂师） | 下层 | `pharmacist` |
| 职员（工头） | 下层 | `foreman` |
| 职员（探险队补给） | 下层 | `expeditionSupplier` |
| 富家子弟 | 上层 | `upperLowerVisitorLuxury` `upperLevelHedonist` |
| 公司狗（企业代表） | 上层 | `corporateBuyer` |
| 公司狗（医院代理） | 上层 | `hospitalAdmin` |
| 公司狗（药商） | 上层 | `shadyPharma` |
| 公司狗（私人厨师） | 上层 | `privateChef` |
| 公司狗（囤水者） | 上层 | `waterStockpiler` |
| 治安部 | 治安部 | 主业原型为空；替换列表见 `security.replacementPrototypes` |
| 反抗军 | 反抗军 | 主业原型为空；替换列表见 `revolution.replacementPrototypes` |
| 小偷 | 黑市 | `thief` |
| 扒手/食物窃贼 | 黑市 | `pettyThief` `foodThief` |

治安部、反抗军的职业 `security` / `revolution` 主业原型列表为空，因此不会主动以主业到店；它们通过各自的 `replacementPrototypes` 表参与替换刷新。

卡特尔事件中的「可疑的农场主」`shadyFarmer` 可转熟客，职业只在工匠（农场主）或工匠（化学家）中等概率产生。

王尔德退休系列每个原型各有独立职业，继承 `unemployed`，`prototypes` 为空、`replacementPrototypes` 只包含自己。它们不能以主业主动到店，只能通过替换刷新；副业/经历到店不受限制。`retired_junker_intro` 排除。

### 职业替换列表

替换目标不再由阵营全局池决定，而是每个职业在 `JobPrototypes.json` 的 `replacementPrototypes` 中单独声明。

当前没有全局 `ReplacementOnlyByFaction`；`upperLevelCitizenPowerBuying`、水客、治安部、反抗军原型只是各职业替换列表中的条目。

职业表可以显式声明不在白名单里的特殊原型作为替换目标；这些条目仍要求原型阵营与熟客阵营一致。

---

## 4. 副业

副业从阵营兼容池随机，**等概率**，无额外权重；通用副业所有阵营可抽。

| 副业 | 可用阵营 | 原版模板 / 自定义 |
|---|---|---|
| 模组爱好者 | 通用 | `stationEngineer` |
| 情报掮客 | 通用 | `shadyCustomerInformation` |
| 育种爱好者 | 下层 / 上层 / 治安部 | 自定义 |
| 高价回收名烟名酒 | 下层 | `offDutyOfficerStoryTreat` |
| 义贼 | 下层 | `thief` |
| 拾荒大师 | 下层 | `scavHaul` |
| 配给站员工 | 下层 | `scavStamp`；仅在配给章已介绍且未被禁入时到店 |
| 上层区志愿者 | 上层 | 自定义；只在物资短缺时到店 |
| 上层区医生 | 上层 | 自定义；电话订货 |
| 海德拉经销商 | 上层 | 自定义；电话订货 |
| 红人 | 上层 | 自定义；不能主动到店 |
| 废品收藏家 | 上层 | `touristJunkSouvenirBuyer` |
| 吹哨人 | 治安部 | 无独立到店模板；不能主动到店 |
| 调查员 | 治安部 | 自定义；电话服务 |
| 神偷 | 黑市 | `thief` |
| 供盒者 | 黑市 | `supplier` |
| 战地医生 | 反抗军 | `clinicNurse` |
| 战士 | 反抗军 | `ul_gun_buyer` |

揭示条件：好感 ≥ **40**。

A+C 的自定义词条虽然可能借用原版模板 id，但实际到店由 `CustomVisit` 构建，并把原型 id 注册进原版工厂；具体见 5.1。

---

## 5. 经历

经历同样从阵营兼容池**等概率**抽取。

| 经历 | 可用阵营 | 原版模板 / 自定义 |
|---|---|---|
| 瘾君子 | 通用 | 自定义 |
| 哨兵崩溃综合症患者 | 通用 | `sickLowers` |
| 肉食主义者 | 通用 | 自定义 |
| 落魄贵族 | 下层 | 被动效果；不能主动到店 |
| 纨绔子弟 | 上层 | 自定义 |
| 派对达人 | 上层 | 自定义 |
| 音乐爱好者 | 黑市 | 自定义 |

揭示条件：好感 ≥ **60**。

### 5.1 自定义访问原型

A+C 的自定义副业/经历原型定义在：

```text
Mods/DeepSpaceFriendBook/CustomPrototypes.json
```

每个条目：

```json
{
  "traitId": "side.breeder",
  "kind": "sideJob",
  "prototypeIds": ["DSFB_BREEDER"],
  "nameZh": "育种爱好者",
  "nameEn": "Seed breeder",
  "replacementPrototypes": []
}
```

- `prototypeIds` 中的每个 id 注册进原版 `StoreClientListDict`，但不加入随机池；
- 数组为空表示该词条没有独立到店原型（被动/电话），不会注册工厂；
- 多个 id 时，每次主动到店等概率选一个；
- 主动到店时仍由 `CustomVisit` 生成行为，最后经 `Adopt` 变成 `dsfb_c_<profileId>`；
- `replacementPrototypes` 供该副业/经历使用；当前仅 `side.volunteer` 配置了原版 `upperLevelCharity`；
- 副业条目权重 2，经历条目权重 1；
- 没有独立到店行为的被动/电话词条不在此文件注册工厂。

### 词条并存

- 每个熟客最多 1 个副业 + 1 个经历；
- 副业/经历模板与主业原型冲突时，只重抽冲突的那个；
- 揭示后写入档案，不会每天重抽。

---

## 6. 主动刷新

### 6.1 每日顺序

每天店铺首次生成顾客时：

1. 陌生客记忆回访入队；
2. **电话预约**入队并写 `lastVisitDay`；
3. **恩惠回礼**检查，成功的熟客写 `lastVisitDay`；
4. **主动刷新**按名额抽取；
5. **日用品补购**加入并写 `lastVisitDay`；
6. **邀请做客**排到队尾，不写 `lastVisitDay`。

前一步已入队或已写 `lastVisitDay` 的熟客不会进入下一步候选池。电话预约、恩惠回礼、主动刷新、补购在入队时都会写 `lastVisitDay`；替换刷新入队时也会写。电话订货、邀请做客不占用当天正常到访。

### 6.2 每日名额

配置项：`regulars_per_slot`，默认 **5**。

```text
每日名额 = max(1, ceil(熟客数 / regulars_per_slot))
```

例：

- 1 位熟客 → 1 个名额；
- 5 位熟客 → 1 个名额；
- 6 位熟客 → 2 个名额。

电话预约、补购、邀请不占这个名额。

### 6.3 候选与抽取

- 必须 `trades >= 1`；
- 今天没有正常到店：`lastVisitDay != today`；
- 不在队列/不在场；
- 今天没有被安排过；
- 行为权重 > 0（见 6.4）；
- 从候选池中**不放回**抽取，最多抽“每日名额”次；池空或次数用尽即结束。

删除的旧规则：回访冷却、近期交易 +30、卖货类每日上限、主动补位最多 12 次尝试、死亡/救援过滤。

### 6.4 行为权重

被抽中的熟客在入队时确定行为，行为只有三种：

| 行为 | 权重 |
|---|---:|
| 职业 | 2 |
| 副业 | 2 |
| 经历 | 1 |

权重为 0 的情况：

- 治安部/反抗军的主业；
- 红人副业；
- 吹哨人副业；
- 上层区志愿者在没有 FOOD/WATER/MEDICAL/ENERGY_CELL 短缺时；
- 落魄贵族经历；
- 未揭示的副业/经历；
- 没有可用模板或自定义实现的行为。

三项权重和为 0：

- 不会主动到店；
- 也不能通过电话预约；
- 只能被替换刷新使用。

权重抽取后：

- 职业 → 从该职业 `prototypes` 等概率选一个 id，用原版工厂精确创建；失败则 warning 并取消本次生成；
- 副业 → 自定义副业到店，或原版副业模板；
- 经历 → 自定义经历到店，或原版经历模板。

`security` / `revolution` 的 `prototypes` 为空，因此没有主业权重；它们仍可用副业/经历到店，并可按各自的 `replacementPrototypes` 参与替换。

王尔德退休系列各有独立 `retired_*` 职业，主业为空、替换列表只含自身；只禁止主业主动到店，副业/经历仍可正常到店。

### 6.4.1 熟客鉴定纠正

有原版鉴定能力的熟客，能力本身仍由原版 `StoreClient.canClientExposeFeature` 决定，不另外维护原型名单。

- 实际品质低于标称：仍走原版识破假货流程，扣声望并暴露标签；
- 实际品质高于标称：不扣声望，熟客提醒“我得提醒你，这笔买卖你亏了”，并把标签改成实际品质；
- 水使用 `WaterFeatureHelper.SetPresumedPurity` 同步标签、显示和价格；
- 化学品使用 `ChemicalProductHelper.SetPurityFeature`；
- 其他标签把 `fakeCondition` 同步为 `realCondition` 并清除暴露状态；
- 只对已绑定的熟客生效，陌生客仍按原版逻辑。

同一个标签不会同时进入“识破假货”和“鉴定纠正”两条路径。

### 6.5 权重

候选熟客权重：

```text
w = 100 + favor
```

不再有近期交易加成。

### 6.6 恩惠

熟客出售物品时，按“未应用折扣的预估价值 − 实际成交价”累计恩惠：

- 【免费】标签：按完整预估价值累计；
- 砍价、捐赠、检查成功折扣等原版降价行为：按降掉的金额累计；
- 邀请做客的分享不计入；
- 收购熟客物品时主动加价，超过未加价估价的部分也计入；估价在事件加成移除前捕获，因此供水危机等市场事件造成的涨价不算玩家加价。

每天检查一次：

- 回礼目标价值 = `min(职业赠礼上限, 当前恩惠值)`；
- 职业赠礼上限、职业/副业/经历礼物列表外置在 Mod 根目录 `GiftPools.json`；
- 候选池 = 职业列表 + 副业列表 + 经历列表，按顺序去重；
- 目标低于候选池最便宜物品时，不触发，恩惠保留；
- 触发前先算好礼物数量；算不出有效礼物就不生成回礼熟客，恩惠仍保留；
- 触发后使用 `AddClient` 追加到当前队列尾部，写 `lastVisitDay`，并清空恩惠。

`GiftPools.json` 结构：

```json
{
  "defaults": { "maxValue": 200, "gifts": ["toothpaste"] },
  "jobs": {
    "scavenger": {
      "maxValue": 200,
      "gifts": ["toothpaste", { "id": "water_jug", "fill": 6000, "purity": 9800, "value": 120 }]
    }
  },
  "sideJobs": { "side.example": [] },
  "experiences": { "exp.example": [] }
}
```

礼物条目可以是字符串，完整使用原版工厂默认状态；也可以是对象，支持 `value`（规划用价值）、`durability`（`"max"` 或数字）、`fill`、`purity`、`condition`（化学品条件 id）。未写 `value` 时取物品 `unitValue`。

职业礼物池支持 `"inherits"`；未写时按 `JobPrototypes.json` 的职业继承链读取父职业。父职业列表先加入，再追加本职业自己的礼物；子职业的 `maxValue` 优先，未写则继承父职业上限。副业/经历礼物池也支持 `"inherits"`，用于它们自己的配置链。

示例：`retired_farmer` 继承下层通用池，并追加三种种子：

```json
"retired_farmer": {
  "gifts": ["nutrifruit_seed", "fillerweed_seed", "bloomberry_seed"]
}
```

`side.mod_enthusiast` 追加原版模组爱好者带来的模组：

```json
"sideJobs": {
  "side.mod_enthusiast": {
    "gifts": [
      "system_module_performance",
      "system_module_efficiancy",
      "system_module_quality",
      "system_module_overclock",
      "system_module_eco",
      "system_module_fineness",
      "system_module_streamlining",
      "farm_module_nutrifruit",
      "farm_module_kotton_loom",
      "node_small"
    ]
  }
}
```

选礼算法：目标低于总价时做 0/1 背包，先保证种类数最多，再保证价值最接近上限；目标足够覆盖每种一件时，每种先取相同基础数量，剩余预算再用 0/1 背包给部分种类各加一件。

陌生客只有触发“转化为熟客”分支时才记录恩惠；无效果和“记住商品再来白拿”分支不记录。

档案簿对应熟客行显示当前恩惠值。
档案簿筛选改为：全部 / 下层 / 上层 / 黑市 / 抵抗军 / 治安部；不再显示顾客性格，也不再有“已故”“瘾君子”等旧筛选。

### 6.7 好感度

- 熟客到店好感默认 +1，可在 Mod 设置调整（0–20）；
- 每次到店后的第一笔买入/卖出好感默认 +1，可在 Mod 设置调整（0–20）；
- 同一次到店的后续买卖不重复加；
- 不同到店分别计算，不按天封顶；
- 免费赠送把陌生客转成熟客时 +1，因为转换发生在交易好感结算之前；
- 好感上限 100；
- 旧 `favor_per_trade` 设置已删除；
- 名片转化仍使用初始好感 10、`trades = 1` 的特殊逻辑。


---

## 7. 替换刷新

### 7.1 触发时机

在 `PlayerStore.GetNextClient` 的 Prefix：

- 玩家按铃/遣散后，下一位顾客真正进店前；
- 只处理 `clientStack[0]` 中非 `rr_*` / 非 `dsfb_c_*` / 非 `DSFB_*`、未绑定熟客的客户；通常是原版普通 NPC；
- 已经是熟客、电话预约、邀请、补购、快递等 `rr_*` / `dsfb_c_*` / `DSFB_*` 客户不处理；
- 替换发生在设置立绘之前，玩家不会看到原版立绘闪一下。

### 7.2 固定 50%，先判定再建池

```text
先 roll 50%
  → 未命中：保留原顾客，不做任何候选筛选
  → 命中：才建立候选池
        → 候选为空 / 构建失败 / 任何异常：保留原顾客
        → 成功：替换成熟客
```

每个生客独立 50%，不是每天只 roll 一次。

### 7.3 目标限制

被替换的原版 NPC 原型必须属于：

- 该熟客职业的 `prototypes`（权重 3）；
- 该熟客职业的 `replacementPrototypes`（权重 1，可不在白名单）；
- 已揭示且为原版模板的副业模板（权重 2）；
- 已揭示且为原版模板的经历模板（权重 1）；
- 自定义副业/经历自己的 `replacementPrototypes`（副业权重 2，经历权重 1）。

职业/原版副业/原版经历条目必须通过 `CustomerRules.json` 白名单；`replacementPrototypes` 是显式配置，可包含特殊原型，但仍要求原型阵营与熟客阵营一致。

### 7.4 每熟客可替换原型表

替换集合 = 主业原型集合 + 副业模板集合 + 经历模板集合 + 职业 replacementPrototypes + 自定义副业/经历 replacementPrototypes。

每个熟客在内存里维护一份缓存：

```text
Dictionary<原型 id, 角色系数>
```

构建顺序：

```text
主业原型                    → 3
副业模板原型                → 2
经历模板原型                → 1
自定义副业 replacementPrototypes → 2
自定义经历 replacementPrototypes → 1
职业 replacementPrototypes   → 1
```

- 同一原型重复出现时保留第一次的系数；
- 原版副业/经历模板必须通过白名单；职业与自定义替换列表不走白名单；
- 所有条目都必须满足原型阵营等于熟客阵营；
- 已弃用按阵营共享的 `ReplacementOnlyByFaction`；
- `DSFB_*` 自定义工厂原型、`dsfb_c_*` 熟客实例和 `rr_*` 临时客户不会被替换；
- 表不写入存档。

缓存签名：

```text
faction | jobId | sideJobId | sideRevealed | experienceId | expRevealed
```

只有访问这张表时，才比较签名；任一字段变化就重建。新游戏/读档时清空缓存。

职业可在 `JobPrototypes.json` 写 `"inherits": "父职业id"`；父职业的 `prototypes` 和 `replacementPrototypes` 会先并入，再叠加本职业自己的列表。

### 7.5 候选筛选与权重

候选熟客必须：

- `trades >= 1`；
- 今天没有正常到店；
- 不在队列/不在场；
- 其可替换原型表包含当前生客原型。

候选阶段只查表，不再对当前生客做额外阵营或目标校验；阵营和条件已在原型表构建阶段过滤。

最终权重：

```text
w = (100 + favor) * 表中的角色系数
```

若筛选池为空，保留原顾客。

### 7.6 替换结果

无论命中哪种匹配，都是：

- 直接把原版 NPC 的熟客身份替换成该熟客；
- 覆盖 identifier、姓名、立绘、阵营，保留目标原本的行为；
- `visits` 增加；
- `lastVisitDay = today`；
- 不额外构建副业/经历客户。

替换不占主动刷新名额。

---

## 8. 电话与到店

### 8.1 电话解锁

- 好感 ≥ **30** 自动分配号码；
- 号码从 **900001** 起；
- 熟客销毁时号码退役为 `PhoneState.None`，保留在 `PhoneClientDict` 中占位，不会重新分配；
- 退役号码拨打时按无此号码处理。

### 8.2 DTMF 菜单

| 代码 | 功能 |
|---|---|
| `1` | 预约明天到店 |
| `2` | 邀请朋友到店（仅朋友） |
| `3` | 调查员服务（仅调查员副业） |
| `4` | 电话订货（有订货模板的副业） |
| `0` | 挂断 |

### 8.3 预约

- 设置 `summonedDay = 明天`；
- 次日电话预约先于主动刷新入队；
- 每天最多 **3** 位（`phone_bookings_per_day`）；
- DTMF 也检查这个上限；
- 不占每日熟客名额；
- 仍会按 6.4 的行为权重决定职业/副业/经历；
- 权重和为 0 时不能预约；
- 电话预约会设置 `lastVisitDay`。

档案簿里的“打电话”按钮已删除；电话统一走 DTMF。

### 8.4 调查员

按 `3`：

- 需要 `side.investigator`；
- 消耗 **300** 信用点；
- 证据等级 **-30**；
- 同一位调查员 **7 天**冷却。

### 8.5 通讯录电话订货附页

档案簿新增按副业分页的“电话订货”附页，列出：

- 货品名称；
- DTMF 代码；
- 数量/送货说明。

电话里不再逐个念商品，只提示查看附页。

当前可订货副业：

- **上层区医生**：商品码 1–6，数量 1–10；原价、无赃物、无加价、无批发折扣；
- **拾荒大师**：先按 `4`，再按商品码 `1–5`，再输入数量 `5–10`；原价、无赃物、无加价、无批发折扣；
- **神偷**：按 `4` → 两位货物码 `01–13` → 数量 `5–10`；没有分类码，也没有“多带几种”选项。
- **海德拉经销商**：商品码 1–2，数量 1–3；原价、无赃物、无加价、无批发折扣；两种货物均为满耐久；

拾荒大师商品：

| 代码 | 商品 |
|---|---|
| 4-01 | 电子元件 |
| 4-02 | 废金属 |
| 4-03 | 能量饮料 |
| 4-04 | 汽水 |
| 4-05 | 化学品（非管制） |

神偷货物（平铺两位码）：

| 代码 | 货物 |
|---|---|
| 4-01 | “永恒”焕活精华液 |
| 4-02 | “同步”神经活性香水 |
| 4-03 | “本源”费洛蒙香水 |
| 4-04 | 生肉（标准） |
| 4-05 | 贝氏优质香草冰淇淋 |
| 4-06 | 生肉（小） |
| 4-07 | 瓶装泉水 |
| 4-08 | 赛纳普斯注射器 |
| 4-09 | 纳洛通注射器 |
| 4-10 | 免疫宁注射器（真货） |
| 4-11 | 一次性涡轮增压器 |
| 4-12 | 刮刮乐彩票 |
| 4-13 | 化学用品（管制） |

### 8.6 上层区医生货物

独立订货菜单：

- 商品码 1–6；
- 数量 1–10；
- 商品 6 是“一袋‘蓝血’”；
- 原价，无赃物、无加价、无批发折扣；
- 次日由快递客户送到。

### 8.7 海德拉经销商货物

独立订货菜单：

- 商品码 1–2：海德拉净水器 / 高级滤芯；
- 数量 1–3；
- 满耐久；
- 原价，无赃物、无加价、无批发折扣；
- 次日由快递客户送到。

海德拉经销商货物：

| 代码 | 货物 |
|---|---|
| 4-01 | 海德拉净水器 |
| 4-02 | 高级滤芯 |

医院、海德拉、拾荒大师、神偷的订货都已接入电话；具体代码见通讯录附页。

### 8.8 电话订货送货者

电话订货由 `Courier.Build` 生成合成客户：

```text
identifier = rr_order_<profileId>|<sideJobId>|<itemId>|<quantity>|<seq>
```

它不是原版原型，也不是 `DSFB_*` 自定义工厂原型；名称、立绘、阵营复制自下单熟客，意图为 `SELL`，次日由未来客户队列入队。它不创建新档案，不参与替换。
到店对话已外置在 `DialogueLines.json` 的 `dialogue.courier.greeting`、`dialogue.courier.done`。

同一熟客的所有电话订货副业共享冷却：默认 **5 天**，可在 Mod 设置调整（0 表示不限制）。冷却从成功下单当天起算，记录在档案的 `lastOrderDay`；未到冷却结束时电话订货会直接拒绝并提示剩余天数。

---

## 9. 熟客购买杂物

每天主动刷新之后调用：

- 好感 ≥ **30**；
- 必须已成交过；
- 每天补购名额随机：**0 / 1 / 2 / 3**，权重 **1 : 4 : 4 : 1**；
- 不占每日熟客名额；
- 每位熟客同一天最多一次；
- 模板 50% / 50%：
  - `spacerFood`
  - `spacerAmenityVariety`
- 随机插入队列任意位置；
- 不属于职业/副业/经历到店；
- 不会选当天已安排的熟客。

---

## 10. 邀请做客

### 10.1 解锁与次数

- 好感 ≥ **80** 自动成为朋友；
- 只有朋友能被邀请；
- 不受“同一熟客每天只能正常到店一次”的限制；
- 同一位朋友每天最多邀请 **1 次**；
- 每天可以邀请多个不同朋友；
- 即使朋友今天已经在队列里/已经到过店，也可以邀请；
- 实际电话邀请排到**队尾**；
- 通讯录测试按钮仅在“启用测试功能”时显示，测试邀请排到**队首**；
- 测试模式下每位熟客的按钮组新增「做客」：直接构建邀请客户并插到队首，不检查朋友身份、邀请次数或队列规则；
- 邀请不设置 `lastVisitDay`，不影响当天正常到访记录。

### 10.2 到店行为

邀请客户是 `SELLNBUY`：

- 预算为 **0**；
- 带来 1–3 件零食/酒展示；
- 展示品是玩家-owned，带隐藏“享用”补正，玩家不能买；
- 玩家放食物/酒到柜台，自动加“分享”`-999%`；
- 朋友按正常交易流程买走；
- 买走的分享商品会**复制一件**留在柜台展示，原商品正常消失；
- 复制品不能再买回；
- 离店时所有展示品销毁；
- 销毁展示品和熟客带来的物品时，统计其中带 `ALCOHOL` 标签的物品总数（同种酒多件按实际数量计），按该数量生成等量空酒瓶（`wine_bottle`），放到柜台并归店主所有；当前熟客不会带走这些空瓶；
- 没有分享任何东西 → 离店扣 **5** 好感；
- 分享过 → 不扣好感；
- 对话顺序为“问候 → 分享 → 点歌”。

### 10.3 邀请点歌

- 第一次邀请做客时，从原版 14 首曲目中随机选定一首作为固定喜欢曲目，并立即记入档案簿；
- 之后每次邀请：50% 请求固定喜欢曲目（“老样子”），50% 从其他曲目随机选一首（仅限本次）；
- 点歌句只存在于邀请客户，普通主业/副业/经历/替换到店不会点歌；
- 磁带播放器播放出当前邀请客户想听的歌时：
  - 仅对当前正在接待的邀请客户生效；
  - 好感 +3，每次邀请只触发一次；
  - 显示固定反应对话；
- 损坏/腐蚀磁带（`trackNl` / `trackNd`）按同一首 `trackN` 计算；
- 离店时按“听到歌 + 分享物品”的状态选择告别语：两者都有、只有一件、两者都没有；
- 曲目表默认原版 `track1`–`track14`，代码保留 `SongCatalog.RegisterTrack` 扩展入口。

---

## 11. 与原版/其他模组的行为边界

替换刷新只排除：

- `rr_*` / `dsfb_c_*` / `DSFB_*` 客户；
- 已绑定熟客；
- `ActiveVisits` 已存在的客户。

因此，其他模组刷出的普通顾客，只要使用原版原型 id，也可能被替换成熟客。这属于当前设计接受的兼容行为。

需要知道的边界：

- `Arrival.Adopt` 会把 `StoreClient.identifier` 改成 `dsfb_c_*`；
- 因此其他模组如果按 `identifier` 判断“这是我的特殊顾客”，替换后会看到新的 id；
- 按原版意图、买卖标签、预算、行为字段触发的效果通常不受影响；
- 按 `identifier` 硬编码判断的效果可能失效；
- 自定义副业/经历只在各自 `replacementPrototypes` 明确列出时进入替换表；工厂原型 `DSFB_*` 本身不会被替换。

这不是替换逻辑要额外解决的问题，但写模组兼容说明时应按这个边界描述。

## 12. 默认参数

| 参数 | 默认值 |
|---|---:|
| 每日名额分母 `regulars_per_slot` | 5 |
| 潜力熟客概率 | 5% |
| 回访权重基数 | 100 |
| 行为权重（职业/副业/经历） | 2 : 2 : 1 |
| 副业揭示好感 | 40 |
| 经历揭示好感 | 60 |
| 朋友好感 | 80 |
| 电话解锁好感 | 30 |
| 替换刷新概率 | 50% |
| 替换角色系数 | 主业 3 / 副业 2 / 经历 1 / 职业替换 1 / 自定义副业替换 2 / 自定义经历替换 1 |
| 名片成本 | 5（0–999） |
| 到店好感 | 1（0–20） |
| 成交好感（每次到店首笔） | 1（0–20） |
| 测试功能 | 默认关闭 |
| 补购名额权重 | 0:1 / 1:4 / 2:4 / 3:1 |
| 电话预约上限 | 3 位/天 |
| 电话订货冷却 | 5 天（0–30，0 为关闭） |
| 邀请上限 | 同一位朋友 1 次/天 |

死亡、救援、姓名锁定、回访冷却、卖货类每日上限、主动补位 12 次尝试、主动补新面孔、测试快捷键、每日一次成交好感上限均已删除。

---

## 13. 数据文件与加载

Mod 身份：ID `deep_space_friend_book`，DLL `DeepSpaceFriendBook.dll`，文件夹 `Mods/DeepSpaceFriendBook`。ID、DLL、命名空间、物品 ID 均已与旧版 `RealRegulars` 分离。

| 文件 | 内容 | 加载 |
|---|---|---|
| `Mods/DeepSpaceFriendBook/JobPrototypes.json` | 职业、主业原型、可替换原型、继承、阵营 | 启动加载，改后重启 |
| `Mods/DeepSpaceFriendBook/PrototypeJobs.json` | 初次原型 → 可选职业 | 启动加载，改后重启 |
| `Mods/DeepSpaceFriendBook/CustomPrototypes.json` | 自定义副业/经历原型工厂、替换列表 | 启动加载，改后重启 |
| `Mods/DeepSpaceFriendBook/NamePools.json` | 内置文化姓名池 | 启动加载，改后重启 |
| `Localization/DialogueLines.json` | 通用对话 | 按目录 mtime 热更新 |
| `Localization/TraitLines.json` | 词条台词 | 按目录 mtime 热更新 |
| `Localization/UI.json` | 通用 UI、提示、弹出消息 | 按目录 mtime 热更新 |
| `Localization/Settings.json` | Mod 设置项 | 按目录 mtime 热更新 |
| `Localization/Items.json` | Mod 自己新增物品的名称/描述 | 按目录 mtime 热更新；原版物品直接读原版 `LocHelper`，不在此重复 |
| `Localization/Names.json` | 职业、副业、经历、称谓 | 按目录 mtime 热更新 |
| `Names.csv` | 自定义完整姓名池 | 按 mtime 热更新 |
| `CustomerRules.json` | 顾客规则开关 | 按 mtime 热更新 |

本地化格式统一为 JSON：

```json
{
  "version": 1,
  "entries": [
    { "id": "ui.example", "zh": "中文文本", "en": "English text" }
  ]
}
```

`id` 后第一个语言字段是当前语言缺失时的默认值；当前语言按游戏 Locale 自动选择。`Localization` 目录下所有 `*.json` 会合并加载，重复 `id` 不允许。`DialogueLines` 与 `TraitLines` 的多候选使用 `id#0`、`id#1` 后缀，程序按同一个 `id` 随机抽取。两者读取时保留完整文本，不拆分；`Lines.GetLines` / `TraitLines.GetLines` 返回“候选文本”数组。对话创建只有一个拆分点：`Dlg.Chain` 按 `\n`（以及 `|`）拆成连续对话段。`Lines.Get` 只用于通知、提示等平面文本，不应直接传给 `Dialogue.SetText` 创建多段对话。

`JobPrototypes.json` 职业字段：

```json
{
  "id": "staff_foreman",
  "nameZh": "职员（工头）",
  "faction": "FACTION_LOWER_LEVEL",
  "prototypes": ["foreman"],
  "replacementPrototypes": ["generic_water_buyer"],
  "inherits": ""
}
```

## 14. 姓名池

- 内置文化池从 `NamePools.json` 读取；
- 支持 `key`、`labelZh`、`labelEn`、`weight`、`western`、`surnames`、`femaleSurnames`、`male`、`female`、`givenFrom`；
- 每个文化可单独在 Mod 设置开启/关闭；
- 所有阵营使用同一套文化权重，不再有阵营偏置；
- 姓氏默认男女共用，只有提供 `femaleSurnames` 的文化才分性别；
- `Names.csv` 是独立自定义完整姓名池，支持热更新。

## 15. 销毁与电话

- 手动删除当前柜台熟客：标记 `pendingRemoval`，先清理队列/预约/电话，遣散后再注销档案；
- 枪杀：允许当前柜台立即注销；
- 两种入口共用 `RegularRemoval`：清理 `clientStack`、`chemicalFeedbackStack`、未来订货队列、预约和 `ActiveVisits`；
- 电话号退役后保留占位，不复用；
- 已绑定 `initialFaction`，无职业阵营时回退。

## 16. 测试功能

- 默认关闭；
- 开启后只在档案簿显示快速测试页和每行测试按钮；
- 测试快捷键 F2–F12 已删除；
- 测试提示默认屏蔽，仅供内部调试。

## 17. 快捷键

- `F11`：打开本 Mod 的设置窗口；输入框处于输入状态时不会触发。
