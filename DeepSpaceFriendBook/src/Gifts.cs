using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DeepSpaceFriendBook;

/// <summary>免费赠与记账、次日回礼、朋友邀请。</summary>
internal static class Gifts
{
	private static readonly HashSet<GameItem> ShareItems = new HashSet<GameItem>();

	private static readonly Dictionary<int, int> SaleAppraised = new Dictionary<int, int>();

	private static readonly string[] SaleDiscountCategories = new string[6] { "discount", "bargainDiscount", "CATEGORY_FREE", "bribeDonation", "confrontSucessDiscount", "bargainBuyingDiscount" };

	private static readonly string[] BuyMarkupCategories = new string[1] { "bargainBuyingMarkup" };

	internal static void CaptureAppraised(GameItem item)
	{
		if (item == null)
		{
			return;
		}
		try
		{
			SaleAppraised[item.uniqueId] = EstimateAppraised(item);
		}
		catch (Exception ex)
		{
			Log.Warn("记录出售估价失败：" + ex.Message);
		}
	}

	internal static void OnSale(GameItem item, StoreClient client, int soldPrice)
	{
		try
		{
			if (item == null || client == null)
			{
				return;
			}
			string identifier = client.identifier ?? "";
			if (identifier.StartsWith("rr_invite_", StringComparison.Ordinal) || identifier.StartsWith("rr_mem_", StringComparison.Ordinal))
			{
				return;
			}
			int appraised;
			if (!SaleAppraised.TryGetValue(item.uniqueId, out appraised))
			{
				appraised = EstimateAppraised(item);
			}
			SaleAppraised.Remove(item.uniqueId);
			int value = Math.Max(0, appraised - soldPrice);
			if (value <= 0)
			{
				return;
			}
			Profile profile = ActiveVisits.Get(client) ?? Arrival.ProfileFromClient(client);
			if (profile == null)
			{
				if (IsFree(item))
				{
					StrangerGifts.OnFreeSale(item, client, value);
				}
				return;
			}
			int grace = GraceFromSavedCredits(value);
			if (grace <= 0)
			{
				return;
			}
			profile.gracePoints += grace;
			DeferredCommit.MarkPersistenceChanged();
			Log.Msg("恩惠入账：" + profile.displayName + " +" + grace + "（累计 " + profile.gracePoints + "）");
			// Notify(Lines.GetFormat("grace.gained", grace, profile.gracePoints));
		}
		catch (Exception ex)
		{
			Log.Warn("恩惠记账失败：" + ex.Message);
		}
	}

	internal static int GraceFromSavedCredits(int savedCredits)
	{
		if (savedCredits <= 0)
		{
			return 0;
		}
		return (int)(savedCredits * Settings.GraceConversionRate);
	}

	internal static bool HasBuyMarkupFeature(GameItem item)
	{
		if (item == null || item.itemFeatures == null)
		{
			return false;
		}
		foreach (ItemFeature feature in item.itemFeatures)
		{
			if (feature == null || feature.isDisabled)
			{
				continue;
			}
			string category = feature.category ?? "";
			string id = feature.identifier ?? "";
			if (category == "bargainBuyingMarkup" || id == "bargainBuyingMarkup")
			{
				return true;
			}
		}
		return false;
	}

	internal static int EstimateBuyBaseline(GameItem item)
	{
		return EstimateWithDisabled(item, BuyMarkupCategories);
	}

	internal static void OnBuyMarkup(GameItem item, StoreClient client, int paid, int baseline = -1)
	{
		try
		{
			if (item == null || client == null)
			{
				return;
			}
			string identifier = client.identifier ?? "";
			if (identifier.StartsWith("rr_invite_", StringComparison.Ordinal) || identifier.StartsWith("rr_mem_", StringComparison.Ordinal))
			{
				return;
			}
			if (baseline == -2 || !HasBuyMarkupFeature(item))
			{
				return;
			}
			Profile profile = ActiveVisits.Get(client) ?? Arrival.ProfileFromClient(client);
			if (profile == null)
			{
				return;
			}
			int appraised = ((baseline >= 0) ? baseline : EstimateWithDisabled(item, BuyMarkupCategories));
			int extra = Math.Max(0, paid - appraised);
			if (extra <= 0)
			{
				return;
			}
			profile.gracePoints += extra;
			DeferredCommit.MarkPersistenceChanged();
			Notify(Lines.GetFormat("grace.buy_markup", extra, profile.gracePoints));
			Log.Msg("收购加价恩惠：" + profile.displayName + " +" + extra + "（累计 " + profile.gracePoints + "）");
		}
		catch (Exception ex)
		{
			Log.Warn("收购加价恩惠记账失败：" + ex.Message);
		}
	}

