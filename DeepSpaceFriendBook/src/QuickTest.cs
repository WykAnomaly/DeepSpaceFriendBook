using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace DeepSpaceFriendBook;

/// <summary>
/// 快速测试：档案簿「快速测试」页与 F3–F7 快捷键。
/// 只用于验收，不影响正常存档逻辑。
/// </summary>
internal static class QuickTest
{
	private static readonly string[] Factions = new string[5]
	{
		"FACTION_LOWER_LEVEL", "FACTION_UPPER_LEVEL", "FACTION_BLACK_MARKET", "FACTION_REVOLUTION", "FACTION_SECURITY"
	};

	internal static string SelectedSideJob = "";

	internal static string SelectedExperience = "";

	private static readonly HashSet<StoreClient> ConversionTestClients = new HashSet<StoreClient>();

	internal static bool IsConversionTestClient(StoreClient client)
	{
		return client != null && ConversionTestClients.Contains(client);
	}

	internal static string SideJobLabel()
	{
		return SelectionName(SelectedSideJob, TraitKind.SideJob);
	}

	internal static string ExperienceLabel()
	{
		return SelectionName(SelectedExperience, TraitKind.Experience);
	}

	internal static void TestGiftReturn()
	{
		Gifts.QueueTestReturn();
	}

	internal static void TestInvite()
	{
		Gifts.QueueTestInvite();
	}

	internal static void TestMemory()
	{
		StrangerGifts.QueueTestMemory();
	}

	internal static void ForceDeliveryNow()
	{
		try
		{
			PlayerStore store = PlayerStore.Instance;
			StoreClientManager manager = store?.storeClientManager;
			List<string> idQueue = store?.futurStoreClientIdQueue;
			List<int> dayQueue = store?.futurStoreClientDayQueue;
			if (manager == null || idQueue == null || dayQueue == null)
			{
				Notify(L10n.T("ui.e058e4478a6c"));
				return;
			}
			List<string> deliveredIds = new List<string>();
			List<StoreClient> clients = new List<StoreClient>();
			for (int i = 0; i < idQueue.Count; i++)
			{
				string id = idQueue[i];
				if (!Courier.IsOrderId(id) || deliveredIds.Contains(id))
				{
					continue;
				}
				StoreClient client = Courier.CreateQueued(id);
				if (client == null)
				{
					continue;
				}
				deliveredIds.Add(id);
				clients.Add(client);
			}
			if (clients.Count == 0)
			{
				Notify(L10n.T("ui.test.delivery_none"));
				return;
			}
			for (int num = idQueue.Count - 1; num >= 0; num--)
			{
				if (Courier.IsOrderId(idQueue[num]) && deliveredIds.Contains(idQueue[num]))
				{
					idQueue.RemoveAt(num);
					if (num < dayQueue.Count)
					{
						dayQueue.RemoveAt(num);
					}
				}
			}
			for (int num2 = clients.Count - 1; num2 >= 0; num2--)
			{
				StoreClient client2 = clients[num2];
				manager.clientStack.RemoveAll((StoreClient c) => c != null && c.identifier == client2.identifier);
				manager.AddNextClient(client2);
				if (!manager.clientStack.Contains(client2))
				{
					manager.clientStack.Insert(0, client2);
				}
			}
			Notify(L10n.F("ui.test.delivery_done", clients.Count));
			Log.Msg("快速测试：送货熟客立刻到店 " + clients.Count + " 位：" + string.Join(",", deliveredIds.ToArray()));
		}
		catch (Exception ex)
		{
			Log.Error("快速测试送货熟客到店失败", ex);
		}
	}

