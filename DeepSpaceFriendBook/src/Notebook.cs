using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeepSpaceFriendBook;

internal static class Notebook
{
	private const string BookId = "regular_archive";

	private static bool _bookDelivered;

	private static bool _pendingJoeVisit;

	private static bool _joeStoryDone;

	private static int _enrollDay = -1;

	private static PaperBookData _data;

	private static PaperBookRegistry.Entry _entry;

	private static bool _dataStale = true;

	private static bool _refreshPending;

	internal static bool HasPendingRefresh => _refreshPending;

	private static ModItemDirectory _dir;

	private static bool _itemReady;

	private static string _bookName;

	private static string _bookDesc;

	internal static string FullId => PaperBookRegistry.FullId(Const.ModId, "regular_archive");

	internal static bool ItemReady => _itemReady;

	internal static string BookName
	{
		get
		{
			if (_bookName == null)
			{
				_bookName = L10n.T("ui.a8ef5a6a985d");
			}
			return _bookName;
		}
	}

	internal static string BookDescription
	{
		get
		{
			if (_bookDesc == null)
			{
				_bookDesc = L10n.T("ui.f049ba0a3b6b");
			}
			return _bookDesc;
		}
	}

	private static void LoadState()
	{
		_bookDelivered = false;
		_pendingJoeVisit = false;
		_joeStoryDone = false;
		_enrollDay = -1;
		try
		{
			string text = null;
			try
			{
				text = ModHelper.GetModData(Const.ModId, "notebook_v1");
			}
			catch
			{
			}
			if (string.IsNullOrEmpty(text))
			{
				return;
			}
			_bookDelivered = Json.Flag(text, "bookDelivered");
			_pendingJoeVisit = Json.Flag(text, "joePending");
			_joeStoryDone = Json.Flag(text, "joeStoryDone");
			_enrollDay = Json.Int(text, "enrollDay", -1);
		}
		catch (Exception ex)
		{
			Log.Warn("读取档案簿状态失败：" + ex.Message);
		}
	}

	private static void SaveState()
	{
		string text = "{\"bookDelivered\":" + (_bookDelivered ? "true" : "false") + ",\"joePending\":" + (_pendingJoeVisit ? "true" : "false") + ",\"joeStoryDone\":" + (_joeStoryDone ? "true" : "false") + ",\"enrollDay\":" + _enrollDay + "}";
		try
		{
			ModHelper.SetModData(Const.ModId, "notebook_v1", text);
		}
		catch (Exception ex)
		{
			Log.Warn("更新档案簿状态失败：" + ex.Message);
		}
	}

	internal static void RegisterBook(ModItemDirectory directory)
	{
		try
		{
			if (directory != null)
			{
				_dir = directory;
			}
			if (_data == null)
			{
				_data = BuildData();
			}
			if (_data == null)
			{
				return;
			}
			if (_entry == null)
			{
				_entry = PaperBookRegistry.Register(Const.ModId, _data);
				if (_entry == null)
				{
					Log.Warn("档案簿注册被拒绝");
					return;
				}
				PaperBookRegistry.OnOpened(FullId, OnBookOpened);
				Log.Msg("档案簿已注册：" + FullId);
			}
			EnsureItem();
		}
		catch (Exception ex)
		{
			Log.Error("注册档案簿失败", ex);
		}
	}

	private static void EnsureItem()
	{
		if (_entry == null || _dir == null)
		{
			return;
		}
		try
		{
			if (_dir.factoryDictionary == null)
			{
				Log.Warn("物品目录尚未建立字典，等下一次机会补注册。");
			}
			else if (!_itemReady || !_dir.Has(Const.BookItemId))
			{
				_dir.Remove(Const.BookItemId);
				_itemReady = _dir.Add(Const.BookItemId, CreateBookItem);
				if (_itemReady)
				{
					Log.Msg("档案簿物品已注册：dsfb_archive_book");
				}
				else
				{
					Log.Warn("档案簿物品注册失败（目录拒绝）");
				}
			}
		}
		catch (Exception ex)
		{
			Log.Error("注册档案簿物品失败", ex);
		}
	}