	private static int EstimateAppraised(GameItem item)
	{
		return EstimateWithDisabled(item, SaleDiscountCategories);
	}

	private static int EstimateWithDisabled(GameItem item, string[] categories)
	{
		try
		{
			List<ItemFeature> disabled = new List<ItemFeature>();
			foreach (ItemFeature feature in item.itemFeatures)
			{
				if (feature == null || feature.isDisabled)
				{
					continue;
				}
				string category = feature.category ?? "";
				string id = feature.identifier ?? "";
				if (Array.IndexOf(categories, category) >= 0 || Array.IndexOf(categories, id) >= 0)
				{
					feature.isDisabled = true;
					disabled.Add(feature);
				}
			}
			long appraised = item.GetNegociatedValue();
			foreach (ItemFeature feature2 in disabled)
			{
				feature2.isDisabled = false;
			}
			return (int)Math.Max(0L, appraised);
		}
		catch (Exception ex)
		{
			Log.Warn("恩惠估价失败：" + ex.Message);
			return 0;
		}
	}

	internal static void TryQueueReturn(StoreClientManager manager, int day)
	{
		try
		{
			foreach (Profile profile in new List<Profile>(Registry.All))
			{
				if (profile == null || profile.gracePoints <= 0 || profile.lastVisitDay == day)
				{
					continue;
				}
				if (IsPresent(manager, profile))
				{
					continue;
				}
				GiftPlan plan = GiftPlanner.Plan(profile, profile.gracePoints);
				if (plan == null || plan.Picks.Count == 0)
				{
					continue;
				}
				StoreClient client = BuildReturn(profile, plan);
				if (client == null)
				{
					continue;
				}
				manager.AddClient(client);
				Favor.OnVisit(profile);
				profile.gracePoints = 0;
				profile.lastVisitDay = day;
				Log.Msg("回礼到店：" + profile.displayName + "（恩惠目标 " + plan.Target + "）");
			}
		}
		catch (Exception ex)
		{
			Log.Warn("排队回礼失败：" + ex.Message);
		}
	}

	internal static void TryQueueInvite(StoreClientManager manager, int day, bool front = false)
	{
		try
		{
			foreach (Profile profile in new List<Profile>(Registry.All))
			{
				if (profile == null || !profile.invitePending || profile.inviteDay != day)
				{
					continue;
				}
				StoreClient client = BuildInvite(profile);
				if (client != null)
				{
					if (front)
					{
						manager.clientStack.Insert(0, client);
					}
					else
					{
						manager.clientStack.Add(client);
					}
					Favor.OnVisit(profile);
					profile.invitePending = false;
					Log.Msg("邀请到店：" + profile.displayName);
				}
			}
		}
		catch (Exception ex)
		{
			Log.Warn("排队邀请失败：" + ex.Message);
		}
	}

