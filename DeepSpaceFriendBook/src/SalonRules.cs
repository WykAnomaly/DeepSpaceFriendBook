using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;

namespace DeepSpaceFriendBook;

internal sealed class SalonItemSelector
{
	internal string[] ItemIds;

	internal string[] TagsAll;

	internal string[] TagsAny;

	internal string Sprite;

	internal int MinCalories;

	internal double MinPurity;

	internal string GenuineCategory;

	internal string GenuineCondition;

	internal bool Matches(GameItem item)
	{
		if (item == null)
		{
			return false;
		}
		if (ItemIds != null && ItemIds.Length > 0 && !Contains(ItemIds, item.identifier))
		{
			return false;
		}
		if (TagsAll != null)
		{
			foreach (string tag in TagsAll)
			{
				if (!item.IsTag(tag))
				{
					return false;
				}
			}
		}
		if (TagsAny != null && TagsAny.Length > 0)
		{
			bool found = false;
			foreach (string tag in TagsAny)
			{
				if (item.IsTag(tag))
				{
					found = true;
					break;
				}
			}
			if (!found)
			{
				return false;
			}
		}
		if (!string.IsNullOrEmpty(Sprite) && !string.Equals(item.spritePath, Sprite, StringComparison.Ordinal))
		{
			return false;
		}
		if (MinCalories > 0 && SalonRules.GetCalories(item) < MinCalories)
		{
			return false;
		}
		if (MinPurity > 0.0 && SalonRules.GetEffectivePurity(item) < MinPurity)
		{
			return false;
		}
		if (!string.IsNullOrEmpty(GenuineCategory) && !SalonRules.IsGenuine(item, GenuineCategory, GenuineCondition))
		{
			return false;
		}
		return true;
	}

	private static bool Contains(string[] values, string value)
	{
		foreach (string candidate in values)
		{
			if (string.Equals(candidate, value, StringComparison.Ordinal))
			{
				return true;
			}
		}
		return false;
	}
}

internal sealed class SalonTopicDef
{
	internal string Id;

	internal string NameKey;

	internal string HintKey;

	internal string PreKey;

	internal string PostKey;

	internal string[] InitiatorFactions = Array.Empty<string>();

	internal string[] InitiatorJobs = Array.Empty<string>();

	internal string[] InitiatorSideJobs = Array.Empty<string>();

	internal SalonItemSelector[] ItemRequirements = Array.Empty<SalonItemSelector>();

	internal bool CanInitiate(Profile guest)
	{
		if (guest == null)
		{
			return false;
		}
		if (InitiatorFactions.Length == 0 && InitiatorJobs.Length == 0 && InitiatorSideJobs.Length == 0)
		{
			return true;
		}
		return Contains(InitiatorFactions, guest.faction) || Contains(InitiatorJobs, guest.jobId) || Contains(InitiatorSideJobs, guest.sideJobId);
	}

	internal bool MatchesItem(GameItem item)
	{
		if (item == null)
		{
			return false;
		}
		foreach (SalonItemSelector requirement in ItemRequirements)
		{
			if (requirement != null && requirement.Matches(item))
			{
				return true;
			}
		}
		return false;
	}

	private static bool Contains(string[] values, string value)
	{
		if (values == null || string.IsNullOrEmpty(value))
		{
			return false;
		}
		foreach (string candidate in values)
		{
			if (string.Equals(candidate, value, StringComparison.Ordinal))
			{
				return true;
			}
		}
		return false;
	}
}

internal sealed class SalonMenuEvaluation
{
	internal List<GameItem> Items = new List<GameItem>();

	internal List<Profile> Guests = new List<Profile>();

	internal int Total;

	internal int Food;

	internal int Drink;

	internal List<Profile> Unmet = new List<Profile>();

	internal HashSet<string> FoodSatisfied = new HashSet<string>(StringComparer.Ordinal);