	private static GameItem CreateBookItem()
	{
		try
		{
			GameItem gameItem = PaperBookRegistry.CreateItem(_entry);
			if (gameItem != null)
			{
				ApplyBookItemFields(gameItem);
				return gameItem;
			}
		}
		catch (Exception ex)
		{
			Log.Error("原版书籍工厂失败，改用自建", ex);
		}
		return BuildFallbackItem();
	}

	private static GameItem BuildFallbackItem()
	{
		GameItem gameItem = ItemDirectory.CreateEmptyItem(Const.BookItemId);
		ApplyBookItemFields(gameItem);
		return gameItem;
	}

	private static void ApplyBookItemFields(GameItem item)
	{
		if (item != null)
		{
			item.name = BookName;
			item.shortDescription = BookDescription;
			item.SetSpriteAndShape("Items/items_misc", "manual1");
			item.EnableTag("DOCUMENT");
			item.SetGameItemType("DOCUMENT");
			item.EnableTag("IMPORTANT_TAG");
			item.EnableTag("GUIDE_PAPER_TAG");
			item.EnableTag("NOT_FOR_RESALE");
			item.unitValue = 0L;
			item.canActivateSlotItemFunc = CanRead;
			item.mayActivateSlotItemFunc = CanRead;
			item.onActivateSlotItemFunc = OnActivate;
		}
	}

	private static bool CanRead(GameItem item, GameInventory inventory, SlotMarker slot)
	{
		return HealthData.CanRead();
	}

	private static void OnActivate(GameItem item, GameInventory inventory, SlotMarker slot)
	{
		Show();
	}

	private static PaperBookData BuildData()
	{
		PaperBookData paperBookData = PaperStarters.NewBook("blank", "regular_archive", BookName);
		if (paperBookData == null)
		{
			return null;
		}
		paperBookData.item = new PaperItemData
		{
			id = Const.BookItemId,
			name = BookName,
			description = BookDescription,
			sprite = "items_misc/manual1",
			value = 100L,
			important = true
		};
		ArchiveSpread.Configure(paperBookData);
		ArchiveBook.Fill(paperBookData);
		ApplyChromeLabels(paperBookData);
		return paperBookData;
	}

	private static void ApplyChromeLabels(PaperBookData d)
	{
		if (d == null || d.chrome == null)
		{
			return;
		}
		try
		{
			List<PaperElementData> list = new List<PaperElementData>();
			foreach (PaperElementData item in d.chrome)
			{
				if (item != null && !(item.type != "button"))
				{
					string text = ChromeLabel(item.action);
					if (text != null)
					{
						list.Add(new PaperElementData
						{
							type = "text",
							x = item.x,
							y = item.y,
							w = item.w,
							h = item.h,
							text = text,
							style = "button",
							align = "center",
							valign = "middle",
							color = "#ffffff",
							fontSize = 9f,
							wrap = false,
							raycast = false
						});
					}
				}
			}
			if (list.Count > 0)
			{
				d.chrome.AddRange(list);
			}
		}
		catch (Exception ex)
		{
			Log.Warn("叠加按钮标签失败：" + ex.Message);
		}
	}

	private static string ChromeLabel(string action)
	{
		return action switch
		{
			"close" => "×", 
			"zoom" => "+", 
			"flip_left" => "<", 
			"flip_right" => ">", 
			_ => null, 
		};
	}

	private static void OnBookOpened(PaperUI ui)
	{
		try
		{
			if ((_dataStale || _refreshPending) && _data != null)
			{
				Registry.EnsureLoaded();
				ArchiveBook.Fill(_data);
				_dataStale = false;
				_refreshPending = false;
				ui.ReplaceData(_data);
				ui.Rebuild();
			}
		}
		catch (Exception ex)
		{
			Log.Error("打开档案簿时补刷失败", ex);
		}
		ArchiveBook.RegisterActions(ui);
	}