	internal static void SpawnConvertibleFoodBankSupplier()
	{
		try
		{
			StoreClientManager manager = PlayerStore.Instance?.storeClientManager;
			if (manager == null)
			{
				Notify(L10n.T("ui.e058e4478a6c"));
				return;
			}
			StoreClient client = StoreClientListDict.CreateStoreClient("foodBankBuyer");
			if (client == null)
			{
				Log.Warn("快速测试：无法构造原版粮站供应商顾客。");
				return;
			}
			ConversionTestClients.Add(client);
			manager.AddNextClient(client);
			if (!manager.clientStack.Contains(client))
			{
				manager.clientStack.Insert(0, client);
				Log.Warn("测试插队：转换测试顾客未能入队，已强制插入队首。");
			}
			bool canConvert = RegularAdmission.CanConvert(client, out string reason);
			Log.Msg("快速测试：生成可转化原版顾客 粮站供应商（foodBankBuyer），可转化=" + canConvert + (canConvert ? "" : "，原因：" + reason));
		}
		catch (Exception ex)
		{
			Log.Error("快速测试生成可转化顾客失败", ex);
		}
	}

	internal static void SpawnRegular()
	{
		try
		{
			StoreClientManager manager = PlayerStore.Instance?.storeClientManager;
			if (manager == null)
			{
				Notify(L10n.T("ui.e058e4478a6c"));
				return;
			}
			string text = Factions[RNG.GetRandomInt(0, Factions.Length - 1)];
			StoreClient storeClient = Arrival.PickAnyAdoptable(text);
			if (storeClient == null)
			{
				Notify(L10n.T("ui.b85cc38dc083"));
				return;
			}
			Profile profile = Arrival.NewPotential(storeClient);
			if (profile == null)
			{
				Notify(L10n.T("ui.203a1718734f"));
				return;
			}
			if (!string.IsNullOrEmpty(SelectedSideJob))
			{
				profile.sideJobId = SelectedSideJob;
			}
			if (!string.IsNullOrEmpty(SelectedExperience))
			{
				profile.experienceId = SelectedExperience;
			}
			profile.trades = 1;
			profile.favor = 60;
			profile.metDay = Registry.Day();
			profile.lastTradeDay = 0;
			Traits.Assign(profile);
			Traits.Refresh(profile);
			Registry.SaveMain();
			Phone.EnsureContact(profile);
			StoreClient visit = BuildForcedVisit(profile);
			if (visit != null)
			{
				EnqueueFront(manager, profile, visit);
			}
			Notify(L10n.F("ui.2a1daec8b2fd", profile.displayName, text));
			Log.Msg("快速测试：生成 " + profile.displayName + " / " + text + " / 词条 " + profile.sideJobId + " + " + profile.experienceId + " / 电话 " + profile.phoneNumber);
		}
		catch (Exception ex)
		{
			Log.Error("快速测试生成熟客失败", ex);
		}
	}

	internal static void BumpFavor()
	{
		try
		{
			int num = 0;
			foreach (Profile item in new List<Profile>(Registry.All))
			{
				if (item != null && item.trades > 0)
				{
					item.favor = Mathf.Clamp(item.favor + 20, 0, 100);
					Traits.Refresh(item);
					num++;
				}
			}
			Registry.SaveMain();
			Notebook.RefreshBookNow();
			Notify(L10n.F("ui.a355e46ae9e6", num));
		}
		catch (Exception ex)
		{
			Log.Error("快速测试加好感失败", ex);
		}
	}

	internal static void RerollAllTraits()
	{
		try
		{
			int count = NightTraits.RerollAllTraits();
			Registry.SaveMain();
			Notebook.RefreshBookNow();
			Notify("重新抽取了 " + count + " 条特质");
		}
		catch (Exception ex)
		{
			Log.Error("快速测试重新抽取特质失败", ex);
		}
	}

	internal static void CycleSideJob()
	{
		SelectedSideJob = Next(TraitKind.SideJob, SelectedSideJob);
		Notify(L10n.F("ui.8f245df56e1f", SideJobLabel()));
	}

	internal static void CycleExperience()
	{
		SelectedExperience = Next(TraitKind.Experience, SelectedExperience);
		Notify(L10n.F("ui.088d9b253941", ExperienceLabel()));
	}

