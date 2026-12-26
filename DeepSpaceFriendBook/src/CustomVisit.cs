using System;
using System.Collections.Generic;

namespace DeepSpaceFriendBook;

/// <summary>
/// 文档里标了“非原版”的词条：不套原版原型，用自建顾客 + 短对话实现。
/// 只写简单行为（收什么 / 卖什么 / 预算），复杂机制（电话订货、调查进度等）仍走各自的系统。
/// </summary>
internal static class CustomVisit
{
	private static readonly string[] LuxuryIds = new string[6]
	{
		"bottled_water_premium", "skincare_cream", "neuroactive_perfume", "pheromone_perfume", "turbo_booster_adv", "scratcher_stack"
	};

	internal static StoreClient Build(Profile p, TraitDef def)
	{
		StoreClient client = BuildRaw(p, def);
		if (client == null || p == null)
		{
			return client;
		}
		Arrival.Adopt(client, p);
		return client;
	}

	private static StoreClient BuildRaw(Profile p, TraitDef def)
	{
		if (p == null || def == null)
		{
			return null;
		}
		switch (def.Id)
		{
		case "side.mod_enthusiast":
			return ModEnthusiastVisit(p, def);
		case "side.luxury_trader":
			return LuxuryTraderVisit(p, def);
		case "side.junk_collector":
			return JunkCollectorVisit(p, def);
		case "exp.sentinel":
			return SentinelVisit(p, def);
		case "side.scrap_master":
		case "side.master_thief":
		case "side.hospital_exec":
			return PoolVisit(p, def);
		case "side.box_supplier":
			return SupplyVisit(p, def);
		case "side.volunteer":
			return VolunteerVisit(p, def);
		case "side.breeder":
			return BreederVisit(p, def);
		case "exp.music_lover":
			return MusicLoverVisit(p, def);
		case "exp.meat_eater":
			return MeatEaterVisit(p, def);
		case "exp.playboy":
			return PlayboyVisit(p, def);
		case "exp.addict":
			return AddictVisit(p, def);
		case "side.hydra_exec":
			return HydraVisit(p, def);
		case "exp.party_animal":
			return PartyVisit(p, def);
		case "side.chemist":
			return ChemistVisit(p, def);
		case "side.justice_man":
			return JusticeManVisit(p, def);
		case "exp.animal_friend":
			return AnimalFriendVisit(p, def);
		case "exp.fitness":
			return FitnessVisit(p, def);
		case "exp.clumsy":
			return ClumsyVisit(p, def);
		default:
			return null;
		}
	}

	internal static string[] Greeting(Profile p, TraitDef def)
	{
		if (def == null)
		{
			return Localization.Group("trait.default");
		}
		return TraitLines.GetLines(def.Id);
	}

	private static StoreClient PartyVisit(Profile p, TraitDef def)
	{
		StoreClient c = Make(p, def);
		c.clientIntent = StoreClient.ClientIntent.DIALOGUE;
		c.nonShootable = true;
		c.dismissable = true;
		Dialogue last;
		string[] lines = TraitLines.GetLines("exp.party_animal");
		c.mainDialogue = Dlg.Chain(p.displayName, lines, out last);
		last.SetEndAction(delegate
		{
			try
			{
				for (int i = 0; i < 2; i++)
				{
					GameItem wine = WineHelper.CreateFinishedWineForDebug(RNG.GetRandomInt(4, 5));
					PlayerStore.Instance.AddDirectSellingItemToTable(wine, isOwend: true);
				}
				DialogUIManager.Instance.CurrentClientLeave();
			}
			catch (Exception ex)
			{
				Log.Warn("派对达人送酒失败：" + ex.Message);
			}
		});
		c.AddBasicDialog();
		c.CompleteClientCreation();
		return c;
	}


	private static int ScrapCount()
	{
		int min = 5;
		int max = 6;
		int dayCounter = StoreStation.GetDayCounter();
		if (dayCounter >= 60)
		{
			min = 8;
			max = 9;
		}
		else if (dayCounter >= 40)
		{
			min = 7;
			max = 8;
		}
		else if (dayCounter >= 20)
		{
			min = 6;
			max = 7;
		}
		return RNG.GetRandomInt(min, max);
	}

