using System;
using System.Globalization;
using UnityEngine;

namespace DeepSpaceFriendBook;

/// <summary>
/// 好感度：每次熟客到店 +1；每次到店后的第一笔成交 +1。基础交易好感和交易相关特质
/// 都只在同一次到店的第一笔成交结算。
/// </summary>
internal static class Favor
{
	internal static string Format(float value)
	{
		return value.ToString("0.##", CultureInfo.InvariantCulture);
	}

	internal static int Weight(Profile profile, int factor = 1)
	{
		if (profile == null)
		{
			return 0;
		}
		return Mathf.Max(0, Mathf.RoundToInt((Const.VisitWeightBase + profile.favor) * factor));
	}

	internal static void OnVisit(Profile profile, bool persist = true)
	{
		try
		{
			if (!Hook.Armed || profile == null || profile.pendingRemoval)
			{
				return;
			}
			profile.favorVisitSerial++;
			float visitGain = Settings.FavorPerVisit + TradeTraits.Current().VisitFavor;
			profile.favor = Mathf.Clamp(profile.favor + visitGain, 0f, 100f);
			if (persist)
			{
				DeferredCommit.MarkProfileChanged(profile);
			}
			else
			{
				Traits.Refresh(profile);
			}
			Log.Msg("Visit favor +" + Favor.Format(visitGain) + ": " + profile.displayName + " (favor " + profile.favor + ", visit serial " + profile.favorVisitSerial + ")");
		}
		catch (Exception ex)
		{
			Log.Error("到店好感记录失败", ex);
		}
	}

	internal static void OnDeal(StoreClient client, int price, string source)
	{
		try
		{
			if (!Hook.Armed || client == null)
			{
				return;
			}
			Profile profile = ActiveVisits.Get(client);
			if (profile == null)
			{
				profile = Arrival.ProfileFromClient(client) ?? Registry.FindByName(client.displayName);
				if (profile != null)
				{
					ActiveVisits.Bind(client, profile);
				}
			}
			if (profile == null || profile.pendingRemoval)
			{
				return;
			}
			if (profile.lastTradeFavorVisit == profile.favorVisitSerial)
			{
				return;
			}
			profile.lastTradeFavorVisit = profile.favorVisitSerial;
			bool flag = profile.trades == 0;
			profile.trades++;
			profile.lastTradeDay = Registry.Day();
			float saleBonus = TradeTraits.Current().DealFavor;
			float tradeGain = Settings.FavorPerTrade + saleBonus;
			profile.favor = Mathf.Clamp(profile.favor + tradeGain, 0f, 100f);
			if (profile.metDay <= 0)
			{
				profile.metDay = Registry.Day();
			}
			DeferredCommit.MarkProfileChanged(profile);
			Log.Msg(source + " favor +" + Favor.Format(tradeGain) + ": " + profile.displayName + " (trade " + profile.trades + ", favor " + profile.favor + ")");
			if (flag)
			{
				Arrival.OnPromoted(profile);
			}
		}
		catch (Exception ex)
		{
			Log.Error("交易好感记录失败", ex);
		}
	}

	/// <summary>免费物品把陌生客转化为熟客时，作为该次到店的第一笔成交 +1。</summary>
	internal static void OnFreeConversion(Profile profile, string source)
	{
		try
		{
			if (!Hook.Armed || profile == null || profile.pendingRemoval)
			{
				return;
			}
			bool flag = profile.trades == 0;
			profile.trades++;
			profile.lastTradeDay = Registry.Day();
			int tradeGain = Settings.FavorPerTrade;
			profile.favor = Mathf.Clamp(profile.favor + tradeGain, 0, 100);
			profile.lastTradeFavorVisit = profile.favorVisitSerial;
			if (profile.metDay <= 0)
			{
				profile.metDay = Registry.Day();
			}
			Registry.SaveMain();
			Traits.Refresh(profile);
			Notebook.RefreshBook();
			Log.Msg(source + " favor +" + tradeGain + ": " + profile.displayName + " (trade " + profile.trades + ", favor " + profile.favor + ")");
			if (flag)
			{
				Arrival.OnPromoted(profile);
			}
		}
		catch (Exception ex)
		{
			Log.Error("免费转化好感记录失败", ex);
		}
	}
}
