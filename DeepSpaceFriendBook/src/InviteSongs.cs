using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeepSpaceFriendBook;

/// <summary>
/// 邀请做客点歌：首次邀请选一首固定喜欢曲目；之后每次邀请 50% 老样子 / 50% 当天想听。
/// 只有当前接待的邀请客户会因播中而获得好感。
/// </summary>
internal static class InviteSongs
{
	private sealed class State
	{
		internal Profile Profile;
		internal string RequestedTrackId;
		internal bool FirstInvite;
		internal bool FavoriteRequest;
		internal bool Heard;
		internal bool Shared;
		internal bool DepartureShown;
	}

	private static readonly Dictionary<StoreClient, State> States = new Dictionary<StoreClient, State>();

	internal static string BeginInvite(StoreClient client, Profile profile)
	{
		if (client == null || profile == null)
		{
			return "";
		}
		string favorite = SongCatalog.Canonical(profile.favoriteSongId);
		bool first = string.IsNullOrEmpty(favorite);
		string requested;
		string key;
		if (first)
		{
			requested = SongCatalog.RandomId();
			profile.favoriteSongId = requested;
			profile.favoriteSongKnown = true;
			Registry.SaveMain();
			Notebook.RefreshBook();
			key = "song.invite.first";
		}
		else if (RNG.Roll(50))
		{
			requested = favorite;
			profile.favoriteSongKnown = true;
			key = "song.invite.same";
		}
		else
		{
			requested = SongCatalog.RandomOther(favorite);
			key = "song.invite.new";
		}
		State state = new State
		{
			Profile = profile,
			RequestedTrackId = requested,
			FirstInvite = first,
			FavoriteRequest = first || string.Equals(requested, favorite, StringComparison.Ordinal)
		};
		States[client] = state;
		Log.Msg("邀请点歌：" + profile.displayName + " → " + SongCatalog.DisplayName(requested) + "（" + (first ? "初次" : (state.FavoriteRequest ? "老样子" : "今天想听")) + "）");
		return Lines.GetFormat(key, SongCatalog.DisplayName(requested));
	}

	internal static void MarkShared(StoreClient client)
	{
		if (client != null && States.TryGetValue(client, out State state))
		{
			state.Shared = true;
			RefreshDeparture(client, state);
		}
	}

	internal static void OnTrackPlayed(string trackId)
	{
		try
		{
			if (PlayerStore.Instance == null || PlayerStore.Instance.currentClientInstance == null)
			{
				return;
			}
			StoreClient client = PlayerStore.Instance.currentClientInstance.GetClientBlueprint();
			if (client == null || !States.TryGetValue(client, out State state) || state.Heard)
			{
				return;
			}
			if (!string.Equals(SongCatalog.Canonical(trackId), state.RequestedTrackId, StringComparison.Ordinal))
			{
				return;
			}
			Profile profile = state.Profile;
			if (profile == null)
			{
				return;
			}
			state.Heard = true;
			profile.favor = Mathf.Clamp(profile.favor + 3, 0, 100);
			Registry.SaveMain();
			Traits.Refresh(profile);
			Notebook.RefreshBook();
			Log.Msg("邀请点歌命中：" + profile.displayName + " +3 好感（" + SongCatalog.DisplayName(state.RequestedTrackId) + "）");
			RefreshDeparture(client, state);
			Dialogue reactionLast;
			Dialogue dialogue = Dlg.Chain(profile.displayName, new string[1] { Lines.Get("song.heard") }, out reactionLast);
			dialogue.priority = 7;
			reactionLast.SetEndAction(delegate
			{
				if (client != null)
				{
					client.dismissable = true;
				}
			});
			Dlg.Interrupt(client, dialogue);
		}
		catch (Exception ex)
		{
			Log.Warn("邀请点歌判定失败：" + ex.Message);
		}
	}

	internal static void AttachDeparture(StoreClient client)
	{
		if (client == null || !States.TryGetValue(client, out State state))
		{
			return;
		}
		RefreshDeparture(client, state);
		Func<bool> previous = client.tryInterceptDismiss;
		client.tryInterceptDismiss = delegate
		{
			if (state.DepartureShown)
			{
				return previous != null && previous();
			}
			Dialogue dialogue = BuildDeparture(state);
			if (DialogUIManager.Instance.StartDialogue(dialogue))
			{
				return true;
			}
			return previous != null && previous();
		};
	}

	internal static void Forget(StoreClient client)
	{
		if (client != null)
		{
			States.Remove(client);
		}
	}

	internal static void Clear()
	{
		States.Clear();
	}

	private static void RefreshDeparture(StoreClient client, State state)
	{
		if (client == null || state == null || state.DepartureShown)
		{
			return;
		}
		client.allDoneDialogue = BuildDeparture(state);
	}

	private static Dialogue BuildDeparture(State state)
	{
		string speaker = state.Profile != null ? state.Profile.displayName : "";
		Dialogue last;
		Dialogue dialogue = Dlg.Chain(speaker, new string[1] { DepartureLine(state) }, out last);
		dialogue.priority = 7;
		dialogue.SetStartAction(delegate
		{
			state.DepartureShown = true;
		});
		last.SetEndAction(delegate
		{
			PlayerStore.Instance.DismissCurrentClient(callNextWhenPossible: false);
		});
		return dialogue;
	}

	private static string DepartureLine(State state)
	{
		if (state.Heard && state.Shared)
		{
			return Lines.Get("song.leave.both");
		}
		if (state.Heard || state.Shared)
		{
			return Lines.Get("song.leave.one");
		}
		return Lines.Get("song.leave.none");
	}
}