	private static StoreClient SellMany(Profile p, TraitDef def, string[] itemIds, int count, int markup = 0, int stolenHeat = 0)
	{
		StoreClient c = Make(p, def);
		c.clientIntent = StoreClient.ClientIntent.SELL;
		c.isBargainAvailable = false;
		c.isOfferWholesale = false;
		Dialogue last;
		c.mainDialogue = Dlg.Chain(p.displayName, Greeting(p, def), out last);
		last.SetEndAction(delegate
		{
			try
			{
				foreach (string text in itemIds)
				{
					for (int i = 0; i < count; i++)
					{
						GameItem gameItem = SupplyCrates.Create(text) ?? DirectoryMaster.Item(text, isOwned: false);
						if (gameItem == null)
						{
							continue;
						}
						if (markup != 0)
						{
							gameItem.unitValue = gameItem.unitValue * (100 + markup) / 100;
						}
						if (stolenHeat > 0)
						{
							StolenHelper.InitStolenItem(gameItem, stolenHeat);
						}
						PlayerStore.Instance.AddDirectSellingItemToTable(gameItem);
					}
				}
			}
			catch (Exception ex)
			{
				Log.Warn("批量发货失败：" + ex.Message);
			}
		});
		c.AddBasicDialog();
		c.CompleteClientCreation();
		return c;
	}

	private static StoreClient HydraVisit(Profile p, TraitDef def)
	{
		StoreClient c = Make(p, def);
		c.clientIntent = StoreClient.ClientIntent.SELL;
		c.isBargainAvailable = false;
		c.isOfferWholesale = false;
		Dialogue last;
		c.mainDialogue = Dlg.Chain(p.displayName, Greeting(p, def), out last);
		last.SetEndAction(delegate
		{
			try
			{
				int count = TraitStock.Count(2, 3);
				foreach (string text in new string[2] { "portable_water_purifier", "water_filter_adv" })
				{
					for (int i = 0; i < count; i++)
					{
						GameItem gameItem = DirectoryMaster.Item(text, isOwned: false);
						if (gameItem != null)
						{
							int maxDurability = DurabilityHelper.GetMaxDurability(gameItem);
							if (maxDurability <= 0)
							{
								maxDurability = 100;
							}
							int num = RNG.GetRandomInt(0, 2);
							int percent = ((num == 0) ? RNG.GetRandomInt(10, 45) : ((num == 1) ? RNG.GetRandomInt(55, 95) : 100));
							DurabilityHelper.SetCurrentDurability(gameItem, Math.Max(1, maxDurability * percent / 100));
							PlayerStore.Instance.AddDirectSellingItemToTable(gameItem);
						}
					}
				}
			}
			catch (Exception ex)
			{
				Log.Warn("海德拉发货失败：" + ex.Message);
			}
		});
		c.isOfferWholesale = true;
		c.wholesaleDiscount = -20;
		c.AddBasicDialog();
		c.CompleteClientCreation();
		return c;
	}

	private static StoreClient SupplyVisit(Profile p, TraitDef def)
	{
		string[] array = new string[4] { "sec_box", "med_box", "eng_box", "service_box" };
		string[] array2 = new string[RNG.GetRandomInt(2, 3)];
		for (int i = 0; i < array2.Length; i++)
		{
			array2[i] = array[RNG.GetRandomInt(0, array.Length - 1)];
		}
		return SellMany(p, def, array2, 1, 0, 100);
	}

