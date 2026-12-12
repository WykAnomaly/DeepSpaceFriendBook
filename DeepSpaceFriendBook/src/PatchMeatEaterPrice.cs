using System;
using HarmonyLib;

namespace DeepSpaceFriendBook;

/// <summary>肉食主义者买肉多付 10%，不修改物品本身。</summary>
[HarmonyPatch(typeof(GameItem), "GetNegociatedValue")]
internal static class PatchMeatEaterPrice
{
	private static readonly string[] Meats = new string[13] { "raw_meat", "small_raw_meat", "processed_meat", "meat_scrap", "fat_meat", "ribwich", "vce_artificial_meat", "fish_fillet", "small_fish_fillet", "tiny_fish_fillet", "large_fish_fillet", "eel_fillet", "small_eel_fillet" };

	internal static void Postfix(GameItem __instance, ref long __result)
	{
		try
		{
			if (__instance == null || __result <= 0 || Array.IndexOf(Meats, __instance.identifier) < 0)
			{
				return;
			}
			StoreClientInstance current = PlayerStore.Instance?.currentClientInstance;
			if (current == null)
			{
				return;
			}
			Profile profile = ActiveVisits.Get(current.GetClientBlueprint());
			if (profile == null)
			{
				profile = Arrival.ProfileFromClient(current.GetClientBlueprint());
			}
			if (profile != null && profile.experienceId == "exp.meat_eater")
			{
				__result = __result * 110 / 100;
			}
		}
		catch (Exception ex)
		{
			Log.Warn("肉食主义者加价失败：" + ex.Message);
		}
	}
}
