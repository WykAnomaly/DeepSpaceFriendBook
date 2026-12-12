using System;
using System.Collections.Generic;

namespace DeepSpaceFriendBook;

/// <summary>熟客销毁统一入口：手动删除与枪杀共用同一套清理。</summary>
internal static class RegularRemoval
{
	internal static bool TryRemove(Profile profile, bool allowCurrent, string source)
	{
		if (profile == null || string.IsNullOrEmpty(profile.id))
		{
			return false;
		}
		try
		{
			if (IsCurrent(profile) && !allowCurrent)
			{
				profile.pendingRemoval = true;
				ClearQueued(profile);
				ClearAppointments(profile);
				Phone.Retire(profile);
				Registry.SaveMain();
				Notebook.RefreshBook();
				Log.Msg("熟客当前在柜台，标记为遣散后销毁：" + profile.displayName + "（" + source + "）");
				return false;
			}
			Finalize(profile, source);
			return true;
		}
		catch (Exception ex)
		{
			Log.Warn("销毁熟客失败：" + ex.Message);
			return false;
		}
	}

	internal static void Finalize(Profile profile, string source = "销毁")
	{
		if (profile == null)
		{
			return;
		}
		ClearQueued(profile);
		ClearAppointments(profile);
		Phone.Retire(profile);
		Registry.Remove(profile.id);
		Notebook.RefreshBook();
		Log.Msg("熟客已销毁：" + profile.displayName + "（" + source + "）");
	}

	private static bool IsCurrent(Profile profile)
	{
		try
		{
			StoreClient client = PlayerStore.Instance?.currentClientInstance?.GetClientBlueprint();
			if (client == null)
			{
				return false;
			}
			return ActiveVisits.Get(client) == profile || client.identifier == "dsfb_c_" + profile.id;
		}
		catch
		{
			return false;
		}
	}

	private static void ClearAppointments(Profile profile)
	{
		profile.summonedDay = 0;
		profile.invitePending = false;
		profile.inviteDay = 0;
	}

	private static void ClearQueued(Profile profile)
	{
		try
		{
			StoreClientManager manager = PlayerStore.Instance?.storeClientManager;
			if (manager != null)
			{
				RemoveFromList(manager.clientStack, profile);
				RemoveFromList(manager.chemicalFeedbackStack, profile);
			}
			PlayerStore store = PlayerStore.Instance;
			if (store != null)
			{
				RemoveFuture(store, profile);
			}
		}
		catch (Exception ex)
		{
			Log.Warn("清理熟客队列失败：" + ex.Message);
		}
	}

	private static void RemoveFromList(List<StoreClient> list, Profile profile)
	{
		if (list == null)
		{
			return;
		}
		for (int i = list.Count - 1; i >= 0; i--)
		{
			StoreClient client = list[i];
			if (client == null || !Matches(client, profile))
			{
				continue;
			}
			ActiveVisits.Unbind(client);
			list.RemoveAt(i);
		}
	}

	private static bool Matches(StoreClient client, Profile profile)
	{
		if (client == null || profile == null)
		{
			return false;
		}
		if (ActiveVisits.Get(client) == profile)
		{
			return true;
		}
		string id = client.identifier ?? "";
		string pid = profile.id;
		return id == "dsfb_c_" + pid
			|| id == "rr_invite_" + pid
			|| id == "rr_gift_" + pid
			|| id.StartsWith("rr_order_" + pid + "|", StringComparison.Ordinal);
	}

	private static void RemoveFuture(PlayerStore store, Profile profile)
	{
		List<string> ids = store.futurStoreClientIdQueue;
		List<int> days = store.futurStoreClientDayQueue;
		if (ids == null)
		{
			return;
		}
		string prefix = "rr_order_" + profile.id + "|";
		for (int i = ids.Count - 1; i >= 0; i--)
		{
			if (ids[i] != null && ids[i].StartsWith(prefix, StringComparison.Ordinal))
			{
				ids.RemoveAt(i);
				if (days != null && i < days.Count)
				{
					days.RemoveAt(i);
				}
			}
		}
	}
}
