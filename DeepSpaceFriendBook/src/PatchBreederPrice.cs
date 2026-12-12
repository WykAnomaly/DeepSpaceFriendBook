using System;
using HarmonyLib;

namespace DeepSpaceFriendBook;

/// <summary>育种爱好者收购改良种子时，按基因复杂度给客户端加价，不改物品本身。</summary>
[HarmonyPatch(typeof(GameItem), "GetNegociatedValue")]
internal static class PatchBreederPrice
{
	internal static void Postfix(GameItem __instance, ref long __result)
	{
		try
		{
			if (__instance == null || __result <= 0)
			{
				return;
			}
			StoreClientInstance current = PlayerStore.Instance?.currentClientInstance;
			if (current == null)
			{
				return;
			}
			StoreClient client = current.GetClientBlueprint();
			if (client == null)
			{
				return;
			}
			Profile profile = ActiveVisits.Get(client);
			if (profile == null)
			{
				profile = Arrival.ProfileFromClient(client);
			}
			if (profile == null || profile.sideJobId != "side.breeder")
			{
				return;
			}
			if (!__instance.IsGameItemType("MODIFIED_SEED"))
			{
				return;
			}
			int complexity = PlantGeneticsHelper.GetComplexity(__instance);
			if (complexity > 0)
			{
				__result = __result * (100 + complexity * Settings.BreederComplexityBonus) / 100;
			}
		}
		catch (Exception ex)
		{
			Log.Warn("育种复杂度加价失败：" + ex.Message);
		}
	}
}
