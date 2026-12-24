using System;
using System.Collections.Generic;

namespace DeepSpaceFriendBook;

internal static class Settings
{
	private static ConfigEntry<int> _arrivalChance;


	private static ConfigEntry<int> _regularsPerSlot;



	private static ConfigEntry<int> _phoneBookingsPerDay;

	private static ConfigEntry<int> _orderCooldownDays;

	private static ConfigEntry<int> _favorPerVisit;

	private static ConfigEntry<int> _favorPerTrade;

	private static ConfigEntry<float> _graceConversionRate;

	private static ConfigEntry<int> _sideJobChance;


	private static ConfigEntry<int> _experienceChance;

	private static ConfigEntry<int> _luxuryCount;

	private static ConfigEntry<int> _celebrityBonus;

	private static ConfigEntry<int> _breederComplexityBonus;

	private static ConfigEntry<int> _replacementChance;

	private static ConfigEntry<int> _replacementDailyLimit;

	private static ConfigEntry<bool> _thiefModules;

	private static ConfigEntry<bool> _modNamePool;

	private static ConfigEntry<bool> _customNamePool;


	private static ConfigEntry<bool> _allowDuplicateNames;

	private static ConfigEntry<bool> _femaleOnly;

	private static ConfigEntry<bool> _maleOnly;

	private static ConfigEntry<bool> _debug;

	private static ConfigEntry<bool> _testMode;

	private static ConfigEntry<string> _commissionDetail;

	private static ConfigEntry<bool> _offstoreBubbleAnchor;

	private static ConfigEntry<int> _cardUseCost;

	private static ConfigEntry<int> _nightFavorAttend;

	private static ConfigEntry<int> _nightFavorMiss;

	private static readonly HashSet<string> CustomerRuleKeys = new HashSet<string>(StringComparer.Ordinal);

	private static readonly Dictionary<string, ConfigEntry<bool>> _cultureEnabled = new Dictionary<string, ConfigEntry<bool>>(StringComparer.Ordinal);

	internal static int ArrivalChance
	{
		get
		{
			if (_arrivalChance == null)
			{
				return Const.ArrivalChanceNormal;
			}
			return _arrivalChance.Value;
		}
	}

	internal static int RegularsPerSlot
	{
		get
		{
			int num = ((_regularsPerSlot != null) ? _regularsPerSlot.Value : 5);
			return Math.Max(1, Math.Min(20, num));
		}
	}

	internal static int PhoneBookingsPerDay
	{
		get
		{
			if (_phoneBookingsPerDay == null)
			{
				return 3;
			}
			return _phoneBookingsPerDay.Value;
		}
	}

	internal static int OrderCooldownDays
	{
		get
		{
			int num = ((_orderCooldownDays != null) ? _orderCooldownDays.Value : 5);
			return Math.Max(0, Math.Min(30, num));
		}
	}

	internal static int FavorPerVisit
	{
		get
		{
			int num = ((_favorPerVisit != null) ? _favorPerVisit.Value : 1);
			return Math.Max(0, Math.Min(20, num));
		}
	}

	internal static int FavorPerTrade
	{
		get
		{
			int num = ((_favorPerTrade != null) ? _favorPerTrade.Value : 1);
			return Math.Max(0, Math.Min(20, num));
		}
	}

	internal static float GraceConversionRate
	{
		get
		{
			float num = ((_graceConversionRate != null) ? _graceConversionRate.Value : 0.8f);
			return Math.Max(0f, Math.Min(1f, num));
		}
	}

	/// <summary>已揭示副业时，一次到店走副业而不是主业的基础概率。</summary>
	internal static int SideJobChance
	{
		get
		{
			if (_sideJobChance == null)
			{
				return 30;
			}
			return _sideJobChance.Value;
		}
	}

	/// <summary>好感 ≥30 后，每天额外跑来买日用品的基础概率。</summary>
	internal static bool ThiefIncludeModules
	{
		get
		{
			if (_thiefModules != null)
			{
				return _thiefModules.Value;
			}
			return false;
		}
	}

	internal static int ReplacementChance
	{
		get
		{
			if (_replacementChance != null)
			{
				return _replacementChance.Value;
			}
			return 50;
		}
	}