	internal static void Show()
	{
		try
		{
			RegisterBook(LocateDirectory());
			FontFallback.Ensure();
			if (_entry == null || _data == null)
			{
				return;
			}
			Registry.EnsureLoaded();
			ArchiveBook.ResetConfirm();
			ArchiveBook.Fill(_data);
			_dataStale = false;
			_refreshPending = false;
			PaperUI paperUI = PaperBookRegistry.GetOpen(FullId);
			if (paperUI != null && paperUI.IsAlive)
			{
				paperUI.ReplaceData(_data);
				paperUI.Rebuild();
				paperUI.Show();
			}
			else
			{
				paperUI = PaperBookRegistry.Open(_entry);
				if (paperUI == null)
				{
					Log.Warn("档案簿打开失败：PaperUI 返回 null（书籍 id " + FullId + "）");
					return;
				}
			}
			Log.Msg("档案簿已打开：档案 " + Registry.Count + " 份，双开页数 " + _data.pages.Count);
			if (paperUI != null)
			{
				ArchiveBook.RegisterActions(paperUI);
			}
		}
		catch (Exception ex)
		{
			Log.Error("打开档案簿失败", ex);
		}
	}

	internal static void MarkDirty()
	{
		_dataStale = true;
		_refreshPending = true;
	}

	/// <summary>请求刷新：显示中留到帧末统一处理，隐藏中留到下次显示前处理。</summary>
	internal static void RefreshBook()
	{
		MarkDirty();
	}

	/// <summary>用户主动操作后的立即刷新。</summary>
	internal static void RefreshBookNow()
	{
		RefreshVisible();
	}

	/// <summary>帧末检查是否有待处理的刷新请求。</summary>
	internal static void FlushDirty()
	{
		if (_refreshPending)
		{
			RefreshVisible();
		}
	}

	private static void RefreshVisible()
	{
		try
		{
			if (_data == null)
			{
				_refreshPending = false;
				return;
			}
			PaperUI open = PaperBookRegistry.GetOpen(FullId);
			if (open == null || !open.IsAlive || !open.IsVisible)
			{
				_refreshPending = false;
				_dataStale = true;
				return;
			}
			ArchiveBook.Fill(_data);
			_dataStale = false;
			_refreshPending = false;
			open.ReplaceData(_data);
			open.Rebuild();
			ArchiveBook.RegisterActions(open);
		}
		catch (Exception ex)
		{
			Log.Error("刷新档案簿失败", ex);
		}
	}

	/// <summary>打开档案簿前刷新数据；原版书籍物品不经过 Notebook.Show 时也不会打开旧页面。</summary>
	internal static void PrepareForOpen()
	{
		if (_data == null)
		{
			return;
		}
		try
		{
			Registry.EnsureLoaded();
			ArchiveBook.Fill(_data);
			_dataStale = false;
			_refreshPending = false;
			PaperUI open = PaperBookRegistry.GetOpen(FullId);
			if (open != null && open.IsAlive)
			{
				open.ReplaceData(_data);
				open.Rebuild();
				ArchiveBook.RegisterActions(open);
			}
		}
		catch (Exception ex)
		{
			Log.Error("打开前刷新档案簿失败", ex);
		}
	}

	internal static bool IsOpen()
	{
		return PaperBookRegistry.IsOpen(FullId);
	}

	internal static bool PlayerHasBook()
	{
		try
		{
			return EmporiumEntry.Instance.HaveItem(Const.BookItemId, ownedOnly: false);
		}
		catch
		{
			return false;
		}
	}

	internal static bool EnsureAvailable()
	{
		try
		{
			if (PlayerHasBook())
			{
				return true;
			}
			GameItem item = NewBookItem(owned: true);
			if (item == null)
			{
				Log.Warn("每日补发档案簿失败：生成失败");
				return false;
			}
			if (!Drop.IntoStore(item))
			{
				Log.Warn("每日补发档案簿失败：柜台/库存/地面都满，明天再试");
				try { item.Destroy(); } catch { }
				return false;
			}
			_bookDelivered = true;
			_pendingJoeVisit = false;
			_joeStoryDone = true;
			_enrollDay = -1;
			SaveState();
			Log.Msg("每日补发档案簿：dsfb_archive_book");
			return true;
		}
		catch (Exception ex)
		{
			Log.Warn("每日补发档案簿失败：" + ex.Message);
			return false;
		}
	}