	private static StoreClient VolunteerVisit(Profile p, TraitDef def)
	{
		List<string> list = new List<string>();
		if (StoreEventManager.GetShortageType("FOOD") >= 1)
		{
			list.Add("FOOD");
		}
		if (StoreEventManager.GetShortageType("WATER") >= 1)
		{
			list.Add("WATER");
		}
		if (StoreEventManager.GetShortageType("MEDICAL") >= 1)
		{
			list.Add("MEDICAL");
		}
		if (StoreEventManager.GetShortageType("ENERGY_CELL") >= 1)
		{
			list.Add("ENERGY_CELL");
		}
		Log.Msg("志愿者短缺判定：FOOD=" + StoreEventManager.GetShortageType("FOOD") + " WATER=" + StoreEventManager.GetShortageType("WATER") + " MEDICAL=" + StoreEventManager.GetShortageType("MEDICAL") + " ENERGY=" + StoreEventManager.GetShortageType("ENERGY_CELL"));
		if (list.Count == 0)
		{
			return null;
		}
		string text = list[RNG.GetRandomInt(0, list.Count - 1)];
		string[] array = ((text == "FOOD") ? new string[2] { "nutrifruit", "processed_meat" } : ((text == "WATER") ? new string[2] { "water_ration", "water_ration_small" } : ((text == "MEDICAL") ? new string[3] { "bandage_item", "hemostatic_bandage_item", "topical_bandage_item" } : new string[2] { "energy_credit", "energy_credit_ext" })));
		StoreClient c = Make(p, def);
		c.clientIntent = StoreClient.ClientIntent.DIALOGUE;
		c.nonShootable = true;
		if (RNG.Roll(50))
		{
			Dialogue last;
			Dialogue dialogue = Dlg.Chain(p.displayName, TraitLines.GetLines("side.volunteer.gift"), out last);
			last.SetEndAction(delegate
			{
				if (text == "ENERGY_CELL")
				{
					GiveVolunteerEnergy(2, donation: false);
				}
				else
				{
					GiveVolunteerItems(array, 2, donation: false);
				}
				DialogUIManager.Instance.CurrentClientLeave();
			});
			c.mainDialogue = dialogue;
		}
		else
		{
			Dialogue helpLast;
			Dialogue dialogue = Dlg.Chain(p.displayName, TraitLines.GetLines("side.volunteer.help"), out helpLast);
			Dialogue feeLast;
			Dialogue feeLine = Dlg.Chain(p.displayName, TraitLines.GetLines("side.volunteer.fee"), out feeLast);
			helpLast.SetNextDialogue(feeLine);
			Dialogue accept = Dlg.Chain("PLAYER", TraitLines.GetLines("side.volunteer.accept"));
			Dialogue acceptNo = Dlg.Chain("PLAYER", TraitLines.GetLines("side.volunteer.accept_nofee"));
			Dialogue decline = Dlg.Chain("PLAYER", TraitLines.GetLines("side.volunteer.decline"));
			feeLast.AddChoice(DirectoryMaster.Item("$"), "", "", accept, delegate
			{
				if (text == "ENERGY_CELL")
				{
					GiveVolunteerEnergy(3, donation: true, fee: true);
				}
				else
				{
					GiveVolunteer(p, array, 3, fee: true);
				}
			});
			feeLast.AddChoice(DirectoryMaster.Item("$"), "", "", acceptNo, delegate
			{
				if (text == "ENERGY_CELL")
				{
					GiveVolunteerEnergy(3, donation: true, fee: false);
				}
				else
				{
					GiveVolunteer(p, array, 3, fee: false);
				}
			});
			feeLast.AddChoice(DirectoryMaster.Item("$"), "", "", decline, delegate
			{
				DialogUIManager.Instance.CurrentClientLeave();
			});
			c.mainDialogue = dialogue;
		}
		c.CompleteClientCreation();
		return c;
	}

	private static void GiveVolunteerItems(string[] pool, int count, bool donation = false)
	{
		try
		{
			for (int i = 0; i < count; i++)
			{
				GameItem gameItem = DirectoryMaster.Item(pool[RNG.GetRandomInt(0, pool.Length - 1)], isOwned: true);
				if (gameItem != null)
				{
					if (donation)
					{
						gameItem.AddItemFeature(ItemFeatureList.FreeFeature());
					}
					PlayerStore.Instance.AddDirectSellingItemToTable(gameItem, isOwend: true);
				}
			}
		}
		catch (Exception ex)
		{
			Log.Warn("志愿者发放失败：" + ex.Message);
		}
	}

	private static void GiveVolunteerEnergy(int count, bool donation, bool fee = false)
	{
		try
		{
			int[] array = new int[3] { 43, 26, 43 };
			for (int i = 0; i < count; i++)
			{
				GameItem gameItem = PreBuiltItemHelper.EnergyCredit(array[i % array.Length]);
				if (gameItem == null)
				{
					continue;
				}
				if (donation)
				{
					gameItem.AddItemFeature(ItemFeatureList.FreeFeature());
				}
				GeneralHelper.SetItemOwned(gameItem);
				PlayerStore.Instance.AddDirectSellingItemToTable(gameItem, isOwend: true);
			}
			if (fee)
			{
				PlayerStore.Instance.ModCash(100);
			}
			Log.Msg("志愿者发放电池：" + count + " 节" + (fee ? "（收下辛苦费 100）" : ""));
			DialogUIManager.Instance.CurrentClientLeave();
		}
		catch (Exception ex)
		{
			Log.Warn("志愿者发放电池失败：" + ex.Message);
		}
	}