	internal HashSet<string> DrinkSatisfied = new HashSet<string>(StringComparer.Ordinal);

	internal int PreferencePoints;

	internal bool HasEnoughGuests
	{
		get
		{
			return Guests.Count >= SalonRules.MinimumGuestCount;
		}
	}

	internal bool MeetsCounts
	{
		get
		{
			int count = Guests.Count;
			return count >= SalonRules.MinimumGuestCount && Total >= count * 2 && Food >= count && Drink >= count;
		}
	}

	internal string UnmetNames()
	{
		List<string> names = new List<string>();
		foreach (Profile profile in Unmet)
		{
			if (profile != null && !string.IsNullOrEmpty(profile.displayName))
			{
				names.Add(profile.displayName);
			}
		}
		return string.Join("、", names);
	}
}

/// <summary>仓库沙龙的餐食分类、宾客偏好和话题物品条件。</summary>
internal static class SalonRules
{
	internal const int MinimumGuestCount = 2;

	private static readonly List<SalonTopicDef> TopicList = new List<SalonTopicDef>();

	private static bool _loaded;

	internal static IReadOnlyList<SalonTopicDef> Topics
	{
		get
		{
			EnsureLoaded();
			return TopicList;
		}
	}

	internal static bool IsFood(GameItem item)
	{
		if (item == null)
		{
			return false;
		}
		return item.IsTag("FOOD");
	}

	internal static bool IsAlcohol(GameItem item)
	{
		return item != null && (item.IsTag("ALCOHOL") || item.IsTag("ALCOHOL_TAG"));
	}

	internal static bool IsLuxury(GameItem item)
	{
		return item != null && item.IsTag("LUXURY_ITEM");
	}

	internal static bool IsSnack(GameItem item)
	{
		return item != null && (item.IsTag("SNACK") || item.IsTag("SNACK_TAG") || item.IsTag("TREAT"));
	}

	// 水量按容器内全部液体的总量计算，不要求其中“水”的毫升数达到 750。
	// 基础水、优质水、纯水都算饮品；水等级不得低于基础水。
	internal static bool IsEnoughWater(GameItem item)
	{
		try
		{
			return item != null && item.IsTag("LIQUID_CONTAINER_TAG") && WaterHelper.GetCurrentCapacityML(item) >= 750 && WaterHelper.GetWaterPurity(item) >= WaterFeatureHelper.BASE_WATER_PURITY;
		}
		catch
		{
			return false;
		}
	}

	// 上层区饮品偏好使用：优质水及以上（仍按总量 ≥750mL 判定）。
	internal static bool IsHighQualityWater(GameItem item)
	{
		try
		{
			return item != null && item.IsTag("LIQUID_CONTAINER_TAG") && WaterHelper.GetCurrentCapacityML(item) >= 750 && WaterHelper.GetWaterPurity(item) >= WaterFeatureHelper.HIGH_QUALITY_WATER_PURITY;
		}
		catch
		{
			return false;
		}
	}

	internal static bool IsDrink(GameItem item)
	{
		if (item == null)
		{
			return false;
		}
		return IsAlcohol(item) || item.IsTag("BREVAGE") || item.IsTag("BEVERAGE") || IsEnoughWater(item);
	}

	internal static bool IsMeal(GameItem item)
	{
		return IsFood(item) || IsDrink(item);
	}

	internal static int GetCalories(GameItem item)
	{
		try
		{
			if (item != null && item.IsTag("CALORIE_VALUE_TAG"))
			{
				return item.GetTagReadonly("CALORIE_VALUE_TAG").GetInt();
			}
		}
		catch
		{
		}
		return 0;
	}

