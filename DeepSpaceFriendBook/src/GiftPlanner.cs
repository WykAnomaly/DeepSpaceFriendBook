using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace DeepSpaceFriendBook;

internal sealed class GiftItemSpec
{
	internal string Id;
	internal int Value;
	internal int StampAmount;
	internal string DurabilityMode;
	internal int Durability;
	internal int Fill;
	internal int Purity;
	internal string Condition;
}

internal sealed class GiftPick
{
	internal GiftItemSpec Spec;
	internal int Count;
}

internal sealed class GiftPlan
{
	internal int Target;
	internal List<GiftPick> Picks = new List<GiftPick>();
}

/// <summary>
/// 回礼规划：职业/副业/经历礼物列表取并集，按价值做 0/1 背包。
/// 职业礼物池支持 inherits，继承父职业的列表和上限。
/// </summary>
internal static class GiftPlanner
{
	private sealed class PoolEntry
	{
		internal int MaxValue;
		internal string Inherits;
		internal List<GiftItemSpec> Gifts = new List<GiftItemSpec>();
		internal List<GiftItemSpec> ReturnGifts = new List<GiftItemSpec>();
	}

	private sealed class ResolvedPool
	{
		internal int MaxValue;
		internal List<GiftItemSpec> Gifts = new List<GiftItemSpec>();
		internal List<GiftItemSpec> ReturnGifts = new List<GiftItemSpec>();
	}

	private static readonly Dictionary<string, int> ValueCache = new Dictionary<string, int>(StringComparer.Ordinal);

	private static bool _loaded;

	private static DateTime _stamp = DateTime.MinValue;

	private static int _defaultMaxValue = 200;

	private static List<GiftItemSpec> _defaultGifts = new List<GiftItemSpec>();

	private static readonly Dictionary<string, PoolEntry> Jobs = new Dictionary<string, PoolEntry>(StringComparer.Ordinal);
	private static readonly Dictionary<string, PoolEntry> SideJobs = new Dictionary<string, PoolEntry>(StringComparer.Ordinal);
	private static readonly Dictionary<string, PoolEntry> Experiences = new Dictionary<string, PoolEntry>(StringComparer.Ordinal);

	/// <summary>沙龙礼物使用的完整候选并集：职业/阵营继承、副业、经历。</summary>
	internal static List<GiftItemSpec> SalonCandidates(Profile profile)
	{
		List<GiftItemSpec> result = new List<GiftItemSpec>();
		if (profile == null)
		{
			return result;
		}
		EnsureLoaded();
		ResolvedPool job = ResolveJob(profile.jobId ?? "", new HashSet<string>(StringComparer.Ordinal));
		HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
		AddUnique(result, seen, (job.Gifts.Count > 0) ? job.Gifts : _defaultGifts);
		AddUnique(result, seen, ResolveList(SideJobs, profile.sideJobId ?? "", new HashSet<string>(StringComparer.Ordinal)));
		AddUnique(result, seen, ResolveList(Experiences, profile.experienceId ?? "", new HashSet<string>(StringComparer.Ordinal)));
		return result;
	}

	internal static GiftPlan Plan(Profile profile, int gracePoints)
	{
		if (profile == null)
		{
			return null;
		}
		EnsureLoaded();
		ResolvedPool job = ResolveJob(profile.jobId ?? "", new HashSet<string>(StringComparer.Ordinal));
		int cap = ((job.MaxValue > 0) ? job.MaxValue : _defaultMaxValue);
		int target = Math.Min(Math.Max(0, gracePoints), Math.Max(0, cap));
		if (target <= 0)
		{
			return null;
		}
		List<GiftItemSpec> candidates = new List<GiftItemSpec>();
		HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
		AddUnique(candidates, seen, (job.Gifts.Count > 0) ? job.Gifts : _defaultGifts);
		AddUnique(candidates, seen, job.ReturnGifts);
		AddUnique(candidates, seen, ResolveList(SideJobs, profile.sideJobId ?? "", new HashSet<string>(StringComparer.Ordinal)));
		AddUnique(candidates, seen, ResolveList(Experiences, profile.experienceId ?? "", new HashSet<string>(StringComparer.Ordinal)));
		List<GiftItemSpec> valued = new List<GiftItemSpec>();
		foreach (GiftItemSpec spec in candidates)
		{
			if (spec == null || string.IsNullOrEmpty(spec.Id))
			{
				continue;
			}
			int value = ResolveValue(spec);
			if (value <= 0 || value > target)
			{
				continue;
			}
			GiftItemSpec copy = new GiftItemSpec
			{
				Id = spec.Id,
				Value = value,
				StampAmount = spec.StampAmount,
				DurabilityMode = spec.DurabilityMode,
				Durability = spec.Durability,
				Fill = spec.Fill,
				Purity = spec.Purity,
				Condition = spec.Condition
			};
			valued.Add(copy);
		}
		if (valued.Count == 0)
		{
			return null;
		}
		int minValue = valued.Min((GiftItemSpec s) => s.Value);
		if (target < minValue)
		{
			return null;
		}
		int sum = 0;
		foreach (GiftItemSpec spec2 in valued)
		{
			sum += spec2.Value;
		}
		GiftPlan plan = new GiftPlan { Target = target };
		if (target < sum)
		{
			PlanSubset(valued, target, plan);
		}
		else
		{
			PlanAll(valued, sum, target, plan);
		}
		return (plan.Picks.Count > 0) ? plan : null;
	}

