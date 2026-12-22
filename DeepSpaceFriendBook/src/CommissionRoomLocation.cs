using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeepSpaceFriendBook;

/// <summary>库房里的会客室：面议地点。</summary>
internal sealed class CommissionRoomLocation : AfterhourLocation
{
	private static CommissionRoomLocation _instance;

	private static bool _subscribed;

	// 沙龙需要更宽的桌面：18 列 × 2.5 = 45 列。
	private const int TableColumns = 45;

	private const int TableRows = 6;

	private const int TableDownOffsetCells = 3;

	private const float RoomPanelWidth = 760f;

	private const float RoomPanelHeight = 620f;

	private bool _frontTableOpen;

	private int _frontTableOriginalWidth;

	private int _frontTableOriginalHeight;

	private int _frontTableOriginalSiblingIndex = -1;

	private bool _frontTableHiddenLogged;

	private GameObject _stage;

	private readonly List<GameObject> _portraits = new List<GameObject>();

	internal CommissionRoomLocation()
	{
		_instance = this;
		if (!_subscribed)
		{
			_subscribed = true;
			NightOuting.ArrivedInternal += OnNightArrived;
		}
	}

	public override string Id => "commission_room";

	public override string Source => Const.ModId;

	public override string ImageKey => "deep_space_friend_book:dsfb_commission_room";

	public override string BackgroundKey => "deep_space_friend_book:dsfb_commission_room";

	public override GameObject StageObject
	{
		get
		{
			try
			{
				if (_stage == null)
				{
					_stage = new GameObject("dsfb_commission_room_stage");
					_stage.AddComponent<CommissionRoomWindowGuard>();
					SpriteRenderer background = _stage.AddComponent<SpriteRenderer>();
					background.sprite = StageSprite("dsfb_commission_room");
					background.sortingOrder = 20;
					Sprite foregroundSprite = StageSprite("dsfb_commission_room_front");
					if (foregroundSprite != null)
					{
						GameObject foreground = new GameObject("dsfb_commission_room_foreground");
						foreground.transform.SetParent(_stage.transform, false);
						SpriteRenderer renderer = foreground.AddComponent<SpriteRenderer>();
						renderer.sprite = foregroundSprite;
						renderer.sortingOrder = 22;
					}
				}
				return _stage;
			}
			catch (Exception ex)
			{
				Log.Warn("创建会客室场景失败：" + ex.Message);
				return null;
			}
		}
	}

	private static Sprite StageSprite(string key)
	{
		try
		{
			if (CustomUIManager.Instance == null)
			{
				return null;
			}
			return CustomUIManager.Instance.GetSprite(Const.ModId + ":" + key, quiet: true);
		}
		catch
		{
			return null;
		}
	}

	public override string AmbienceId => "";

	public override bool UsesAfterhourBag => false;

	public override bool ShowsStoreCounters => false;

	public override Vector2? GetFrontCounterPosition(int canvasWidth, int canvasHeight)
	{
		try
		{
			EmporiumEntry emporium = EmporiumEntry.Instance;
			if (emporium == null || emporium.frontInvWindow == null)
			{
				return null;
			}
			int width = emporium.frontInvWindow.widthPixels;
			int height = emporium.frontInvWindow.heightPixels;
			int gridSize = UISettings.current != null ? UISettings.current.gridSize : 16;
			return new Vector2((float)(canvasWidth - width) * 0.5f, (float)(-(canvasHeight - height)) * 0.5f - (float)(TableDownOffsetCells * gridSize));
		}
		catch
		{
			return null;
		}
	}

	public override string GetTitle()
	{
		return L10n.T("ui.commission.room_title");
	}

	public override bool IsAvailable()
	{
		return base.IsAvailable() && CommissionRoomUnlock.Unlocked;
	}

	public override bool IsDiscovered()
	{
		try
		{
			// 会客室是店内的固定地点：开放夜间外出并购买王尔德的人脉解锁项后，
			// 才可作为邀请目的地，不依赖当前委托是否已进入 meet 阶段。
			return PlayerStore.Instance != null && PlayerStore.Instance.isAfterhoursIntroduced && CommissionRoomUnlock.Unlocked;
		}
		catch
		{
			return false;
		}
	}

