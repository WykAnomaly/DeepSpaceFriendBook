using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeepSpaceFriendBook;

/// <summary>
/// 登门拜访店铺：复用 DrJackson 的商店场景、库存与交易交互。
/// </summary>
internal static class VisitShop
{
	private static bool _active;
	private static bool _pendingShopReply;
	private static bool _purchaseSeen;
	private static Profile _profile;
	private static StoreClient _merchant;
	private static int _stockDay = -1;
	private static readonly Dictionary<string, List<GameItem>> _dailyStock = new Dictionary<string, List<GameItem>>(StringComparer.Ordinal);
	private static readonly Dictionary<string, string> _dailyTemplates = new Dictionary<string, string>(StringComparer.Ordinal);
	private static SpriteRenderer _shopSceneRenderer;
	private static Sprite _originalShopSprite;
	private static GameObject _portraitObject;
	private static BackflipIdleAnimator _portraitMotion;
	private static GameObject _foregroundObject;

	internal static bool Active => _active;

	internal static void ResetStockCache()
	{
		_stockDay = -1;
		ClearStockCache();
	}

	private static void EnsureStockDay()
	{
		int day = Registry.Day();
		if (_stockDay == day)
		{
			return;
		}
		_stockDay = day;
		ClearStockCache();
	}

	private static void ClearStockCache()
	{
		foreach (List<GameItem> items in _dailyStock.Values)
		{
			if (items == null)
			{
				continue;
			}
			foreach (GameItem item in items)
			{
				if (item == null)
				{
					continue;
				}
				try
				{
					if (!(item is GameItemElement element) || !element.IsDestroyed())
					{
						item.Destroy();
					}
				}
				catch
				{
				}
			}
		}
		_dailyStock.Clear();
		_dailyTemplates.Clear();
	}

	private static void RestoreStock(List<GameItem> items)
	{
		if (items == null)
		{
			return;
		}
		foreach (GameItem item in items)
		{
			if (item == null)
			{
				continue;
			}
			try
			{
				if (item is GameItemElement element && element.IsDestroyed())
				{
					continue;
				}
				PlayerStore.Instance.AddDirectSellingItemToTable(item, isOwend: false, isStolen: false, ignorePerk: true);
			}
			catch (Exception ex)
			{
				Log.Warn("恢复店铺余货失败：" + ex.Message);
			}
		}
	}

	private static void CaptureStockForDay()
	{
		if (_profile == null || string.IsNullOrEmpty(_profile.id) || _merchant == null || EmporiumEntry.Instance == null)
		{
			return;
		}
		try
		{
			EnsureStockDay();
			List<GameItem> stock = new List<GameItem>();
			HashSet<GameItem> seen = new HashSet<GameItem>();
			try
			{
				AddStockItems(StockPageHelper.GetHeldItems(_merchant), stock, seen);
			}
			catch (Exception ex)
			{
				Log.Warn("读取店铺库存页余货失败：" + ex.Message);
			}
			AddStockItems(EmporiumEntry.Instance.frontInvinvElement?.childItems, stock, seen);
			AddStockItems(EmporiumEntry.Instance.backInvinvElement?.childItems, stock, seen);
			_dailyStock[_profile.id] = stock;
			Log.Msg("店铺当日余货：" + _profile.displayName + " / " + stock.Count + " 件");
		}
		catch (Exception ex)
		{
			Log.Warn("缓存店铺余货失败：" + ex.Message);
		}
	}

	private static void AddStockItems(IEnumerable<GameItem> items, List<GameItem> stock, HashSet<GameItem> seen)
	{
		if (items == null)
		{
			return;
		}
		List<GameItem> snapshot = new List<GameItem>();
		foreach (GameItem item in items)
		{
			snapshot.Add(item);
		}
		foreach (GameItem item in snapshot)
		{
			if (item == null || GeneralHelper.IsItemOwned(item) || !seen.Add(item))
			{
				continue;
			}
			GameInventory parent = item.parentInventory;
			if (parent != null)
			{
				parent.Expel(item);
			}
			stock.Add(item);
		}
	}

