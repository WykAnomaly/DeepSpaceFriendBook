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
}