	private static StoreClient BuildInvite(Profile profile)
	{
		List<GameItem> brought = new List<GameItem>();
		bool shared = false;
		StoreClient client = new StoreClient();
		client.identifier = "rr_invite_" + profile.id;
		client.displayName = profile.displayName;
		client.realName = profile.displayName;
		client.spriteName = profile.spriteName;
		client.clientFaction = profile.faction;
		client.clientIntent = StoreClient.ClientIntent.SELLNBUY;
		client.isBargainAvailable = false;
		client.isRegularSellDisable = true;
		client.nonShootable = true;
		client.SetBudget(0);
		client.willAcceptItem = delegate(GameItem item)
		{
			return item != null && (item.IsTag("FOOD") || item.IsTag("ALCOHOL") || item.IsTag("ALCOHOL_TAG") || item.IsTag("BREVAGE") || item.IsTag("BEVERAGE") || item.IsTag("PROCESSED_FOOD") || item.IsTag("SNACK") || item.IsTag("SNACK_TAG"));
		};
		client.onItemAddedToCounters = delegate(GameItem item)
		{
			try
			{
				if (item != null && GeneralHelper.IsItemOwned(item) && (item.IsTag("FOOD") || item.IsTag("ALCOHOL") || item.IsTag("ALCOHOL_TAG") || item.IsTag("BREVAGE") || item.IsTag("BEVERAGE") || item.IsTag("PROCESSED_FOOD") || item.IsTag("SNACK") || item.IsTag("SNACK_TAG")))
				{
					item.RemoveFeatureByCategory("bribeDonation");
					ItemFeature share = ItemFeatureList.Donation();
					share.identifier = "rr_share";
					share.category = "bribeDonation";
					string text = Lines.Get("share.label");
					share.SetPublicDisplay(text);
					share.SetActualDisplay(text);
					share.featureType = ItemFeature.FeatureType.TemporarySelling;
					item.AddItemFeature(share);
					ShareItems.Add(item);
				}
			}
			catch (Exception ex)
			{
				Log.Warn("分享补正失败：" + ex.Message);
			}
		};
		client.onItemBought = delegate(GameItem item, int cost)
		{
			try
			{
				if (item != null)
				{
					shared = true;
					InviteSongs.MarkShared(client);
					GameItem display = CopyShareDisplay(item);
					if (display != null)
					{
						brought.Add(display);
					}
				}
			}
			catch
			{
			}
		};
		client.onItemSold = null;
		string songLine = InviteSongs.BeginInvite(client, profile);
		string[] inviteTexts = new string[3] { Lines.Get("invite.greeting"), Lines.Get("invite.share"), songLine };
		Dialogue lastLine;
		client.mainDialogue = Dlg.Chain(profile.displayName, inviteTexts, out lastLine);
		client.OnDismiss = delegate
		{
			try
			{
				if (!shared)
				{
					profile.favor = Mathf.Max(0f, profile.favor - 5f);
					Notify(Lines.Get("invite.no_share"));
				}
				int alcoholCount = 0;
				foreach (GameItem item in brought)
				{
					if (item != null && item.IsTag("ALCOHOL"))
					{
						alcoholCount++;
					}
				}
				foreach (GameItem item in brought)
				{
					if (item != null)
					{
						GraphUtils.TryDestroyAll(new List<GameItem> { item }, 1);
					}
				}
				for (int i = 0; i < alcoholCount; i++)
				{
					GameItem emptyBottle = ItemSpawner.Spawn("wine_bottle", owned: true);
					if (emptyBottle != null)
					{
						PlayerStore.Instance.AddDirectSellingItemToTable(emptyBottle, isOwend: true);
					}
				}
				if (alcoholCount > 0)
				{
					Log.Msg("邀请离店：按酒类物品总数生成空酒瓶 " + alcoholCount + " 个");
				}
				InviteSongs.Forget(client);
				Registry.SaveMain();
			}
			catch
			{
			}
		};
		if (lastLine != null)
		{
			lastLine.SetEndAction(delegate
			{
				string[] pool = new string[6] { "processed_meat", "cat_bar", "li_eat_snackbar", "galaxy_blend", "red_beer", "nudka" };
				int count = RNG.GetRandomInt(1, 3);
				for (int i = 0; i < count; i++)
				{
					string id = pool[RNG.GetRandomInt(0, pool.Length - 1)];
					GameItem item = ItemSpawner.Spawn(id, owned: false);
					if (item != null)
					{
						brought.Add(item);
						PlayerStore.Instance.AddDirectSellingItemToTable(item);
					}
				}
			});
		}
		client.AddBasicDialog();
		client.allDoneDialogue = null;
		client.CompleteClientCreation();
		InviteSongs.AttachDeparture(client);
		ActiveVisits.Bind(client, profile);
		return client;
	}

	private static GameItem CopyShareDisplay(GameItem item)
	{
		try
		{
			GameItem display = item.CloneLinked();
			if (display == null)
			{
				return null;
			}
			display.RemoveFeatureTemporarySelling();
			display.RemoveFeatureTemporaryBuying();
			display.EnableTag("NOT_FOR_RESALE");
			GeneralHelper.SetItemOwned(display, true);
			PlayerStore.Instance.AddDirectSellingItemToTable(display, isOwend: true);
			return display;
		}
		catch (Exception ex)
		{
			Log.Warn("复制分享展示品失败：" + ex.Message);
			return null;
		}
	}

	private static ItemFeature GiftDonationBuying()
	{
		ItemFeature itemFeature = ItemFeatureList.Donation();
		itemFeature.featureType = ItemFeature.FeatureType.TemporaryBuying;
		itemFeature.identifier = "rr_giftDonation";
		itemFeature.category = "bribeDonation";
		return itemFeature;
	}

	private static bool ShareFood(Profile profile)
	{
		return ShareTag("FOOD");
	}

	private static bool ShareDrink(Profile profile)
	{
		return ShareTag("ALCOHOL") || ShareTag("BREVAGE");
	}

