using System;
using HarmonyLib;

namespace DeepSpaceFriendBook;

/// <summary>每天开始时检查活跃委托的委托单是否还在。</summary>
[HarmonyPatch(typeof(StoreClientManager), "OnNewDay")]
internal static class PatchCommissionDayStart
{
	internal static void Postfix()
	{
		try
		{
			CommissionSystem.Validate();
		}
		catch (Exception ex)
		{
			Log.Warn("每日校验委托失败：" + ex.Message);
		}
	}
}