	private static string Next(TraitKind kind, string current)
	{
		List<TraitDef> list = Traits.All(kind);
		if (list.Count == 0)
		{
			return "";
		}
		int num = -1;
		for (int i = 0; i < list.Count; i++)
		{
			if (list[i].Id == current)
			{
				num = i;
				break;
			}
		}
		num++;
		return (num >= list.Count) ? "" : list[num].Id;
	}

	private static string SelectionName(string id, TraitKind kind)
	{
		if (string.IsNullOrEmpty(id))
		{
			return L10n.T("quicktest.random");
		}
		TraitDef traitDef = Traits.Get(id);
		string text = ((traitDef != null) ? Traits.NameOf(id) : id);
		if (kind == TraitKind.SideJob && traitDef != null && string.IsNullOrEmpty(traitDef.TemplateId) && !Traits.IsNonVanilla(id))
		{
			text += L10n.T("quicktest.no_template");
		}
		return text;
	}

	internal static void ForceSideJob()
	{
		try
		{
			StoreClientManager manager = PlayerStore.Instance?.storeClientManager;
			if (manager == null)
			{
				Notify(L10n.T("ui.e058e4478a6c"));
				return;
			}
			Profile profile = PickProfile();
			if (profile == null)
			{
				Notify(L10n.T("ui.c05262fb1a0d"));
				return;
			}
			if (!string.IsNullOrEmpty(SelectedSideJob) && profile.sideJobId != SelectedSideJob)
			{
				profile.sideJobId = SelectedSideJob;
				Traits.Refresh(profile);
				Registry.SaveMain();
			}
			TraitDef traitDef = Traits.Get(profile.sideJobId);
			if (traitDef != null && traitDef.Id == "side.junk_collector")
			{
				GrantJunkSamples();
			}
			if (traitDef == null || (string.IsNullOrEmpty(traitDef.TemplateId) && !Traits.IsNonVanilla(traitDef.Id)))
			{
				Notify(L10n.F("ui.a354cbb98553", Traits.NameOf(profile.sideJobId)));
				ForceExperience();
				return;
			}
			StoreClient storeClient = (Traits.IsNonVanilla(traitDef.Id) ? CustomVisit.Build(profile, traitDef) : Arrival.BuildTemplateVisit(profile, traitDef.TemplateId, "测试副业「" + Traits.NameOf(traitDef.Id) + "」"));
			if (storeClient != null)
			{
				EnqueueFront(manager, profile, storeClient);
				Notify(L10n.F("ui.8f60e7e7093c", profile.displayName, Traits.NameOf(traitDef.Id)));
			}
			else
			{
				Notify(L10n.F("ui.8056e6fcf19e", traitDef.TemplateId));
			}
		}
		catch (Exception ex)
		{
			Log.Error("快速测试副业失败", ex);
		}
	}

	internal static void ForceExperience()
	{
		try
		{
			StoreClientManager manager = PlayerStore.Instance?.storeClientManager;
			if (manager == null)
			{
				Notify(L10n.T("ui.e058e4478a6c"));
				return;
			}
			Profile profile = PickProfile();
			if (profile == null)
			{
				Notify(L10n.T("ui.c05262fb1a0d"));
				return;
			}
			if (!string.IsNullOrEmpty(SelectedExperience) && profile.experienceId != SelectedExperience)
			{
				profile.experienceId = SelectedExperience;
				Traits.Refresh(profile);
				Registry.SaveMain();
			}
			StoreClient storeClient = Arrival.BuildExperienceVisit(profile);
			if (storeClient != null)
			{
				EnqueueFront(manager, profile, storeClient);
				Notify(L10n.F("ui.41759dd82c29", profile.displayName, Traits.NameOf(profile.experienceId)));
			}
		}
		catch (Exception ex)
		{
			Log.Error("快速测试经历失败", ex);
		}
	}

