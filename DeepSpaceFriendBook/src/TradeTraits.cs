using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeepSpaceFriendBook;

/// <summary>
/// 交易相关词条的全局被动汇总。所有未移除熟客的每一份特质都生效；同一 id 在不同熟客/来源中的份数也相加，不按 id 去重。
/// </summary>
internal static class TradeTraits
{
	internal const string GoodImpressionId = "night.good_impression";

	internal const string HospitalityId = "night.hospitality";

	internal const string SalesmanshipId = "night.salesmanship";

	internal const string LoyalCustomerId = "night.loyal_customer";

	internal const string EvidenceCleanerId = "night.evidence_cleaner";

	internal const string ConnectionsLowerId = "night.connections_lower";

	internal const string ConnectionsUpperId = "night.connections_upper";

	internal const string ConnectionsBlackMarketId = "night.connections_black_market";

	internal const string ConnectionsSecurityId = "night.connections_security";

	internal const string ConnectionsRevolutionId = "night.connections_revolution";

	internal const string PhilanthropistId = "night.philanthropist";

	internal const string ImmunityId = "night.immunity";

	internal const string WellReputedId = "night.well_reputed";

	internal sealed class Summary
	{
		internal float InitialFavor;

		internal float VisitFavor;

		internal float DealFavor;

		internal float CrimeReductionPercent;

		internal float LoyalBudgetPercent;

		internal float LowerBudgetPercent;

		internal float UpperBudgetPercent;

		internal float BlackMarketBudgetPercent;

		internal float SecurityBudgetPercent;

		internal float RevolutionBudgetPercent;

		internal int PhilanthropistLevel;

		internal int ImmunityLevel;

		internal int WellReputedLevel;

		internal bool HasAny
		{
			get
			{
				return InitialFavor > 0f || VisitFavor > 0f || DealFavor > 0f || CrimeReductionPercent > 0f ||
					LowerBudgetPercent > 0f || UpperBudgetPercent > 0f || BlackMarketBudgetPercent > 0f ||
					SecurityBudgetPercent > 0f || RevolutionBudgetPercent > 0f || PhilanthropistLevel > 0 || ImmunityLevel > 0;
			}
		}

		internal float BudgetPercentFor(string faction)
		{
			if (faction == "FACTION_LOWER_LEVEL")
			{
				return LowerBudgetPercent;
			}
			if (faction == "FACTION_UPPER_LEVEL")
			{
				return UpperBudgetPercent;
			}
			if (faction == "FACTION_BLACK_MARKET")
			{
				return BlackMarketBudgetPercent;
			}
			if (faction == "FACTION_SECURITY")
			{
				return SecurityBudgetPercent;
			}
			if (faction == "FACTION_REVOLUTION")
			{
				return RevolutionBudgetPercent;
			}
			// 忠实顾客对所有客人生效；人脉广只加成各自阵营。
			return LoyalBudgetPercent + ReputationBudgetPercent(faction, WellReputedLevel);
		}
	}

	internal static Summary Current()
	{
		Dictionary<string, int> levels = NightTraits.TotalLevels();
		Summary summary = new Summary();
		summary.InitialFavor = Level(levels, GoodImpressionId) * 3f;
		summary.VisitFavor = Level(levels, HospitalityId) * 0.5f;
		summary.DealFavor = Level(levels, SalesmanshipId) * 0.5f;
		summary.CrimeReductionPercent = Mathf.Min(100f, Level(levels, EvidenceCleanerId) * 5f);
		summary.PhilanthropistLevel = Level(levels, PhilanthropistId);
		summary.ImmunityLevel = Level(levels, ImmunityId);
		int wellReputed = Level(levels, WellReputedId);
		summary.WellReputedLevel = wellReputed;
		float loyal = Level(levels, LoyalCustomerId) * 1f;
		summary.LoyalBudgetPercent = loyal;
		summary.LowerBudgetPercent = loyal + Level(levels, ConnectionsLowerId) * 1.5f + ReputationBudgetPercent("FACTION_LOWER_LEVEL", wellReputed);
		summary.UpperBudgetPercent = loyal + Level(levels, ConnectionsUpperId) * 1.5f + ReputationBudgetPercent("FACTION_UPPER_LEVEL", wellReputed);
		summary.BlackMarketBudgetPercent = loyal + Level(levels, ConnectionsBlackMarketId) * 1.5f + ReputationBudgetPercent("FACTION_BLACK_MARKET", wellReputed);
		summary.SecurityBudgetPercent = loyal + Level(levels, ConnectionsSecurityId) * 1.5f + ReputationBudgetPercent("FACTION_SECURITY", wellReputed);
		summary.RevolutionBudgetPercent = loyal + Level(levels, ConnectionsRevolutionId) * 1.5f + ReputationBudgetPercent("FACTION_REVOLUTION", wellReputed);
		return summary;
	}

	private static float ReputationBudgetPercent(string factionId, int level)
	{
		if (level <= 0 || string.IsNullOrEmpty(factionId))
		{
			return 0f;
		}
		try
		{
			StoreReputation storeReputation = StoreReputation.GetStoreReputation(factionId);
			if (storeReputation == null)
			{
				return 0f;
			}
			int reputation = storeReputation.GetReputation();
			if (reputation <= 100)
			{
				return 0f;
			}
			int steps = (reputation - 100) / 10;
			return steps * 0.5f * level;
		}
		catch
		{
			return 0f;
		}
	}

	internal static void ApplyInitialFavor(Profile profile)
	{
		if (profile == null)
		{
			return;
		}
		float bonus = Current().InitialFavor;
		if (bonus > 0f)
		{
			profile.favor = Mathf.Clamp(profile.favor + bonus, 0f, 100f);
		}
	}

	internal static void ApplyArrivalBudget(StoreClient client, Profile profile)
	{
		try
		{
			if (client == null || !client.useClientBudget)
			{
				return;
			}
			string faction = client.clientFaction;
			if (string.IsNullOrEmpty(faction) || string.Equals(faction, "NONE", StringComparison.Ordinal))
			{
				faction = profile != null ? (profile.faction ?? "") : "";
			}
			Summary current = Current();
			// 忠实顾客对所有客人生效；人脉广只对目标阵营生效。
			float percent = current.BudgetPercentFor(faction);
			if (percent <= 0f)
			{
				return;
			}
			int budget = client.GetBudget();
			int bonus = RNG.MultiplyAndRound(budget, percent / 100.0);
			if (bonus != 0)
			{
				client.OverrideBudget(budget + bonus);
			}
		}
		catch (Exception ex)
		{
			Log.Warn("到店预算特质加成失败：" + ex.Message);
		}
	}

	internal static int ReduceCrimeAmount(int amount)
	{
		if (amount <= 0)
		{
			return amount;
		}
		float percent = Current().CrimeReductionPercent;
		if (percent <= 0f)
		{
			return amount;
		}
		if (percent > 100f)
		{
			percent = 100f;
		}
		int cut = RNG.MultiplyAndRound(amount, percent / 100.0);
		return Math.Max(0, amount - cut);
	}

	private static int Level(Dictionary<string, int> levels, string id)
	{
		return levels.TryGetValue(id, out int level) ? level : 0;
	}
}
