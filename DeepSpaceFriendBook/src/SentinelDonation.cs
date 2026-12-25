using System;
using UnityEngine;

namespace DeepSpaceFriendBook;

/// <summary>哨兵经历：离店时若没有成交，提供捐赠 200 信用点 / 什么也不做的选择。</summary>
internal static class SentinelDonation
{
	private const int DonationCost = 200;

	private const int DonationFavor = 5;

	private sealed class Session
	{
		internal Profile Profile;

		internal bool Traded;

		internal bool PromptShown;
	}

	internal static void Attach(StoreClient client, Profile profile)
	{
		if (client == null || profile == null)
		{
			return;
		}
		Session session = new Session { Profile = profile };
		Action<GameItem, int> previousBought = client.onItemBought;
		client.onItemBought = delegate(GameItem item, int cost)
		{
			session.Traded = true;
			if (previousBought != null)
			{
				previousBought(item, cost);
			}
		};
		Action<GameItem, int> previousSold = client.onItemSold;
		client.onItemSold = delegate(GameItem item, int cost)
		{
			session.Traded = true;
			if (previousSold != null)
			{
				previousSold(item, cost);
			}
		};
		Func<bool> previousIntercept = client.tryInterceptDismiss;
		client.tryInterceptDismiss = delegate
		{
			try
			{
				if (!session.Traded && !session.PromptShown)
				{
					Dialogue prompt = BuildPrompt(session);
					if (prompt != null && DialogUIManager.Instance.StartDialogue(prompt))
					{
						session.PromptShown = true;
						return true;
					}
				}
			}
			catch (Exception ex)
			{
				Log.Warn("哨兵离店选择失败：" + ex.Message);
			}
			return previousIntercept != null && previousIntercept();
		};
	}

	private static Dialogue BuildPrompt(Session session)
	{
		Profile profile = session.Profile;
		if (profile == null)
		{
			return null;
		}
		Dialogue last;
		Dialogue prompt = Dlg.Chain(profile.displayName, TraitLines.GetLines("exp.sentinel.exit"), out last);
		prompt.priority = 7;
		Dialogue responseLast;
		Dialogue response = Dlg.Chain(profile.displayName, TraitLines.GetLines("exp.sentinel.donate"), out responseLast);
		response.priority = 7;
		responseLast.SetEndAction(Dismiss);
		Dialogue donateChoice = Dlg.Line(Dlg.Player, PickLine("exp.sentinel.choice.donate")).SetNextDialogue(response);
		donateChoice.priority = 7;
		Dialogue declineChoice = Dlg.Line(Dlg.Player, PickLine("exp.sentinel.choice.nothing"));
		declineChoice.priority = 7;
		declineChoice.SetEndAction(Dismiss);
		last.AddChoice(DirectoryMaster.Item("$"), "", "", donateChoice, delegate
		{
			Donate(profile);
		}, () => PlayerStore.Instance.GetCash() >= DonationCost);
		last.AddChoice(DirectoryMaster.Item("cancel"), "", "", declineChoice);
		return prompt;
	}

	private static void Donate(Profile profile)
	{
		try
		{
			if (PlayerStore.Instance.GetCash() < DonationCost)
			{
				return;
			}
			PlayerStore.Instance.ModCash(-DonationCost);
			profile.favor = Mathf.Clamp(profile.favor + (float)DonationFavor, 0f, 100f);
			Registry.SaveMain();
			Traits.Refresh(profile);
			Notebook.RefreshBook();
			Log.Msg("哨兵捐赠：" + profile.displayName + " -" + DonationCost + " 信用点，好感 +" + DonationFavor);
		}
		catch (Exception ex)
		{
			Log.Warn("哨兵捐赠失败：" + ex.Message);
		}
	}

	private static string PickLine(string group)
	{
		string[] lines = TraitLines.GetLines(group);
		return (lines != null && lines.Length > 0) ? (lines[0] ?? "") : "";
	}

	private static void Dismiss()
	{
		try
		{
			PlayerStore.Instance.DismissCurrentClient(callNextWhenPossible: false);
		}
		catch (Exception ex)
		{
			Log.Warn("哨兵离店失败：" + ex.Message);
		}
	}
}
