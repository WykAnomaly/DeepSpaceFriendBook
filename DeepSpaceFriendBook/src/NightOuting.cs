using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace DeepSpaceFriendBook;

internal sealed class NightLocation
{
	internal string Id;
	internal string Title;

	internal NightLocation(string id, string title)
	{
		Id = id;
		Title = title;
	}
}

/// <summary>
/// 主模组负责邀请数据、地点池、赴约/爽约和公开事件。
/// 外出特质效果、经验增加、零元购内容由子模根据公开 API 处理；交易相关特质由主模组处理。
/// </summary>
internal static class NightOuting
{
	private const int MaxInvites = 3;

	private const int PhonePageSize = 8;

	private static readonly Dictionary<string, List<Profile>> ArrivedPools = new Dictionary<string, List<Profile>>(StringComparer.Ordinal);

	private static readonly Dictionary<string, int> PhonePages = new Dictionary<string, int>(StringComparer.Ordinal);

	internal static event Action<string, List<Profile>> ArrivedInternal;

	internal static event Action<string, List<Profile>> ArrivedAllInternal;

	internal static event Action<string, List<Profile>> CompletedInternal;

	internal static event Action<Profile, string> MissedInternal;

	internal static event Action<Profile, int> FavorGainedInternal;

	internal static event Action<Profile, float> FavorGainedValueInternal;

	internal static List<NightLocation> Locations()
	{
		List<NightLocation> list = new List<NightLocation>();
		try
		{
			foreach (AfterhourLocation location in AfterhourLocation.GetAll())
			{
				if (location == null || string.IsNullOrEmpty(location.Id))
				{
					continue;
				}
				if (!location.IsDiscovered())
				{
					continue;
				}
				list.Add(new NightLocation(location.Id, location.GetTitle()));
			}
		}
		catch (Exception ex)
		{
			Log.Warn("读取夜间外出地点失败：" + ex.Message);
		}
		return list;
	}

	internal static NightLocation FindLocation(string id)
	{
		if (string.IsNullOrEmpty(id))
		{
			return null;
		}
		foreach (NightLocation location in Locations())
		{
			if (location.Id == id)
			{
				return location;
			}
		}
		return null;
	}

	/// <summary>今天已到场或仍在等待赴约的人数；取消的预约不计。</summary>
	internal static int DailyOutingCount(int day)
	{
		int count = 0;
		foreach (Profile profile in Registry.All)
		{
			if (profile != null && profile.nightInviteDay == day && !string.IsNullOrEmpty(profile.nightInviteLocation))
			{
				count++;
			}
		}
		return count;
	}

	/// <summary>今晚仍然有效、尚未赴约的预约名单，按预约顺序排列。</summary>
	internal static List<Profile> TodayReservations()
	{
		List<Profile> list = new List<Profile>();
		int today = Registry.Day();
		foreach (Profile profile in Registry.All)
		{
			if (profile != null && profile.nightInviteActive && profile.nightInviteDay == today)
			{
				list.Add(profile);
			}
		}
		list.Sort(delegate(Profile a, Profile b)
		{
			int order = a.nightInviteOrder.CompareTo(b.nightInviteOrder);
			if (order != 0)
			{
				return order;
			}
			return string.CompareOrdinal(a.displayName, b.displayName);
		});
		return list;
	}

	internal static string InviteError(Profile profile)
	{
		if (profile == null || profile.pendingRemoval)
		{
			return L10n.T("ui.night.invalid");
		}
		if (profile.favor < 30)
		{
			return L10n.F("ui.night.favor_low", 30);
		}
		int today = Registry.Day();
		if (profile.nightInviteActive)
		{
			return L10n.T("ui.night.already_invited");
		}
		if (profile.nightInviteDay == today)
		{
			return L10n.T("ui.night.already_invited");
		}
		if (profile.nightCooldownUntil > today)
		{
			return L10n.F("ui.night.cooldown", profile.nightCooldownUntil - today);
		}
		if (DailyOutingCount(today) >= MaxInvites)
		{
			return L10n.F("ui.night.full", MaxInvites);
		}
		if (Locations().Count == 0)
		{
			return L10n.T("ui.night.no_location");
		}
		return null;
	}

	internal static bool CanInvite(Profile profile)
	{
		return InviteError(profile) == null;
	}