	/// <summary>测试生成的这一位不打概率：选了副业/经历就 100% 用选中的那个。</summary>
	private static StoreClient BuildForcedVisit(Profile p)
	{
		if (!string.IsNullOrEmpty(SelectedSideJob))
		{
			TraitDef traitDef = Traits.Get(SelectedSideJob);
			if (traitDef != null)
			{
				if (Traits.IsNonVanilla(traitDef.Id))
				{
					StoreClient custom = CustomVisit.Build(p, traitDef);
					if (custom != null)
					{
						return custom;
					}
				}
				else if (!string.IsNullOrEmpty(traitDef.TemplateId))
				{
					StoreClient templateClient = Arrival.BuildTemplateVisit(p, traitDef.TemplateId, "测试副业「" + Traits.NameOf(traitDef.Id) + "」");
					if (templateClient != null)
					{
						return templateClient;
					}
				}
			}
			return Arrival.BuildPrimaryVisit(p);
		}
		if (!string.IsNullOrEmpty(SelectedExperience))
		{
			TraitDef experienceDef = Traits.Get(SelectedExperience);
			if (experienceDef != null && Traits.IsNonVanilla(experienceDef.Id))
			{
				StoreClient custom = CustomVisit.Build(p, experienceDef);
				if (custom != null)
				{
					return custom;
				}
			}
			return Arrival.BuildExperienceVisit(p);
		}
		return Arrival.BuildPrimaryVisit(p);
	}

	private static Profile PickProfile()
	{
		try
		{
			StoreClient counterClient;
			Profile counterProfile;
			if (Arrival.TryCurrentCounter(out counterClient, out counterProfile) && counterProfile != null)
			{
				return counterProfile;
			}
		}
		catch
		{
		}
		foreach (Profile item in Registry.All)
		{
			if (item != null && item.trades > 0)
			{
				return item;
			}
		}
		return null;
	}

	internal static void ForceShopping(string profileId)
	{
		try
		{
			StoreClientManager manager = PlayerStore.Instance?.storeClientManager;
			Profile profile = Registry.Get(profileId);
			if (manager == null || profile == null)
			{
				return;
			}
			string templateId = ShoppingPrototypes.RandomId();
			StoreClient storeClient = Arrival.BuildTemplateVisit(profile, templateId, "测试杂物");
			if (storeClient != null)
			{
				EnqueueFront(manager, profile, storeClient);
				Notify(L10n.F("ui.544e0fb29a4c", profile.displayName, templateId));
			}
		}
		catch (Exception ex)
		{
			Log.Error("测试杂物失败", ex);
		}
	}

	internal static void GrantJunkSamples()
	{
		try
		{
			HashSet<string> hashSet = new HashSet<string>();
			int num = 0;
			foreach (string identifier in DirectoryMaster.GetIdentifierList<GameItem>())
			{
				if (num >= 5)
				{
					break;
				}
				try
				{
					if (!hashSet.Add(identifier))
					{
						continue;
					}
					GameItem gameItem = DirectoryMaster.Item(identifier, isOwned: true);
					if (gameItem != null && !gameItem.IsTag("LUXURY_ITEM") && (gameItem.IsTag("JUNK") || gameItem.IsTag("MATERIAL") || gameItem.IsTag("MAKESHIFT")))
					{
						PlayerStore.Instance.AddDirectToWeightedTable(gameItem, isOwend: true);
						num++;
					}
				}
				catch
				{
				}
			}
			Notify(L10n.F("ui.170f8fce7f49", num));
			Log.Msg("测试废品：放入 " + num + " 件");
		}
		catch (Exception ex)
		{
			Log.Error("刷废品失败", ex);
		}
	}