	/// <summary>
	/// 话题纯度判定：化学产品的数值标签与真实纯度特征取较高值。
	/// 有些物品只设置了 CATEGORY_CHEMICAL_PURITY 真实条件而没有数值标签，不能因此被判成 0%。
	/// </summary>
	internal static double GetEffectivePurity(GameItem item)
	{
		if (item == null)
		{
			return 0.0;
		}
		double purity = 0.0;
		try
		{
			purity = ChemicalProductHelper.GetPurity(item);
		}
		catch
		{
		}
		try
		{
			ItemFeature feature = item.FindItemFeatureByCategory("CATEGORY_CHEMICAL_PURITY");
			ItemCondition condition = feature?.realCondition;
			double gradePurity = GetGradePurity(condition?.identifier);
			if (gradePurity > purity)
			{
				purity = gradePurity;
			}
		}
		catch
		{
		}
		return purity;
	}

	private static double GetGradePurity(string identifier)
	{
		switch (identifier)
		{
		case "lab_pure":
			return 99.0;
		case "pharma_grade":
			return 90.0;
		case "near_pharma":
			return 80.0;
		case "street_standard":
			return 60.0;
		case "cut_product":
			return 45.0;
		case "junk_grade":
			return 30.0;
		default:
			return 0.0;
		}
	}

	internal static bool IsGenuine(GameItem item, string category, string condition)
	{
		try
		{
			if (item == null || string.IsNullOrEmpty(category))
			{
				return false;
			}
			ItemFeature feature = item.FindItemFeatureByCategory(category);
			if (feature == null || feature.realCondition == null)
			{
				return false;
			}
			if (string.IsNullOrEmpty(condition))
			{
				return true;
			}
			return string.Equals(feature.realCondition.identifier, condition, StringComparison.Ordinal);
		}
		catch
		{
			return false;
		}
	}

	internal static bool IsFoodPreferenceMet(Profile guest, GameItem item)
	{
		if (guest == null || item == null || !IsFood(item))
		{
			return false;
		}
		switch (guest.faction)
		{
		case "FACTION_LOWER_LEVEL":
			return GetCalories(item) >= 400;
		case "FACTION_UPPER_LEVEL":
			return IsLuxury(item);
		case "FACTION_REVOLUTION":
			return IsSnack(item);
		default:
			return true;
		}
	}

	internal static bool IsDrinkPreferenceMet(Profile guest, GameItem item)
	{
		if (guest == null || item == null || !IsDrink(item))
		{
			return false;
		}
		switch (guest.faction)
		{
		case "FACTION_UPPER_LEVEL":
			return IsHighQualityWater(item) || IsLuxury(item);
		case "FACTION_REVOLUTION":
		case "FACTION_BLACK_MARKET":
			return IsAlcohol(item);
		default:
			return true;
		}
	}

	internal static SalonMenuEvaluation EvaluateMenu(IEnumerable<Profile> guests, IEnumerable<GameItem> tableItems)
	{
		SalonMenuEvaluation evaluation = new SalonMenuEvaluation();
		if (guests != null)
		{
			foreach (Profile guest in guests)
			{
				if (guest != null)
				{
					evaluation.Guests.Add(guest);
				}
			}
		}
		if (tableItems != null)
		{
			foreach (GameItem item in tableItems)
			{
				if (item == null || !GeneralHelper.IsItemOwned(item) || !IsMeal(item))
				{
					continue;
				}
				evaluation.Items.Add(item);
				evaluation.Total++;
				if (IsFood(item))
				{
					evaluation.Food++;
				}
				if (IsDrink(item))
				{
					evaluation.Drink++;
				}
			}
		}
		foreach (Profile guest in evaluation.Guests)
		{
			bool foodOk = false;
			bool drinkOk = false;
			foreach (GameItem item in evaluation.Items)
			{
				if (!foodOk && IsFoodPreferenceMet(guest, item))
				{
					foodOk = true;
				}
				if (!drinkOk && IsDrinkPreferenceMet(guest, item))
				{
					drinkOk = true;
				}
				if (foodOk && drinkOk)
				{
					break;
				}
			}
			if (foodOk)
			{
				evaluation.FoodSatisfied.Add(guest.id ?? "");
				evaluation.PreferencePoints++;
			}
			if (drinkOk)
			{
				evaluation.DrinkSatisfied.Add(guest.id ?? "");
				evaluation.PreferencePoints++;
			}
			if (!foodOk || !drinkOk)
			{
				evaluation.Unmet.Add(guest);
			}
		}
		return evaluation;
	}

