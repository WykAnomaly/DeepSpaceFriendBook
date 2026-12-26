using System;
using HarmonyLib;

namespace DeepSpaceFriendBook;

/// <summary>
/// 原版治安部客户端收尾方法不保证填写 clientFaction；至少 offDutyOfficerStoryBeer 会留为 NONE。
/// 这里仅在为空/NONE 时补 FACTION_SECURITY，避免该原型交易不计治安部声望。
/// </summary>
[HarmonyPatch(typeof(StoreClient), nameof(StoreClient.CompleteSecClient))]
internal static class PatchSecurityClientFaction
{
	[HarmonyPostfix]
	internal static void Postfix(StoreClient __instance)
	{
		try
		{
			if (__instance == null)
			{
				return;
			}
			if (!string.IsNullOrEmpty(__instance.clientFaction) && !string.Equals(__instance.clientFaction, "NONE", StringComparison.OrdinalIgnoreCase))
			{
				return;
			}
			__instance.clientFaction = "FACTION_SECURITY";
			string identifier = __instance.identifier ?? "?";
			Log.Once("sec_faction_fill_" + identifier, "治安部客户端阵营为空，已补 FACTION_SECURITY：" + identifier);
		}
		catch (Exception ex)
		{
			Log.Warn("治安部客户端阵营补全失败：" + ex.Message);
		}
	}
}
