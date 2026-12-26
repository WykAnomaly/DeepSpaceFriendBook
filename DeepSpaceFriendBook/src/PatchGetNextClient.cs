using System;
using HarmonyLib;

namespace DeepSpaceFriendBook;

/// <summary>玩家按铃/遣散后真正叫下一位时，先按替换刷新概率判定，再让原版取队列。</summary>
[HarmonyPatch(typeof(PlayerStore), "GetNextClient")]
internal static class PatchGetNextClient
{
	internal static void Prefix()
	{
		try
		{
			StoreClientManager manager = PlayerStore.Instance?.storeClientManager;
			if (manager?.clientStack == null || manager.clientStack.Count == 0)
			{
				return;
			}
			StoreClient npc = manager.clientStack[0];
			if (QuickTest.IsConversionTestClient(npc))
			{
				return;
			}
			if (npc == null || string.IsNullOrEmpty(npc.identifier) || npc.identifier.StartsWith("rr_", StringComparison.Ordinal) || npc.identifier.StartsWith("dsfb_c_", StringComparison.Ordinal) || npc.identifier.StartsWith("DSFB_", StringComparison.Ordinal))
			{
				return;
			}
			if (ActiveVisits.Get(npc) != null)
			{
				return;
			}
			Replacement.TryReplace(npc);
		}
		catch (Exception ex)
		{
			Log.Warn("替换刷新触发失败：" + ex.Message);
		}
	}

	internal static void Postfix()
	{
		try
		{
			PlayerStore store = PlayerStore.Instance;
			StoreClientInstance instance = store?.currentClientInstance;
			if (instance == null)
			{
				return;
			}
			StoreClient client = instance.GetClientBlueprint();
			if (client == null)
			{
				return;
			}
			// 到店时再对齐一次档案阵营（防止排队期间换职业或模板漏改），并应用交易特质预算加成。
			Profile profile = ActiveVisits.Get(client) ?? Arrival.ProfileFromClient(client);
			if (profile != null && !string.IsNullOrEmpty(profile.faction))
			{
				string previousFaction = client.clientFaction;
				if (!string.Equals(previousFaction, profile.faction, StringComparison.Ordinal))
				{
					Log.Warn("熟客到店阵营兜底：" + profile.displayName + "（" + profile.id + "）原阵营 " + (string.IsNullOrEmpty(previousFaction) ? "<空>" : previousFaction) + " → " + profile.faction + "；client=" + (client.identifier ?? "?"));
				}
				client.clientFaction = profile.faction;
			}
			TradeTraits.ApplyArrivalBudget(client, profile);
		}
		catch (Exception ex)
		{
			Log.Warn("到店阵营/预算挂接失败：" + ex.Message);
		}
	}
}