	private static bool ShareTag(string tag)
	{
		try
		{
			foreach (GameItem item in EmporiumEntry.Instance.GetAllItems())
			{
				if (item != null && GeneralHelper.IsItemOwned(item) && item.IsTag(tag))
				{
					GraphUtils.TryDestroyAll(new List<GameItem> { item }, 1);
					return true;
				}
			}
		}
		catch
		{
		}
		return false;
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

	internal static void QueueTestReturn()
	{
		try
		{
			Profile profile = Registry.All.FirstOrDefault(p => p != null && p.gracePoints > 0);
			if (profile == null)
			{
				// Notify(Lines.Get("test.none"));
				return;
			}
			profile.gracePoints = Math.Max(profile.gracePoints, 1);
			profile.lastVisitDay = 0;
			TryQueueReturn(PlayerStore.Instance.storeClientManager, Registry.Day());
			Log.Msg("测试回礼：已插入队首 " + profile.displayName);
		}
		catch (Exception ex)
		{
			Log.Warn("测试回礼失败：" + ex.Message);
		}
	}

	internal static void QueueTestInvite(Profile explicitProfile = null)
	{
		try
		{
			Profile profile = explicitProfile;
			if (profile == null)
			{
				profile = Registry.All.FirstOrDefault(p => p != null && p.friend)
					?? Registry.All.FirstOrDefault(p => p != null);
			}
			if (profile == null)
			{
				// Notify(Lines.Get("test.none"));
				return;
			}
			if (explicitProfile == null)
			{
				profile.favor = Mathf.Max(profile.favor, 90f);
				profile.friend = true;
				profile.inviteDay = Registry.Day();
				profile.invitePending = true;
			}
			StoreClient client = BuildInvite(profile);
			if (client == null)
			{
				Log.Warn("测试邀请：构建邀请客户失败。");
				// Notify(Lines.Get("test.none"));
				return;
			}
			StoreClientManager manager = PlayerStore.Instance.storeClientManager;
			manager.clientStack.RemoveAll(c => c != null && c.identifier == client.identifier);
			manager.clientStack.Insert(0, client);
			if (explicitProfile == null)
			{
				profile.invitePending = false;
			}
			Registry.SaveMain();
			Log.Msg("测试邀请：已插入队首 " + profile.displayName);
		}
		catch (Exception ex)
		{
			Log.Warn("测试邀请失败：" + ex.Message);
		}
	}

	private static StoreClient BuildReturn(Profile profile, GiftPlan plan)
	{
		if (plan == null || plan.Picks.Count == 0)
		{
			return null;
		}
		StoreClient client = new StoreClient();
		client.identifier = "rr_gift_" + profile.id;
		client.displayName = profile.displayName;
		client.realName = profile.displayName;
		client.spriteName = profile.spriteName;
		client.clientFaction = profile.faction;
		client.clientIntent = StoreClient.ClientIntent.SELL;
		client.isBargainAvailable = false;
		client.OnDismiss = delegate
		{
			Registry.SaveMain();
			Log.Msg("回礼结算（离店清零）：" + profile.displayName);
		};
		Dialogue giftLast;
		client.mainDialogue = Dlg.Chain(profile.displayName, new string[1] { Lines.Get("gift.greeting") }, out giftLast);
		giftLast.SetEndAction(delegate
			{
				foreach (GiftPick pick in plan.Picks)
				{
					for (int i = 0; i < pick.Count; i++)
					{
						try
						{
							GameItem item = GiftPlanner.Create(pick.Spec);
							if (item != null)
							{
								item.AddItemFeature(GiftDonationBuying());
								PlayerStore.Instance.AddDirectSellingItemToTable(item);
							}
						}
						catch (Exception ex)
						{
							Log.Warn("回礼物品生成失败：" + pick.Spec.Id + " " + ex.Message);
						}
					}
				}
			});
		Dialogue giftDoneLast;
		client.allDoneDialogue = Dlg.Chain(profile.displayName, new string[1] { Lines.Get("gift.done") }, out giftDoneLast);
		giftDoneLast.SetEndAction(delegate
		{
			DialogUIManager.Instance.CurrentClientLeave();
		});
		client.AddBasicDialog();
		client.CompleteClientCreation();
		ActiveVisits.Bind(client, profile);
		return client;
	}

	internal static bool IsFree(GameItem item)
	{
		ItemFeature feature = item.FindItemFeatureByCategory("CATEGORY_FREE");
		return feature != null && feature.GetCurrentItemCondition() != null && feature.GetCurrentItemCondition().identifier == "freeFree";
	}

	internal static bool IsShareItem(GameItem item)
	{
		return item != null && ShareItems.Contains(item);
	}

	private static bool IsPresent(StoreClientManager manager, Profile profile)
	{
		try
		{
			foreach (StoreClient client in manager.clientStack)
			{
				if (client != null && client.displayName == profile.displayName)
				{
					return true;
				}
			}
		}
		catch
		{
		}
		return false;
	}
}
