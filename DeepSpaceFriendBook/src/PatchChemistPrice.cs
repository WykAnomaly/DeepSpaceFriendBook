using System;
using HarmonyLib;

namespace DeepSpaceFriendBook;

/// <summary>化学爱好者收购纯液体时覆盖原版沟渠水估值，不改物品本身。</summary>
[HarmonyPatch(typeof(GameItem), "GetNegociatedValue")]
internal static class PatchChemistPrice
{
	internal static void Postfix(GameItem __instance, ref long __result)
	{
		try
		{
			if (__instance == null)
			{
				return;
			}
			StoreClientInstance current = PlayerStore.Instance?.currentClientInstance;
			if (current == null)
			{
				return;
			}
			StoreClient client = current.GetClientBlueprint();
			if (!ChemistRules.IsActiveClient(client))
			{
				return;
			}
			long price;
			if (ChemistRules.TryGetPrice(__instance, out price))
			{
				__result = price;
			}
		}
		catch (Exception ex)
		{
			Log.Warn("化学爱好者定价失败：" + ex.Message);
		}
	}
}