	internal static int ReplacementDailyLimit
	{
		get
		{
			int num = ((_replacementDailyLimit != null) ? _replacementDailyLimit.Value : 10);
			return Math.Max(0, Math.Min(99, num));
		}
	}

	internal static int BreederComplexityBonus
	{
		get
		{
			if (_breederComplexityBonus != null)
			{
				return _breederComplexityBonus.Value;
			}
			return 5;
		}
	}

	internal static int CelebrityBonus
	{
		get
		{
			if (_celebrityBonus != null)
				{
					return _celebrityBonus.Value;
				}
				return 1;
			}
		}

	internal static int LuxuryGoodsCount
	{
		get
		{
			if (_luxuryCount == null)
			{
				return 4;
			}
			return _luxuryCount.Value;
		}
	}

	internal static int ExperienceChance
	{
		get
		{
			if (_experienceChance == null)
			{
				return 25;
			}
			return _experienceChance.Value;
		}
	}

	internal static bool ModNamePool
	{
		get
		{
			if (_modNamePool != null)
			{
				return _modNamePool.Value;
			}
			return true;
		}
	}

	internal static bool CustomNamePool
	{
		get
		{
			if (_customNamePool != null)
			{
				return _customNamePool.Value;
			}
			return false;
		}
	}


	internal static bool AllowDuplicateNames
	{
		get
		{
			if (_allowDuplicateNames != null)
			{
				return _allowDuplicateNames.Value;
			}
			return false;
		}
	}

	internal static bool ForceFemale
	{
		get
		{
			if (_femaleOnly != null)
			{
				return _femaleOnly.Value;
			}
			return false;
		}
	}

	internal static bool ForceMale
	{
		get
		{
			if (!ForceFemale && _maleOnly != null)
			{
				return _maleOnly.Value;
			}
			return false;
		}
	}

	internal static bool CultureEnabled(string key)
	{
		if (!string.IsNullOrEmpty(key) && _cultureEnabled.TryGetValue(key, out var entry) && entry != null)
		{
			return entry.Value;
		}
		return true;
	}

	internal static bool HasEnabledCulture()
	{
		foreach (KeyValuePair<string, ConfigEntry<bool>> item in _cultureEnabled)
		{
			if (item.Value != null && item.Value.Value)
			{
				return true;
			}
		}
		return _cultureEnabled.Count == 0;
	}

	internal static int CardUseCost
	{
		get
		{
			return (_cardUseCost != null) ? Math.Max(0, _cardUseCost.Value) : 5;
		}
	}

	internal static bool Debug
	{
		get
		{
			if (_debug != null)
			{
				return _debug.Value;
			}
			return false;
		}
	}

	internal static bool TestMode
	{
		get
		{
			if (_testMode != null)
			{
				return _testMode.Value;
			}
			return false;
		}
	}

	internal static bool CommissionDetailDetailed
	{
		get
		{
			if (_commissionDetail == null)
			{
				return false;
			}
			return string.Equals(_commissionDetail.Value, L10n.T("settings.commission_detail.detailed"), StringComparison.Ordinal);
		}
	}

	internal static bool OffstoreBubbleAnchor
	{
		get
		{
			if (_offstoreBubbleAnchor != null)
			{
				return _offstoreBubbleAnchor.Value;
			}
			return true;
		}
	}

	internal static int NightFavorAttend
	{
		get
		{
			return _nightFavorAttend != null ? Math.Max(0, Math.Min(20, _nightFavorAttend.Value)) : 1;
		}
	}

	internal static int NightFavorMiss
	{
		get
		{
			return _nightFavorMiss != null ? Math.Max(0, Math.Min(20, _nightFavorMiss.Value)) : 5;
		}
	}

