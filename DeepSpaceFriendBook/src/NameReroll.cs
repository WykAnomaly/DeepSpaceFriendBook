using System;
using System.Collections.Generic;

namespace DeepSpaceFriendBook;

/// <summary>
/// 模组菜单的“重新随机名字”动作。已有姓名文化的熟客沿用该文化；没有记录的按当前启用的姓名池回退。
/// </summary>
internal static class NameReroll
{
	private static readonly string[] ProfileClientPrefixes = new string[5]
	{
		"dsfb_c_",
		"dsfb_commission_",
		"dsfb_shop_",
		"rr_invite_",
		"rr_gift_"
	};

	internal static void Run()
	{
		try
		{
			List<Profile> profiles = new List<Profile>(Registry.All);
			int changed = 0;
			int skipped = 0;
			foreach (Profile profile in profiles)
			{
				if (profile == null || string.IsNullOrEmpty(profile.displayName) || profile.pendingRemoval)
				{
					continue;
				}
				string oldName = profile.displayName;
				string nextName = "";
				if (!string.IsNullOrEmpty(profile.nameCulture))
				{
					nextName = Names.PickNameForCulture(profile.nameCulture, profile.Female, oldName, out bool cultureKnown);
					if (!cultureKnown)
					{
						nextName = Names.PickNameFromCurrentPools(profile.Female, profile.faction, oldName);
					}
				}
				else
				{
					nextName = Names.PickNameFromCurrentPools(profile.Female, profile.faction, oldName);
				}
				if (string.IsNullOrEmpty(nextName) || nextName == oldName)
				{
					skipped++;
					continue;
				}
				profile.displayName = nextName;
				changed++;
			}
			if (changed > 0)
			{
				Registry.SaveMain();
				Notebook.RefreshBook();
				RefreshClientNames();
				Phone.RefreshContactNames();
			}
			Log.Msg("重新随机熟客名字：" + changed + " 位成功，" + skipped + " 位跳过（共 " + profiles.Count + " 位）。");
			if (changed > 0)
			{
				Notify(L10n.F("ui.reroll_names.done", changed));
			}
			else
			{
				Notify(L10n.T("ui.reroll_names.none"));
			}
		}
		catch (Exception ex)
		{
			Log.Error("重新随机熟客名字失败", ex);
			Notify(L10n.T("ui.reroll_names.none"));
		}
	}

	private static void RefreshClientNames()
	{
		try
		{
			PlayerStore store = PlayerStore.Instance;
			if (store == null)
			{
				return;
			}
			StoreClientManager manager = store.storeClientManager;
			if (manager != null)
			{
				RefreshClientStack(manager.clientStack);
				RefreshClientStack(manager.chemicalFeedbackStack);
			}
			if (store.currentClientInstance != null)
			{
				RefreshClient(store.currentClientInstance.GetClientBlueprint());
			}
		}
		catch (Exception ex)
		{
			Log.Warn("刷新熟客队列姓名失败：" + ex.Message);
		}
	}

	private static void RefreshClientStack(List<StoreClient> stack)
	{
		if (stack == null)
		{
			return;
		}
		foreach (StoreClient client in stack)
		{
			RefreshClient(client);
		}
	}

	private static void RefreshClient(StoreClient client)
	{
		Profile profile = ClientOwner(client);
		if (profile == null || string.IsNullOrEmpty(profile.displayName))
		{
			return;
		}
		client.displayName = profile.displayName;
		client.realName = profile.displayName;
	}

	private static Profile ClientOwner(StoreClient client)
	{
		if (client == null || string.IsNullOrEmpty(client.identifier))
		{
			return null;
		}
		Profile bound = ActiveVisits.Get(client);
		if (bound != null)
		{
			return bound;
		}
		foreach (string prefix in ProfileClientPrefixes)
		{
			if (client.identifier.StartsWith(prefix, StringComparison.Ordinal))
			{
				Profile profile = Registry.Get(client.identifier.Substring(prefix.Length));
				if (profile != null)
				{
					return profile;
				}
			}
		}
		return null;
	}

	private static void Notify(string text)
	{
		try
		{
			if (StoreUIManager.Instance != null)
			{
				StoreUIManager.Instance.Notify(text);
			}
		}
		catch
		{
		}
	}
}
