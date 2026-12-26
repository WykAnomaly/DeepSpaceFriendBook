using System;
using HarmonyLib;

namespace DeepSpaceFriendBook;

/// <summary>喝掺药水后回来的复购客，如果原本是熟客，就绑回同一个 Profile。</summary>
[HarmonyPatch(typeof(StoreClientListSpec), "CreateChemicalReturningClient")]
internal static class PatchChemicalReturning
{
	internal static void Postfix(SoldItem soldItem, ref StoreClient __result)
	{
		try
		{
			if (soldItem == null || __result == null || string.IsNullOrEmpty(soldItem.clientId) || !soldItem.clientId.StartsWith("dsfb_c_"))
			{
				return;
			}
			Profile profile = Registry.Get(soldItem.clientId.Substring("dsfb_c_".Length));
			if (profile == null)
			{
				return;
			}
			if (profile.lastVisitDay == Registry.Day() || IsAlreadyPresent(soldItem.clientId))
			{
				__result = null;
				return;
			}
			__result.identifier = soldItem.clientId;
			// 原版复购客的阵营取自 SoldItem；熟客可能换过职业，或原成交走模板而记录了模板阵营，这里统一跟档案走。
			if (!string.IsNullOrEmpty(profile.faction))
			{
				__result.clientFaction = profile.faction;
			}
			ActiveVisits.Bind(__result, profile);
			profile.visits++;
			profile.lastVisitDay = Registry.Day();
			Favor.OnVisit(profile);
			Log.Msg("复购客绑回熟客：" + profile.displayName + "（" + soldItem.itemName + "）");
		}
		catch (Exception ex)
		{
			Log.Warn("复购客绑定失败：" + ex.Message);
		}
	}

	private static bool IsAlreadyPresent(string id)
	{
		try
		{
			StoreClientManager manager = PlayerStore.Instance?.storeClientManager;
			if (manager == null)
			{
				return false;
			}
			if (manager.clientStack != null)
			{
				foreach (StoreClient client in manager.clientStack)
				{
					if (client != null && client.identifier == id)
					{
						return true;
					}
				}
			}
			if (manager.chemicalFeedbackStack != null)
			{
				foreach (StoreClient client2 in manager.chemicalFeedbackStack)
				{
					if (client2 != null && client2.identifier == id)
					{
						return true;
					}
				}
			}
			StoreClient current = PlayerStore.Instance?.currentClientInstance?.GetClientBlueprint();
			return current != null && current.identifier == id;
		}
		catch
		{
			return false;
		}
	}
}
