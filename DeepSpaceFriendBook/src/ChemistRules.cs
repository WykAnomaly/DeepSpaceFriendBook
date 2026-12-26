using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;

namespace DeepSpaceFriendBook;

/// <summary>
/// 化学爱好者：收购纯水，以及成分 100% 且不属于水/六种基础污染物的纯试剂。
/// 纯水沿用原版估值；纯试剂成交价按等体积纯水价值 × 外置倍数计算。
/// 当前游戏内纯水 40 信用点/升、基础水 20 信用点/升；纯水价值按 40/L 计算。
/// 外置列表：ChemistPrices.json。
/// </summary>
internal static class ChemistRules
{
	internal sealed class PriceRule
	{
		internal string LiquidId;

		internal double Multiplier;
	}

	private const long PartsPerLiter = 1000000L;

	private const double LegacyDefaultMultiplier = 2.0;

	private static readonly object Gate = new object();

	private static readonly HashSet<string> ExcludedLiquidIds = new HashSet<string>
	{
		"water",
		"heavy_metal",
		"microbe",
		"organic_waste",
		"mineral",
		"chemical_contaminant",
		"physical_contaminant"
	};

	// v2 语义：倍数是纯水价值的倍数；当前 10 × 40/L = 400/L。
	// 旧版 v1 沿用旧字段口径，Load 时会按旧基准换算，维持原价。
	private static readonly List<PriceRule> DefaultRules = new List<PriceRule>
	{
		new PriceRule { LiquidId = "acid", Multiplier = 10.0 },
		new PriceRule { LiquidId = "base", Multiplier = 10.0 },
		new PriceRule { LiquidId = "alcohol", Multiplier = 10.0 },
		new PriceRule { LiquidId = "reducing_agent", Multiplier = 10.0 }
	};

	private static readonly HashSet<StoreClient> ActiveClients = new HashSet<StoreClient>();

	private static List<PriceRule> _rules;

	private static double _pureWaterValuePerLiter;

	private static double _defaultMultiplier = LegacyDefaultMultiplier;

	private static bool _loaded;

	internal static void RegisterClient(StoreClient client)
	{
		if (client == null)
		{
			return;
		}
		lock (Gate)
		{
			ActiveClients.Add(client);
		}
		Action previous = client.OnDismiss;
		client.OnDismiss = delegate
		{
			try
			{
				lock (Gate)
				{
					ActiveClients.Remove(client);
				}
			}
			catch (Exception ex)
			{
				Log.Warn("化学爱好者离店清理失败：" + ex.Message);
			}
			if (previous != null)
			{
				previous();
			}
		};
	}

	internal static bool IsActiveClient(StoreClient client)
	{
		if (client == null)
		{
			return false;
		}
		lock (Gate)
		{
			return ActiveClients.Contains(client);
		}
	}

	internal static bool Accepts(GameItem item)
	{
		if (item == null || !item.IsTag("LIQUID_CONTAINER_TAG"))
		{
			return false;
		}
		if (IsPureWater(item))
		{
			return true;
		}
		int totalParts = WaterHelper.GetTotalVolume(item);
		return FindPureReagentId(item, totalParts) != null;
	}

	internal static bool TryGetPrice(GameItem item, out long price)
	{
		price = 0L;
		if (item == null || !item.IsTag("LIQUID_CONTAINER_TAG"))
		{
			return false;
		}
		int totalParts = WaterHelper.GetTotalVolume(item);
		string liquidId = FindPureReagentId(item, totalParts);
		if (liquidId == null)
		{
			return false;
		}
		EnsureLoaded();
		double multiplier = _defaultMultiplier;
		foreach (PriceRule rule in _rules)
		{
			if (string.Equals(rule.LiquidId, liquidId, StringComparison.Ordinal))
			{
				multiplier = rule.Multiplier;
				break;
			}
		}
		if (multiplier <= 0.0)
		{
			return false;
		}
		double liters = (double)totalParts / (double)PartsPerLiter;
		double value = _pureWaterValuePerLiter * liters * multiplier;
		long rounded = (long)Math.Round(value, MidpointRounding.AwayFromZero);
		price = Math.Max(1L, rounded);
		return true;
	}

	private static bool IsPureWater(GameItem item)
	{
		return item != null && item.IsTag("LIQUID_CONTAINER_TAG") && WaterHelper.GetWaterPurity(item) >= WaterFeatureHelper.PURE_WATER_PURITY;
	}

	internal static GameItem CreatePharmaStock(string identifier)
	{
		if (string.IsNullOrEmpty(identifier))
		{
			return null;
		}
		GameItem item = DirectoryMaster.Item(identifier, isOwned: false);
		if (item == null)
		{
			return null;
		}
		// 90% 到 98.99%：稳定落在药用级，不越过实验室纯级阈值。
		ChemFinisherRecipe.SetCompositionByPurity(item, 90, 99, identifier);
		ChemicalProductHelper.GradeProduct(item);
		return item;
	}

