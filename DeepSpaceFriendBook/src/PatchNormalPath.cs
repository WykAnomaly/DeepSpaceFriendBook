using HarmonyLib;

namespace DeepSpaceFriendBook;

/// <summary>
/// 标记“原版普通散客”的生成窗口：只有 HandleNormalClient 里抽出来的顾客才算普通散客。
/// 剧情、事件、通缉、供应商、检查、信息商等客人各自走别的 handler，不在窗口内。
/// </summary>
[HarmonyPatch(typeof(StoreClientManager), "HandleNormalClient")]
internal static class PatchNormalPath
{
	internal static void Prefix()
	{
		RegularRules.EnterNormalPath();
	}

	internal static void Postfix(StoreClientManager __instance)
	{
		RegularRules.ExitNormalPath();
		Arrival.ResolvePendingSides(__instance);
	}
}

/// <summary>
/// 放贷人换普通客这条路径也会调用 PickClient，但换出来的确实是原版普通客，一并算普通路径。
/// </summary>
[HarmonyPatch(typeof(StoreClientManager), "ReplaceLoanSharkWithRandomClient")]
internal static class PatchNormalPathLoanShark
{
	internal static void Prefix()
	{
		RegularRules.EnterNormalPath();
	}

	internal static void Postfix()
	{
		RegularRules.ExitNormalPath();
	}
}