	private static void GiveVolunteer(Profile p, string[] pool, int count, bool fee)
	{
		try
		{
			GiveVolunteerItems(pool, count, donation: true);
			if (fee)
			{
				PlayerStore.Instance.ModCash(100);
			}
			Log.Msg("志愿者发放物资：" + p.displayName + (fee ? "（收下辛苦费 100）" : "（拒收辛苦费）"));
			DialogUIManager.Instance.CurrentClientLeave();
		}
		catch (Exception ex)
		{
			Log.Warn("志愿者发放失败：" + ex.Message);
		}
	}

	private static StoreClient ModEnthusiastVisit(Profile p, TraitDef def)
	{
		StoreClient c = Make(p, def);
		c.clientIntent = StoreClient.ClientIntent.SELLNBUY;
		c.SetBudget(300);
		AddTag(c, "MODULE");
		AddTag(c, "NODE");
		string[] array = new string[9]
		{
			"system_module_performance", "system_module_efficiancy", "system_module_quality", "system_module_overclock",
			"system_module_eco", "system_module_fineness", "system_module_streamlining",
			"farm_module_nutrifruit", "farm_module_kotton_loom"
		};
		Dialogue last;
		c.mainDialogue = Dlg.Chain(p.displayName, Greeting(p, def), out last);
		last.SetEndAction(delegate
		{
			try
			{
				GameItem kit = DirectoryMaster.Item("module_bay_expansion_kit", isOwned: false);
				if (kit != null)
				{
					PlayerStore.Instance.AddDirectSellingItemToTable(kit);
				}
				int num = TraitStock.Count(1, 2);
				for (int i = 0; i < num; i++)
				{
					GameItem gameItem = DirectoryMaster.Item(array[RNG.GetRandomInt(0, array.Length - 1)], isOwned: false);
					if (gameItem != null)
					{
						PlayerStore.Instance.AddDirectSellingItemToTable(gameItem);
					}
				}
			}
			catch (Exception ex)
			{
				Log.Warn("模组发货失败：" + ex.Message);
			}
		});
		c.AddBasicDialog();
		c.CompleteClientCreation();
		return c;
	}

	private static StoreClient PoolVisit(Profile p, TraitDef def)
	{
		SideJobTemplates.Template template = SideJobTemplates.Get(def.Id);
		if (template == null || template.Items.Count == 0)
		{
			return null;
		}
		int total = template.VisitTotalCount(StoreStation.GetDayCounter());
		int pick = Math.Min(template.VisitPickCount, template.Items.Count);
		if (pick <= 0 || total <= 0)
		{
			return null;
		}
		List<int> indexes = new List<int>();
		List<int> candidates = new List<int>();
		for (int i = 0; i < template.Items.Count; i++)
		{
			candidates.Add(i);
		}
		for (int i = 0; i < pick; i++)
		{
			int index = RNG.GetRandomInt(0, candidates.Count - 1);
			indexes.Add(candidates[index]);
			candidates.RemoveAt(index);
		}
		int baseCount = total / pick;
		int remainder = total % pick;
		StoreClient c = Make(p, def);
		c.clientIntent = StoreClient.ClientIntent.SELL;
		c.isBargainAvailable = false;
		c.isOfferWholesale = template.WholesaleDiscount != 0;
		c.wholesaleDiscount = template.WholesaleDiscount;
		Dialogue last;
		c.mainDialogue = Dlg.Chain(p.displayName, Greeting(p, def), out last);
		last.SetEndAction(delegate
		{
			try
			{
				for (int i = 0; i < indexes.Count; i++)
				{
					SideJobTemplates.PoolItem item = template.Items[indexes[i]];
					int count = baseCount + ((i < remainder) ? 1 : 0);
					for (int j = 0; j < count; j++)
					{
						GameItem gameItem = SideJobTemplates.Create(item);
						if (gameItem == null)
						{
							continue;
						}
						if (template.MarkupPercent != 0)
						{
							gameItem.unitValue = gameItem.unitValue * (100 + template.MarkupPercent) / 100;
						}
						if (template.StolenHeat > 0)
						{
							StolenHelper.InitStolenItem(gameItem, template.StolenHeat);
						}
						PlayerStore.Instance.AddDirectSellingItemToTable(gameItem);
					}
				}
			}
			catch (Exception ex)
			{
				Log.Warn("模板到店发货失败：" + ex.Message);
			}
		});
		c.AddBasicDialog();
		c.CompleteClientCreation();
		return c;
	}

