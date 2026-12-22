using System;
using HarmonyLib;

namespace DeepSpaceFriendBook;

/// <summary>
/// 下一次外出的香水增益状态。取值沿用原版 StoreClient.perfumeInfluence：
/// 1 = 神经活性香水（外出好感 x1.5），2 = 费洛蒙香水（外出好感 x2）。
/// 待生效标记只保留到当天，首次到达夜间地点时转入本次外出状态；次日醒来清空。
/// 外出途中使用时直接作用于本次外出，不再留到下一次。
/// </summary>
internal static class OutingPerfume
{
	internal const int None = 0;

	internal const int Neuroactive = 1;

	internal const int Pheromone = 2;

	private const string StateKey = "outing_perfume_v1";

	private const string DayKey = "outing_perfume_day_v1";

	private static int _pendingInfluence;

	private static int _pendingDay = -1;

	private static int _activeInfluence;

	private static bool _outInProgress;

	private static bool _loaded;

	internal static event Action ActiveChanged;

	internal static int PendingInfluence
	{
		get
		{
			EnsureLoaded();
			ExpireIfNeeded();
			return _pendingInfluence;
		}
	}

	internal static int ActiveInfluence
	{
		get
		{
			EnsureLoaded();
			return _activeInfluence;
		}
	}

	internal static bool HasPending
	{
		get
		{
			return PendingInfluence != None;
		}
	}

	internal static bool HasActive
	{
		get
		{
			return ActiveInfluence != None;
		}
	}

	internal static bool InOuting
	{
		get
		{
			EnsureLoaded();
			return _outInProgress;
		}
	}

	/// <summary>本次外出的好感结算倍率：1 为 1.5 倍，2 为 2 倍。</summary>
	internal static float FavorGainMultiplier
	{
		get
		{
			int influence = ActiveInfluence;
			if (influence == Neuroactive)
			{
				return 1.5f;
			}
			if (influence == Pheromone)
			{
				return 2f;
			}
			return 1f;
		}
	}

	internal static void LoadState()
	{
		_loaded = true;
		_pendingInfluence = None;
		_pendingDay = -1;
		_activeInfluence = None;
		_outInProgress = false;
		try
		{
			_pendingInfluence = Clamp(ModHelper.GetModDataInt(Const.ModId, StateKey));
			_pendingDay = ModHelper.GetModDataInt(Const.ModId, DayKey, -1);
			if (ExpireIfNeeded())
			{
				SaveState();
			}
		}
		catch (Exception ex)
		{
			Log.Warn("读取外出香水状态失败：" + ex.Message);
		}
	}

	internal static void ResetAll()
	{
		_loaded = true;
		_pendingInfluence = None;
		_pendingDay = -1;
		_outInProgress = false;
		SetActiveInfluence(None);
		SaveState();
	}

	internal static void SetInfluence(int influence)
	{
		EnsureLoaded();
		int value = Clamp(influence);
		if (_outInProgress)
		{
			// 已在外出地点：立即作用于本次外出，不再留作下一次。
			_pendingInfluence = None;
			_pendingDay = -1;
			SaveState();
			SetActiveInfluence(value);
			return;
		}
		_pendingInfluence = value;
		_pendingDay = (_pendingInfluence != None) ? Registry.Day() : -1;
		SaveState();
	}

	internal static void Clear()
	{
		SetInfluence(None);
	}

	/// <summary>首次到达本次夜间外出的地点时调用；不论有没有同行熟客都会消耗待生效标记。</summary>
	internal static void BeginOuting(string locationId)
	{
		EnsureLoaded();
		if (_outInProgress)
		{
			return;
		}
		_outInProgress = true;
		if (ExpireIfNeeded())
		{
			SaveState();
		}
		int active = _pendingInfluence;
		_pendingInfluence = None;
		_pendingDay = -1;
		if (active != None)
		{
			SaveState();
			Log.Msg("外出香水生效：" + active + "（" + locationId + "）");
		}
		SetActiveInfluence(active);
	}

	internal static void EndOuting()
	{
		EnsureLoaded();
		_outInProgress = false;
		SetActiveInfluence(None);
	}