	internal static void EnsureLoaded()
	{
		if (_loaded)
		{
			return;
		}
		_loaded = true;
		try
		{
			string path = Path.Combine(Const.ModFolder, "SalonTopics.json");
			if (!File.Exists(path))
			{
				Log.Warn("缺少 SalonTopics.json：沙龙话题不会加载。");
				return;
			}
			JObject root = JObject.Parse(File.ReadAllText(path));
			JArray topics = root["topics"] as JArray;
			if (topics == null)
			{
				Log.Warn("SalonTopics.json 缺少 topics 数组。");
				return;
			}
			foreach (JToken token in topics)
			{
				if (!(token is JObject obj))
				{
					continue;
				}
				string id = obj.Value<string>("id") ?? "";
				if (string.IsNullOrEmpty(id))
				{
					continue;
				}
				JObject initiator = obj["initiator"] as JObject ?? obj["guestAny"] as JObject;
				SalonTopicDef def = new SalonTopicDef
				{
					Id = id,
					NameKey = obj.Value<string>("nameKey") ?? ("salon.topic." + id + ".name"),
					HintKey = obj.Value<string>("hintKey") ?? ("salon.topic." + id + ".hint"),
					PreKey = obj.Value<string>("preKey") ?? ("salon.topic." + id + ".pre"),
					PostKey = obj.Value<string>("postKey") ?? ("salon.topic." + id + ".post"),
					InitiatorFactions = ReadStringArray(initiator?["factions"]),
					InitiatorJobs = ReadStringArray(initiator?["jobs"]),
					InitiatorSideJobs = ReadStringArray(initiator?["sideJobs"])
				};
				List<SalonItemSelector> requirements = new List<SalonItemSelector>();
				JArray items = obj["items"] as JArray;
				if (items != null)
				{
					foreach (JToken itemToken in items)
					{
						if (!(itemToken is JObject itemObj))
						{
							continue;
						}
						SalonItemSelector selector = new SalonItemSelector
						{
							ItemIds = ReadStringArray(itemObj["itemIds"]),
							TagsAll = ReadStringArray(itemObj["tagsAll"]),
							TagsAny = ReadStringArray(itemObj["tagsAny"]),
							Sprite = itemObj.Value<string>("sprite") ?? "",
							MinCalories = itemObj.Value<int?>("minCalories") ?? 0,
							MinPurity = itemObj.Value<double?>("minPurity") ?? 0.0,
							GenuineCategory = itemObj.Value<string>("genuineCategory") ?? "",
							GenuineCondition = itemObj.Value<string>("genuineCondition") ?? ""
						};
						requirements.Add(selector);
					}
				}
				def.ItemRequirements = requirements.ToArray();
				TopicList.Add(def);
			}
			SalonDialogueLibrary.EnsureLoaded(TopicList);
			Log.Msg("沙龙话题已加载：" + TopicList.Count + " 个（" + path + "）");
		}
		catch (Exception ex)
		{
			Log.Warn("读取 SalonTopics.json 失败：" + ex.Message);
		}
	}

	private static string[] ReadStringArray(JToken token)
	{
		if (token is JArray array)
		{
			List<string> list = new List<string>();
			foreach (JToken item in array)
			{
				string value = item?.Value<string>();
				if (!string.IsNullOrEmpty(value))
				{
					list.Add(value);
				}
			}
			return list.ToArray();
		}
		string single = token?.Value<string>();
		if (!string.IsNullOrEmpty(single))
		{
			return new string[1] { single };
		}
		return Array.Empty<string>();
	}
}
