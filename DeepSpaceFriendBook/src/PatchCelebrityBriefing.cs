using HarmonyLib;

namespace DeepSpaceFriendBook;

/// <summary>红人次日开局在简报里加一句提示。</summary>
[HarmonyPatch(typeof(StoreClientManager), "OnNewDay")]
internal static class PatchCelebrityBriefing
{
	internal static void Postfix()
	{
		try
		{
			if (Traits.CelebrityBoost)
			{
				PlayerStore.Instance.AddNightLog(L10n.T("ui.635247b3743a"), "cc7755");
			}
		}
		catch
		{
		}
	}
}