	internal static void NotifyDealAccepted()
	{
		if (!_active || !_purchaseSeen)
		{
			return;
		}
		_purchaseSeen = false;
		if (_portraitMotion != null)
		{
			_portraitMotion.PlayBackflip();
		}
		QueueShopPurchaseReply(_profile);
	}

	internal static void HideCreditDisplay()
	{
		try
		{
			StoreUIManager manager = StoreUIManager.Instance;
			if (manager == null || manager.storeCreditDisplay == null || manager.storeCreditDisplay.creditDisplayText == null)
			{
				return;
			}
			manager.storeCreditDisplay.creditDisplayText.gameObject.SetActive(false);
		}
		catch (Exception ex)
		{
			Log.Warn("隐藏余额显示失败：" + ex.Message);
		}
	}

	internal static void Open(Profile p)
	{
		_active = true;
		_pendingShopReply = false;
		_purchaseSeen = false;
		_profile = p;
		_merchant = null;
		EnsureStockDay();
		try
		{
			if (p == null || MapUIManager.Instance == null || PlayerStore.Instance == null)
			{
				VisitSystem.ReturnToBook();
				return;
			}
			List<GameItem> cachedStock = null;
			bool hasCachedStock = !string.IsNullOrEmpty(p.id) && _dailyStock.TryGetValue(p.id, out cachedStock);
			MapUIManager map = MapUIManager.Instance;
			PlayerStore.Instance.playerLocation = PlayerStore.PlayerLocation.INVENTOR;
			VisitLocation.SetStageVisible(false);
			if (map.upgradeStoreScene != null)
			{
				map.upgradeStoreScene.SetActive(true);
				ReplaceShopSceneBackground(p);
			}
			if (EmporiumEntry.Instance != null)
			{
				// 串门整次外出共用一套 afterhour 背包/地面/双手栏；切店铺只切交易界面，
				// 不重复 Transfer，避免背包和手中物品被刷新/清空。
				// Show() 会把窗口位置重置到默认锚点；先 Show，再 Validate 设置布局。
				EmporiumEntry.Instance.frontInvWindow.Show();
				EmporiumEntry.Instance.backInvWindow.Show();
				EmporiumEntry.Instance.Validate();
				map.TransferBackInvToCounter();
				EmporiumEntry.Instance.FitExpandedFrontCounterAboveBag();
			}
			StoreClient merchant = BuildMerchant(p);
			_merchant = merchant;
			if (merchant != null)
			{
				// 按原版 DrJackson 的顺序：先在 stockingAhead 阶段生成库存，再激活商人，最后接管库存页。
				// 同一店铺同一游戏日只生成一次库存；再次进入只恢复上次留下的货物。
				StockPageHelper.BeginStockingAhead();
				try
				{
					if (hasCachedStock)
					{
						RestoreStock(cachedStock);
					}
					else
					{
						StockMerchant(merchant);
						AddFallbackStock(p);
					}
				}
				finally
				{
					StockPageHelper.EndStockingAhead();
				}
				ActivateMerchant(merchant);
				// 进店/购买由独立气泡层固定播报，原版购买后的 accept/allDone 对话不再启动。
				// OnDealAccepted 的默认回退分支由 PatchVisitShopPurchaseDialogue 拦截。
				merchant.mainDialogue = null;
				merchant.acceptDealDialogue = null;
				merchant.acceptDealDialoguePlayed = true;
				merchant.allDoneDialogue = null;
				merchant.isMainDialogueStarted = false;
				// 原版一次结算多件时会按件触发 onItemSold；这里只记下发生过成交，
				// 由 OnDealAccepted 的一次性补丁统一播报“谢谢惠顾”。
				merchant.onItemSold = (Action<GameItem, int>)Delegate.Combine(merchant.onItemSold, new Action<GameItem, int>(delegate
				{
					_purchaseSeen = true;
				}));
				if (PlayerStore.Instance.currentClientInstance != null)
				{
					StockPageHelper.AdoptPages(PlayerStore.Instance.currentClientInstance.GetClientBlueprint());
				}
				Log.Msg("店铺拜访：" + p.displayName + " / 前台 " + (EmporiumEntry.Instance?.frontInvinvElement?.childItems.Count ?? 0) + " / 后台 " + (EmporiumEntry.Instance?.backInvinvElement?.childItems.Count ?? 0) + " / 库存页 " + StockPageHelper.GetPageCount(merchant));
			}
			if (map.UIUpgradeMerchantPanel != null)
			{
				map.UIUpgradeMerchantPanel.SetActive(true);
			}
			if (StoreUIManager.Instance != null)
			{
				StoreUIManager.Instance.SetClientPositionToDrJackson();
				if (StoreUIManager.Instance.storeCreditDisplay != null && StoreUIManager.Instance.storeCreditDisplay.creditDisplayText != null)
				{
					StoreUIManager.Instance.storeCreditDisplay.creditDisplayText.gameObject.SetActive(true);
				}
				map.SetCreditDisplayPositionToDrJackson();
			}
			PlayerStore.Instance.daySinceLastBrowseUpgrade = 0;
			if (merchant != null)
			{
				ShowShopDialogue(p, L10n.T("ui.visit.shop_greeting"), delegate
				{
					ShowPendingShopReply(p);
				});
			}
		}
		catch (Exception ex)
		{
			Log.Error("打开店铺拜访失败", ex);
			Close();
			VisitSystem.ReturnToBook();
		}
	}