	private static StoreClient MasterThiefVisit(Profile p, TraitDef def)
	{
		string pool = ThiefPools.Names[RNG.GetRandomInt(0, ThiefPools.Names.Length - 1)];
		string[] array = ThiefPools.Draw(pool, 10);
		if (array.Length == 0)
		{
			Log.Warn("神偷这次没货。");
			return null;
		}
		StoreClient c = SellMany(p, def, array, 1, 10, 100);
		c.isOfferWholesale = false;
		Log.Msg("神偷到店：池 " + ThiefPools.Label(pool) + "，10 件赃物");
		return c;
	}

	private static StoreClient SentinelVisit(Profile p, TraitDef def)
	{
		StoreClient c = Make(p, def);
		c.clientIntent = StoreClient.ClientIntent.BUY;
		Dialogue last;
		c.mainDialogue = Dlg.Chain(p.displayName, Greeting(p, def), out last);
		if (c.clientBuyingIdList != null)
		{
			c.clientBuyingIdList.Add("large_purple_injector");
		}
		c.SetBudget(250);
		c.AddBasicDialog();
		c.CompleteClientCreation();
		SentinelDonation.Attach(c, p);
		return c;
	}

	private static StoreClient JunkCollectorVisit(Profile p, TraitDef def)
	{
		StoreClient c = Make(p, def);
		c.clientIntent = StoreClient.ClientIntent.BARTER;
		BarterOffer barterOffer = new BarterOffer();
		barterOffer.barterTextBody = string.Join("\n", TraitLines.GetLines("side.junk_collector.barter"));
		string[] rewards = new string[4] { "portable_water_purifier", "pheromone_perfume", "raw_meat", "skincare_cream" };
		foreach (string reward in rewards)
		{
			string rewardId = reward;
			barterOffer.AddOfferSet(delegate
			{
				try
				{
					GameItem gameItem = DirectoryMaster.Item(rewardId, isOwned: false);
					if (gameItem != null)
					{
						if (gameItem.identifier == "portable_water_purifier")
						{
							DurabilityHelper.SetCurrentDurability(gameItem, DurabilityHelper.GetMaxDurability(gameItem));
						}
						PlayerStore.Instance.AddDirectSellingItemToTable(gameItem);
					}
				}
				catch (Exception ex)
				{
					Log.Warn("废品收藏家发货失败：" + ex.Message);
				}
			});
		}
		barterOffer.getBarterResult = delegate
		{
			BarterResult barterResult = new BarterResult();
			List<GameItem> list = FindJunkPayment();
			if (list.Count >= 5)
			{
				barterResult.isAccepted = true;
				barterResult.response = string.Join("\n", TraitLines.GetLines("side.junk_collector.accepted"));
			}
			else
			{
				barterResult.isAccepted = false;
				barterResult.response = string.Join("\n", TraitLines.GetLines("side.junk_collector.not_enough"));
			}
			return barterResult;
		};
		c.SetBarterOffer(barterOffer);
		Dialogue last;
		c.mainDialogue = Dlg.Chain(p.displayName, Greeting(p, def), out last);
		last.SetEndAction(delegate
		{
			barterOffer.InstanciateOffer();
		});
		Dialogue repeatLast;
		c.repeatDialogue = Dlg.Chain(p.displayName, TraitLines.GetLines("side.junk_collector.repeat"), out repeatLast);
		Dialogue acceptLast;
		c.acceptDealDialogue = Dlg.Chain(p.displayName, TraitLines.GetLines("side.junk_collector.deal"), out acceptLast);
		Dialogue doneLast;
		c.allDoneDialogue = Dlg.Chain(p.displayName, TraitLines.GetLines("side.junk_collector.done"), out doneLast);
		doneLast.SetEndAction(delegate
		{
			DialogUIManager.Instance.CurrentClientLeave();
		});
		c.CompleteClientCreation();
		return c;
	}

	internal static List<GameItem> FindJunkPayment()
	{
		List<GameItem> list = new List<GameItem>();
		try
		{
			HashSet<string> hashSet = new HashSet<string>();
			foreach (GameItem gameItem in EmporiumEntry.Instance.GetOwnedItemsBack())
			{
				if (list.Count >= 5)
				{
					break;
				}
				if (gameItem != null && (gameItem.IsTag("JUNK") || gameItem.IsTag("MATERIAL") || gameItem.IsTag("MAKESHIFT")) && hashSet.Add(gameItem.identifier))
				{
					list.Add(gameItem);
				}
			}
		}
		catch (Exception ex)
		{
			Log.Warn("查找易物材料失败：" + ex.Message);
		}
		return list;
	}

