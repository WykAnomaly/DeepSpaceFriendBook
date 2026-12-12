using System;
using System.Collections.Generic;

namespace DeepSpaceFriendBook;

/// <summary>
/// 可作为熟客的原版原型总表。来源：work/职业-原型映射.md。
/// 所有熟客创建路径都必须通过 RegularAdmission，不得各自维护资格判断。
/// </summary>
internal static class PrototypeCatalog
{
	// 职业原型
	private static readonly string[] JobPrototypes = new string[26]
	{
		"scavGeneral", "scavHaul", "scavCrate", "scavInspectable", "scavengerHousehold",
		"scavBlood", "miner", "rareLowerLevelChemist", "lowerInventor",
		"farmer_standard", "farmerMinor", "clinicNurse", "lowLevelDoctor",
		"nurseMinor2", "pharmacist", "foreman", "expeditionSupplier",
		"upperLowerVisitorLuxury", "upperLevelHedonist", "corporateBuyer",
		"hospitalAdmin", "shadyPharma", "privateChef",
		"thief", "pettyThief", "foodThief"
	};

	// 仅替换目标
	private static readonly string[] ReplacementOnlyPrototypes = new string[15]
	{
		"generic_water_buyer", "scavWaterShopper", "scavWaterMinor", "waterScavenger",
		"waterSpace2", "thirstySpacer", "upperLevelCitizenPowerBuying",
		"patrolOfficer", "offDutyOfficerStoryTreat", "offDutyOfficerStoryBeer",
		"secRequisitionOfficer", "secSurplusMerchant",
		"revolutionaryBuyer", "revRaider", "revQuartermaster"
	};

	// 可转熟客但不进入主业表/替换表的特殊原型
	private static readonly string[] SpecialPrototypes = new string[24]
	{
		"scavBarter", "normalFoodBarter", "addictBarter",
		"iceMiner", "material_surplus_client",
		"upperLevelServantHoboParty", "brokeUpperLevel",
		"upperLevelVisitorMinor", "upperLevelCitizenPowerBuying",
		"wornOutSpacer", "waterStockpiler",
		"lower_level_flexi_buyer", "mercenaryBuyer", "upperLowerVisitor", "ulDiscerningShopper",
		"shadyFarmer",
		"retired_gunsmith", "retired_farmer", "retired_rancher", "retired_aquafarmer",
		"retired_water_merchant", "retired_junker", "retired_winemaker", "retired_chemist"
	};

	private static readonly HashSet<string> All = Build();

	internal static bool IsRegularPrototype(string identifier)
	{
		return !string.IsNullOrEmpty(identifier) && (All.Contains(identifier) || Jobs.IsAnyJobPrototype(identifier) || PrototypeJobMap.JobsFor(identifier).Count > 0);
	}

	internal static IEnumerable<string> RegularPrototypes => All;

	private static HashSet<string> Build()
	{
		HashSet<string> set = new HashSet<string>(StringComparer.Ordinal);
		foreach (string id in JobPrototypes)
		{
			set.Add(id);
		}
		foreach (string id in ReplacementOnlyPrototypes)
		{
			set.Add(id);
		}
		foreach (string id in SpecialPrototypes)
		{
			set.Add(id);
		}
		return set;
	}
}