	internal static string Reserve(Profile profile, string locationId)
	{
		string error = InviteError(profile);
		if (error != null)
		{
			return error;
		}
		NightLocation location = FindLocation(locationId);
		if (location == null)
		{
			return L10n.T("ui.night.no_location");
		}
		int today = Registry.Day();
		int order = 0;
		foreach (Profile item in Registry.All)
		{
			if (item != null && item.nightInviteDay == today)
			{
				order = Mathf.Max(order, item.nightInviteOrder);
			}
		}
		profile.nightInviteDay = today;
		profile.nightInviteLocation = locationId;
		profile.nightInviteActive = true;
		profile.nightInviteOrder = order + 1;
		int cooldown = NightTraits.CooldownDays(profile);
		profile.nightCooldownUntil = cooldown > 0 ? today + cooldown : 0;
		Registry.SaveMain();
		Notebook.RefreshBook();
		Log.Msg("夜间预约：" + profile.displayName + " → " + location.Title + "（CD " + cooldown + "）");
		return null;
	}

	internal static bool Cancel(Profile profile)
	{
		if (profile == null || !profile.nightInviteActive || profile.nightInviteDay != Registry.Day())
		{
			return false;
		}
		profile.nightInviteActive = false;
		profile.nightInviteLocation = "";
		Registry.SaveMain();
		Notebook.RefreshBook();
		Log.Msg("夜间预约取消：" + profile.displayName);
		return true;
	}

	internal static void ResolveArrival(string locationId)
	{
		if (string.IsNullOrEmpty(locationId))
		{
			return;
		}
		int today = Registry.Day();
		List<Profile> arrived = new List<Profile>();
		foreach (Profile profile in Registry.All)
		{
			if (profile != null && profile.nightInviteActive && profile.nightInviteDay == today && profile.nightInviteLocation == locationId)
			{
				arrived.Add(profile);
			}
		}
		if (arrived.Count == 0)
		{
			return;
		}
		if (locationId == "commission_room")
		{
			// 会客室按邀请顺序摆放立绘；其它地点保持原有的 Registry 顺序，
			// 不改变垃圾场、零元购商场等既有到达事件顺序。
			Dictionary<string, int> registryOrder = new Dictionary<string, int>(StringComparer.Ordinal);
			int registryIndex = 0;
			foreach (Profile item in Registry.All)
			{
				if (item != null && !string.IsNullOrEmpty(item.id) && !registryOrder.ContainsKey(item.id))
				{
					registryOrder[item.id] = registryIndex++;
				}
			}
			arrived.Sort(delegate(Profile a, Profile b)
			{
				int order = a.nightInviteOrder.CompareTo(b.nightInviteOrder);
				if (order != 0)
				{
					return order;
				}
				registryOrder.TryGetValue(a.id, out int indexA);
				registryOrder.TryGetValue(b.id, out int indexB);
				return indexA.CompareTo(indexB);
			});
		}
		foreach (Profile profile in arrived)
		{
			if (profile != null)
			{
				profile.nightInviteActive = false;
			}
		}
		ArrivedPools[locationId] = arrived;
		Registry.SaveMain();
		Notebook.RefreshBook();
		try
		{
			ArrivedInternal?.Invoke(locationId, arrived);
			ArrivedAllInternal?.Invoke(locationId, arrived);
		}
		catch (Exception ex)
		{
			Log.Warn("夜间到达事件失败：" + ex.Message);
		}
	}

	internal static void ResolveLeave(string locationId)
	{
		if (string.IsNullOrEmpty(locationId) || !ArrivedPools.TryGetValue(locationId, out List<Profile> arrived))
		{
			return;
		}
		ArrivedPools.Remove(locationId);
		try
		{
			CompletedInternal?.Invoke(locationId, arrived);
		}
		catch (Exception ex)
		{
			Log.Warn("夜间返回事件失败：" + ex.Message);
		}
		// 到达时已冻结本次随行快照；好感与特质刷新在离店后结算，
		// 避免本次外出中刚解锁的特质反过来参与本次外出。
		try
		{
			int outingPerfume = OutingPerfume.ActiveInfluence;
			float favorMultiplier = OutingPerfume.FavorGainMultiplier;
			if (outingPerfume != OutingPerfume.None)
			{
				Log.Msg("外出香水效果生效：" + outingPerfume + "（好感倍率 x" + Favor.Format(favorMultiplier) + "）");
			}
			List<KeyValuePair<Profile, float>> favorGains = new List<KeyValuePair<Profile, float>>();
			foreach (Profile arrivedProfile in arrived)
			{
				if (arrivedProfile == null)
				{
					continue;
				}
				float beforeFavor = arrivedProfile.favor;
				arrivedProfile.favor = Mathf.Clamp(arrivedProfile.favor + (float)Settings.NightFavorAttend * favorMultiplier, 0f, 100f);
				float gained = arrivedProfile.favor - beforeFavor;
				if (gained > 0f)
				{
					favorGains.Add(new KeyValuePair<Profile, float>(arrivedProfile, gained));
				}
				ApplyTraitRefresh(arrivedProfile);
				Log.Msg("夜间赴约：" + arrivedProfile.displayName + " → " + locationId + "（好感 +" + Favor.Format(gained) + " → " + Favor.Format(arrivedProfile.favor) + "）");
			}
			Registry.SaveMain();
			Notebook.RefreshBook();
			foreach (KeyValuePair<Profile, float> gain in favorGains)
			{
				FavorGainedValueInternal?.Invoke(gain.Key, gain.Value);
				int rounded = Mathf.RoundToInt(gain.Value);
				if (rounded != 0)
				{
					FavorGainedInternal?.Invoke(gain.Key, rounded);
				}
			}
		}
		catch (Exception ex)
		{
			Log.Warn("回店结算夜间赴约失败：" + ex.Message);
		}
	}