	private static StoreClient BreederVisit(Profile p, TraitDef def)
	{
		StoreClient c = Make(p, def);
		c.clientIntent = StoreClient.ClientIntent.BUY;
		c.SetBudget(450);
		c.willAcceptItem = (GameItem item) => item != null && (item.IsGameItemType("SEED_ITEM_TAG") || item.IsTag("SEED_ITEM_TAG"));
		c.clientBuyingTagList.Add("SEED_ITEM_TAG");
		c.clientBuyingTagList.Add("MODIFIED_SEED");
		Dialogue last;
		c.mainDialogue = Dlg.Chain(p.displayName, Greeting(p, def), out last);
		c.AddBasicDialog();
		c.CompleteClientCreation();
		return c;
	}

	private static StoreClient MusicLoverVisit(Profile p, TraitDef def)
	{
		string[] array = new string[7] { "cassette1", "cassette2", "cassette3", "cassette4", "cassette5", "cassette6", "cassette7" };
		List<string> list = new List<string>();
		foreach (string text in array)
		{
			if (!PlayerStore.Instance.IsPlayerOwnThisItem(text))
			{
				list.Add(text);
			}
		}
		while (list.Count < 4)
		{
			list.Add(array[RNG.GetRandomInt(0, array.Length - 1)]);
		}
		string[] array2 = new string[4];
		for (int i = 0; i < 4; i++)
		{
			array2[i] = list[i];
		}
		return SellMany(p, def, array2, 1, 0, 50);
	}

	private static StoreClient MeatEaterVisit(Profile p, TraitDef def)
	{
		StoreClient c = Make(p, def);
		c.clientIntent = StoreClient.ClientIntent.BUY;
		c.SetBudget(350);
		MeatFoodRules.AllowPurchase(c);
		Dialogue last;
		c.mainDialogue = Dlg.Chain(p.displayName, Greeting(p, def), out last);
		c.AddBasicDialog();
		c.CompleteClientCreation();
		return c;
	}

	private static StoreClient PlayboyVisit(Profile p, TraitDef def)
	{
		StoreClient c = Make(p, def);
		c.clientIntent = StoreClient.ClientIntent.BUY;
		c.SetBudget(750);
		AddTag(c, "CIGARETTE_TAG");
		AddTag(c, "ALCOHOL");
		AddTag(c, "LUXURY_ITEM");
		AddTag(c, "LOTTERY_IS_WINNING_TAG");
		Dialogue last;
		c.mainDialogue = Dlg.Chain(p.displayName, Greeting(p, def), out last);
		c.AddBasicDialog();
		c.CompleteClientCreation();
		return c;
	}

	private static StoreClient AddictVisit(Profile p, TraitDef def)
	{
		StoreClient c = Make(p, def);
		c.clientIntent = StoreClient.ClientIntent.BUY;
		c.SetBudget(400);
		AddTag(c, "NARCOTIC");
		AddTag(c, "SUBSTANCE");
		if (c.clientBuyingIdList != null)
		{
			c.clientBuyingIdList.Add("pure_white_injector");
			c.clientBuyingIdList.Add("black_injector");
		}
		Dialogue last;
		c.mainDialogue = Dlg.Chain(p.displayName, AddictRules.ArrivalLines(p), out last);
		c.AddBasicDialog();
		c.CompleteClientCreation();
		AddictRules.Attach(c, p);
		return c;
	}

	private static StoreClient ChemistVisit(Profile p, TraitDef def)
	{
		StoreClient c = Make(p, def);
		c.clientIntent = StoreClient.ClientIntent.SELLNBUY;
		c.SetBudget(500);
		c.IsPersonalConsumption = false;
		c.isOfferWholesale = true;
		c.wholesaleDiscount = -10;
		c.willAcceptItem = (GameItem item) => ChemistRules.Accepts(item);
		Dialogue last;
		c.mainDialogue = Dlg.Chain(p.displayName, Greeting(p, def), out last);
		last.SetEndAction(delegate
		{
			try
			{
				foreach (string identifier in new string[2] { "caffeine_pill", "dream_dust" })
				{
					for (int i = 0; i < 4; i++)
					{
						GameItem stock = ChemistRules.CreatePharmaStock(identifier);
						if (stock != null)
						{
							PlayerStore.Instance.AddDirectSellingItemToTable(stock);
						}
					}
				}
			}
			catch (Exception ex)
			{
				Log.Warn("化学爱好者备货失败：" + ex.Message);
			}
		});
		c.AddBasicDialog();
		c.CompleteClientCreation();
		ChemistRules.RegisterClient(c);
		return c;
	}

