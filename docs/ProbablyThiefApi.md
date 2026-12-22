# 深空友人帐：夜间外出 API（v1）

供 **深空当铺：可能是偷盗**（`probably_thief`）等子模组使用。

## 依赖

```xml
<Prerequisites>
  <Mod>deep_space_friend_book</Mod>
</Prerequisites>
```

子模组引用 `DeepSpaceFriendBook.dll`，只使用 `DeepSpaceFriendBook.DSFBApi` 和公开 DTO，不访问 `Profile`、`Registry`、`ActiveVisits` 等内部类型。

## 主模组负责

- 特质定义、生成、等级、经验、存档
- 交易相关特质效果与档案簿第一开左页汇总
- 档案第 3 页
- 夜间邀请、地点池、赴约、爽约、冷却
- 统一本地化
- 外出特质效果/零元购不实现

## 子模组负责

- 外出特质行为、经验增加
- 零元购地点、行动、警戒、事件
- 战利品表和本地化文本（通过主模组 L10n 注册）

## 事件

```csharp
DSFBApi.NightOutingArrived   // 到达指定地点：ProfileView, NightLocationView
DSFBApi.NightOutingArrivedAll // 到达指定地点（整批）：locationId, List<ProfileView>
DSFBApi.NightOutingCompleted // 离开地点返回店里：NightOutingResult；先于回店好感结算触发
DSFBApi.NightOutingMissed    // 次日爽约：ProfileView, locationId
DSFBApi.OutingPerfumeChanged // 本次外出生效的香水发生变化：无参数，重新调用 GetActiveOutingPerfume()
```

外出特质的经验增加必须由子模组在 `NightOutingCompleted` 中自行判断并调用，主模组不会自动加经验。交易相关特质没有地点条件，主模组不会给它们加经验。

```csharp
DSFBApi.NightOutingCompleted += result =>
{
    if (result.LocationId != "dumping_ground") return;
    foreach (var profile in result.Profiles)
    {
        foreach (var trait in profile.NightTraits)
        {
            if (Array.IndexOf(trait.Locations, result.LocationId) >= 0)
                DSFBApi.TryAddNightTraitExperience(profile.Id, trait.Source, 1);
        }
    }
};
```

## 主要接口

```csharp
ProfileView GetProfile(string profileId);
List<ProfileView> GetProfiles();

List<NightTraitView> GetNightTraits(string profileId);
bool TryAddNightTraitExperience(string profileId, NightTraitSource source, int amount);
bool TrySetNightTrait(string profileId, NightTraitSource source, string traitId, int level);
void RegisterNightTrait(NightTraitRegistration registration);

List<NightLocationView> GetNightLocations();
NightInviteView GetNightInvitation(string profileId);
OutingPerfumeView GetActiveOutingPerfume();
bool TryReserveNightOuting(string profileId, string locationId, out string error);
bool CancelNightOuting(string profileId);

void RegisterLocalization(string id, string zh, string en);
string Localize(string id);
```

`ProfileView.Favor` 为兼容旧子模组的 `int` 快照（向下取整）；精确值（可含小数）读取 `ProfileView.FavorValue`。

本次外出生效的香水通过下面的 DTO 读取；没有则返回 `null`。`Influence` 为 1 表示神经活性香水，为 2 表示费洛蒙香水。该状态只在本次外出期间有效，回店后清空；外出途中切换香水会立即更新，并触发 `OutingPerfumeChanged`。

```csharp
public sealed class OutingPerfumeView
{
    public int Influence;
    public float FavorGainMultiplier;
}
```

## 特质来源

```csharp
public enum NightTraitSource
{
    Job,
    SideJob,
    Experience
}
```

每个来源最多一个特质，总共 3 个。第 1 槽可来自通用、阵营或职业专属池；通用池当前为空。第 1 槽换职业重抽的代码已保留但默认关闭；当前换职业保留原词条，空槽不会因换职业解锁。`ProfileView.NightTraits` 只返回已生成的特质。

## 当前内置特质 ID

拾荒：

- `night.cautious`
- `night.quick`
- `night.scrap_gold`
- `night.scrapper_machine`
- `night.scav_master_side`
- `night.module_hunter`
- `night.junk_cash`

黑市/零元购：

- `night.shadow_hand`
- `night.great_thief`
- `night.fixer`
- `night.habitual`
- `night.music_lover`
- `night.master_thief`

交易相关（主模组实现，无地点条件；每份都生效，同一 id 的多份也相加，百分比加算不连乘）：

- `night.good_impression`
- `night.hospitality`
- `night.salesmanship`
- `night.loyal_customer`
- `night.evidence_cleaner`
- `night.connections_lower`
- `night.connections_upper`
- `night.connections_black_market`
- `night.connections_security`
- `night.connections_revolution`

黑市特质的地点条件使用约定 ID `zero_dollar_mall`；子模组应把零元购地点注册为该 ID，或通过 `RegisterNightTrait` 覆盖定义。

义贼副业不产生独立特质 ID，而是从黑市职业特质池中抽一个。

## 地点池

- 每天最多 3 条预约，不分地点
- 每个地点一个逻辑池，预约时加入
- 取消立即移出池
- 到达地点时冻结本次随行熟客快照并发布到达事件；离开地点回店时结算该池全部熟客的好感、刷新特质并清空该池
- 回店好感结算发生在 `NightOutingCompleted` 之后、`NightFavorGained` 之前
- 晚间结算时仍留在池中的熟客才算爽约，好感 -5
- 同一晚多次外出时，其他地点的池子仍可继续赴约

## 特质经验

- 1 → 2：3 点
- 2 → 3：7 点
- 升级后进度清零
- 满级不再累计，页面显示 `7/7`
- 主模组只提供 `TryAddNightTraitExperience`；子模组负责判断哪些特质应加经验