	internal static List<Profile> ArrivedAt(string locationId)
	{
		if (!string.IsNullOrEmpty(locationId) && ArrivedPools.TryGetValue(locationId, out List<Profile> arrived))
		{
			return new List<Profile>(arrived);
		}
		return new List<Profile>();
	}

	internal static void Reset()
	{
		ArrivedPools.Clear();
	}

	internal static void ResolveDayEnd()
	{
		int today = Registry.Day();
		bool changed = false;
		foreach (Profile profile in Registry.All)
		{
			if (profile == null || !profile.nightInviteActive || profile.nightInviteDay > today)
			{
				continue;
			}
			profile.nightInviteActive = false;
			string missedLocation = profile.nightInviteLocation ?? "";
			profile.nightInviteLocation = "";
			profile.favor = Mathf.Clamp(profile.favor - Settings.NightFavorMiss, 0, 100);
			ApplyTraitRefresh(profile);
			changed = true;
			Log.Msg("夜间爽约：" + profile.displayName + "（好感 -" + Settings.NightFavorMiss + "）");
			Notify(L10n.F("ui.night.missed", profile.displayName));
			try
			{
				MissedInternal?.Invoke(profile, missedLocation);
			}
			catch (Exception ex)
			{
				Log.Warn("夜间爽约事件失败：" + ex.Message);
			}
		}
		if (changed)
		{
			Registry.SaveMain();
			Notebook.RefreshBook();
		}
	}

	private static void ApplyTraitRefresh(Profile profile)
	{
		try
		{
			Traits.Refresh(profile);
		}
		catch (Exception ex)
		{
			Log.Warn("夜间好感后刷新特质失败：" + ex.Message);
		}
	}

	internal static bool PhoneHasMultiplePages()
	{
		return Locations().Count > PhonePageSize;
	}

	internal static void ResetPhoneState(Profile profile)
	{
		if (profile != null && !string.IsNullOrEmpty(profile.id))
		{
			PhonePages.Remove(profile.id);
		}
	}

	internal static string PhoneMenu(Profile profile)
	{
		StringBuilder text = new StringBuilder();
		text.Append(L10n.T("ui.night.phone_menu")).Append('\n');
		List<NightLocation> locations = Locations();
		int pageCount = PhonePageCount(locations.Count);
		int page = PhonePageFor(profile, pageCount);
		if (pageCount > 1)
		{
			text.Append(L10n.F("ui.night.phone_page", page + 1, pageCount)).Append('\n');
		}
		int start = page * PhonePageSize;
		int end = Math.Min(start + PhonePageSize, locations.Count);
		for (int i = start; i < end; i++)
		{
			text.Append(i - start + 1).Append(". ").Append(locations[i].Title).Append('\n');
		}
		if (pageCount > 1)
		{
			text.Append((page + 1 < pageCount) ? L10n.T("ui.night.phone_next_page") : L10n.T("ui.night.phone_first_page")).Append('\n');
		}
		text.Append(L10n.T("ui.night.phone_cancel"));
		return text.ToString();
	}