	private static StoreClient JusticeManVisit(Profile p, TraitDef def)
	{
		StoreClient c = Make(p, def);
		c.clientIntent = StoreClient.ClientIntent.BUY;
		c.SetBudget(500);
		AddTag(c, "WEAPON");
		AddTag(c, "AMMUNITION");
		Dialogue last;
		c.mainDialogue = Dlg.Chain(p.displayName, Greeting(p, def), out last);
		c.AddBasicDialog();
		c.CompleteClientCreation();
		return c;
	}

	private static StoreClient AnimalFriendVisit(Profile p, TraitDef def)
	{
		StoreClient c = Make(p, def);
		c.clientIntent = StoreClient.ClientIntent.BUY;
		c.SetBudget(200);
		if (c.clientBuyingIdList != null)
		{
			c.clientBuyingIdList.Add("fish_scrap");
			c.clientBuyingIdList.Add("fillerweed");
		}
		Dialogue last;
		c.mainDialogue = Dlg.Chain(p.displayName, Greeting(p, def), out last);
		c.AddBasicDialog();
		c.CompleteClientCreation();
		return c;
	}

	private static StoreClient FitnessVisit(Profile p, TraitDef def)
	{
		StoreClient c = Make(p, def);
		c.clientIntent = StoreClient.ClientIntent.BUY;
		c.SetBudget(300);
		c.willAcceptItem = (GameItem item) => IsFitnessFood(item);
		Dialogue last;
		c.mainDialogue = Dlg.Chain(p.displayName, Greeting(p, def), out last);
		c.AddBasicDialog();
		c.CompleteClientCreation();
		return c;
	}

	private static StoreClient ClumsyVisit(Profile p, TraitDef def)
	{
		StoreClient c = Make(p, def);
		c.clientIntent = StoreClient.ClientIntent.SELLNBUY;
		c.SetBudget(500);
		c.isOfferWholesale = true;
		c.wholesaleDiscount = -10;
		c.willAcceptItem = (GameItem item) => item != null && item.IsTag("MODULE") && item.identifier != "system_module_corrupt" && item.identifier != "system_module_ruined";
		Dialogue last;
		c.mainDialogue = Dlg.Chain(p.displayName, Greeting(p, def), out last);
		last.SetEndAction(delegate
		{
			try
			{
				foreach (string identifier in new string[2] { "system_module_corrupt", "system_module_ruined" })
				{
					for (int i = 0; i < 2; i++)
					{
						GameItem stock = DirectoryMaster.Item(identifier, isOwned: false);
						if (stock != null)
						{
							PlayerStore.Instance.AddDirectSellingItemToTable(stock);
						}
					}
				}
			}
			catch (Exception ex)
			{
				Log.Warn("手残党备货失败：" + ex.Message);
			}
		});
		c.AddBasicDialog();
		c.CompleteClientCreation();
		return c;
	}

	private static bool IsFitnessFood(GameItem item)
	{
		return item != null && item.IsTag("FOOD") && item.IsTag("CALORIE_VALUE_TAG") && item.GetTagReadonly("CALORIE_VALUE_TAG").GetInt() <= 100;
	}

	private static StoreClient HospitalVisit(Profile p, TraitDef def)
	{
		string[] array = new string[5] { "zyanide_pill", "birth_control_pill", "phagimycin_pill", "box_tampon", "pack_condom" };
		List<string> list = new List<string>(array);
		string[] array2 = new string[2];
		for (int i = 0; i < 2; i++)
		{
			int index = RNG.GetRandomInt(0, list.Count - 1);
			array2[i] = list[index];
			list.RemoveAt(index);
		}
		StoreClient c = SellMany(p, def, array2, TraitStock.Count(4, 6));
		c.isOfferWholesale = true;
		c.wholesaleDiscount = -20;
		return c;
	}

