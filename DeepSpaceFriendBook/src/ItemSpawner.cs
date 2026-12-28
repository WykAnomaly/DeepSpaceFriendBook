using System;
using System.Collections.Generic;
using System.Linq;

namespace DeepSpaceFriendBook;

/// <summary>一次物品生成请求的可选覆盖参数；0 / 空表示沿用桥接层该 id 的预设。</summary>
public class ItemSpawnOptions
{
	public string Variant;
	public int StampAmount;
	public string DurabilityMode;
	public int Durability;
	public int Fill;
	public int Purity;
	public string Condition;
	public int Charge;
}

/// <summary>
/// 模组侧统一物品生成桥接层。外部表只写 id（可带 variant / 覆盖属性），
/// 这里按 id 提供默认成品形态并映射到原版工厂；未登记的 id 回落原版 ItemSpawner。
/// </summary>
internal static class ItemSpawner
{
	private sealed class Preset
	{
		internal Func<ItemSpawnOptions, GameItem> Factory;
		internal string DurabilityMode;
		internal int Durability;
		internal int Fill;
		internal int Purity;
		internal string Condition;
	}

	private static readonly Dictionary<string, Preset> Presets = BuildPresets();

	private static Dictionary<string, Preset> BuildPresets()
	{
		Dictionary<string, Preset> presets = new Dictionary<string, Preset>(StringComparer.Ordinal);
		// 原版 DirectoryMaster 只给空容器；外部表写这些容器 id 时默认给装满的原版满盒。
		Add(presets, "water_test_container", (ItemSpawnOptions _) => PreBuiltItemHelper.FullWaterTestStripBox());
		Add(presets, "water_tablet_container", (ItemSpawnOptions _) => PreBuiltItemHelper.FullWaterPurificationTabletBox());
		Add(presets, "nutrient_tablet_container", (ItemSpawnOptions _) => PreBuiltItemHelper.FullNutrientTabletBox());
		Add(presets, "nutrifruit_seed_packet", (ItemSpawnOptions _) => PreBuiltItemHelper.FullNutrifruitSeedPacket());
		Add(presets, "beerCase", (ItemSpawnOptions _) => PreBuiltItemHelper.FullBeer());
		// 物资箱：原版裸箱是空容器，统一走预装战利品箱工厂。
		Add(presets, "sec_box", (ItemSpawnOptions _) => PreBuiltItemHelper.LootCrateSecurity());
		Add(presets, "med_box", (ItemSpawnOptions _) => PreBuiltItemHelper.LootCrateMedical());
		Add(presets, "eng_box", (ItemSpawnOptions _) => PreBuiltItemHelper.LootCrateEngineering());
		Add(presets, "service_box", (ItemSpawnOptions _) => PreBuiltItemHelper.LootCrateService());
		Add(presets, "evidence_box", (ItemSpawnOptions _) => PreBuiltItemHelper.LootCrateEvidence());
		// 耐久类默认满耐久，集中在这里。
		Add(presets, "water_filter", null, durabilityMode: "max");
		Add(presets, "water_filter_adv", null, durabilityMode: "max");
		Add(presets, "kotton_fabric", null, durabilityMode: "max");
		Add(presets, "portable_water_purifier", null, durabilityMode: "max");
		// 同 id 不同真假/状态：默认值与显式变体。
		Add(presets, "packet_red_cigarette", (ItemSpawnOptions _) => PreBuiltItemHelper.GenuineCigarette());
		AddVariant(presets, "packet_red_cigarette", "fake", (ItemSpawnOptions _) => PreBuiltItemHelper.FakeCigarette());
		AddVariant(presets, "packet_red_cigarette", "counterfeit", (ItemSpawnOptions _) => PreBuiltItemHelper.CounterfeitCigarette());
		AddVariant(presets, "packet_red_cigarette", "fake_counterfeit", (ItemSpawnOptions _) => PreBuiltItemHelper.FakeCounterfeitCigarette());
		AddVariant(presets, "packet_red_cigarette", "fake_story", (ItemSpawnOptions _) => PreBuiltItemHelper.FakeCigaretteStory());
		Add(presets, "large_purple_injector", (ItemSpawnOptions _) => PreBuiltItemHelper.CreateRealGenuineInjector());
		AddVariant(presets, "large_purple_injector", "expired", (ItemSpawnOptions _) => PreBuiltItemHelper.CreateRealExpiredInjector());
		AddVariant(presets, "large_purple_injector", "counterfeit", (ItemSpawnOptions _) => PreBuiltItemHelper.CreateRealCounterfeitInjector());
		AddVariant(presets, "large_purple_injector", "unusable", (ItemSpawnOptions _) => PreBuiltItemHelper.CreateRealUnusableInjector());
		AddVariant(presets, "large_purple_injector", "random", (ItemSpawnOptions _) => PreBuiltItemHelper.CreateRandomInjector());
		// 已完成葡萄酒（随机配方）难以用数据字段表达，作为变体工厂直通原版。
		AddVariant(presets, "wine_bottle", "finished", (ItemSpawnOptions _) => WineHelper.CreateFinishedWineForDebug(RNG.GetRandomInt(4, 5)));
		// 配给券：stampAmount 有值时写真券，否则与原版默认一致；另提供真假变体。
		Add(presets, "food_stamp", (ItemSpawnOptions options) => (options != null && options.StampAmount > 0) ? PreBuiltItemHelper.CreateRealStamp(options.StampAmount) : global::ItemSpawner.Spawn("food_stamp"));
		AddVariant(presets, "food_stamp", "real", (ItemSpawnOptions options) => (options != null && options.StampAmount > 0) ? PreBuiltItemHelper.CreateRealStamp(options.StampAmount) : PreBuiltItemHelper.CreateRealStamp());
		AddVariant(presets, "food_stamp", "fake", (ItemSpawnOptions _) => PreBuiltItemHelper.CreateFakeStamp());
		AddVariant(presets, "food_stamp", "random", (ItemSpawnOptions _) => PreBuiltItemHelper.CreateRandomStamp());
		// 电池：charge 有值时按原版 PreBuiltItemHelper 写入电量，否则原版默认。
		Add(presets, "energy_credit", (ItemSpawnOptions options) => (options != null && options.Charge > 0) ? PreBuiltItemHelper.EnergyCredit(options.Charge) : global::ItemSpawner.Spawn("energy_credit"));
		Add(presets, "energy_credit_ext", (ItemSpawnOptions options) => (options != null && options.Charge > 0) ? PreBuiltItemHelper.EnergyCreditExt(options.Charge) : global::ItemSpawner.Spawn("energy_credit_ext"));
		Add(presets, "energy_credit_dis", (ItemSpawnOptions options) => (options != null && options.Charge > 0) ? PreBuiltItemHelper.BatteryDisposable(options.Charge) : global::ItemSpawner.Spawn("energy_credit_dis"));
		// 随机模组 / 节点：统一走原版 random_* 预置工厂。
		Add(presets, "random_performance_module", (ItemSpawnOptions _) => PreBuiltItemHelper.RandomPerformanceModule());
		Add(presets, "random_efficiency_module", (ItemSpawnOptions _) => PreBuiltItemHelper.RandomEfficiencyModule());
		Add(presets, "random_quality_module", (ItemSpawnOptions _) => PreBuiltItemHelper.RandomQualityModule());
		Add(presets, "random_overclock_module", (ItemSpawnOptions _) => PreBuiltItemHelper.RandomOverclockModule());
		Add(presets, "random_eco_module", (ItemSpawnOptions _) => PreBuiltItemHelper.RandomEcoModule());
		Add(presets, "random_fineness_module", (ItemSpawnOptions _) => PreBuiltItemHelper.RandomFinenessModule());
		Add(presets, "random_node", (ItemSpawnOptions _) => PreBuiltItemHelper.RandomNode());
		return presets;
	}