	internal static void EndOuting(string locationId)
	{
		EndOuting();
	}

	internal static void OnWakingUp()
	{
		EnsureLoaded();
		_outInProgress = false;
		SetActiveInfluence(None);
		if (ExpireIfNeeded())
		{
			SaveState();
			Log.Msg("外出香水标记已过期");
		}
	}

	private static bool ExpireIfNeeded()
	{
		if (_pendingInfluence == None)
		{
			if (_pendingDay != -1)
			{
				_pendingDay = -1;
				return true;
			}
			return false;
		}
		int today = Registry.Day();
		if (today > 0 && _pendingDay != today)
		{
			_pendingInfluence = None;
			_pendingDay = -1;
			return true;
		}
		return false;
	}

	private static void EnsureLoaded()
	{
		if (!_loaded)
		{
			LoadState();
		}
	}

	private static int Clamp(int influence)
	{
		return Math.Max(None, Math.Min(Pheromone, influence));
	}

	private static void SetActiveInfluence(int influence)
	{
		if (_activeInfluence == influence)
		{
			return;
		}
		_activeInfluence = influence;
		try
		{
			ActiveChanged?.Invoke();
		}
		catch (Exception ex)
		{
			Log.Warn("通知外出香水变化失败：" + ex.Message);
		}
	}

	private static void SaveState()
	{
		try
		{
			ModHelper.SetModDataInt(Const.ModId, StateKey, _pendingInfluence);
			ModHelper.SetModDataInt(Const.ModId, DayKey, _pendingDay);
		}
		catch (Exception ex)
		{
			Log.Warn("保存外出香水状态失败：" + ex.Message);
		}
	}
}

/// <summary>
/// 给原版香水追加“切换”操作：不改原版激活回调，只在切换时消耗一次并记录下次外出状态。
/// </summary>
internal static class OutingPerfumeToggle
{
	internal static void Attach(GameItem item, int influence)
	{
		if (item == null)
		{
			return;
		}
		item.mayToggleSlotItemFunc += CanToggle;
		item.canToggleSlotItemFunc += CanToggle;
		item.onToggleSlotItemFunc += delegate(GameItem s, GameInventory _, SlotMarker _)
		{
			OnToggle(s, influence);
		};
	}

	private static bool CanToggle(GameItem item, GameInventory inventory, SlotMarker marker)
	{
		return item != null && GeneralHelper.IsItemOwned(item) && UseCountHelper.CanUse(item);
	}

	private static void OnToggle(GameItem item, int influence)
	{
		if (item == null || !GeneralHelper.IsItemOwned(item) || !UseCountHelper.CanUse(item))
		{
			return;
		}
		try
		{
			OutingPerfume.SetInfluence(influence);
			Log.Msg("外出香水状态：" + influence + "（" + item.identifier + "，" + (OutingPerfume.InOuting ? "本次外出" : "下一次外出") + "）");
			UseCountHelper.Use(item);
			if (AudioManager.Instance != null)
			{
				AudioManager.Instance.Play2("perfume_spray");
			}
		}
		catch (Exception ex)
		{
			Log.Warn("切换外出香水失败：" + ex.Message);
		}
	}
}

[HarmonyPatch(typeof(AmenitiesItemDirectory), "InitNeuroactivePerfumeSpray")]
internal static class PatchOutingPerfumeNeuroactive
{
	private static void Postfix(GameItem item)
	{
		try
		{
			OutingPerfumeToggle.Attach(item, OutingPerfume.Neuroactive);
		}
		catch (Exception ex)
		{
			Log.Warn("追加神经活性香水切换操作失败：" + ex.Message);
		}
	}
}

[HarmonyPatch(typeof(AmenitiesItemDirectory), "PheromonePerfume")]
internal static class PatchOutingPerfumePheromone
{
	private static void Postfix(GameItem __result)
	{
		try
		{
			OutingPerfumeToggle.Attach(__result, OutingPerfume.Pheromone);
		}
		catch (Exception ex)
		{
			Log.Warn("追加费洛蒙香水切换操作失败：" + ex.Message);
		}
	}
}