	private static void QueueShopPurchaseReply(Profile p)
	{
		if (!_active)
		{
			return;
		}
		if (CommissionDialoguePanel.IsActive || (DialogUIManager.Instance != null && DialogUIManager.Instance.currentDialog != null))
		{
			_pendingShopReply = true;
			return;
		}
		ShowShopReply(p);
	}

	private static void ShowPendingShopReply(Profile p)
	{
		if (_active && _pendingShopReply)
		{
			ShowShopReply(p);
		}
	}

	private static void ShowShopReply(Profile p)
	{
		if (!_active)
		{
			_pendingShopReply = false;
			return;
		}
		if (CommissionDialoguePanel.IsActive || (DialogUIManager.Instance != null && DialogUIManager.Instance.currentDialog != null))
		{
			_pendingShopReply = true;
			return;
		}
		_pendingShopReply = false;
		ShowShopDialogue(p, L10n.T("ui.visit.shop_purchase"), delegate
		{
			ShowPendingShopReply(p);
		});
	}

	private static void ShowShopDialogue(Profile p, string text, Action onDone = null)
	{
		if (!_active || p == null || string.IsNullOrEmpty(text))
		{
			return;
		}
		try
		{
			List<CommissionDialoguePage> pages = new List<CommissionDialoguePage>();
			Dialogue chain = Dlg.Chain(p.displayName, new string[1] { text }, out Dialogue _);
			while (chain != null)
			{
				pages.Add(new CommissionDialoguePage
				{
					Speaker = "shopkeeper",
					SpeakerName = p.displayName,
					Text = chain.plainText ?? "",
					Profile = p
				});
				chain = chain.nextDialogue;
			}
			CommissionDialoguePanel.Show(pages, onDone, contextCheck: () => _active);
		}
		catch (Exception ex)
		{
			Log.Warn("播放店铺对话失败：" + ex.Message);
		}
	}

	private static void ReplaceShopSceneBackground(Profile p)
	{
		try
		{
			if (_shopSceneRenderer != null)
			{
				return;
			}
			GameObject scene = MapUIManager.Instance?.upgradeStoreScene;
			if (scene == null)
			{
				return;
			}
			Transform target = scene.transform.Find("inventor_scene");
			if (target == null)
			{
				return;
			}
			_shopSceneRenderer = target.GetComponent<SpriteRenderer>();
			if (_shopSceneRenderer == null)
			{
				return;
			}
			_originalShopSprite = _shopSceneRenderer.sprite;
			Sprite shopSprite = CustomUIManager.Instance?.GetSprite(Const.ModId + ":dsfb_visit_shop", quiet: true);
			if (shopSprite == null)
			{
				return;
			}
			_shopSceneRenderer.sprite = shopSprite;
			CreateShopLayers(p);
		}
		catch (Exception ex)
		{
			Log.Warn("替换拜访店铺背景失败：" + ex.Message);
		}
	}