	private static void Add(Dictionary<string, Preset> presets, string id, Func<ItemSpawnOptions, GameItem> factory, string durabilityMode = null, int durability = 0, int fill = 0, int purity = 0, string condition = null)
	{
		presets[id] = new Preset
		{
			Factory = factory,
			DurabilityMode = durabilityMode,
			Durability = durability,
			Fill = fill,
			Purity = purity,
			Condition = condition
		};
	}

	private static void AddVariant(Dictionary<string, Preset> presets, string id, string variant, Func<ItemSpawnOptions, GameItem> factory, string durabilityMode = null, int durability = 0, int fill = 0, int purity = 0, string condition = null)
	{
		presets[id + "#" + variant] = new Preset
		{
			Factory = factory,
			DurabilityMode = durabilityMode,
			Durability = durability,
			Fill = fill,
			Purity = purity,
			Condition = condition
		};
	}

	private static Preset FindPreset(string id, string variant)
	{
		if (!string.IsNullOrEmpty(variant))
		{
			if (Presets.TryGetValue(id + "#" + variant, out Preset variantPreset))
			{
				return variantPreset;
			}
			Log.Once("preset_variant_missing_" + id + "#" + variant, "物品预设缺少变体，回退基础预设/原版：" + id + "#" + variant);
		}
		return Presets.TryGetValue(id, out Preset preset) ? preset : null;
	}

