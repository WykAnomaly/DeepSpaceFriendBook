using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeepSpaceFriendBook;

/// <summary>
/// 回店后汇总本次夜间外出获得经验/升级的特质。
/// 经验由子模组通过 DSFBApi 增加；这里只收集公开的收入事件。
/// </summary>
internal static class NightSummary
{
	private static readonly List<NightTraitExperienceGain> Entries = new List<NightTraitExperienceGain>();
	private static readonly List<KeyValuePair<string, float>> FavorEntries = new List<KeyValuePair<string, float>>();
	private static bool _installed;
	private static bool _active;
	private static bool _pending;
	private static string _locationTitle;

	internal static void Install()
	{
		if (_installed)
		{
			return;
		}
		_installed = true;
		DSFBApi.NightOutingArrivedAll += OnArrived;
		DSFBApi.NightTraitExperienceGained += OnExperience;
		NightOuting.FavorGainedValueInternal += OnFavor;
		DSFBApi.NightOutingCompleted += OnCompleted;
		ModHook.OnAfterhourLeaveLate += OnAfterhourLeaveLate;
	}

	private static void OnArrived(string locationId, List<ProfileView> profiles)
	{
		Entries.Clear();
		FavorEntries.Clear();
		_locationTitle = locationId;
		_active = true;
	}

	private static void OnFavor(Profile profile, float amount)
	{
		if (_active && profile != null && amount > 0f)
		{
			FavorEntries.Add(new KeyValuePair<string, float>(profile.displayName, amount));
		}
	}

	private static void OnExperience(NightTraitExperienceGain gain)
	{
		if (_active && gain != null)
		{
			Entries.Add(gain);
		}
	}

	private static void OnCompleted(NightOutingResult result)
	{
		if (!_active)
		{
			return;
		}
		if (result != null && !string.IsNullOrEmpty(result.LocationTitle))
		{
			_locationTitle = result.LocationTitle;
		}
		_pending = true;
	}

	private static void OnAfterhourLeaveLate(string locationId)
	{
		// 原版顺序：OnReturningStoreLate 先于 OnAfterhourLeaveLate。
		// 这里在 ResolveLeave 之后、经验事件加完之后展示。
		if (_pending)
		{
			_pending = false;
			Show();
		}
	}

	private static void Show()
	{
		if (!_active)
		{
			return;
		}
		_active = false;
		if ((Entries.Count == 0 && FavorEntries.Count == 0) || CustomUIManager.Instance == null)
		{
			Entries.Clear();
			FavorEntries.Clear();
			return;
		}
		try
		{
			CustomUIBuilder builder = CustomUIManager.Instance.CreateWindow("dsfb_night_summary", L10n.T("ui.night_summary.title"), "meta").SetCloseOnEscape();
			builder.SetSize(620f, 460f).SetPosition(new Vector2(0f, 80f));
			builder.AddHeader(L10n.T("ui.night_summary.title"));
			if (!string.IsNullOrEmpty(_locationTitle))
			{
				builder.AddLabel(L10n.F("ui.night_summary.location", _locationTitle));
			}
			foreach (KeyValuePair<string, float> favor in FavorEntries)
			{
				builder.AddLabel(L10n.F("ui.night_summary.favor_row", favor.Key, Favor.Format(favor.Value)));
			}
			foreach (NightTraitExperienceGain gain in Entries)
			{
				if (gain == null)
				{
					continue;
				}
				string profileName = gain.Profile != null ? gain.Profile.DisplayName : "";
				string traitName = string.IsNullOrEmpty(gain.TraitName) ? gain.TraitId : gain.TraitName;
				string row = L10n.F("ui.night_summary.row", profileName, traitName, gain.Amount);
				if (gain.LeveledUp)
				{
					row += "  " + L10n.F("ui.night_summary.levelup", gain.OldLevel, gain.NewLevel);
				}
				builder.AddLabel(row);
			}
			builder.Show();
		}
		catch (Exception ex)
		{
			Log.Warn("显示外出总结失败：" + ex.Message);
		}
		Entries.Clear();
		FavorEntries.Clear();
	}
}