	private static StoreClient LuxuryTraderVisit(Profile p, TraitDef def)
	{
		StoreClient c = Make(p, def);
		c.clientIntent = StoreClient.ClientIntent.SELLNBUY;
		c.SetBudget(500);
		AddTag(c, "CIGARETTE_TAG");
		AddTag(c, "ALCOHOL");
		AddTag(c, "BREVAGE");
		AddTag(c, "TREAT");
		List<string> greeting = new List<string>(Greeting(p, def));
		greeting.Add(L10n.T("trait.side.luxury_trader.prompt"));
		Dialogue last;
		c.mainDialogue = Dlg.Chain(p.displayName, greeting, out last);
		string buyLabel = L10n.T("trait.side.luxury_trader.buy");
		string sellLabel = L10n.T("trait.side.luxury_trader.sell");
		Dialogue buyReply = Dlg.Line(Dlg.Player, buyLabel);
		last.AddChoice(DirectoryMaster.Item("$"), buyLabel, "", buyReply, delegate
		{
			c.clientIntent = StoreClient.ClientIntent.SELL;
			if (c.clientBuyingTagList != null)
			{
				c.clientBuyingTagList.Clear();
			}
			AddLuxuryTraderStock();
		});
		Dialogue sellReply = Dlg.Line(Dlg.Player, sellLabel);
		last.AddChoice(DirectoryMaster.Item("$"), sellLabel, "", sellReply, delegate
		{
			c.clientIntent = StoreClient.ClientIntent.BUY;
		});
		c.AddBasicDialog();
		c.CompleteClientCreation();
		return c;
	}

	private static void AddLuxuryTraderStock()
	{
		try
		{
			int count = Settings.LuxuryGoodsCount;
			for (int i = 0; i < count; i++)
			{
				PlayerStore.Instance.AddDirectSellingItemToTable(PreBuiltItemHelper.GenuineCigarette());
				PlayerStore.Instance.AddDirectSellingItemToTable("nudka");
				PlayerStore.Instance.AddDirectSellingItemToTable("red_beer");
			}
			Log.Msg("烟酒买家选择买：已上货 " + count + " 组");
		}
		catch (Exception ex)
		{
			Log.Warn("烟酒发货失败：" + ex.Message);
		}
	}

	private static StoreClient Buy(Profile p, TraitDef def, string[] tags, int budget, bool variety = false)
	{
		StoreClient c = Make(p, def);
		c.clientIntent = StoreClient.ClientIntent.BUY;
		Dialogue last;
		c.mainDialogue = Dlg.Chain(p.displayName, Greeting(p, def), out last);
		foreach (string item in tags)
		{
			if (c.clientBuyingTagList != null && !c.clientBuyingTagList.Contains(item))
			{
				c.clientBuyingTagList.Add(item);
			}
		}
		if (variety)
		{
			c.SetVariety();
		}
		c.SetBudget(budget);
		c.AddBasicDialog();
		c.CompleteClientCreation();
		return c;
	}

	private static StoreClient Sell(Profile p, TraitDef def, string itemId, int count, int markup = 0)
	{
		StoreClient c = Make(p, def);
		c.clientIntent = StoreClient.ClientIntent.SELL;
		c.isBargainAvailable = false;
		c.isOfferWholesale = false;
		Dialogue last;
		c.mainDialogue = Dlg.Chain(p.displayName, Greeting(p, def), out last);
		last.SetEndAction(delegate
		{
			try
			{
				for (int i = 0; i < count; i++)
				{
					GameItem gameItem = DirectoryMaster.Item(itemId, isOwned: false);
					if (gameItem == null)
					{
						continue;
					}
					if (markup != 0)
					{
						gameItem.unitValue = gameItem.unitValue * (100 + markup) / 100;
					}
					PlayerStore.Instance.AddDirectSellingItemToTable(gameItem);
				}
			}
			catch (Exception ex)
			{
				Log.Warn("非原版词条发货失败：" + ex.Message);
			}
		});
		c.AddBasicDialog();
		c.CompleteClientCreation();
		return c;
	}

	private static void AddTag(StoreClient c, string tag)
	{
		if (c != null && c.clientBuyingTagList != null && !c.clientBuyingTagList.Contains(tag))
		{
			c.clientBuyingTagList.Add(tag);
		}
	}

	private static StoreClient Make(Profile p, TraitDef def)
	{
		StoreClient c = CustomPrototypes.CreateActor(def.Id) ?? new StoreClient();
		c.displayName = p.displayName;
		c.realName = p.displayName;
		c.clientFaction = p.faction;
		c.spriteName = Sprites.Concrete(p.spriteName, p.faction, p.Female);
		return c;
	}
}