	private static void CreateShopLayers(Profile p)
	{
		try
		{
			Bounds background = _shopSceneRenderer.bounds;
			Transform parent = _shopSceneRenderer.transform.parent;
			Sprite portraitSprite = null;
			if (p != null && SpriteDict.Instance != null)
			{
				string spriteName = !string.IsNullOrEmpty(p.spriteName) ? p.spriteName : Sprites.Concrete("default", p.faction, p.Female);
				portraitSprite = PortraitStudioCompat.Resolve(spriteName);
			}
			if (portraitSprite != null)
			{
				GameObject portrait = new GameObject("dsfb_visit_portrait_" + p.id);
				portrait.transform.SetParent(parent, false);
				SpriteRenderer renderer = portrait.AddComponent<SpriteRenderer>();
				renderer.sprite = portraitSprite;
				renderer.sortingOrder = _shopSceneRenderer.sortingOrder + 1;
				Bounds portraitBounds = portraitSprite.bounds;
				float targetHeight = background.size.y * 0.52f;
				float scale = portraitBounds.size.y > 0f ? targetHeight / portraitBounds.size.y : 1f;
				Vector3 parentScale = parent != null ? parent.lossyScale : Vector3.one;
				portrait.transform.localScale = new Vector3(scale / Mathf.Max(0.0001f, parentScale.x), scale / Mathf.Max(0.0001f, parentScale.y), 1f);
				portrait.transform.position = new Vector3(background.center.x, background.min.y + background.size.y * 0.42f + targetHeight * 0.5f, _shopSceneRenderer.transform.position.z - 0.01f);
				PortraitDialogueAnchor dialogueAnchor = portrait.AddComponent<PortraitDialogueAnchor>();
				dialogueAnchor.Capture(renderer);
				BackflipIdleAnimator idleAnimator = portrait.AddComponent<BackflipIdleAnimator>();
				idleAnimator.ConfigureIdle(targetHeight, parentScale.y);
				_portraitMotion = idleAnimator;
				_portraitObject = portrait;
			}
			Sprite frontSprite = CustomUIManager.Instance?.GetSprite(Const.ModId + ":dsfb_visit_shop_front", quiet: true);
			if (frontSprite != null)
			{
				GameObject foreground = new GameObject("dsfb_visit_counter_front");
				foreground.transform.SetParent(parent, false);
				SpriteRenderer renderer2 = foreground.AddComponent<SpriteRenderer>();
				renderer2.sprite = frontSprite;
				renderer2.sortingOrder = _shopSceneRenderer.sortingOrder + 2;
				foreground.transform.position = _shopSceneRenderer.transform.position;
				foreground.transform.rotation = _shopSceneRenderer.transform.rotation;
				foreground.transform.localScale = _shopSceneRenderer.transform.localScale;
				_foregroundObject = foreground;
			}
		}
		catch (Exception ex)
		{
			Log.Warn("创建店铺分层失败：" + ex.Message);
		}
	}

	private static void RestoreShopSceneBackground()
	{
		try
		{
			if (_portraitObject != null)
			{
				UnityEngine.Object.Destroy(_portraitObject);
			}
			if (_foregroundObject != null)
			{
				UnityEngine.Object.Destroy(_foregroundObject);
			}
			if (_shopSceneRenderer != null && _originalShopSprite != null)
			{
				_shopSceneRenderer.sprite = _originalShopSprite;
			}
		}
		catch (Exception ex)
		{
			Log.Warn("恢复拜访店铺背景失败：" + ex.Message);
		}
		_portraitObject = null;
		_portraitMotion = null;
		_foregroundObject = null;
		_shopSceneRenderer = null;
		_originalShopSprite = null;
	}

