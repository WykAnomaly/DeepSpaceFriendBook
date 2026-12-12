using System;
using HarmonyLib;

namespace DeepSpaceFriendBook;

[HarmonyPatch(typeof(PlayerStore), "DismissCurrentClient", new Type[]
{
	typeof(bool),
	typeof(bool),
	typeof(bool)
})]
internal static class PatchDismiss
{
	private static StoreClientInstance _dismissing;

	internal static void Prefix(PlayerStore __instance)
	{
		try
		{
			_dismissing = __instance?.currentClientInstance;
		}
		catch
		{
			_dismissing = null;
		}
	}

	internal static void Postfix()
	{
		try
		{
			StoreClientInstance dismissing = _dismissing;
			_dismissing = null;
			if (dismissing != null)
			{
				StoreClient clientBlueprint = dismissing.GetClientBlueprint();
				Profile profile = ActiveVisits.Get(clientBlueprint);
				if (profile != null && (profile.pendingRemoval || profile.trades == 0))
				{
					RegularRemoval.Finalize(profile, profile.pendingRemoval ? "遣散后销毁" : "未成交离店");
				}
				ActiveVisits.Unbind(clientBlueprint);
			}
		}
		catch (Exception ex)
		{
			if (Settings.Debug)
			{
				Log.Warn("离店清理失败：" + ex.Message);
			}
		}
	}
}