	public override void Arrive()
	{
		SalonSystem.OnRoomArrive();
		ClearPortraits();
		ShowArrived(NightOuting.ArrivedAt(Id));
		try
		{
			// 会客室不消耗外出次数。普通外出和档案簿直进最终都调用本方法；
			// 进入时先补 1，抵消原版返回链路对 visitLeftTonight 的扣减。
			if (PlayerStore.Instance != null)
			{
				PlayerStore.Instance.visitLeftTonight++;
			}
		}
		catch (Exception ex)
		{
			Log.Warn("进入会客室保存外出次数失败：" + ex.Message);
		}
		OpenFrontTable();
	}

	public override void Leave()
	{
		SalonSystem.OnRoomLeave();
		CloseFrontTable();
		ClearPortraits();
	}

	private void OpenFrontTable()
	{
		if (_frontTableOpen)
		{
			return;
		}
		try
		{
			EmporiumEntry emporium = EmporiumEntry.Instance;
			if (emporium == null || emporium.frontInvWindow == null || emporium.frontInvinvElement == null)
			{
				return;
			}
			_frontTableOriginalWidth = emporium.frontInvinvElement.inventoryShape.width;
			_frontTableOriginalHeight = emporium.frontInvinvElement.inventoryShape.height;
			_frontTableOriginalSiblingIndex = emporium.frontInvWindow.handler != null ? emporium.frontInvWindow.handler.gameObject.transform.GetSiblingIndex() : -1;
			_frontTableHiddenLogged = false;
			emporium.frontInvinvElement.SetShape(TableColumns, TableRows);
			emporium.frontInvinvElement.onSlotAddItemEndFunc += OnFrontTableItemAdded;
			emporium.frontInvinvElement.onSlotRemoveItemEndFunc += OnFrontTableItemRemoved;
			emporium.frontInvWindow.Validate();
			emporium.frontInvWindow.Show();
			_frontTableOpen = true;
			ShowRoomUtilities(emporium);
			emporium.Validate();
			RefreshRoomWindows();
		}
		catch (Exception ex)
		{
			Log.Warn("打开会客室桌面前物品栏失败：" + ex.Message);
			_frontTableOpen = false;
		}
	}

	private void CloseFrontTable()
	{
		if (!_frontTableOpen)
		{
			return;
		}
		_frontTableOpen = false;
		try
		{
			EmporiumEntry emporium = EmporiumEntry.Instance;
			if (emporium == null)
			{
				return;
			}
			if (emporium.frontInvinvElement != null)
			{
				emporium.frontInvinvElement.onSlotAddItemEndFunc -= OnFrontTableItemAdded;
				emporium.frontInvinvElement.onSlotRemoveItemEndFunc -= OnFrontTableItemRemoved;
				ReturnFrontTableItems(emporium);
			}
			HideRoomUtilities(emporium);
			if (emporium.frontInvWindow != null)
			{
				emporium.frontInvWindow.Hide();
				RestoreFrontTableOrder(emporium);
			}
			if (emporium.frontInvinvElement != null && _frontTableOriginalWidth > 0 && _frontTableOriginalHeight > 0)
			{
				emporium.frontInvinvElement.SetShape(_frontTableOriginalWidth, _frontTableOriginalHeight);
				emporium.frontInvWindow.Validate();
			}
		}
		catch (Exception ex)
		{
			Log.Warn("关闭会客室桌面前物品栏失败：" + ex.Message);
		}
	}

	private static void ShowRoomUtilities(EmporiumEntry emporium)
	{
		try
		{
			if (emporium == null)
			{
				return;
			}
			// 直接使用原版商店的主库存窗口和磁带播放器窗口，不复制界面。
			if (emporium.invWindow != null)
			{
				emporium.invWindow.rectTransform.gameObject.SetActive(true);
			}
			if (emporium.cassettePlayerWindow != null)
			{
				emporium.cassettePlayerWindow.rectTransform.gameObject.SetActive(true);
			}
		}
		catch (Exception ex)
		{
			Log.Warn("显示会客室商店窗口失败：" + ex.Message);
		}
	}

	private static void HideRoomUtilities(EmporiumEntry emporium)
	{
		try
		{
			if (emporium == null)
			{
				return;
			}
			if (emporium.cassettePlayerWindow != null)
			{
				emporium.cassettePlayerWindow.rectTransform.gameObject.SetActive(false);
			}
			if (emporium.invWindow != null)
			{
				emporium.invWindow.rectTransform.gameObject.SetActive(false);
			}
		}
		catch (Exception ex)
		{
			Log.Warn("隐藏会客室商店窗口失败：" + ex.Message);
		}
	}

