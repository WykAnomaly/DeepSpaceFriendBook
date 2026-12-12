using System;
using System.Collections.Generic;
using HarmonyLib;

namespace DeepSpaceFriendBook;

[HarmonyPatch(typeof(StoreUIManager), "Shoot")]
internal static class PatchShotRegular
{
	internal static void Prefix()
	{
		try
		{
			PlayerStore store = PlayerStore.Instance;
			StoreClientInstance instance = store?.currentClientInstance;
			StoreClient client = instance?.GetClientBlueprint();
			if (client == null || client.survivesShot)
			{
				return;
			}
			Profile profile = ActiveVisits.Get(client) ?? Arrival.ProfileFromClient(client);
			if (profile == null || string.IsNullOrEmpty(profile.id))
			{
				return;
			}
			RegularRemoval.TryRemove(profile, true, "枪杀");
		}
		catch (Exception ex)
		{
			Log.Warn("枪杀熟客清理失败：" + ex.Message);
		}
	}
}
