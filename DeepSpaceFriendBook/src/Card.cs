using System;
using System.Collections.Generic;

namespace DeepSpaceFriendBook;

internal static class Card
{
	private const string StateDataKey = "card_v1";

	private static bool _wildePending;

	private static bool _storyDone;

	private static int _schedDay = -1;

	private static string _name;

	private static string _flavor;

	private static ModItemDirectory _dir;

	private static bool _itemReady;

	private static string Name
	{
		get
		{
			if (_name == null)
			{
				_name = L10n.T("ui.3f04a2b91fe2");
			}
			return _name;
		}
	}

	private static string Desc
	{
		get
		{
			int cost = Settings.CardUseCost;
			string text = L10n.T("ui.1943d634af3b");
			string price = L10n.F("ui.e6a3e920aa21", cost);
			return text + "\n" + price;
		}
	}

	private static string Flavor
	{
		get
		{
			if (_flavor == null)
			{
				_flavor = L10n.T("ui.44afd29c354e");
			}
			return _flavor;
		}
	}

	internal static bool ItemReady => _itemReady;

	private static void LoadState()
	{
		_wildePending = false;
		_storyDone = false;
		_schedDay = -1;
		try
		{
			string modData = ModHelper.GetModData(Const.ModId, "card_v1");
			if (!string.IsNullOrEmpty(modData))
			{
				_wildePending = Json.Flag(modData, "wildePending");
				_storyDone = Json.Flag(modData, "cardDone");
				_schedDay = Json.Int(modData, "schedDay", -1);
			}
		}
		catch (Exception ex)
		{
			Log.Warn("读名片状态失败：" + ex.Message);
		}
	}

	private static void SaveState()
	{
		string value = "{\"wildePending\":" + (_wildePending ? "true" : "false") + ",\"cardDone\":" + (_storyDone ? "true" : "false") + ",\"schedDay\":" + _schedDay + "}";
		try
		{
			ModHelper.SetModData(Const.ModId, "card_v1", value);
		}
		catch (Exception ex)
		{
			Log.Warn("写名片状态失败：" + ex.Message);
		}
	}

