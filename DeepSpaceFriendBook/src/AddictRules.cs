using System;
using System.Globalization;

namespace DeepSpaceFriendBook;

/// <summary>
/// 瘾君子经历：仅购买纳洛通/塞纳普斯且没有买其他物品的连续到店次数。
/// 计数只在离店时结算；连续 3 次后重抽经历与经历槽夜间特质。
/// </summary>
internal static class AddictRules
{
	private const int TargetCount = 3;

	private const string AddictId = "exp.addict";

	private const string PureWhiteId = "pure_white_injector";

	private const string BlackId = "black_injector";

	private sealed class Session
	{
		internal Profile Profile;

		internal bool InjectorBought;

		internal bool OtherBought;

		internal bool TobaccoBought;

		internal bool AnyBought;

		internal bool Processed;
	}

	internal static string[] ArrivalLines(Profile p)
	{
		if (p != null && p.addictStreak > 0)
		{
			string[] lines = Localization.PickLines("trait.exp.addict.streak");
			if (lines != null && lines.Length > 0)
			{
				int remaining = Math.Max(0, TargetCount - p.addictStreak);
				for (int i = 0; i < lines.Length; i++)
				{
					try
					{
						lines[i] = string.Format(CultureInfo.InvariantCulture, lines[i] ?? "", remaining);
					}
					catch
					{
					}
				}
				return lines;
			}
		}
		return TraitLines.GetLines(AddictId);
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
			try
			{
				Record(session, item);
			}
			catch (Exception ex)
			{
				Log.Warn("瘾君子计数记录失败：" + ex.Message);
			}
			if (previousBought != null)
			{
				previousBought(item, cost);
			}
		};
		Func<bool> previousIntercept = client.tryInterceptDismiss;
		client.tryInterceptDismiss = delegate
		{
			try
			{
				Dialogue exit = Evaluate(session, allowDialogue: true, out _);
				if (exit != null && DialogUIManager.Instance.StartDialogue(exit))
				{
					return true;
				}
			}
			catch (Exception ex)
			{
				Log.Warn("瘾君子离店对话失败：" + ex.Message);
			}
			return previousIntercept != null && previousIntercept();
		};
		Dialogue done = client.allDoneDialogue;
		if (done != null)
		{
			Dialogue last = done;
			int guard = 0;
			while (last.nextDialogue != null && guard++ < 200)
			{
				last = last.nextDialogue;
			}
			last.SetEndAction(delegate
			{
				try
				{
					Dialogue exit = Evaluate(session, allowDialogue: true, out _);
					if (exit != null && DialogUIManager.Instance.StartDialogue(exit))
					{
						return;
					}
				}
				catch (Exception ex)
				{
					Log.Warn("瘾君子自动离店对话失败：" + ex.Message);
				}
				try
				{
					PlayerStore.Instance.DismissCurrentClient(callNextWhenPossible: false);
				}
				catch (Exception ex)
				{
					Log.Warn("瘾君子自动离店失败：" + ex.Message);
				}
			});
		}
		Action previousDismiss = client.OnDismiss;
		client.OnDismiss = delegate
		{
			try
			{
				if (!session.Processed)
				{
					Evaluate(session, allowDialogue: false, out _);
				}
			}
			catch (Exception ex)
			{
				Log.Warn("瘾君子离店结算失败：" + ex.Message);
			}
			if (previousDismiss != null)
			{
				previousDismiss();
			}
		};
	}

	private static void Record(Session session, GameItem item)
	{
		if (session == null || item == null)
		{
			return;
		}
		session.AnyBought = true;
		if (item.identifier == PureWhiteId || item.identifier == BlackId)
		{
			session.InjectorBought = true;
		}
		else
		{
			session.OtherBought = true;
		}
		if (item.IsTag("CIGARETTE_TAG") || item.IsTag("ALCOHOL"))
		{
			session.TobaccoBought = true;
		}
	}

	private static Dialogue Evaluate(Session session, bool allowDialogue, out string outcome)
	{
		outcome = "";
		if (session == null || session.Processed || session.Profile == null)
		{
			return null;
		}
		session.Processed = true;
		Profile profile = session.Profile;
		if (!session.AnyBought)
		{
			outcome = "未购买，计数不变";
			return null;
		}
		int before = profile.addictStreak;
		bool onlyInjectors = session.InjectorBought && !session.OtherBought;
		if (before > 0 && session.TobaccoBought)
		{
			profile.addictStreak = 0;
			Save(profile);
			outcome = "计数中购买烟酒，计数清零";
			if (!allowDialogue)
			{
				return null;
			}
			return BuildExitDialogue(profile, "exp.addict.leave.tobacco");
		}
		if (onlyInjectors)
		{
			int count = before + 1;
			if (count >= TargetCount)
			{
				string newExperience = Traits.RerollExperience(profile, AddictId);
				profile.addictStreak = 0;
				if (!string.IsNullOrEmpty(newExperience))
				{
					profile.experienceId = newExperience;
					profile.expRevealed = true;
					try
					{
						NightTraits.Sync(profile);
					}
					catch (Exception ex)
					{
						Log.Warn("瘾君子经历特质重抽失败：" + ex.Message);
					}
				}
				Save(profile);
				outcome = "连续3次，重抽经历" + (string.IsNullOrEmpty(newExperience) ? "失败" : ("→" + newExperience));
				Log.Msg("瘾君子戒断：" + profile.displayName + " 经历重抽为 " + (string.IsNullOrEmpty(newExperience) ? "（无）" : Traits.NameOf(newExperience)));
				if (!allowDialogue)
				{
					return null;
				}
				return BuildExitDialogue(profile, "exp.addict.leave.success");
			}
			profile.addictStreak = count;
			Save(profile);
			outcome = "连续购买注射器，计数=" + count;
			if (!allowDialogue)
			{
				return null;
			}
			return BuildExitDialogue(profile, "exp.addict.leave.remaining", TargetCount - count);
		}
		if (before != 0)
		{
			profile.addictStreak = 0;
			Save(profile);
			outcome = "购买其他物品，计数清零";
		}
		else
		{
			outcome = "购买其他物品，计数仍为0";
		}
		return null;
	}

	private static Dialogue BuildExitDialogue(Profile profile, string group, params object[] args)
	{
		string[] lines = TraitLines.GetLines(group);
		string[] formatted = new string[lines.Length];
		for (int i = 0; i < lines.Length; i++)
		{
			string line = lines[i] ?? "";
			if (args != null && args.Length > 0)
			{
				try
				{
					line = string.Format(CultureInfo.InvariantCulture, line, args);
				}
				catch
				{
				}
			}
			formatted[i] = line;
		}
		Dialogue last;
		Dialogue dialogue = Dlg.Chain(profile.displayName, formatted, out last);
		dialogue.priority = 7;
		last.SetEndAction(delegate
		{
			try
			{
				PlayerStore.Instance.DismissCurrentClient(callNextWhenPossible: false);
			}
			catch (Exception ex)
			{
				Log.Warn("瘾君子离店失败：" + ex.Message);
			}
		});
		return dialogue;
	}

	private static void Save(Profile profile)
	{
		try
		{
			Registry.SaveMain();
			Notebook.RefreshBook();
		}
		catch (Exception ex)
		{
			Log.Warn("瘾君子保存失败：" + ex.Message);
		}
		Log.Msg("瘾君子计数：" + profile.displayName + " 连续=" + profile.addictStreak + " 经历=" + profile.experienceId);
	}
}
