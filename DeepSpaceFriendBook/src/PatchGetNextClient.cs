using System;
using HarmonyLib;

namespace DeepSpaceFriendBook;

/// <summary>玩家按铃/遣散后真正叫下一位时，先做 50% 替换判定，再让原版取队列。</summary>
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
			// profile 仅用于客户端未带阵营时的兜底；所有到店客人都应用交易特质预算加成。
			Profile profile = ActiveVisits.Get(client) ?? Arrival.ProfileFromClient(client);
			TradeTraits.ApplyArrivalBudget(client, profile);
		}
		catch (Exception ex)
		{
			Log.Warn("到店预算特质加成挂接失败：" + ex.Message);
		}
	}
}