	private static ModItemDirectory LocateDirectory()
	{
		if (_dir != null)
		{
			return _dir;
		}
		_dir = Notebook.LocateDirectory();
		return _dir;
	}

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
			Log.Error("注册名片失败", ex);
		}
	}

	private static void EnsureItem()
	{
		if (_dir == null)
		{
			return;
		}
		try
		{
			if (_dir.factoryDictionary != null && (!_itemReady || !_dir.Has(Const.CardItemId)))
			{
				_dir.Remove(Const.CardItemId);
				_itemReady = _dir.Add(Const.CardItemId, CreateCardItem);
				if (_itemReady)
				{
					Log.Msg("名片物品已注册：dsfb_business_card");
				}
				else
				{
					Log.Warn("名片物品注册失败（目录拒绝）");
				}
			}
		}
		catch (Exception ex)
		{
			Log.Error("注册名片物品失败", ex);
		}
	}

	private static GameItem CreateCardItem()
	{
		GameItem gameItem = ItemDirectory.CreateEmptyItem(Const.CardItemId);
		ApplyCardFields(gameItem);
		return gameItem;
	}

	private static void ApplyCardFields(GameItem item)
	{
		if (item != null)
		{
			item.name = Name;
			item.shortDescription = Desc;
			item.flavorText = Flavor;
			item.SetSpriteAndShape("Items/items_misc", "card_wild");
			item.SetGameItemType("DOCUMENT");
			item.EnableTag("IMPORTANT_TAG");
			item.unitValue = 0L;
			try
			{
				AudioHelper.InitCartonCard(item);
			}
			catch
			{
			}
			item.DisableTag("USE_COUNT_ITEM_TAG");
			item.DisableTag("USE_COUNT_REFILL_DAYS_INT");
			item.DisableTag("USE_COUNT_REFILL_PROGRESS_INT");
			item.canActivateSlotItemFunc = CanHandOut;
			item.mayActivateSlotItemFunc = CanHandOut;
			item.onActivateSlotItemFunc = OnUse;
		}
	}

	internal static void RefreshFields()
	{
		try
		{
			EmporiumEntry instance = EmporiumEntry.Instance;
			if (instance == null)
			{
				return;
			}
			foreach (GameItem item in instance.GetAllItems())
			{
				if (item != null && item.identifier == Const.CardItemId)
				{
					ApplyCardFields(item);
				}
			}
		}
		catch (Exception ex)
		{
			Log.Warn("刷新名片描述失败：" + ex.Message);
		}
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
				if (allItem != null && allItem.identifier == Const.CardItemId)
				{
					ApplyCardFields(allItem);
					num++;
				}
			}
			if (num > 0)
			{
				Log.Msg("名片实例已修复 " + num + " 张");
			}
		}
		catch (Exception ex)
		{
			Log.Warn("修复名片失败：" + ex.Message);
		}
	}

	private static bool CanHandOut(GameItem item, GameInventory inventory, SlotMarker slot)
	{
		try
		{
			return GeneralHelper.IsItemOwned(item);
		}
		catch
		{
			return false;
		}
	}

	private static void OnUse(GameItem item, GameInventory inventory, SlotMarker slot)
	{
		try
		{
			StoreClient storeClient = null;
			try
			{
				StoreClientInstance currentClientInstance = PlayerStore.Instance.currentClientInstance;
				if (currentClientInstance != null)
				{
					storeClient = currentClientInstance.GetClientBlueprint();
				}
			}
			catch
			{
			}
			if (storeClient == null)
			{
				Notify(L10n.T("ui.e77c3cdb1667"));
				return;
			}
			if (DialogueGate.IsCustomerTalking())
			{
				return;
			}
			if (!Arrival.CanBecomeRegular(storeClient))
			{
				Profile existing = Arrival.ProfileFromClient(storeClient);
				bool allowed = RegularRules.IsAllowed(storeClient.identifier);
				Log.Msg("名片检查失败：id=" + (storeClient.identifier ?? "") + " allowed=" + allowed + " profile=" + (existing != null));
				if (existing != null && existing.trades > 0)
				{
					Notify(L10n.T("ui.7ad05a4b89ae"));
				}
				else
				{
					Notify(L10n.T("ui.31bff399683d"));
				}
				return;
			}
			PlayerStore store = PlayerStore.Instance;
			int useCost = Settings.CardUseCost;
			if (store == null || store.playerCash < useCost)
			{
				Notify(L10n.F("ui.a756e0c9f3e3", useCost));
				return;
			}
			Profile profile = Arrival.ConvertWithCard(storeClient);
			if (profile == null)
			{
				Notify(L10n.T("ui.31bff399683d"));
				return;
			}
			StrangerGifts.CancelPendingFor(storeClient);
			store.PayMoney(useCost);
			Log.Msg("名片使用：支付 " + useCost + " 信用点");
			PlayIntro(storeClient, profile);
		}
		catch (Exception ex)
		{
			Log.Error("名片使用失败", ex);
		}
	}

	private static void PlayIntro(StoreClient c, Profile p)
	{
		try
		{
			Dialogue dialogue = Dlg.Line(p.displayName, L10n.F("ui.8eb9e2b33e7d", p.displayName));
			dialogue.SetEndAction(delegate
			{
				try
				{
					c.dismissable = true;
				}
				catch
				{
				}
			});
			if (!Dlg.Interrupt(c, dialogue))
			{
				try
				{
					PlayerStore.Instance.AddNightLog(L10n.F("ui.ffe86a1e2c76", p.displayName), "5b8bb5");
					return;
				}
				catch
				{
					return;
				}
			}
		}
		catch (Exception ex)
		{
			Log.Warn("播放自我介绍失败：" + ex.Message);
		}
	}

	private static void Notify(string text)
	{
		try
		{
			StoreUIManager.Instance.Notify(text);
		}
		catch
		{
			Log.Msg("提示（Notify 失败）：" + text);
		}
	}

	internal static void OnInventorStock(List<GameItem> ownedItems)
	{
		try
		{
			if (Hook.Armed && _storyDone && !ExistsAnywhere())
			{
				GameItem gameItem = NewCardItem(owned: false);
				if (gameItem != null)
				{
					gameItem.unitValue = 500L;
					PlayerStore.Instance.AddDirectSellingItemToTable(gameItem);
					Log.Msg("杰克逊博士上架名片（回购 500）：玩家手头没有名片");
				}
			}
		}
		catch (Exception ex)
		{
			Log.Warn("名片回购上架失败：" + ex.Message);
		}
	}

	internal static bool ExistsAnywhere()
	{
		try
		{
			EmporiumEntry instance = EmporiumEntry.Instance;
			if (instance == null)
			{
				return false;
			}
			foreach (GameItem allItem in instance.GetAllItems())
			{
				if (allItem != null && allItem.identifier == Const.CardItemId)
				{
					return true;
				}
			}
			return instance.HaveItem(Const.CardItemId, ownedOnly: false);
		}
		catch
		{
			return false;
		}
	}

	internal static void CheckUnlock()
	{
		try
		{
			if (Hook.Armed && !_storyDone && !_wildePending)
			{
				int baseStoreAttractiveness;
				try
				{
					baseStoreAttractiveness = PlayerStore.Instance.baseStoreAttractiveness;
				}
				catch
				{
					return;
				}
				if (baseStoreAttractiveness >= 700)
				{
					_wildePending = true;
					_schedDay = Registry.Day();
					SaveState();
					Log.Msg("店铺吸引力升级 3 完成（基础吸引力 " + baseStoreAttractiveness + "），已预约乔·王尔德明日送名片");
				}
			}
		}
		catch (Exception ex)
		{
			Log.Warn("名片解锁检查失败：" + ex.Message);
		}
	}

	internal static StoreClient TakePendingWildeVisit()
	{
		if (!_wildePending || _storyDone)
		{
			return null;
		}
		return BuildWildeClient();
	}

	private static StoreClient BuildWildeClient()
	{
		try
		{
			StoreClient storeClient = new StoreClient();
			storeClient.identifier = "dsfb_joe_card";
			storeClient.displayName = LocHelper.GetLocalizedClientName("name_joe_wild");
			storeClient.spriteName = "joe";
			storeClient.bubbleColor = "pink";
			storeClient.nonShootable = true;
			storeClient.clientIntent = StoreClient.ClientIntent.DIALOGUE;
			storeClient.dismissable = false;
			Dialogue dialogue = new Dialogue();
			dialogue.SetText(storeClient.displayName, L10n.T("ui.4be9694b296d")).NextDialogue().SetText(storeClient.displayName, L10n.T("ui.b7abb95b7750"))
				.NextDialogue()
				.SetText(storeClient.displayName, L10n.T("ui.d3fef2d751c9"))
				.NextDialogue()
				.SetText(storeClient.displayName, L10n.T("ui.c48dec5558f0"))
				.SetEndAction(delegate
				{
					try
					{
						_storyDone = true;
						_wildePending = false;
						SaveState();
						if (PlayerHasCard())
						{
							Log.Msg("Wilde 送名片：玩家已持有，只播放剧情");
							PlayerStore.Instance.DismissCurrentClient(callNextWhenPossible: false);
						}
						else
						{
							GameItem gameItem = NewCardItem(owned: true);
							if (gameItem == null)
							{
								Log.Error("名片生成失败，未交付");
								SaveState();
							}
							else if (!Drop.IntoStore(gameItem))
							{
								Log.Warn("Wilde 送名片时柜台 / 库存 / 地面都满，改为次日开门兜底送达");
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
								PlayerStore.Instance.DismissCurrentClient(callNextWhenPossible: false);
							}
						}
					}
					catch (Exception ex2)
					{
						Log.Error("交付名片失败", ex2);
					}
				});
			storeClient.mainDialogue = dialogue;
			storeClient.AddBasicDialog();
			storeClient.CompleteClientCreation();
			Log.Msg("乔·王尔德顾客对象已构建（送名片）");
			return storeClient;
		}
		catch (Exception ex)
		{
			Log.Error("构建乔·王尔德失败", ex);
			return null;
		}
	}

	internal static void DeliverIfPending()
	{
		try
		{
			if (!_wildePending)
			{
				return;
			}
			if (PlayerHasCard())
			{
				_storyDone = true;
				_wildePending = false;
				SaveState();
				return;
			}
			int num = Registry.Day();
			if (_schedDay >= 0 && num - _schedDay < 2)
			{
				Log.Msg("名片等 Wilde 上门（预约第 " + _schedDay + " 天，今天第 " + num + " 天）");
				return;
			}
			GameItem gameItem = NewCardItem(owned: true);
			if (gameItem == null)
			{
				Log.Error("名片兜底送达失败：生成失败");
				return;
			}
			if (!Drop.IntoStore(gameItem))
			{
				Log.Warn("名片兜底送达失败：放不下，下次开门再试");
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
			_storyDone = true;
			_wildePending = false;
			SaveState();
			PlayerStore.Instance.AddNightLog(L10n.T("ui.aeb60b7e4700"), "5b8bb5");
			Log.Msg("名片兜底送达（Wilde 那一趟未送到）");
		}
		catch (Exception ex)
		{
			Log.Error("名片兜底送达失败", ex);
		}
	}

	internal static bool EnsureAvailable()
	{
		try
		{
			if (PlayerHasCard())
			{
				return true;
			}
			GameItem item = NewCardItem(owned: true);
			if (item == null)
			{
				Log.Warn("每日补发名片失败：生成失败");
				return false;
			}
			if (!Drop.IntoStore(item))
			{
				Log.Warn("每日补发名片失败：柜台/库存/地面都满，明天再试");
				try { item.Destroy(); } catch { }
				return false;
			}
			_storyDone = true;
			_wildePending = false;
			SaveState();
			Log.Msg("每日补发名片：dsfb_business_card");
			return true;
		}
		catch (Exception ex)
		{
			Log.Warn("每日补发名片失败：" + ex.Message);
			return false;
		}
	}

	private static bool PlayerHasCard()
	{
		try
		{
			return EmporiumEntry.Instance.HaveItem(Const.CardItemId, ownedOnly: false);
		}
		catch
		{
			return false;
		}
	}

	private static GameItem NewCardItem(bool owned)
	{
		try
		{
			Register(LocateDirectory());
			GameItem gameItem = DirectoryMaster.Item(Const.CardItemId, owned);
			if (gameItem != null && !string.IsNullOrEmpty(gameItem.name) && gameItem.name != Const.CardItemId)
			{
				return gameItem;
			}
			gameItem = CreateCardItem();
			GeneralHelper.SetItemOwned(gameItem, owned);
			if (gameItem.uniqueId == 0)
			{
				gameItem.uniqueId = PlayerStore.Instance.GetUniqueID();
			}
			Log.Warn("名片由兜底工厂生成（物品目录未命中）");
			return gameItem;
		}
		catch (Exception ex)
		{
			Log.Error("生成名片失败", ex);
			return null;
		}
	}

	internal static void RefreshState()
	{
		LoadState();
		Register(LocateDirectory());
		RepairExistingItems();
	}
}