	internal static GameItem Spawn(string id, bool owned, ItemSpawnOptions options = null)
	{
		if (string.IsNullOrEmpty(id))
		{
			return null;
		}
		Preset preset = FindPreset(id, options?.Variant);
		GameItem item;
		try
		{
			item = (preset?.Factory != null) ? preset.Factory(options ?? new ItemSpawnOptions()) : global::ItemSpawner.Spawn(id);
		}
		catch (Exception ex)
		{
			Log.Warn("物品生成失败：" + id + " / " + ex.Message);
			return null;
		}
		if (item == null)
		{
			return null;
		}
		try
		{
			GeneralHelper.SetItemOwned(item, owned);
			ApplyOptions(item, preset, options);
		}
		catch (Exception ex)
		{
			Log.Warn("物品初始化失败：" + id + " / " + ex.Message);
		}
		return item;
	}

	internal static GameItem SpawnFromTable(string tableId, bool owned, ItemSpawnOptions options = null)
	{
		if (string.IsNullOrEmpty(tableId))
		{
			return null;
		}
		string id;
		try
		{
			id = TableMaster.Roll(tableId);
		}
		catch (Exception ex)
		{
			Log.Warn("物品表抽取失败：" + tableId + " / " + ex.Message);
			return null;
		}
		if (string.IsNullOrEmpty(id))
		{
			return null;
		}
		return Spawn(id, owned, options);
	}

	private static void ApplyOptions(GameItem item, Preset preset, ItemSpawnOptions options)
	{
		string durabilityMode = options?.DurabilityMode;
		if (string.IsNullOrEmpty(durabilityMode))
		{
			durabilityMode = preset?.DurabilityMode;
		}
		int durability = ((options != null && options.Durability > 0) ? options.Durability : (preset?.Durability ?? 0));
		if (item.IsTag(DurabilityHelper.DURABILITY_TAG) && (string.Equals(durabilityMode, "max", StringComparison.OrdinalIgnoreCase) || durability > 0))
		{
			int target = string.Equals(durabilityMode, "max", StringComparison.OrdinalIgnoreCase) ? DurabilityHelper.GetMaxDurability(item) : durability;
			DurabilityHelper.SetCurrentDurability(item, target);
		}
		int fill = ((options != null && options.Fill > 0) ? options.Fill : (preset?.Fill ?? 0));
		if (fill > 0 && item.IsTag("LIQUID_CONTAINER_TAG"))
		{
			int purity = ((options != null && options.Purity > 0) ? options.Purity : ((preset != null && preset.Purity > 0) ? preset.Purity : 9800));
			WaterHelper.AddWater(item, 0, fill, useRange: true, purity, purity);
		}
		string condition = options?.Condition;
		if (string.IsNullOrEmpty(condition))
		{
			condition = preset?.Condition;
		}
		if (!string.IsNullOrEmpty(condition) && ItemConditionList.conditionLookup.ContainsKey("CATEGORY_CHEMICAL_PURITY"))
		{
			ItemCondition found = ItemConditionList.conditionLookup["CATEGORY_CHEMICAL_PURITY"].FirstOrDefault((ItemCondition c) => c.identifier == condition);
			if (found != null)
			{
				ChemicalProductHelper.SetPurityFeature(item, found);
			}
		}
	}
}
