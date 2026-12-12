using System;
using System.Collections.Generic;
using HarmonyLib;

namespace DeepSpaceFriendBook;

/// <summary>原版无 conditions 的 BarterOffer 成交会收走整个后台；废品收藏家只收 5 件。</summary>
[HarmonyPatch(typeof(BarterOffer), "OnBarterAccepted")]
internal static class PatchBarterAccepted
{
	internal static bool Prefix(BarterOffer __instance)
	{
		try
		{
			StoreClient ownerClient = __instance.ownerClient;
			if (ownerClient == null)
			{
				return true;
			}
			Profile profile = ActiveVisits.Get(ownerClient);
			if (profile == null)
			{
				profile = Arrival.ProfileFromClient(ownerClient);
			}
			if (profile == null || profile.sideJobId != "side.junk_collector")
			{
				return true;
			}
			List<GameItem> list = CustomVisit.FindJunkPayment();
			if (list.Count >= 5)
			{
				PlayerStore.Instance.OnItemsSold(list);
			}
			return false;
		}
		catch (Exception ex)
		{
			Log.Warn("废品易物结算失败：" + ex.Message);
			return false;
		}
	}
}