	internal static void DumpProfiles()
	{
		try
		{
			StringBuilder stringBuilder = new StringBuilder();
			stringBuilder.AppendLine("name,faction,firstVisit,jobId,jobPrototype,side,experience,favor,revealed");
			foreach (Profile item in Registry.All)
			{
				if (item != null)
				{
					stringBuilder.Append(item.displayName).Append(',').Append(item.faction).Append(',').Append(item.prototypeId).Append(',')
						.Append(item.jobId).Append(',').Append(item.jobPrototypeId).Append(',').Append(item.sideJobId).Append(',')
						.Append(item.experienceId).Append(',').Append(Favor.Format(item.favor)).Append(',').Append(item.sideRevealed ? "side" : "").Append(item.expRevealed ? "exp" : "").AppendLine();
				}
			}
			string text = Path.Combine(Const.ModFolder, "Profiles.csv");
			File.WriteAllText(text, stringBuilder.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
			Notify(L10n.T("ui.5f307af41e5e"));
			Log.Msg("测试导出：" + text);
		}
		catch (Exception ex)
		{
			Log.Error("导出职业失败", ex);
		}
	}

	internal static void ForceReplacement()
	{
		try
		{
			StoreClientManager manager = PlayerStore.Instance?.storeClientManager;
			if (manager == null)
			{
				Notify(L10n.T("ui.94a96568b214"));
				return;
			}
			string target = "";
			foreach (Profile item in Registry.All)
			{
				if (item == null || item.trades < 1 || item.lastVisitDay == Registry.Day())
				{
					continue;
				}
				bool present = false;
				foreach (StoreClient queued in manager.clientStack)
				{
					if (queued != null && queued.displayName == item.displayName)
					{
						present = true;
						break;
					}
				}
				if (present)
				{
					continue;
				}
				string[] array = Jobs.Prototypes(item.jobId);
				if (array.Length > 0)
				{
					target = array[RNG.GetRandomInt(0, array.Length - 1)];
					break;
				}
			}
			if (string.IsNullOrEmpty(target))
			{
				string[] array2 = new string[3] { "scavGeneral", "clinicNurse", "patrolOfficer" };
				target = array2[RNG.GetRandomInt(0, array2.Length - 1)];
			}
			StoreClient storeClient = StoreClientListDict.CreateStoreClient(target);
			if (storeClient == null)
			{
				Notify(L10n.F("ui.ba8b2016925c", target));
				return;
			}
			manager.clientStack.Insert(0, storeClient);
			bool flag = Replacement.TryReplace(storeClient, force: true);
			StoreClient storeClient2 = (manager.clientStack.Count > 0) ? manager.clientStack[0] : null;
			string text = ((storeClient2 != null) ? storeClient2.displayName : "?");
			if (flag)
			{
				Notify(L10n.F("ui.236f8a1c716a", target, text));
			}
			else
			{
				Notify(L10n.F("ui.f5e04fd5668e", target));
			}
		}
		catch (Exception ex)
		{
			Log.Error("强制替换测试失败", ex);
		}
	}

	internal static void ForceJobVisit()
	{
		try
		{
			StoreClientManager manager = PlayerStore.Instance?.storeClientManager;
			if (manager == null)
			{
				Notify(L10n.T("ui.94a96568b214"));
				return;
			}
			Profile profile = null;
			foreach (Profile item in Registry.All)
			{
				if (item != null && item.trades > 0 && !string.IsNullOrEmpty(item.jobId))
				{
					profile = item;
					break;
				}
			}
			if (profile == null)
			{
				Notify(L10n.T("ui.ad4014ce7f4c"));
				return;
			}
			StoreClient storeClient = Arrival.BuildPrimaryVisit(profile);
			if (storeClient == null)
			{
				Notify(L10n.T("ui.f0e6eb1f79df"));
				return;
			}
			EnqueueFront(manager, profile, storeClient);
			Notify(L10n.F("ui.a28d6fea3844", profile.displayName, Jobs.Name(profile.jobId)));
		}
		catch (Exception ex)
		{
			Log.Error("强制主业到店失败", ex);
		}
	}

	internal static void ForceProfileVisit(string profileId, string kind)
	{
		try
		{
			StoreClientManager manager = PlayerStore.Instance?.storeClientManager;
			Profile profile = Registry.Get(profileId);
			if (manager == null || profile == null)
			{
				Notify(L10n.T("ui.6c37a2153cca"));
				return;
			}
			StoreClient storeClient = null;
			if (kind == "main")
			{
				storeClient = Arrival.BuildPrimaryVisit(profile);
			}
			else if (kind == "side")
			{
				TraitDef traitDef = Traits.Get(profile.sideJobId);
				if (traitDef == null || (string.IsNullOrEmpty(traitDef.TemplateId) && !Traits.IsNonVanilla(traitDef.Id)))
				{
					Notify(L10n.F("ui.8631d46a4813", Traits.NameOf(profile.sideJobId)));
					return;
				}
				if (traitDef.Id == "side.junk_collector")
				{
					GrantJunkSamples();
				}
				storeClient = (Traits.IsNonVanilla(traitDef.Id) ? CustomVisit.Build(profile, traitDef) : Arrival.BuildTemplateVisit(profile, traitDef.TemplateId, "通讯录测试副业"));
			}
			else if (kind == "exp")
			{
				storeClient = Arrival.BuildExperienceVisit(profile);
			}
			if (storeClient == null)
			{
				Notify(L10n.F("ui.b00de7869414", profile.displayName));
				return;
			}
			EnqueueFront(manager, profile, storeClient);
			Notify(L10n.F("ui.e5af798b9c45", profile.displayName, kind));
		}
		catch (Exception ex)
		{
			Log.Error("通讯录强制到店失败", ex);
		}
	}

	internal static void ForceCommission()
	{
		try
		{
			bool started = CommissionSystem.QuickStart(out string message);
			Notify(started ? message : (string.IsNullOrEmpty(message) ? "快速开始委托失败" : message));
		}
		catch (Exception ex)
		{
			Log.Error("快速开始委托失败", ex);
		}
	}

	internal static void ForceCommissionTarget()
	{
		try
		{
			Profile target = CommissionSystem.QuickTarget();
			if (target == null)
			{
				Notify("没有符合条件的委托目标");
				return;
			}
			ForceProfileVisit(target.id, "main");
		}
		catch (Exception ex)
		{
			Log.Error("强制委托目标到店失败", ex);
		}
	}

	internal static void ForceInvite(string profileId)
	{
		try
		{
			Profile profile = Registry.Get(profileId);
			if (profile == null)
			{
				Notify(L10n.T("ui.6c37a2153cca"));
				return;
			}
			Gifts.QueueTestInvite(profile);
			Notify(L10n.F("ui.e5af798b9c45", profile.displayName, "invite"));
		}
		catch (Exception ex)
		{
			Log.Error("通讯录强制邀请到店失败", ex);
		}
	}

	internal static void SetEvidence()
	{
		try
		{
			SecData secData = PlayerStore.Instance.secData;
			if (secData.crimeAmount.Count == 0)
			{
				secData.crimeTypes.Add("WEAPON_TRAFFICKING");
				secData.crimeAmount.Add(1000);
				secData.crimeAmountTotal.Add(0);
			}
			else
			{
				secData.crimeAmount[0] = 1000;
			}
			secData.evidenceLevel = 50;
			Notify(L10n.T("ui.a464716fd58f"));
		}
		catch (Exception ex)
		{
			Log.Error("设置调查进度失败", ex);
		}
	}

	internal static void ExportItemTable()
	{
		try
		{
			string text = Path.Combine(Const.ModFolder, "ItemIds.csv");
			string text2 = Path.Combine(Const.ModFolder, "ItemTags.csv");
			List<string> identifierList = DirectoryMaster.GetIdentifierList<GameItem>();
			StringBuilder stringBuilder = new StringBuilder();
			stringBuilder.AppendLine("id,name,shortDescription");
			StringBuilder stringBuilder2 = new StringBuilder();
			stringBuilder2.AppendLine("id,name,itemTypes,tags");
			int num = 0;
			foreach (string item in identifierList)
			{
				try
				{
					GameItem gameItem = DirectoryMaster.Item(item, isOwned: false);
					if (gameItem != null)
					{
						string text3 = (gameItem.name ?? "").Replace(",", "，").Replace("\n", " ");
						string text4 = (gameItem.shortDescription ?? "").Replace(",", "，").Replace("\n", " ");
						stringBuilder.Append(item).Append(',').Append(text3).Append(',').Append(text4).AppendLine();
						List<string> list = new List<string>();
						List<string> list2 = new List<string>();
						try
						{
							List<string> gameItemType = gameItem.GetGameItemType();
							if (gameItemType != null)
							{
								foreach (string type in gameItemType)
								{
									if (!string.IsNullOrEmpty(type))
									{
										list.Add(type);
									}
								}
							}
							if (gameItem.modifiedState != null && gameItem.modifiedState.dict != null)
							{
								foreach (KeyValuePair<string, TagState> item2 in gameItem.modifiedState.dict)
								{
									if (item2.Value != null && item2.Value.IsEnabled() && !string.IsNullOrEmpty(item2.Key))
									{
										list2.Add(item2.Key);
									}
								}
							}
						}
						catch
						{
						}
						list.Sort(StringComparer.Ordinal);
						list2.Sort(StringComparer.Ordinal);
						stringBuilder2.Append(item).Append(',').Append(text3).Append(',').Append(string.Join(";", list.ToArray())).Append(',').Append(string.Join(";", list2.ToArray())).AppendLine();
						num++;
					}
				}
				catch
				{
				}
			}
			File.WriteAllText(text, stringBuilder.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
			File.WriteAllText(text2, stringBuilder2.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
			Notify(L10n.F("ui.385cb007cc64", num, Const.ModFolder));
		}
		catch (Exception ex)
		{
			Log.Error("导出物品表失败", ex);
		}
	}

	internal static void GiveBook()
	{
		try
		{
			if (Notebook.PlayerHasBook())
			{
				Notify(L10n.T("ui.bd181b6ade03"));
				return;
			}
			GameItem gameItem = Notebook.NewBookItem(owned: true);
			if (gameItem != null && Drop.IntoStore(gameItem))
			{
				Notify(L10n.T("ui.a5d25cbf7fb7"));
			}
			else
			{
				Notify(L10n.T("ui.620db672c2ec"));
			}
		}
		catch (Exception ex)
		{
			Log.Error("快速测试补发档案簿失败", ex);
		}
	}

	/// <summary>同一个熟客可能有旧队列条目，先清掉同 identifier 的，再插到队首，保证下一趟就是他。</summary>
	private static void EnqueueFront(StoreClientManager manager, Profile profile, StoreClient client)
	{
		try
		{
			string text = "dsfb_c_" + profile.id;
			manager.clientStack.RemoveAll((StoreClient c) => c != null && c.identifier == text);
			manager.AddNextClient(client);
			if (!manager.clientStack.Contains(client))
			{
				// AddNextClient 可能因为线人/流行文化等拦截而不入队；测试模式下强制插队首。
				manager.clientStack.Insert(0, client);
				Log.Warn("测试插队：AddNextClient 未入队，已强制插入队首（" + text + "）");
			}
			Log.Msg("测试队列：队首 " + client.identifier + "，队列共 " + manager.clientStack.Count + " 位");
		}
		catch (Exception ex)
		{
			Log.Warn("测试插队失败：" + ex.Message);
			try
			{
				manager.clientStack.Insert(0, client);
			}
			catch
			{
			}
		}
	}

	private static void Notify(string text)
	{
		try
		{
			// StoreUIManager.Instance.Notify(text);
		}
		catch
		{
		}
		Log.Msg("快速测试：" + text);
	}
}