	private static StoreClient BuildMerchant(Profile p)
	{
		string template = PickTemplate(p);
		if (string.IsNullOrEmpty(template))
		{
			return null;
		}
		StoreClient client = StoreClientListDict.CreateStoreClient(template);
		if (client == null)
		{
			return null;
		}
		client.displayName = p.displayName;
		client.realName = p.displayName;
		client.spriteName = p.spriteName;
		client.identifier = "dsfb_shop_" + p.id;
		if (!string.IsNullOrEmpty(p.faction))
		{
			client.clientFaction = p.faction;
		}
		client.nonShootable = true;
		client.dismissable = false;
		// 商店界面需要把熟客视为“出售者”，玩家才能从柜台上购买。
		client.clientIntent = StoreClient.ClientIntent.SELL;
		CommissionSystem.AttachCounterHandler(client, p);
		return client;
	}

	private static string PickTemplate(Profile p)
	{
		if (p == null || string.IsNullOrEmpty(p.jobId))
		{
			return "";
		}
		string[] preferred = Jobs.Prototypes(p.jobId);
		if (p.jobId == "mystery_merchant" && preferred != null && preferred.Length > 0)
		{
			return PickDailyTemplate(p, preferred);
		}
		if (preferred != null && preferred.Length > 0)
		{
			return preferred[0];
		}
		string[] replacement = Jobs.ReplacementPrototypes(p.jobId);
		if (replacement != null && replacement.Length > 0)
		{
			// retired_common 会继承一批普通顾客原型；退职职业自己的商店原型通常就是 jobId 本身。
			for (int i = 0; i < replacement.Length; i++)
			{
				if (string.Equals(replacement[i], p.jobId, StringComparison.Ordinal) || string.Equals(replacement[i], p.jobPrototypeId, StringComparison.Ordinal))
				{
					return replacement[i];
				}
			}
			return replacement[replacement.Length - 1];
		}
		return "";
	}

	private static string PickDailyTemplate(Profile p, string[] prototypes)
	{
		if (!string.IsNullOrEmpty(p.id) && _dailyTemplates.TryGetValue(p.id, out string chosen) && Array.IndexOf(prototypes, chosen) >= 0)
		{
			return chosen;
		}
		chosen = prototypes[RNG.GetRandomInt(0, prototypes.Length - 1)];
		if (!string.IsNullOrEmpty(p.id))
		{
			_dailyTemplates[p.id] = chosen;
		}
		Log.Msg("神秘商人店铺原型：" + p.displayName + " → " + chosen + "（" + prototypes.Length + " 选 1）");
		return chosen;
	}

	private static void ActivateMerchant(StoreClient client)
	{
		try
		{
			if (MapUIManager.Instance != null)
			{
				MapUIManager.Instance.ActivateClientOutsideStore();
			}
			PlayerStore.Instance.currentClientInstance = StoreClientInstance.CreateClientInstance(client);
			if (StoreClientMono.Instance != null && StoreClientMono.Instance.image != null && client != null)
			{
				StoreClientMono.Instance.image.sprite = PortraitStudioCompat.Resolve(client.GetSprite());
			}
			if (StoreUIManager.Instance != null)
			{
				StoreUIManager.Instance.HideClient();
			}
			PlayerStore.Instance.isClientArrived = true;
		}
		catch (Exception ex)
		{
			Log.Warn("激活店铺商人失败：" + ex.Message);
		}
	}