	private static ResolvedPool ResolveJob(string id, HashSet<string> seen)
	{
		ResolvedPool result = new ResolvedPool();
		if (string.IsNullOrEmpty(id) || !seen.Add(id))
		{
			return result;
		}
		Jobs.TryGetValue(id, out var entry);
		string parent = (entry != null) ? entry.Inherits : null;
		if (string.IsNullOrEmpty(parent))
		{
			parent = DeepSpaceFriendBook.Jobs.Inherits(id);
		}
		HashSet<string> giftIds = new HashSet<string>(StringComparer.Ordinal);
		HashSet<string> returnGiftIds = new HashSet<string>(StringComparer.Ordinal);
		if (!string.IsNullOrEmpty(parent))
		{
			ResolvedPool parentPool = ResolveJob(parent, seen);
			result.MaxValue = parentPool.MaxValue;
			AddUnique(result.Gifts, giftIds, parentPool.Gifts);
			AddUnique(result.ReturnGifts, returnGiftIds, parentPool.ReturnGifts);
		}
		if (entry != null)
		{
			if (entry.MaxValue > 0)
			{
				result.MaxValue = entry.MaxValue;
			}
			AddUnique(result.Gifts, giftIds, entry.Gifts);
			AddUnique(result.ReturnGifts, returnGiftIds, entry.ReturnGifts);
		}
		return result;
	}

	private static List<GiftItemSpec> ResolveList(Dictionary<string, PoolEntry> source, string id, HashSet<string> seen)
	{
		List<GiftItemSpec> result = new List<GiftItemSpec>();
		if (string.IsNullOrEmpty(id) || !seen.Add(id) || !source.TryGetValue(id, out var entry))
		{
			return result;
		}
		HashSet<string> giftIds = new HashSet<string>(StringComparer.Ordinal);
		if (!string.IsNullOrEmpty(entry.Inherits))
		{
			AddUnique(result, giftIds, ResolveList(source, entry.Inherits, seen));
		}
		AddUnique(result, giftIds, entry.Gifts);
		return result;
	}

	private static void PlanSubset(List<GiftItemSpec> specs, int target, GiftPlan plan)
	{
		int n = specs.Count;
		int[,] dp = new int[n + 1, target + 1];
		bool[,] take = new bool[n + 1, target + 1];
		for (int i = 0; i <= n; i++)
		{
			for (int w = 0; w <= target; w++)
			{
				dp[i, w] = -1000000;
			}
		}
		dp[0, 0] = 0;
		for (int i = 1; i <= n; i++)
		{
			int value = specs[i - 1].Value;
			for (int w = 0; w <= target; w++)
			{
				dp[i, w] = dp[i - 1, w];
				if (w >= value && dp[i - 1, w - value] >= 0)
				{
					int candidate = dp[i - 1, w - value] + 1;
					if (candidate > dp[i, w])
					{
						dp[i, w] = candidate;
						take[i, w] = true;
					}
				}
			}
		}
		int bestCount = 0;
		int bestWeight = 0;
		for (int w = 0; w <= target; w++)
		{
			if (dp[n, w] > bestCount || (dp[n, w] == bestCount && w > bestWeight && dp[n, w] >= 0))
			{
				bestCount = dp[n, w];
				bestWeight = w;
			}
		}
		if (bestCount <= 0)
		{
			return;
		}
		bool[] selected = new bool[n];
		int weight = bestWeight;
		for (int i = n; i >= 1; i--)
		{
			if (take[i, weight])
			{
				selected[i - 1] = true;
				weight -= specs[i - 1].Value;
			}
		}
		for (int j = 0; j < n; j++)
		{
			if (selected[j])
			{
				plan.Picks.Add(new GiftPick { Spec = specs[j], Count = 1 });
			}
		}
	}

