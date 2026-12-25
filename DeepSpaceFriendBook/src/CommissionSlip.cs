using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeepSpaceFriendBook;

/// <summary>
/// 委托单物品。委托状态在 CommissionSystem，物品本身记录当前委托的展示信息。
/// </summary>
internal static class CommissionSlip
{
	private static ModItemDirectory _dir;
	private static bool _itemReady;

	internal static bool ItemReady => _itemReady;

	internal static void Register(ModItemDirectory directory)
	{
		try
		{
			if (directory != null)
			{
				_dir = directory;
			}
			EnsureItem();
		}
		catch (Exception ex)
		{
			Log.Error("注册委托单失败", ex);
		}
	}

	private static void EnsureItem()
	{
		if (_dir == null)
		{
			_dir = Notebook.LocateDirectory();
		}
		if (_dir == null)
		{
			return;
		}
		try
		{
			if (_dir.factoryDictionary != null && (!_itemReady || !_dir.Has(Const.CommissionSlipItemId)))
			{
				_dir.Remove(Const.CommissionSlipItemId);
				_itemReady = _dir.Add(Const.CommissionSlipItemId, CreateItem);
				if (_itemReady)
				{
					Log.Msg("委托单物品已注册：" + Const.CommissionSlipItemId);
				}
			}
		}
		catch (Exception ex)
		{
			Log.Error("注册委托单物品失败", ex);
		}
	}

	private static GameItem CreateItem()
	{
		GameItem item = ItemDirectory.CreateEmptyItem(Const.CommissionSlipItemId);
		ApplyFields(item);
		return item;
	}

	private static void ApplyFields(GameItem item)
	{
		if (item == null)
		{
			return;
		}
		CommissionDef activeDef = CommissionSystem.ActiveDef;
		item.name = activeDef != null ? L10n.F("ui.commission.slip.named", activeDef.Name) : L10n.T("ui.commission.slip.name");
		item.shortDescription = Summary(activeDef);
		item.flavorText = L10n.T("ui.commission.slip.flavor");
		item.SetSpriteAndShape("Items/items_misc", "card_wild");
		item.SetGameItemType("DOCUMENT");
		item.EnableTag("IMPORTANT_TAG");
		item.unitValue = 0L;
	}

	private static string Summary(CommissionDef activeDef)
	{
		string summary = Settings.CommissionDetailDetailed ? CommissionSystem.ActiveDetailedSummary() : CommissionSystem.ActiveSummary();
		string formLine = FormAvailability(activeDef);
		if (!string.IsNullOrEmpty(formLine))
		{
			summary = string.IsNullOrEmpty(summary) ? formLine : summary + "\n" + formLine;
		}
		return string.IsNullOrEmpty(summary) ? L10n.T("ui.commission.slip.empty") : summary;
	}

	/// <summary>物品提示条在拼装描述前按当前设置重算，避免旧委托单沿用创建时的文字。</summary>
	internal static void RefreshTooltip(RichTextBuilder builder, GameItem item)
	{
		try
		{
			if (item != null && item.identifier == Const.CommissionSlipItemId)
			{
				item.shortDescription = Summary(CommissionSystem.ActiveDef);
			}
		}
		catch (Exception ex)
		{
			Log.Warn("刷新委托单提示失败：" + ex.Message);
		}
	}

	private static string FormAvailability(CommissionDef def)
	{
		if (def == null)
		{
			return "";
		}
		bool handover = def.HasForm("handover");
		bool meet = def.HasForm("meet");
		if (handover && meet)
		{
			return L10n.T("ui.commission.form_available_both");
		}
		if (meet)
		{
			return L10n.T("ui.commission.form_available_meet");
		}
		if (handover)
		{
			return L10n.T("ui.commission.form_available_handover");
		}
		return "";
	}

	internal static void RefreshFields()
	{
		try
		{
			EmporiumEntry instance = EmporiumEntry.Instance;
			if (instance != null)
			{
				foreach (GameItem item in instance.GetAllItems())
				{
					if (item != null && item.identifier == Const.CommissionSlipItemId)
					{
						ApplyFields(item);
					}
				}
			}
			foreach (GameItem item in HomeTable.GetItems())
			{
				if (item != null && item.identifier == Const.CommissionSlipItemId)
				{
					ApplyFields(item);
				}
			}
		}
		catch (Exception ex)
		{
			Log.Warn("刷新委托单描述失败：" + ex.Message);
		}
	}

