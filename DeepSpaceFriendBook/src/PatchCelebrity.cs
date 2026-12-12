using System;
using HarmonyLib;

namespace DeepSpaceFriendBook;

/// <summary>“红人”词条：到访次日给原版每日顾客数 +1（不叠加，上限仍按原版 6）。</summary>
[HarmonyPatch(typeof(StoreClientManager), "GetNormalCustomerCount")]
internal static class PatchCelebrity
{
	internal static void Postfix(ref int __result)
	{
		try
		{
			if (Traits.CelebrityBoost)
			{
				__result = Math.Min(6, __result + Settings.CelebrityBonus);
			}
		}
		catch
		{
		}
	}
}