	internal static GameItem NewBookItem(bool owned)
	{
		try
		{
			RegisterBook(LocateDirectory());
			GameItem gameItem = DirectoryMaster.Item(Const.BookItemId, owned);
			if (gameItem != null && !string.IsNullOrEmpty(gameItem.name) && gameItem.name != Const.BookItemId)
			{
				ApplyBookItemFields(gameItem);
				return gameItem;
			}
			gameItem = BuildFallbackItem();
			GeneralHelper.SetItemOwned(gameItem, owned);
			if (gameItem.uniqueId == 0)
			{
				gameItem.uniqueId = PlayerStore.Instance.GetUniqueID();
			}
			Log.Warn("档案簿由兜底工厂生成（物品目录未命中）");
			return gameItem;
		}
		catch (Exception ex)
		{
			Log.Error("生成档案簿失败", ex);
			return null;
		}
	}

	internal static ModItemDirectory LocateDirectory()
	{
		if (_dir != null)
		{
			return _dir;
		}
		try
		{
			_dir = UnityEngine.Object.FindObjectOfType<ModItemDirectory>();
		}
		catch (Exception ex)
		{
			Log.Warn("查找模组物品目录失败：" + ex.Message);
		}
		return _dir;
	}

	internal static void RepairExistingItems()
	{
		try
		{
			EmporiumEntry instance = EmporiumEntry.Instance;
			if (instance == null)
			{
				return;
			}
			int num = 0;
			foreach (GameItem allItem in instance.GetAllItems())
			{
				if (allItem != null && !(allItem.identifier != Const.BookItemId))
				{
					bool flag = allItem.name != BookName || allItem.shortDescription != BookDescription || allItem.spritePath != "manual1" || allItem.unitValue != 0L || !allItem.IsTag("NOT_FOR_RESALE");
					if (allItem.onActivateSlotItemFunc == null || allItem.canActivateSlotItemFunc == null || allItem.mayActivateSlotItemFunc == null)
					{
						flag = true;
					}
					if (flag)
					{
						ApplyBookItemFields(allItem);
						num++;
					}
				}
			}
			if (num > 0)
			{
				Log.Msg("已修复 " + num + " 本档案簿（外观 / 名称 / 激活回调）");
			}
		}
		catch (Exception ex)
		{
			Log.Warn("修复档案簿失败：" + ex.Message);
		}
	}

	internal static void OnFirstRegularCreated()
	{
		LoadState();
		if (!_joeStoryDone && !_pendingJoeVisit)
		{
			_pendingJoeVisit = true;
			_enrollDay = Registry.Day();
			SaveState();
			Log.Msg("已预约 Joe Wild 送档案簿（第 " + _enrollDay + " 天）");
		}
	}

	internal static void DeliverIfPending()
	{
		try
		{
			if (_bookDelivered)
			{
				return;
			}
			bool joeStoryDone = _joeStoryDone;
			if ((!joeStoryDone && !_pendingJoeVisit) || Registry.RegularCount == 0)
			{
				return;
			}
			if (PlayerHasBook())
			{
				_bookDelivered = true;
				_joeStoryDone = true;
				_pendingJoeVisit = false;
				SaveState();
				return;
			}
			int num = Registry.Day();
			if (_pendingJoeVisit && _enrollDay >= 0 && num - _enrollDay < 3)
			{
				Log.Msg("档案簿等 Joe Wild 上门（预约第 " + _enrollDay + " 天，今天第 " + num + " 天）");
				return;
			}
			GameItem gameItem = NewBookItem(owned: true);
			if (gameItem == null)
			{
				Log.Error("兜底送达失败：书生成失败");
				return;
			}
			if (!Drop.IntoStore(gameItem))
			{
				Log.Warn("兜底送达失败：柜台 / 库存 / 地面都放不下，下次开门再试");
				try
				{
					gameItem.Destroy();
					return;
				}
				catch
				{
					return;
				}
			}
			_bookDelivered = true;
			_pendingJoeVisit = false;
			SaveState();
			if (joeStoryDone)
			{
				Log.Msg("档案簿补送（Joe 的剧情已演过，当时没能落到店里）");
				return;
			}
			_joeStoryDone = true;
			SaveState();
			PlayerStore.Instance.AddNightLog(L10n.T("ui.1536275f4511"), "cc7755");
			Log.Msg("档案簿兜底送达（Joe 那一趟未送到）");
		}
		catch (Exception ex)
		{
			Log.Error("兜底送达失败", ex);
		}
	}