	private static void PlanAll(List<GiftItemSpec> specs, int sum, int target, GiftPlan plan)
	{
		int baseCount = target / sum;
		if (baseCount <= 0)
		{
			PlanSubset(specs, target, plan);
			return;
		}
		int remaining = target - baseCount * sum;
		for (int i = 0; i < specs.Count; i++)
		{
			plan.Picks.Add(new GiftPick { Spec = specs[i], Count = baseCount });
		}
		if (remaining <= 0)
		{
			return;
		}
		int n = specs.Count;
		int[,] dp = new int[n + 1, remaining + 1];
		bool[,] take = new bool[n + 1, remaining + 1];
		for (int i = 0; i <= n; i++)
		{
			for (int w = 0; w <= remaining; w++)
			{
				dp[i, w] = -1;
			}
		}
		dp[0, 0] = 0;
		for (int i = 1; i <= n; i++)
		{
			int value = specs[i - 1].Value;
			for (int w = 0; w <= remaining; w++)
			{
				dp[i, w] = dp[i - 1, w];
				if (w >= value && dp[i - 1, w - value] >= 0)
				{
					int candidate = dp[i - 1, w - value] + value;
					if (candidate > dp[i, w])
					{
						dp[i, w] = candidate;
						take[i, w] = true;
					}
				}
			}
		}
		int bestWeight = 0;
		for (int w = 0; w <= remaining; w++)
		{
			if (dp[n, w] >= 0)
			{
				bestWeight = w;
			}
		}
		bool[] extra = new bool[n];
		int weight2 = bestWeight;
		for (int i = n; i >= 1; i--)
		{
			if (take[i, weight2])
			{
				extra[i - 1] = true;
				weight2 -= specs[i - 1].Value;
			}
		}
		for (int j = 0; j < n; j++)
		{
			if (extra[j])
			{
				plan.Picks[j].Count++;
			}
		}
	}

	private static void AddUnique(List<GiftItemSpec> target, HashSet<string> seen, List<GiftItemSpec> source)
	{
		if (source == null)
		{
			return;
		}
		foreach (GiftItemSpec spec in source)
		{
			string key = (spec != null && spec.StampAmount > 0) ? (spec.Id + "#stamp" + spec.StampAmount) : ((spec != null) ? spec.Id : null);
			if (spec != null && !string.IsNullOrEmpty(spec.Id) && seen.Add(key))
			{
				target.Add(spec);
			}
		}
	}

	private static int ResolveValue(GiftItemSpec spec)
	{
		if (spec.Value > 0)
		{
			return spec.Value;
		}
		if (spec.StampAmount > 0)
		{
			return (int)Math.Max(0.0, Math.Floor(spec.StampAmount * 0.75));
		}
		int cached;
		if (ValueCache.TryGetValue(spec.Id, out cached))
		{
			return cached;
		}
		int value = 0;
		try
		{
			GameItem item = DirectoryMaster.Item(spec.Id, isOwned: false);
			if (item != null)
			{
				value = (int)Math.Max(0L, item.unitValue);
				try
				{
					item.Destroy();
				}
				catch
				{
				}
			}
		}
		catch (Exception ex)
		{
			if (Settings.Debug)
			{
				Log.Warn("回礼估价失败：" + spec.Id + " / " + ex.Message);
			}
		}
		ValueCache[spec.Id] = value;
		return value;
	}

	internal static GameItem Create(GiftItemSpec spec)
	{
		if (spec == null || string.IsNullOrEmpty(spec.Id))
		{
			return null;
		}
		GameItem item = null;
		try
		{
			if (spec.StampAmount > 0 && string.Equals(spec.Id, "food_stamp", StringComparison.Ordinal))
			{
				item = PreBuiltItemHelper.CreateRealStamp(spec.StampAmount);
				if (item != null)
				{
					GeneralHelper.SetItemOwned(item, false);
				}
			}
			else
			{
				item = DirectoryMaster.Item(spec.Id, isOwned: false);
			}
		}
		catch (Exception ex)
		{
			if (Settings.Debug)
			{
				Log.Warn("回礼物品生成失败：" + spec.Id + " / " + ex.Message);
			}
			return null;
		}
		if (item == null)
		{
			return null;
		}
		try
		{
			if (string.Equals(spec.DurabilityMode, "max", StringComparison.OrdinalIgnoreCase) || spec.Id == "portable_water_purifier")
			{
				DurabilityHelper.SetCurrentDurability(item, DurabilityHelper.GetMaxDurability(item));
			}
			else if (spec.Durability > 0)
			{
				DurabilityHelper.SetCurrentDurability(item, spec.Durability);
			}
			if (spec.Fill > 0 && item.IsTag("LIQUID_CONTAINER_TAG"))
			{
				int purity = ((spec.Purity > 0) ? spec.Purity : 9800);
				WaterHelper.AddWater(item, 0, spec.Fill, useRange: true, purity, purity);
			}
			if (!string.IsNullOrEmpty(spec.Condition) && ItemConditionList.conditionLookup.ContainsKey("CATEGORY_CHEMICAL_PURITY"))
			{
				ItemCondition condition = ItemConditionList.conditionLookup["CATEGORY_CHEMICAL_PURITY"].FirstOrDefault((ItemCondition c) => c.identifier == spec.Condition);
				if (condition != null)
				{
					ChemicalProductHelper.SetPurityFeature(item, condition);
				}
			}
		}
		catch (Exception ex)
		{
			if (Settings.Debug)
			{
				Log.Warn("回礼物品初始化失败：" + spec.Id + " / " + ex.Message);
			}
		}
		return item;
	}

