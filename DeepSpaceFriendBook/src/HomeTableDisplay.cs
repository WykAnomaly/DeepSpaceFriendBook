using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeepSpaceFriendBook;

/// <summary>
/// 住宅与会客室桌面上的只读招待品格。尺寸取用户从桌面裁图给出的实际区域高度；
/// 默认横向 18 格，按桌面宽高比计算行数。
/// </summary>
internal static class HomeTableDisplay
{
	private sealed class TableLayout
	{
		internal float TopRatio;
		internal float HeightRatio;
		internal int Rows;
	}

	private static PixelWindow _window;
	private static GameGridInventory _grid;

	internal static void Show(Profile profile, string homeKey)
	{
		if (profile == null)
		{
			return;
		}
		Close();
		try
		{
			TableLayout layout = LayoutFor(homeKey);
			if (layout == null)
			{
				return;
			}
			GameGridInventory grid = new GameGridInventory(18, layout.Rows);
			grid.SetTransparency(0.92f);
			grid.HideBorder();
			string[] labels = VisitSystem.TableItems(profile);
			string[] ids = VisitSystem.TableItemIds(profile);
			for (int i = 0; i < labels.Length && i < ids.Length; i++)
			{
				GameItem item = DirectoryMaster.Item(ids[i]);
				if (item == null)
				{
					continue;
				}
				item.name = labels[i];
				item.forceDisableActivate = true;
				item.forceDisableUse = true;
				if (GraphUtils.TryAcceptAll(grid, item) <= 0)
				{
					item.Destroy();
				}
			}
			grid.LockInv();
			PixelWindow window = new PixelWindow(canMove: false, title: null);
			window.SetTransparency(0.99f);
			window.HideBorder();
			window.Attach(grid);
			window.Validate();
			window.Show();
			RectTransform canvas = RenderHandler.current?.windowUICanvasObject?.GetComponent<RectTransform>();
			if (canvas != null)
			{
				Vector2 size = canvas.sizeDelta;
				if (size.x <= 0f || size.y <= 0f)
				{
					size = canvas.rect.size;
				}
				RectTransform rect = window.rectTransform;
				rect.anchorMin = new Vector2(0f, 1f);
				rect.anchorMax = new Vector2(0f, 1f);
				rect.pivot = new Vector2(0f, 1f);
				rect.anchoredPosition = new Vector2(0f, -size.y * layout.TopRatio);
				rect.localScale = new Vector3(size.x / Mathf.Max(1f, window.widthPixels), size.y * layout.HeightRatio / Mathf.Max(1f, window.heightPixels), 1f);
			}
			_window = window;
			_grid = grid;
		}
		catch (Exception ex)
		{
			Log.Warn("创建桌面招待品区失败：" + ex.Message);
			Close();
		}
	}

	internal static void Close()
	{
		try
		{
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
			Log.Warn("清理桌面招待品区失败：" + ex.Message);
		}
		_window = null;
		_grid = null;
	}

	internal static float TableTopRatio(string homeKey)
	{
		TableLayout layout = LayoutFor(homeKey);
		return layout != null ? layout.TopRatio : 0.5f;
	}

	private static TableLayout LayoutFor(string homeKey)
	{
		switch (homeKey)
		{
		case "dsfb_home_lower":
			return new TableLayout { TopRatio = 313f / 576f, HeightRatio = 197f / 576f, Rows = 3 };
		case "dsfb_home_upper":
			return new TableLayout { TopRatio = 307f / 576f, HeightRatio = 145f / 576f, Rows = 3 };
		case "dsfb_home_revolution":
			return new TableLayout { TopRatio = 331f / 576f, HeightRatio = 153f / 576f, Rows = 3 };
		case "dsfb_home_black":
			return new TableLayout { TopRatio = 266f / 576f, HeightRatio = 216f / 576f, Rows = 4 };
		case "dsfb_home_security":
			return new TableLayout { TopRatio = 346f / 566f, HeightRatio = 145f / 566f, Rows = 3 };
		case "dsfb_commission_room":
			return new TableLayout { TopRatio = 325f / 576f, HeightRatio = 174f / 576f, Rows = 3 };
		default:
			return null;
		}
	}
}