	internal static void RefreshState()
	{
		LoadState();
		_dataStale = true;
		_refreshPending = false;
	}

	internal static void ReconcileDelivered()
	{
		try
		{
			if (_bookDelivered && !PlayerHasBook())
			{
				_bookDelivered = false;
				_pendingJoeVisit = false;
				_enrollDay = -1;
				SaveState();
				Log.Warn("状态记着已送达，但店里找不到档案簿：判定为当初被销毁，下次开门重新送达");
			}
		}
		catch (Exception ex)
		{
			Log.Warn("核对送达状态失败：" + ex.Message);
		}
	}

	internal static StoreClient TakePendingJoeVisit()
	{
		if (!_pendingJoeVisit || _joeStoryDone)
		{
			return null;
		}
		return BuildJoeClient();
	}

	internal static StoreClient BuildJoeClient()
	{
		try
		{
			StoreClient storeClient = new StoreClient();
			storeClient.identifier = "dsfb_joe_book";
			storeClient.displayName = LocHelper.GetLocalizedClientName("name_joe_wild");
			storeClient.spriteName = "joe";
			storeClient.bubbleColor = "pink";
			storeClient.nonShootable = true;
			storeClient.clientIntent = StoreClient.ClientIntent.DIALOGUE;
			storeClient.dismissable = false;
			Dialogue dialogue = new Dialogue();
			dialogue.SetText(storeClient.displayName, L10n.T("ui.cfbd4afcad9d")).NextDialogue().SetText(storeClient.displayName, L10n.T("ui.90990312cc53"))
				.NextDialogue()
				.SetText(storeClient.displayName, L10n.T("ui.08984456bf8a"))
				.NextDialogue()
				.SetText(storeClient.displayName, L10n.T("ui.29c7315f8f6c"))
				.SetEndAction(delegate
				{
					try
					{
						_joeStoryDone = true;
						_pendingJoeVisit = false;
						if (PlayerHasBook())
						{
							_bookDelivered = true;
							SaveState();
							Log.Msg("Joe 送书：玩家已持有档案簿，只播放剧情");
							PlayerStore.Instance.DismissCurrentClient(callNextWhenPossible: false);
						}
						else
						{
							GameItem gameItem = NewBookItem(owned: true);
							if (gameItem == null)
							{
								Log.Error("档案簿生成失败，未交付");
								SaveState();
							}
							else if (!Drop.IntoStore(gameItem))
							{
								Log.Warn("Joe 送书时柜台 / 库存 / 地面都满，改为次日开门兜底送达");
								try
								{
									gameItem.Destroy();
								}
								catch
								{
								}
								SaveState();
							}
							else
							{
								_bookDelivered = true;
								SaveState();
								PlayerStore.Instance.DismissCurrentClient(callNextWhenPossible: false);
							}
						}
					}
					catch (Exception ex2)
					{
						Log.Error("交付档案簿失败", ex2);
					}
				});
			storeClient.mainDialogue = dialogue;
			storeClient.AddBasicDialog();
			storeClient.CompleteClientCreation();
			Log.Msg("Joe Wild 顾客对象已构建（对话 " + (dialogue != null) + "，立绘 " + storeClient.spriteName + "）");
			return storeClient;
		}
		catch (Exception ex)
		{
			Log.Error("构建 Joe Wild 失败", ex);
			return null;
		}
	}
}
