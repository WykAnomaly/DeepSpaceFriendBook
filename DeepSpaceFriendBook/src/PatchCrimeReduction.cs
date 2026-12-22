using System;
using HarmonyLib;

namespace DeepSpaceFriendBook;

/// <summary>罪证清理大师：所有来源写入的罪证量都先按词条总减免比例缩减。</summary>
[HarmonyPatch(typeof(SecData), "CommitCrime")]
internal static class PatchCrimeReduction
{
	internal static void Prefix(ref int amount)
	{
		try
		{
			amount = TradeTraits.ReduceCrimeAmount(amount);
		}
		catch (Exception ex)
		{
			Log.Warn("罪证增长减免失败：" + ex.Message);
		}
	}
}