	/// <summary>返回容器中唯一的纯液体 id；要求该液体占总体积 100%，且不在水/六种基础污染物中。</summary>
	private static string FindPureReagentId(GameItem item, int totalParts)
	{
		if (item == null || !item.IsTag("LIQUID_CONTAINER_TAG") || totalParts <= 0)
		{
			return null;
		}
		string found = null;
		foreach (Liquid liquid in Liquid.Liquids)
		{
			int amount = item.ReadTagInt(liquid.currentPart);
			if (amount <= 0)
			{
				continue;
			}
			if (amount != totalParts || found != null)
			{
				return null;
			}
			found = liquid.identifier;
		}
		if (found == null || ExcludedLiquidIds.Contains(found))
		{
			return null;
		}
		return found;
	}

	/// <summary>
	/// 当前游戏内纯水 40 信用点/升、基础水 20 信用点/升。
	/// 纯试剂定价使用纯水单价，直接取 40/L；不再在旧的基础水价 40 上叠加纯水 +100% 条件（那会得到 80/L）。
	/// 纯试剂原版按含水量会被标成沟渠水（-90%），该条件在 PatchChemistPrice 中临时停用。
	/// </summary>
	private static double DerivePureWaterValuePerLiter()
	{
		return 40.0;
	}

	private static void EnsureLoaded()
	{
		if (_loaded)
		{
			return;
		}
		lock (Gate)
		{
			if (_loaded)
			{
				return;
			}
			_rules = new List<PriceRule>(DefaultRules);
			_pureWaterValuePerLiter = DerivePureWaterValuePerLiter();
			_defaultMultiplier = LegacyDefaultMultiplier;
			try
			{
				string path = Path.Combine(Const.ModFolder, "ChemistPrices.json");
				if (!File.Exists(path))
				{
					Log.Warn("找不到化学爱好者价格表，使用默认值：" + path);
				}
				else
				{
					Load(path);
				}
			}
			catch (Exception ex)
			{
				Log.Warn("读取化学爱好者价格表失败，使用默认值：" + ex.Message);
			}
			_loaded = true;
		}
	}

	private static void Load(string path)
	{
		JObject root = JObject.Parse(File.ReadAllText(path));
		JToken versionToken = root["version"];
		int version = (versionToken != null) ? versionToken.Value<int>() : 1;

		double oldBasePricePerLiter = WaterFeatureHelper.GetWaterPrice((int)PartsPerLiter);
		if (oldBasePricePerLiter <= 0.0)
		{
			oldBasePricePerLiter = WaterFeatureHelper.BASE_WATER_PRICE_PER_LITER;
		}
		if (version < 2)
		{
			JToken legacyPerLiter = root["pureWaterPricePerLiter"];
			if (legacyPerLiter != null)
			{
				double value = legacyPerLiter.Value<double>();
				if (value > 0.0)
				{
					oldBasePricePerLiter = value;
				}
			}
		}
		else
		{
			JToken perLiter = root["pureWaterPricePerLiter"];
			if (perLiter != null)
			{
				double value = perLiter.Value<double>();
				if (value > 0.0)
				{
					_pureWaterValuePerLiter = value;
				}
			}
		}
		JToken defaultMultiplierToken = root["defaultMultiplier"];
		if (defaultMultiplierToken != null)
		{
			double value = defaultMultiplierToken.Value<double>();
			if (value > 0.0)
			{
				_defaultMultiplier = value;
			}
		}
		JArray array = root["liquids"] as JArray;
		if (array == null)
		{
			Log.Warn("化学爱好者价格表缺少 liquids：" + path);
			return;
		}
		List<PriceRule> rules = new List<PriceRule>();
		foreach (JToken token in array)
		{
			if (!(token is JObject obj))
			{
				continue;
			}
			string id = obj.Value<string>("id") ?? "";
			if (string.IsNullOrEmpty(id) || !Liquid.LiquidDict.ContainsKey(id))
			{
				Log.Warn("化学爱好者价格表跳过无效液体 id：" + id);
				continue;
			}
			double multiplier = obj.Value<double?>("multiplier") ?? (version < 2 ? LegacyDefaultMultiplier : _defaultMultiplier);
			if (version < 2)
			{
				// 旧版按旧价格字段/旧基准计算；换算到当前纯水价值后保持旧版价格。
				multiplier *= oldBasePricePerLiter / _pureWaterValuePerLiter;
			}
			if (multiplier <= 0.0)
			{
				Log.Warn("化学爱好者价格表跳过非正倍数：" + id);
				continue;
			}
			rules.Add(new PriceRule { LiquidId = id, Multiplier = multiplier });
		}
		if (rules.Count > 0)
		{
			_rules = rules;
		}
		Log.Msg("化学爱好者价格表已加载：" + _rules.Count + " 种液体，纯水价值 " + _pureWaterValuePerLiter + "/L，默认倍数 " + _defaultMultiplier + ((version < 2) ? "（旧版 v1 倍数已按旧基准换算）" : ""));
	}
}