	internal static void HandlePhone(Profile profile, string code)
	{
		if (profile == null)
		{
			return;
		}
		if (string.IsNullOrEmpty(code))
		{
			PhonePages[profile.id] = 0;
			string error = InviteError(profile);
			PhoneDtmfBridge.Reply(profile, (error != null) ? (error + "\n" + PhoneMenu(profile)) : PhoneMenu(profile), hangUp: false);
			return;
		}
		if (code == "9")
		{
			PhonePages.Remove(profile.id);
			if (Cancel(profile))
			{
				PhoneDtmfBridge.Reply(profile, L10n.T("ui.night.phone_cancelled"), hangUp: true);
			}
			else
			{
				PhoneDtmfBridge.Reply(profile, L10n.T("ui.night.no_active_invite"), hangUp: true);
			}
			return;
		}
		List<NightLocation> locations = Locations();
		int pageCount = PhonePageCount(locations.Count);
		if (code == "0")
		{
			if (pageCount > 1)
			{
				int currentPage = PhonePageFor(profile, pageCount);
				PhonePages[profile.id] = (currentPage + 1) % pageCount;
				PhoneDtmfBridge.Reply(profile, PhoneMenu(profile), hangUp: false);
				return;
			}
			PhoneDtmfBridge.Reply(profile, L10n.T("ui.night.phone_invalid") + "\n" + PhoneMenu(profile), hangUp: false);
			return;
		}
		int choice;
		if (!int.TryParse(code, out choice) || choice < 1 || choice > PhonePageSize)
		{
			PhoneDtmfBridge.Reply(profile, L10n.T("ui.night.phone_invalid") + "\n" + PhoneMenu(profile), hangUp: false);
			return;
		}
		int locationIndex = PhonePageFor(profile, pageCount) * PhonePageSize + choice - 1;
		if (locationIndex >= locations.Count)
		{
			PhoneDtmfBridge.Reply(profile, L10n.T("ui.night.phone_invalid") + "\n" + PhoneMenu(profile), hangUp: false);
			return;
		}
		string error2 = Reserve(profile, locations[locationIndex].Id);
		if (error2 != null)
		{
			PhonePages.Remove(profile.id);
			PhoneDtmfBridge.Reply(profile, error2, hangUp: true);
			return;
		}
		PhonePages.Remove(profile.id);
		PhoneDtmfBridge.Reply(profile, L10n.F("ui.night.phone_reserved", locations[locationIndex].Title), hangUp: true);
	}

	private static int PhonePageCount(int locationCount)
	{
		int pages = (locationCount + PhonePageSize - 1) / PhonePageSize;
		return (pages > 0) ? pages : 1;
	}

	private static int PhonePageFor(Profile profile, int pageCount)
	{
		if (pageCount < 1)
		{
			pageCount = 1;
		}
		int page = 0;
		if (profile != null && !string.IsNullOrEmpty(profile.id))
		{
			PhonePages.TryGetValue(profile.id, out page);
			if (page < 0)
			{
				page = 0;
			}
			page %= pageCount;
			PhonePages[profile.id] = page;
		}
		return page;
	}

	internal static void OpenTopic(Profile profile)
	{
		if (DialogueGate.IsCustomerTalking())
		{
			return;
		}
		string error = InviteError(profile);
		if (error != null)
		{
			Notify(error);
			return;
		}
		try
		{
			Dialogue dialogue = new Dialogue().SetText(profile.displayName, L10n.F("ui.night.topic", profile.displayName));
			dialogue.SetEndAction(delegate
			{
				OpenSelector(profile);
			});
			DialogUIManager.Instance.StartDialogue(dialogue);
		}
		catch (Exception ex)
		{
			Log.Warn("夜间邀请话题失败：" + ex.Message);
			OpenSelector(profile);
		}
	}

	internal static void OpenSelector(Profile profile)
	{
		string error = InviteError(profile);
		if (error != null)
		{
			Notify(error);
			return;
		}
		if (CustomUIManager.Instance == null)
		{
			Notify(L10n.T("ui.night.ui_unavailable"));
			return;
		}
		List<NightLocation> locations = Locations();
		CustomUIWindow window = null;
		CustomUIBuilder builder = CustomUIManager.Instance.CreateWindow("dsfb_night_invite", L10n.T("ui.night.invite_title"), "meta").SetCloseOnEscape();
		builder.AddLabel(L10n.F("ui.night.invite_body", profile.displayName, MaxInvites));
		foreach (NightLocation location in locations)
		{
			NightLocation captured = location;
			builder.AddButton(captured.Title, delegate
			{
				string reserveError = Reserve(profile, captured.Id);
				if (reserveError != null)
				{
					Notify(reserveError);
				}
				else
				{
					Notify(L10n.F("ui.night.reserved", captured.Title));
					window?.Close();
				}
			});
		}
		builder.AddSeparator(null, 4);
		builder.AddButton(L10n.T("ui.night.close"), delegate
		{
			window?.Close();
		});
		window = builder.Show();
		WindowFit.FitHeight(window);
	}

	private static void Notify(string text)
	{
		try
		{
			StoreUIManager.Instance.Notify(text);
		}
		catch
		{
		}
	}
}

