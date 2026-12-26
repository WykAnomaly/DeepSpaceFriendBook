using System;

namespace DeepSpaceFriendBook;

/// <summary>
/// 每日特质计数（当前用于“豁免权”）。存入当前存档的 ModData，按游戏天数自动重置。
/// 每日上限由所有熟客、所有槽位中同名特质的等级总和决定。
/// </summary>
internal static class TraitDaily
{
	private const string DataKey = "trade_trait_daily_v1";

	internal static int ImmunityRemaining(int max)
	{
		if (max <= 0)
		{
			return 0;
		}
		ReadState(out int day, out int used);
		if (day != Registry.Day())
		{
			used = 0;
		}
		return Math.Max(0, max - used);
	}

	internal static bool TryUseImmunity()
	{
		int max = NightTraits.TotalLevel(TradeTraits.ImmunityId);
		if (max <= 0)
		{
			return false;
		}
		int today = Registry.Day();
		ReadState(out int day, out int used);
		if (day != today)
		{
			day = today;
			used = 0;
		}
		if (used >= max)
		{
			return false;
		}
		used++;
		WriteState(day, used);
		return true;
	}

	internal static void Reset()
	{
		WriteState(0, 0);
	}

	private static void ReadState(out int day, out int used)
	{
		day = 0;
		used = 0;
		try
		{
			string json = ModHelper.GetModData(Const.ModId, DataKey);
			if (string.IsNullOrEmpty(json))
			{
				return;
			}
			day = Json.Int(json, "day", 0);
			used = Json.Int(json, "immunityUsed", 0);
			if (used < 0)
			{
				used = 0;
			}
		}
		catch
		{
		}
	}

	private static void WriteState(int day, int used)
	{
		try
		{
			ModHelper.SetModData(Const.ModId, DataKey, "{\"day\":" + day + ",\"immunityUsed\":" + used + "}");
		}
		catch (Exception ex)
		{
			Log.Warn("写每日特质次数失败：" + ex.Message);
		}
	}
}