	internal static void RefreshRoomWindows()
	{
		try
		{
			CommissionRoomLocation instance = _instance;
			MapUIManager map = MapUIManager.Instance;
			if (instance == null || !instance._frontTableOpen || map == null || map.Current == null || map.Current.Id != instance.Id)
			{
				return;
			}
			EmporiumEntry emporium = EmporiumEntry.Instance;
			if (emporium == null)
			{
				return;
			}
			if (emporium.frontInvWindow != null)
			{
				if (!emporium.frontInvWindow.IsVisible())
				{
					emporium.frontInvWindow.Show();
					PositionFrontTable(emporium);
					if (!instance._frontTableHiddenLogged)
					{
						instance._frontTableHiddenLogged = true;
						Log.Msg("会客室桌面被隐藏，已重新显示。");
					}
				}
				Transform tableTransform = emporium.frontInvWindow.handler != null ? emporium.frontInvWindow.handler.gameObject.transform : null;
				if (tableTransform != null && tableTransform.parent != null && tableTransform.GetSiblingIndex() != tableTransform.parent.childCount - 1)
				{
					tableTransform.SetAsLastSibling();
				}
			}
			if (emporium.invWindow != null && !emporium.invWindow.IsVisible())
			{
				emporium.invWindow.rectTransform.gameObject.SetActive(true);
			}
			if (emporium.cassettePlayerWindow != null && !emporium.cassettePlayerWindow.IsVisible())
			{
				emporium.cassettePlayerWindow.rectTransform.gameObject.SetActive(true);
			}
			PositionCassettePlayer(emporium);
		}
		catch (Exception ex)
		{
			Log.Warn("刷新会客室商店窗口失败：" + ex.Message);
		}
	}

	private static void PositionFrontTable(EmporiumEntry emporium)
	{
		try
		{
			if (emporium == null || emporium.frontInvWindow == null || RenderHandler.current == null || RenderHandler.current.windowUICanvasObject == null)
			{
				return;
			}
			RectTransform canvas = RenderHandler.current.windowUICanvasObject.GetComponent<RectTransform>();
			if (canvas != null)
			{
				emporium.GetFrontInvPosition((int)canvas.sizeDelta.x, (int)canvas.sizeDelta.y);
			}
		}
		catch
		{
		}
	}

	private static void PositionCassettePlayer(EmporiumEntry emporium)
	{
		try
		{
			if (emporium == null || emporium.invWindow == null || emporium.cassettePlayerWindow == null || RenderHandler.current == null || RenderHandler.current.windowUICanvasObject == null)
			{
				return;
			}
			RectTransform canvas = RenderHandler.current.windowUICanvasObject.GetComponent<RectTransform>();
			if (canvas == null)
			{
				return;
			}
			float x = canvas.sizeDelta.x - emporium.cassettePlayerWindow.widthPixels;
			float y = emporium.invWindow.rectTransform.anchoredPosition.y;
			emporium.cassettePlayerWindow.rectTransform.anchoredPosition = new Vector2(x, y);
		}
		catch (Exception ex)
		{
			Log.Warn("摆放会客室磁带播放器失败：" + ex.Message);
		}
	}

	private void RestoreFrontTableOrder(EmporiumEntry emporium)
	{
		try
		{
			if (_frontTableOriginalSiblingIndex >= 0 && emporium != null && emporium.frontInvWindow != null && emporium.frontInvWindow.handler != null)
			{
				Transform transform = emporium.frontInvWindow.handler.gameObject.transform;
				if (transform.parent != null && transform.parent.childCount > 0)
				{
					transform.SetSiblingIndex(Mathf.Clamp(_frontTableOriginalSiblingIndex, 0, transform.parent.childCount - 1));
				}
			}
		}
		catch (Exception ex)
		{
			Log.Warn("恢复会客室桌面层级失败：" + ex.Message);
		}
		_frontTableOriginalSiblingIndex = -1;
	}

	private static void OnFrontTableItemAdded(GameItem item, GameInventory inventory, SlotMarker slot)
	{
		SalonSystem.OnTableItemAdded(item);
		CommissionSystem.HandleRoomSlipItem(item);
	}

	private static void OnFrontTableItemRemoved(GameItem item, GameInventory inventory, SlotMarker slot)
	{
		SalonSystem.OnTableItemRemoved(item);
	}