	private static void EnsureLoaded()
	{
		string path = FilePath();
		DateTime stamp = DateTime.MinValue;
		try
		{
			if (System.IO.File.Exists(path))
			{
				stamp = System.IO.File.GetLastWriteTimeUtc(path);
			}
		}
		catch
		{
		}
		if (_loaded && stamp == _stamp)
		{
			return;
		}
		_loaded = true;
		_stamp = stamp;
		Jobs.Clear();
		SideJobs.Clear();
		Experiences.Clear();
		_defaultGifts = new List<GiftItemSpec>();
		_defaultMaxValue = 200;
		ValueCache.Clear();
		try
		{
			if (!System.IO.File.Exists(path))
			{
				Log.Warn("找不到回礼配置：" + path);
				return;
			}
			JObject root = JObject.Parse(System.IO.File.ReadAllText(path));
			JObject defaults = root["defaults"] as JObject;
			if (defaults != null)
			{
				_defaultMaxValue = (defaults.Value<int?>("maxValue") ?? 200);
				_defaultGifts = ReadSpecs(defaults["gifts"]);
			}
			LoadPools(root["jobs"] as JObject, Jobs);
			LoadPools(root["sideJobs"] as JObject, SideJobs);
			LoadPools(root["experiences"] as JObject, Experiences);
			Log.Msg("回礼配置已加载：" + Jobs.Count + " 个职业");
		}
		catch (Exception ex)
		{
			Log.Error("读取回礼配置失败", ex);
		}
	}

	private static void LoadPools(JObject root, Dictionary<string, PoolEntry> target)
	{
		if (root == null)
		{
			return;
		}
		foreach (JProperty property in root.Properties())
		{
			target[property.Name] = ReadPool(property.Value);
		}
	}

	private static PoolEntry ReadPool(JToken token)
	{
		PoolEntry pool = new PoolEntry();
		if (token is JArray array)
		{
			pool.Gifts = ReadSpecs(array);
			return pool;
		}
		JObject obj = token as JObject;
		if (obj == null)
		{
			return pool;
		}
		pool.MaxValue = (obj.Value<int?>("maxValue") ?? 0);
		pool.Inherits = obj.Value<string>("inherits");
		pool.Gifts = ReadSpecs(obj["gifts"]);
		pool.ReturnGifts = ReadSpecs(obj["returnGifts"]);
		return pool;
	}

	private static List<GiftItemSpec> ReadSpecs(JToken token)
	{
		List<GiftItemSpec> list = new List<GiftItemSpec>();
		if (!(token is JArray array))
		{
			return list;
		}
		foreach (JToken item in array)
		{
			GiftItemSpec spec = null;
			if (item.Type == JTokenType.String)
			{
				spec = new GiftItemSpec { Id = item.Value<string>() };
			}
			else if (item is JObject obj)
			{
				spec = new GiftItemSpec
				{
					Id = obj.Value<string>("id"),
					Value = (obj.Value<int?>("value") ?? 0),
					StampAmount = (obj.Value<int?>("stampAmount") ?? 0),
					Fill = (obj.Value<int?>("fill") ?? 0),
					Purity = (obj.Value<int?>("purity") ?? 0),
					Condition = obj.Value<string>("condition")
				};
				JToken durability = obj["durability"];
				if (durability != null)
				{
					if (durability.Type == JTokenType.String)
					{
						spec.DurabilityMode = durability.Value<string>();
					}
					else
					{
						spec.Durability = (durability.Value<int?>() ?? 0);
					}
				}
			}
			if (spec != null && !string.IsNullOrEmpty(spec.Id))
			{
				list.Add(spec);
			}
		}
		return list;
	}

	private static string FilePath()
	{
		return System.IO.Path.Combine(Const.ModFolder, "GiftPools.json");
	}}