	private static void AddFallbackStock(Profile p)
	{
		try
		{
			if (p == null || EmporiumEntry.Instance == null || EmporiumEntry.Instance.frontInvinvElement == null)
			{
				return;
			}
			string[] items = null;
			int copies = 1;
			if (p.jobId == "artisan_inventor")
			{
				items = new[] { "printer", "printer_plastic", "screwdriver", "wire" };
			}
			else if (p.jobId == "artisan_food_stall")
			{
				items = new[] { "soda_red", "energy_drink", "cat_bar", "li_eat_snackbar", "beis_icecream" };
				copies = 2;
			}
			if (items == null)
			{
				return;
			}
			foreach (string id in items)
			{
				for (int i = 0; i < copies; i++)
				{
					GameItem item = ItemSpawner.Spawn(id, owned: false);
					if (item != null)
					{
						PlayerStore.Instance.AddDirectSellingItemToTable(item);
					}
				}
			}
		}
		catch (Exception ex)
		{
			Log.Warn("补充店铺货物失败：" + ex.Message);
		}
	}

	private static void StockMerchant(StoreClient client)
	{
		try
		{
			Dialogue line = client?.mainDialogue;
			if (line == null)
			{
				return;
			}
			int guard = 0;
			while (line.nextDialogue != null && guard++ < 32)
			{
				line = line.nextDialogue;
			}
			line.ExecuteEndAction();
		}
		catch (Exception ex)
		{
			Log.Warn("生成店铺货物失败：" + ex.Message);
		}
	}

	internal static void Close()
	{
		if (!_active)
		{
			return;
		}
		CaptureStockForDay();
		_active = false;
		_pendingShopReply = false;
		_purchaseSeen = false;
		HideCreditDisplay();
		try
		{
			MapUIManager map = MapUIManager.Instance;
			if (NegociationUIManager.Instance != null)
			{
				NegociationUIManager.Instance.CloseUI();
			}
			if (EmporiumEntry.Instance != null)
			{
				List<GameItem> owned = new List<GameItem>();
				GameGridInventory[] grids = new GameGridInventory[2]
				{
					EmporiumEntry.Instance.frontInvinvElement,
					EmporiumEntry.Instance.backInvinvElement
				};
				foreach (GameGridInventory grid in grids)
				{
					if (grid == null)
					{
						continue;
					}
					foreach (GameItem childItem in grid.childItems)
					{
						if (GeneralHelper.IsItemOwned(childItem))
						{
							childItem.CloseContentWindow(includeChildren: true);
							grid.Expel(childItem);
							owned.Add(childItem);
						}
					}
				}
				EmporiumEntry.Instance.ResetFrontCounterGrid();
				EmporiumEntry.Instance.ClearFrontInv();
				EmporiumEntry.Instance.ClearBackInv();
				if (map != null)
				{
					map.TransferCounterToBackInv();
				}
				foreach (GameItem item in owned)
				{
					GraphUtils.EmporiumTryAdd(EmporiumEntry.Instance.backInvWindow, item);
				}
				// 离开店铺后回到串门外出的总览/熟人家，不能把原版前后柜台继续留在场景里。
				// 与 OnLeaveStore 一致，只做 SetActive(false)，保留 WindowsHandler/浮层登记；
				// 这样回店时 OnArriveStore 重新激活后柜台，家中的临时委托柜台也能照常复用。
				if (EmporiumEntry.Instance.frontInvWindow != null)
				{
					EmporiumEntry.Instance.frontInvWindow.rectTransform.gameObject.SetActive(false);
				}
				if (EmporiumEntry.Instance.backInvWindow != null)
				{
					EmporiumEntry.Instance.backInvWindow.rectTransform.gameObject.SetActive(false);
				}
			}
			if (map != null)
			{
				map.ResetCreditDisplayPosition();
				map.DeactivateClientOutsideStore();
				if (map.UIUpgradeMerchantPanel != null)
				{
					map.UIUpgradeMerchantPanel.SetActive(false);
				}
				if (map.upgradeStoreScene != null)
				{
					map.upgradeStoreScene.SetActive(false);
				}
				RestoreShopSceneBackground();
			}
			VisitLocation.SetStageVisible(true);
			VisitSystem.SetStage(VisitSystem.EntrySpriteKeyForViews());
		}
		catch (Exception ex)
		{
			Log.Warn("关闭店铺拜访清理失败：" + ex.Message);
		}
		_profile = null;
		_merchant = null;
	}
}