	private static void ReturnFrontTableItems(EmporiumEntry emporium)
	{
		foreach (GameItem item in new List<GameItem>(emporium.frontInvinvElement.childItems))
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
			emporium.frontInvinvElement.Expel(item);
			int remaining = item.unitCount;
			if (emporium.invElement != null)
			{
				remaining = GraphUtils.TryAcceptAll(emporium.invElement, item);
			}
			if (remaining > 0 && emporium.backInvinvElement != null)
			{
				remaining = GraphUtils.TryAcceptAll(emporium.backInvinvElement, item);
			}
			if (remaining > 0)
			{
				Log.Warn("会客室桌面物品未能全部收回：" + item.name);
				if (!Drop.IntoStore(item))
				{
					Log.Warn("会客室桌面物品无处安放：" + item.name);
				}
			}
		}
	}

	private static void OnNightArrived(string locationId, List<Profile> arrived)
	{
		if (_instance != null && locationId == _instance.Id)
		{
			_instance.ShowArrived(arrived);
			SalonSystem.MarkDirty();
		}
	}

	private void ShowArrived(List<Profile> arrived)
	{
		try
		{
			ClearPortraits();
			if (arrived == null || arrived.Count == 0 || _stage == null)
			{
				return;
			}
			SpriteRenderer background = _stage.GetComponent<SpriteRenderer>();
			if (background == null)
			{
				return;
			}
			List<Profile> guests = new List<Profile>();
			foreach (Profile profile in arrived)
			{
				if (profile != null)
				{
					guests.Add(profile);
				}
			}
			int count = guests.Count;
			string order = "";
			for (int i = 0; i < count; i++)
			{
				if (i > 0)
				{
					order += " → ";
				}
				order += guests[i].displayName;
			}
			Log.Msg("会客室到场（邀请序，从左到右）：" + order);
			float spacing = count <= 1 ? 0f : Mathf.Min(0.30f, 0.64f / (float)(count - 1));
			for (int i = 0; i < count; i++)
			{
				float offset = count <= 1 ? 0f : ((float)i - (float)(count - 1) * 0.5f) * spacing;
				GameObject portrait = VisitLocation.CreateHomePortrait(background, guests[i], offset, Id);
				if (portrait != null)
				{
					_portraits.Add(portrait);
				}
			}
		}
		catch (Exception ex)
		{
			Log.Warn("显示会客室到场熟客失败：" + ex.Message);
		}
	}

	private void ClearPortraits()
	{
		for (int i = 0; i < _portraits.Count; i++)
		{
			if (_portraits[i] != null)
			{
				UnityEngine.Object.Destroy(_portraits[i]);
			}
		}
		_portraits.Clear();
	}

	public override void BuildPanel(CustomUIBuilder builder)
	{
		if (builder == null)
		{
			return;
		}
		// 会客室面板是返回的唯一入口，禁止关闭；玩家只能使用面板里的“返回”按钮离开。
		// 宽度固定为 760；高度先给初始值，显示后由 WindowFit 按当前内容收紧。
		builder.SetSize(RoomPanelWidth, RoomPanelHeight);
		builder.SetCloseOnEscape(false);
		if (builder.Handle != null && builder.Handle.frame != null && builder.Handle.frame.closeButton != null)
		{
			builder.Handle.frame.closeButton.gameObject.SetActive(false);
		}
		CommissionDef def = CommissionSystem.ActiveDef;
		Profile principal = CommissionSystem.ActivePrincipal;
		Profile trustee = CommissionSystem.ActiveTrustee;
		SalonSystem.BuildRoomPanel(builder);
		if (Settings.TestMode)
		{
			builder.AddSeparator(null, 4);
			builder.AddLabel(L10n.T("ui.commission.test_hint"));
			builder.AddButton(L10n.T("ui.commission.test_all"), CommissionDialogueTest.PlayAll);
		}
		if (def == null || principal == null || trustee == null)
		{
			builder.AddLabel(L10n.T("ui.commission.no_target"));
			return;
		}
		builder.AddLabel(principal.displayName + " → " + trustee.displayName);
		builder.AddLabel(L10n.T("ui.commission.room_hint"));
		if (!CommissionSystem.CanMeetAtRoom())
		{
			builder.AddLabel(L10n.T("ui.commission.room_wait"));
		}
		// 到达事件在面板构建之后才填充 ArrivedPools；按钮始终保留，由 StartRoomMeet 重新校验。
		builder.AddButton(L10n.T("ui.commission.room_start"), delegate
		{
			CommissionSystem.StartRoomMeet();
		});
	}
}
