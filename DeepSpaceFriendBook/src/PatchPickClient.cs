using System;
using HarmonyLib;

namespace DeepSpaceFriendBook;

[HarmonyPatch(typeof(StoreClientManager), "PickClient")]
internal static class PatchPickClient
{
	[HarmonyPostfix]
	internal static void Postfix(ref StoreClient __result)
	{
		try
		{
			if (Hook.Armed && __result != null)
			{
				Arrival.OnPicked(ref __result);
			}
		}
		catch (Exception ex)
		{
			Log.Error("PickClient 后缀失败", ex);
		}
	}
}
