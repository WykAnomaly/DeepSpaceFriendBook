using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeepSpaceFriendBook;

/// <summary>
/// 住宅桌面的常驻可交互物品栏；委托与未来的家庭聚会共用。
/// 窗口尺寸与位置跟随原版后柜台；离开住宅时直接清空桌面，不把桌上的物品退回玩家。
/// </summary>
internal static class HomeTable
{
	private static PixelWindow _window;
	private static GameGridInventory _grid;

	internal static void Show()
	{
		Close();
		try
		{
			GameGridInventory grid = new GameGridInventory(18, 4);
			grid.SetTransparency(0.85f);
			grid.HideBorder();
			grid.slotPriorityFunc = (GameItem _, GameInventory _, SlotMarker _) => 4;
			grid.onSlotAddItemEndFunc += OnItemAdded;
			PixelWindow window = new PixelWindow(canMove: false, title: null);
			window.SetTransparency(0.85f);
			window.HideBorder();
			window.Attach(grid);
			window.Validate();
			_window = window;
			_grid = grid;
			window.Show();
			EmporiumEntry emporium = EmporiumEntry.Instance;
			if (emporium != null && emporium.backInvWindow != null)
			{
				// 与原版后柜台完全同位同尺寸；串门场景的后柜台位置由 VisitLocation 提供。
				RectTransform source = emporium.backInvWindow.rectTransform;
				RectTransform rect = window.rectTransform;
				rect.anchorMin = source.anchorMin;
				rect.anchorMax = source.anchorMax;
				rect.pivot = source.pivot;
				rect.localScale = source.localScale;
				rect.localRotation = source.localRotation;
				rect.anchoredPosition = source.anchoredPosition;
			}
		}
		catch (Exception ex)
		{
			Log.Warn("创建住宅桌面物品栏失败：" + ex.Message);
			Close();
		}
	}

	internal static void Close()
	{
		try
		{
			GameGridInventory grid = _grid;
			_grid = null;
			if (grid != null)
			{
				grid.onSlotAddItemEndFunc -= OnItemAdded;
				foreach (GameItem item in new List<GameItem>(grid.childItems))
				{
					if (item == null)
					{
						continue;
					}
					try
					{
						item.CloseContentWindow(includeChildren: true);
					}
					catch
					{
					}
					grid.Expel(item);
					try
					{
						item.Destroy();
					}
					catch
					{
					}
				}
			}
			if (_window != null)
			{
				_window.Hide();
				if (_window.rectTransform != null)
				{
					UnityEngine.Object.Destroy(_window.rectTransform.gameObject);
				}
			}
		}
		catch (Exception ex)
		{
			Log.Warn("清理住宅桌面物品栏失败：" + ex.Message);
		}
		_window = null;
		_grid = null;
	}

	internal static List<GameItem> GetItems()
	{
		if (_grid == null)
		{
			return new List<GameItem>();
		}
		return new List<GameItem>(_grid.childItems);
	}

	internal static float TableTopRatio(string homeKey)
	{
		// 只用于住宅立绘落脚点；桌面物品栏本身固定跟随后柜台位置。
		switch (homeKey)
		{
		case "dsfb_home_lower":
			return 313f / 576f;
		case "dsfb_home_upper":
			return 307f / 576f;
		case "dsfb_home_revolution":
			return 331f / 576f;
		case "dsfb_home_black":
			return 266f / 576f;
		case "dsfb_home_security":
			return 346f / 566f;
		case "dsfb_commission_room":
			return 325f / 576f;
		default:
			return 0.5f;
		}
	}

	private static void OnItemAdded(GameItem item, GameInventory inventory, SlotMarker slot)
	{
		CommissionSystem.HandleHomeSlipItem(item);
	}
}
