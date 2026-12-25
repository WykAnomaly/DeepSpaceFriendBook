using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;

namespace DeepSpaceFriendBook;

/// <summary>
/// 化学爱好者：只收购纯水/纯酸/纯碱/纯酒精/纯还原剂；成交价按等体积纯水价值 × 外置倍数计算。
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

	private static readonly object Gate = new object();

	// 水保留原版估值；其余四种按纯水基准 40/L 的 10 倍覆盖，即 400/L。
	private static readonly List<PriceRule> DefaultRules = new List<PriceRule>
	{
		new PriceRule { LiquidId = "acid", Multiplier = 10.0 },
		new PriceRule { LiquidId = "base", Multiplier = 10.0 },
		new PriceRule { LiquidId = "alcohol", Multiplier = 10.0 },
		new PriceRule { LiquidId = "reducing_agent", Multiplier = 10.0 }
	};

	private static readonly HashSet<StoreClient> ActiveClients = new HashSet<StoreClient>();

	private static List<PriceRule> _rules;

	private static double _pureWaterValuePerLiter = WaterFeatureHelper.BASE_WATER_PRICE_PER_LITER;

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
		if (IsPureWater(item))
		{
			return true;
		}
		return FindRule(item) != null;
	}

	internal static bool TryGetPrice(GameItem item, out long price)
	{
		price = 0L;
		PriceRule rule = FindRule(item);
		if (rule == null)
		{
			return false;
		}
		int totalParts = WaterHelper.GetTotalVolume(item);
		if (totalParts <= 0)
		{
			return false;
		}
		double liters = (double)totalParts / (double)PartsPerLiter;
		double value = _pureWaterValuePerLiter * liters * rule.Multiplier;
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

	private static PriceRule FindRule(GameItem item)
	{
		if (item == null || !item.IsTag("LIQUID_CONTAINER_TAG"))
		{
			return null;
		}
		EnsureLoaded();
		int totalParts = WaterHelper.GetTotalVolume(item);
		if (totalParts <= 0)
		{
			return null;
		}
		foreach (PriceRule rule in _rules)
		{
			if (IsPureNonWater(item, totalParts, rule.LiquidId))
			{
				return rule;
			}
		}
		return null;
	}

	private static bool IsPureNonWater(GameItem item, int totalParts, string liquidId)
	{
		if (liquidId == "water")
		{
			return false;
		}
		string partTag = Liquid.GetCurrentPartFromId(liquidId);
		if (string.IsNullOrEmpty(partTag))
		{
			return false;
		}
		int amount = item.ReadTagInt(partTag);
		return amount > 0 && amount == totalParts;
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
			_pureWaterValuePerLiter = WaterFeatureHelper.BASE_WATER_PRICE_PER_LITER;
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
		JToken perLiter = root["pureWaterPricePerLiter"];
		if (perLiter != null)
		{
			double value = perLiter.Value<double>();
			if (value > 0.0)
			{
				_pureWaterValuePerLiter = value;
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
			double multiplier = obj.Value<double?>("multiplier") ?? 2.0;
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
		Log.Msg("化学爱好者价格表已加载：" + rules.Count + " 种液体，纯水基准 " + _pureWaterValuePerLiter + "/L");
	}
}