	internal static bool HasItem()
	{
		try
		{
			EmporiumEntry instance = EmporiumEntry.Instance;
			if (instance != null)
			{
				HashSet<GameItem> trashed = TrashedItems(instance);
				foreach (GameItem item in instance.GetAllItems())
				{
					if (item != null && item.identifier == Const.CommissionSlipItemId && !trashed.Contains(item))
					{
						return true;
					}
				}
			}
			foreach (GameItem item in HomeTable.GetItems())
			{
				if (item != null && item.identifier == Const.CommissionSlipItemId)
				{
					return true;
				}
			}
			return false;
		}
		catch
		{
			return false;
		}
	}

	private static HashSet<GameItem> TrashedItems(EmporiumEntry instance)
	{
		HashSet<GameItem> result = new HashSet<GameItem>();
		try
		{
			if (instance == null || instance.trashInvElement == null)
			{
				return result;
			}
			List<GameItem> items = new List<GameItem>();
			GraphUtils.CollectAllChildrenType(instance.trashInvElement, items);
			foreach (GameItem item in items)
			{
				if (item != null)
				{
					result.Add(item);
				}
			}
		}
		catch
		{
		}
		return result;
	}

	internal static GameItem NewItem(bool owned)
	{
		try
		{
			EnsureItem();
			GameItem item = DirectoryMaster.Item(Const.CommissionSlipItemId, owned);
			if (item != null)
			{
				ApplyFields(item);
				GeneralHelper.SetItemOwned(item, owned);
				if (item.uniqueId == 0 && PlayerStore.Instance != null)
				{
					item.uniqueId = PlayerStore.Instance.GetUniqueID();
				}
			}
			return item;
		}
		catch (Exception ex)
		{
			Log.Warn("生成委托单失败：" + ex.Message);
			return null;
		}
	}

	/// <summary>发起对话开始时把委托单以未拥有状态摆到前台柜台；顾客离场时原版会清掉未拥有物品。</summary>
	internal static bool PlaceUnownedOnCounter()
	{
		try
		{
			EmporiumEntry instance = EmporiumEntry.Instance;
			if (instance == null || instance.frontInvinvElement == null)
			{
				return false;
			}
			GameItem item = NewItem(owned: false);
			if (item == null)
			{
				return false;
			}
			int remaining = GraphUtils.TryAcceptAllMid(instance.frontInvinvElement, item);
			if (remaining > 0)
			{
				remaining = GraphUtils.TryAcceptAll(instance.frontInvinvElement, item);
			}
			if (remaining > 0 && instance.backInvinvElement != null)
			{
				remaining = GraphUtils.TryAcceptAll(instance.backInvinvElement, item);
			}
			if (remaining > 0)
			{
				Log.Warn("委托单无法摆上柜台（剩余 " + remaining + "）");
				if (item.parentInventory == null)
				{
					item.Destroy();
				}
				return false;
			}
			return true;
		}
		catch (Exception ex)
		{
			Log.Warn("生成未拥有委托单失败：" + ex.Message);
			return false;
		}
	}

	/// <summary>接取时把场上现有的委托单转为已拥有；若单子已丢失则返回 false。</summary>
	internal static bool ClaimOffer()
	{
		try
		{
			EmporiumEntry instance = EmporiumEntry.Instance;
			if (instance == null)
			{
				return false;
			}
			GameItem chosen = null;
			HashSet<GameItem> trashed = TrashedItems(instance);
			foreach (GameItem item in instance.GetAllItems())
			{
				if (item == null || item.identifier != Const.CommissionSlipItemId || trashed.Contains(item))
				{
					continue;
				}
				if (!GeneralHelper.IsItemOwned(item))
				{
					chosen = item;
					break;
				}
				if (chosen == null)
				{
					chosen = item;
				}
			}
			if (chosen == null)
			{
				return false;
			}
			GeneralHelper.SetItemOwned(chosen, true);
			return true;
		}
		catch (Exception ex)
		{
			Log.Warn("接取委托单失败：" + ex.Message);
			return false;
		}
	}

	internal static void Give()
	{
		try
		{
			if (HasItem())
			{
				return;
			}
			GameItem item = NewItem(owned: true);
			if (item == null)
			{
				return;
			}
			if (!Drop.IntoStore(item))
			{
				Log.Warn("委托单无处可放");
				item.Destroy();
			}
		}
		catch (Exception ex)
		{
			Log.Warn("发放委托单失败：" + ex.Message);
		}
	}
}