	internal static void RegisterCustomerRules()
	{
		try
		{
			RegularRules.EnsureReady();
			ModConfig config = ModConfig.For(Const.ModId);
			foreach (KeyValuePair<string, string> item in RegularRules.Catalog())
			{
				string id = item.Key;
				if (string.IsNullOrEmpty(id))
				{
					continue;
				}
				string key = "customer_rule_" + id;
				if (!CustomerRuleKeys.Add(key))
				{
					continue;
				}
				bool defaultValue = RegularRules.IsAllowed(id);
				string label = item.Value;
				ConfigEntry<bool> entry = config.Define(key, defaultValue, L10n.T("settings.section.rules"), () => (label == id) ? id : (label + " (" + id + ")"), () => L10n.T("settings.rules.desc"));
				if (entry.Value != defaultValue)
				{
					entry.Set(defaultValue);
				}
				entry.OnChanged += delegate(bool allowed)
				{
					RegularRules.SetAllowed(id, allowed);
				};
			}
		}
		catch (Exception ex)
		{
			Log.Warn("注册顾客规则设置失败：" + ex.Message);
		}
	}

	internal static void Register()
	{
		try
		{
			ModConfig modConfig = ModConfig.For(Const.ModId);
			_arrivalChance = modConfig.Define("arrival_chance", Const.ArrivalChanceNormal, L10n.T("settings.section.repeat"), () => L10n.T("settings.arrival_chance.label"), 5, 80, () => L10n.T("settings.arrival_chance.desc"));
			_regularsPerSlot = modConfig.Define("regulars_per_slot", 5, L10n.T("settings.section.repeat"), () => L10n.T("settings.regulars_per_slot.label"), 1, 20, () => L10n.T("settings.regulars_per_slot.desc"));
					_phoneBookingsPerDay = modConfig.Define("phone_bookings_per_day", 3, L10n.T("settings.section.repeat"), () => L10n.T("settings.phone_bookings_per_day.label"), 0, 8, () => L10n.T("settings.phone_bookings_per_day.desc"));
			_orderCooldownDays = modConfig.Define("order_cooldown_days", 5, L10n.T("settings.section.repeat"), () => L10n.T("settings.order_cooldown_days.label"), 0, 30, () => L10n.T("settings.order_cooldown_days.desc"));
			_favorPerVisit = modConfig.Define("favor_per_visit", 1, L10n.T("settings.section.repeat"), () => L10n.T("settings.favor_per_visit.label"), 0, 20, () => L10n.T("settings.favor_per_visit.desc"));
			_favorPerTrade = modConfig.Define("favor_per_trade", 1, L10n.T("settings.section.repeat"), () => L10n.T("settings.favor_per_trade.label"), 0, 20, () => L10n.T("settings.favor_per_trade.desc"));
			_graceConversionRate = modConfig.Define("grace_conversion_rate", 0.8f, L10n.T("settings.section.repeat"), () => L10n.T("settings.grace_conversion_rate.label"), 0f, 1f, () => L10n.T("settings.grace_conversion_rate.desc"));
			_sideJobChance = modConfig.Define("side_job_chance", 30, L10n.T("settings.section.trait"), () => L10n.T("settings.side_job_chance.label"), 0, 100, () => L10n.T("settings.side_job_chance.desc"));
			_replacementChance = modConfig.Define("replacement_chance", 50, L10n.T("settings.section.trait"), () => L10n.T("settings.replacement_chance.label"), 0, 100, () => L10n.T("settings.replacement_chance.desc"));
			_replacementDailyLimit = modConfig.Define("replacement_daily_limit", 10, L10n.T("settings.section.trait"), () => L10n.T("settings.replacement_daily_limit.label"), 0, 99, () => L10n.T("settings.replacement_daily_limit.desc"));
			_breederComplexityBonus = modConfig.Define("breeder_complexity_bonus", 5, L10n.T("settings.section.trait"), () => L10n.T("settings.breeder_complexity_bonus.label"), 0, 20, () => L10n.T("settings.breeder_complexity_bonus.desc"));
			_celebrityBonus = modConfig.Define("celebrity_bonus", 1, L10n.T("settings.section.trait"), () => L10n.T("settings.celebrity_bonus.label"), 0, 5, () => L10n.T("settings.celebrity_bonus.desc"));
			_thiefModules = modConfig.Define("thief_include_modules", defaultValue: false, L10n.T("settings.section.trait"), () => L10n.T("settings.thief_include_modules.label"), () => L10n.T("settings.thief_include_modules.desc"));
			_luxuryCount = modConfig.Define("luxury_goods_count", 4, L10n.T("settings.section.trait"), () => L10n.T("settings.luxury_goods_count.label"), 1, 5, () => L10n.T("settings.luxury_goods_count.desc"));
			_experienceChance = modConfig.Define("experience_chance", 25, L10n.T("settings.section.trait"), () => L10n.T("settings.experience_chance.label"), 0, 100, () => L10n.T("settings.experience_chance.desc"));
				_modNamePool = modConfig.Define("mod_name_pool", defaultValue: true, L10n.T("settings.section.name"), () => L10n.T("settings.mod_name_pool.label"), () => L10n.T("settings.mod_name_pool.desc"));
			_customNamePool = modConfig.Define("custom_name_pool", defaultValue: false, L10n.T("settings.section.name"), () => L10n.T("settings.custom_name_pool.label"), () => L10n.T("settings.custom_name_pool.desc"));
				_allowDuplicateNames = modConfig.Define("allow_duplicate_names", defaultValue: false, L10n.T("settings.section.name"), () => L10n.T("settings.allow_duplicate_names.label"), () => L10n.T("settings.allow_duplicate_names.desc"));
			_femaleOnly = modConfig.Define("female_only", defaultValue: false, L10n.T("settings.section.name"), () => L10n.T("settings.female_only.label"), () => L10n.T("settings.female_only.desc"));
			_maleOnly = modConfig.Define("male_only", defaultValue: false, L10n.T("settings.section.name"), () => L10n.T("settings.male_only.label"), () => L10n.T("settings.male_only.desc"));
			foreach (KeyValuePair<string, string> item in Names.CultureOptions())
			{
				string key = item.Key;
				string label = item.Value;
				bool defaultEnabled = key == "zh" || key == "jp";
				_cultureEnabled[key] = modConfig.Define("culture_" + key, defaultValue: defaultEnabled, L10n.T("settings.section.name"), () => label, () => L10n.T("settings.culture.desc"));
			}
			_debug = modConfig.Define("debug", defaultValue: false, L10n.T("settings.section.advanced"), () => L10n.T("settings.debug.label"), () => L10n.T("settings.debug.desc"));
			_testMode = modConfig.Define("test_mode", defaultValue: false, L10n.T("settings.section.advanced"), () => L10n.T("settings.test_mode.label"), () => L10n.T("settings.test_mode.desc"));
		_commissionDetail = modConfig.Define("commission_detail", L10n.T("settings.commission_detail.concise"), L10n.T("settings.section.commission"), () => L10n.T("settings.commission_detail.label"), new[]
		{
			L10n.T("settings.commission_detail.concise"),
			L10n.T("settings.commission_detail.detailed")
		}, () => L10n.T("settings.commission_detail.desc"));
		_commissionDetail.OnChanged += delegate
		{
			CommissionSlip.RefreshFields();
		};
		_offstoreBubbleAnchor = modConfig.Define("offstore_bubble_anchor", defaultValue: true, L10n.T("settings.section.commission"), () => L10n.T("settings.offstore_bubble_anchor.label"), () => L10n.T("settings.offstore_bubble_anchor.desc"));
			_cardUseCost = modConfig.Define("card_use_cost", 5, L10n.T("settings.section.card"), () => L10n.T("settings.card_use_cost.label"), 0, 999, () => L10n.T("settings.card_use_cost.desc"));
			_nightFavorAttend = modConfig.Define("night_favor_attend", 1, L10n.T("settings.section.repeat"), () => L10n.T("settings.night_favor_attend.label"), 0, 20, () => L10n.T("settings.night_favor_attend.desc"));
			_nightFavorMiss = modConfig.Define("night_favor_miss", 5, L10n.T("settings.section.repeat"), () => L10n.T("settings.night_favor_miss.label"), 0, 20, () => L10n.T("settings.night_favor_miss.desc"));
			_cardUseCost.OnChanged += delegate { Card.RefreshFields(); };
		}
		catch (Exception ex)
		{
			Log.Error("注册设置失败", ex);
		}
	}
}
