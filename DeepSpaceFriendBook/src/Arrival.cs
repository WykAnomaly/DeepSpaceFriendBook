using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeepSpaceFriendBook;

internal static class Arrival
{
	private struct GiftEntry
	{
		public string Id;

		public int Weight;

		public int Min;

		public int Max;

		public GiftEntry(string id, int weight)
			: this(id, weight, 1, 1)
		{
		}

		public GiftEntry(string id, int weight, int min, int max)
		{
			Id = id;
			Weight = weight;
			Min = min;
			Max = max;
		}
	}

	private static readonly string[] BlacklistPrefix = new string[22]
	{
		"wanted", "insurance", "tutorial", "appraisal", "janitor", "sawyer", "joe", "rev_", "raid_", "sec_",
		"barter", "story", "addictBarter", "addictGeneral", "merchant", "shadyMerchant", "abby", "church_", "preacher", "cartel_",
		"jackson", "rr_"
	};


	private static int _lastQueueDay = -1;

	private static int _queuedDay = -1;

	private static readonly HashSet<string> QueuedToday = new HashSet<string>();

	private sealed class PendingSide
	{
		public Profile profile;

		public TraitDef def;
	}

	private static readonly List<PendingSide> PendingSides = new List<PendingSide>();

	private sealed class PendingExperience
	{
		public Profile profile;

		public TraitDef def;
	}

	private static readonly List<PendingExperience> PendingExperiences = new List<PendingExperience>();

	private static readonly GiftEntry[] GiftUpper = new GiftEntry[3]
	{
		new GiftEntry("neuroactive_perfume", 30),
		new GiftEntry("pheromone_perfume", 30),
		new GiftEntry("skincare_cream", 40)
	};

	private static readonly GiftEntry[] GiftBlack = new GiftEntry[9]
	{
		new GiftEntry("common_electronic", 20),
		new GiftEntry("gun_part", 12),
		new GiftEntry("salve", 10),
		new GiftEntry("rubbing_alcohol", 10),
		new GiftEntry("surgery_tool", 10),
		new GiftEntry("nudka", 12),
		new GiftEntry("galaxy_blend", 11),
		new GiftEntry("RR_SUPPLY_BOX", 5),
		new GiftEntry("RR_KEYCARD", 10)
	};

	private static readonly GiftEntry[] GiftRev = new GiftEntry[5]
	{
		new GiftEntry("handmade_pistol", 20),
		new GiftEntry("smg", 8),
		new GiftEntry("small_pistol_ammo", 30, 1, 3),
		new GiftEntry("smoke_grenade", 20),
		new GiftEntry("c4", 4)
	};

	private static readonly GiftEntry[] GiftSec = new GiftEntry[4]
	{
		new GiftEntry("tazer", 10),
		new GiftEntry("small_pistol_ammo", 30, 1, 3),
		new GiftEntry("hemostatic_bandage_item", 30, 1, 2),
		new GiftEntry("pink_injector", 30)
	};

	private static readonly GiftEntry[] GiftLower = new GiftEntry[8]
	{
		new GiftEntry("cat_bar", 25),
		new GiftEntry("nudka", 25),
		new GiftEntry("soda_red", 20),
		new GiftEntry("energy_drink", 15),
		new GiftEntry("processed_milk", 15),
		new GiftEntry("bottled_water_premium", 4),
		new GiftEntry("salve", 12),
		new GiftEntry("caffeine_pill", 8)
	};

	private static readonly Dictionary<string, Sprite> _renderLock = new Dictionary<string, Sprite>();

	private static HashSet<Sprite> _dictSprites;

	private static int _dictSpriteCount = -1;

	private static void SyncQueued(int day)
	{
		if (_queuedDay != day)
		{
			_queuedDay = day;
			QueuedToday.Clear();
		}
	}

	private static bool AlreadyScheduled(string id)
	{
		if (string.IsNullOrEmpty(id))
		{
			return false;
		}
		SyncQueued(Registry.Day());
		return QueuedToday.Contains(id);
	}

	private static void MarkScheduled(string id)
	{
		if (!string.IsNullOrEmpty(id))
		{
			SyncQueued(Registry.Day());
			QueuedToday.Add(id);
		}
	}

	internal static void ResetDailyState()
	{
		_lastQueueDay = -1;
		_queuedDay = -1;
		QueuedToday.Clear();
		PendingSides.Clear();
		PendingExperiences.Clear();
	}

	internal static string ConcreteSprite(string sprite, string faction, bool female)
	{
		if (!string.IsNullOrEmpty(sprite) && sprite != "default")
		{
			return sprite;
		}
		return Sprites.For(faction, female);
	}

	private static string RandomSpriteFor(string faction)
	{
		return Sprites.For(faction, RNG.GetRandomInt(0, 1) == 1);
	}

	internal static bool IsConvertiblePrototype(StoreClient c)
	{
		if (c == null || string.IsNullOrEmpty(c.identifier))
		{
			return false;
		}
		RegularRules.EnsureReady();
		return RegularRules.IsAllowed(c.identifier);
	}

	/// <summary>
	/// 名片等“玩家主动”入口用：安全条件 + 可转化规则，但不要求处于普通生成窗口。
	/// </summary>
	internal static bool CanBecomeRegular(StoreClient c)
	{
		string reason;
		return RegularAdmission.CanConvert(c, out reason);
	}

	internal static TraitDef PickCustomSideVisit(Profile p)
	{
		if (p == null || !p.sideRevealed || string.IsNullOrEmpty(p.sideJobId) || !RNG.Roll(Settings.SideJobChance))
		{
			return null;
		}
		TraitDef traitDef = Traits.Get(p.sideJobId);
		if (traitDef == null || !Traits.IsNonVanilla(traitDef.Id))
		{
			return null;
		}
		return traitDef;
	}

	internal static TraitDef PickSideVisit(Profile p)
	{
		if (p == null || !p.sideRevealed || string.IsNullOrEmpty(p.sideJobId) || !RNG.Roll(Settings.SideJobChance))
		{
			return null;
		}
		TraitDef traitDef = Traits.Get(p.sideJobId);
		if (traitDef == null || Traits.IsNonVanilla(traitDef.Id) || string.IsNullOrEmpty(traitDef.TemplateId))
		{
			return null;
		}
		if (traitDef.Id == "side.ration_worker" && !RationWorkerAvailable())
		{
			return null;
		}
		return traitDef;
	}

	internal static TraitDef PickExperienceVisit(Profile p)
	{
		if (p == null || string.IsNullOrEmpty(p.experienceId) || !p.expRevealed || !RNG.Roll(Settings.ExperienceChance))
		{
			return null;
		}
		TraitDef traitDef = Traits.Get(p.experienceId);
		if (traitDef == null)
		{
			return null;
		}
		if (!Traits.IsNonVanilla(traitDef.Id) && string.IsNullOrEmpty(traitDef.TemplateId))
		{
			return null;
		}
		return traitDef;
	}

	internal static void ResolvePendingSides(StoreClientManager manager)
	{
		try
		{
			if (manager == null || PendingSides.Count == 0)
			{
				return;
			}
			foreach (PendingSide item in PendingSides)
			{
				StoreClient storeClient = null;
				foreach (StoreClient item2 in manager.clientStack)
				{
					if (item2 != null && item2.identifier == item.def.TemplateId)
					{
						storeClient = item2;
						break;
					}
				}
				if (storeClient != null)
				{
					storeClient.displayName = item.profile.displayName;
					storeClient.realName = item.profile.displayName;
					ApplySprite(storeClient, item.profile);
					SetUniqueIdentifier(storeClient, item.profile);
					TraitBehavior.Apply(storeClient, item.profile, item.def.TemplateId);
					item.profile.visits++;
					item.profile.lastVisitDay = Registry.Day();
					Registry.SaveMain();
					ActiveVisits.Bind(storeClient, item.profile);
					Log.Msg("副业「" + Traits.NameOf(item.def.Id) + "」替换原版NPC：" + item.profile.displayName);
				}
				else
				{
					StoreClient storeClient2 = BuildTemplateVisit(item.profile, item.def.TemplateId, "副业「" + Traits.NameOf(item.def.Id) + "」");
					if (storeClient2 != null)
					{
						manager.AddClient(storeClient2);
					}
				}
			}
			foreach (PendingExperience item in PendingExperiences)
			{
				StoreClient storeClient3 = null;
				foreach (StoreClient item2 in manager.clientStack)
				{
					if (item2 != null && item2.identifier == item.def.TemplateId)
					{
						storeClient3 = item2;
						break;
					}
				}
				if (storeClient3 != null)
				{
					storeClient3.displayName = item.profile.displayName;
					storeClient3.realName = item.profile.displayName;
					ApplySprite(storeClient3, item.profile);
					SetUniqueIdentifier(storeClient3, item.profile);
					item.profile.visits++;
					item.profile.lastVisitDay = Registry.Day();
					Registry.SaveMain();
					ActiveVisits.Bind(storeClient3, item.profile);
					Log.Msg("经历「" + Traits.NameOf(item.def.Id) + "」替换原版NPC：" + item.profile.displayName);
				}
				else
				{
					StoreClient storeClient4 = BuildTemplateVisit(item.profile, item.def.TemplateId, "经历「" + Traits.NameOf(item.def.Id) + "」");
					if (storeClient4 != null)
					{
						manager.AddClient(storeClient4);
					}
				}
			}
			PendingSides.Clear();
			PendingExperiences.Clear();
		}
		catch (System.Exception ex)
		{
			Log.Error("结算副业替换失败", ex);
		}
	}

	internal static void OnPicked(ref StoreClient result)
	{
		try
		{
			if (!Hook.Armed || result == null || !RegularRules.InNormalPath)
			{
				return;
			}
			RegularRules.EnsureReady();
			string sourceMod = null;
			try { sourceMod = result.sourceModId; } catch { }
			if (!string.IsNullOrEmpty(sourceMod) && !string.Equals(sourceMod, Const.ModId, StringComparison.OrdinalIgnoreCase))
			{
				return;
			}
			string admissionReason;
			if (!RegularAdmission.CanConvert(result, out admissionReason))
			{
				return;
			}
			if (Registry.Count == 0)
			{
				Registry.EnsureLoaded();
			}
			if (RNG.GetRandomInt(0, 99) < Const.Chance(Const.PotentialChance))
			{
				Profile profile = NewPotential(result);
				if (profile != null)
				{
					Log.Msg("潜力熟客进店：" + profile.displayName + "（" + NameOf(profile.faction) + "，成交后转熟客）");
				}
			}
		}
		catch (Exception ex)
		{
			Log.Error("PickClient 后缀失败", ex);
		}
	}

	internal static void SetUniqueIdentifier(StoreClient c, Profile p)
	{
		if (c == null || p == null || string.IsNullOrEmpty(p.id))
		{
			return;
		}
		try
		{
			c.identifier = "dsfb_c_" + p.id;
		}
		catch (Exception ex)
		{
			if (Settings.Debug)
			{
				Log.Warn("设置顾客 id 失败：" + ex.Message);
			}
		}
	}

	internal static Profile ProfileFromClient(StoreClient c)
	{
		try
		{
			string text = c?.identifier;
			if (!string.IsNullOrEmpty(text) && text.StartsWith("dsfb_c_", StringComparison.Ordinal))
			{
				return Registry.Get(text.Substring(5));
			}
		}
		catch
		{
		}
		return null;
	}

	internal static bool TryCurrentCounter(out StoreClient c, out Profile p)
	{
		c = null;
		p = null;
		try
		{
			if (!Hook.Armed)
			{
				return false;
			}
			PlayerStore instance = PlayerStore.Instance;
			if (instance == null || instance.currentClientInstance == null)
			{
				return false;
			}
			c = instance.currentClientInstance.GetClientBlueprint();
			if (c == null)
			{
				return false;
			}
			p = ActiveVisits.Get(c);
			if (p == null)
			{
				p = ProfileFromClient(c) ?? Registry.FindByName(c.displayName);
				if (p != null)
				{
					ActiveVisits.Bind(c, p);
				}
			}
			return p != null;
		}
		catch
		{
			return false;
		}
	}

	internal static Profile NewPotential(StoreClient c)
	{
		try
		{
			string admissionReason;
			if (!RegularAdmission.CanConvert(c, out admissionReason))
			{
				Log.Msg("熟客准入拒绝（" + admissionReason + "）：" + (c.identifier ?? ""));
				return null;
			}
			string text = c.spriteName;
			if (string.IsNullOrEmpty(text) || text == "default")
			{
				text = c.GetSprite();
			}
			if (string.IsNullOrEmpty(text) || text == "default")
			{
				text = RandomSpriteFor(c.clientFaction);
			}
			c.spriteName = text;
			Profile profile = Profile.Create(text, c.clientFaction, c.displayName);
			if (profile == null)
			{
				return null;
			}
			profile.spriteName = text;
			profile.trades = 0;
			profile.visits = 0;
			TradeTraits.ApplyInitialFavor(profile);
			CaptureBehavior(profile, c);
			Registry.Put(profile);
			Adopt(c, profile);
			return profile;
		}
		catch (Exception ex)
		{
			Log.Warn("创建潜力熟客失败：" + ex.Message);
			return null;
		}
	}

	internal static Profile ConvertWithCard(StoreClient c)
	{
		try
		{
			if (c == null)
			{
				return null;
			}
			string admissionReason;
			if (!RegularAdmission.CanConvert(c, out admissionReason))
			{
				Log.Msg("名片准入拒绝（" + admissionReason + "）：" + (c.identifier ?? ""));
				return null;
			}
			Profile existing = ProfileFromClient(c);
			if (existing != null)
			{
				existing.favor = 10;
				TradeTraits.ApplyInitialFavor(existing);
				existing.visits = 1;
				existing.trades = 1;
				existing.metDay = Registry.Day();
				existing.lastVisitDay = Registry.Day();
				Registry.Put(existing);
				Traits.Assign(existing);
				Traits.Refresh(existing);
				ActiveVisits.Bind(c, existing);
				Log.Msg("名片转化潜力熟客：" + existing.displayName);
				return existing;
			}
			if (Registry.Count == 0)
			{
				Registry.EnsureLoaded();
			}
			string text = c.spriteName;
			if (string.IsNullOrEmpty(text) || text == "default")
			{
				text = c.GetSprite();
			}
			if (string.IsNullOrEmpty(text) || text == "default")
			{
				text = RandomSpriteFor(c.clientFaction);
			}
			c.spriteName = text;
			bool value = Profile.IsFemaleSprite(text);
			Profile profile = Profile.Create(text, c.clientFaction, null, value);
			if (profile == null)
			{
				return null;
			}
			profile.spriteName = text;
			CaptureBehavior(profile, c);
			profile.favor = 10;
			TradeTraits.ApplyInitialFavor(profile);
			profile.visits = 1;
			profile.trades = 1;
			try
			{
				profile.metDay = Registry.Day();
				profile.lastVisitDay = Registry.Day();
			}
			catch
			{
			}
			Registry.Put(profile);
			Traits.Assign(profile);
			Traits.Refresh(profile);
			StoreClient.ClientIntent clientIntent = c.clientIntent;
			Adopt(c, profile);
			try
			{
				c.clientIntent = clientIntent;
			}
			catch
			{
			}
			Notebook.RefreshBook();
			Log.Msg("名片转化：" + c.displayName + " → " + profile.displayName + "（" + NameOf(profile.faction) + "，好感 10，来意 " + profile.intent + "）");
			return profile;
		}
		catch (Exception ex)
		{
			Log.Error("名片转化失败", ex);
			return null;
		}
	}

	internal static void OnPromoted(Profile p)
	{
		if (p == null)
		{
			return;
		}
		try
		{
			Log.Msg("潜力熟客转正：" + p.displayName + "（好感 " + p.favor + "）");
			Traits.Assign(p);
			Traits.Refresh(p);
			Notebook.RefreshBook();
			try
			{
				StoreUIManager.Instance.Notify(L10n.F("ui.f4cc5e3b7f91", p.displayName));
			}
			catch
			{
			}
		}
		catch (Exception ex)
		{
			Log.Warn("转正处理失败：" + ex.Message);
		}
	}

	private static bool AlreadyQueued(StoreClientManager manager, Profile p)
	{
		if (p == null)
		{
			return false;
		}
		try
		{
			if (manager?.clientStack != null)
			{
				foreach (StoreClient item in manager.clientStack)
				{
					if (item != null && item.displayName == p.displayName)
					{
						return true;
					}
				}
			}
			StoreClient storeClient = PlayerStore.Instance?.currentClientInstance?.GetClientBlueprint();
			if (storeClient != null && storeClient.displayName == p.displayName)
			{
				return true;
			}
		}
		catch
		{
		}
		return false;
	}

	internal static void TryQueueRegular(StoreClientManager manager)
	{
		try
		{
			if (!Hook.Armed || manager == null)
			{
				return;
			}
			RegularRules.ResetPath();
			RegularRules.EnsureReady();
			int day = Registry.Day();
			if (_lastQueueDay == day)
			{
				return;
			}
			_lastQueueDay = day;
			if (Registry.Count == 0)
			{
				Registry.EnsureLoaded();
			}
			Card.EnsureAvailable();
			Notebook.EnsureAvailable();
			FreeLabeler.EnsureAvailable();
			StrangerGifts.TryQueueMemories(manager, day);
			int added = 0;
			int phoneCount = 0;
			bool dirty = false;
			if (CommissionSystem.TryQueuePrincipal(manager, day))
			{
				added++;
				dirty = true;
			}
			HashSet<string> queuedNames = SnapshotQueuedNames(manager);
			foreach (Profile profile in new List<Profile>(Registry.All))
			{
				if (profile == null || profile.trades < 1 || profile.summonedDay != day)
				{
					continue;
				}
				if (queuedNames.Contains(profile.displayName))
				{
					profile.summonedDay = 0;
					dirty = true;
					continue;
				}
				StoreClient client = BuildActiveBehaviorVisit(profile, out var behavior);
				if (client != null)
				{
					manager.AddClient(client);
					Favor.OnVisit(profile, false);
					queuedNames.Add(profile.displayName);
					phoneCount++;
					added++;
					profile.lastVisitDay = day;
					profile.summonedDay = 0;
					MarkScheduled(profile.id);
					dirty = true;
					Log.Msg("电话预约到店：" + profile.displayName + "（" + behavior + "），不占每日名额");
				}
				else
				{
					profile.summonedDay = day + 1;
					dirty = true;
					Log.Warn("电话预约构建失败：" + profile.displayName + "，顺延到明天");
				}
			}
			Gifts.TryQueueReturn(manager, day);
			queuedNames = SnapshotQueuedNames(manager);
			List<Profile> pool = new List<Profile>();
			foreach (Profile profile2 in Registry.All)
			{
				if (profile2 == null || profile2.trades < 1 || profile2.lastVisitDay == day || AlreadyScheduled(profile2.id) || queuedNames.Contains(profile2.displayName))
				{
					continue;
				}
				if (ActiveBehaviorWeight(profile2) <= 0)
				{
					continue;
				}
				pool.Add(profile2);
			}
			int quota = RegularQuota();
			for (int i = 0; i < quota && pool.Count > 0; i++)
			{
				Profile chosen = PickWeightedList(pool);
				if (chosen == null)
				{
					break;
				}
				pool.Remove(chosen);
				StoreClient client2 = BuildActiveBehaviorVisit(chosen, out var behavior2);
				if (client2 == null)
				{
					continue;
				}
				manager.AddClient(client2);
				Favor.OnVisit(chosen, false);
				queuedNames.Add(chosen.displayName);
				added++;
				chosen.lastVisitDay = day;
				MarkScheduled(chosen.id);
				dirty = true;
				Log.Msg("回头客进店（主动刷新）：" + chosen.displayName + "（" + behavior2 + "，好感 " + chosen.favor + "）");
			}
			TryQueueShopping(manager, day, ref added);
			Gifts.TryQueueInvite(manager, day);
			if (dirty)
			{
				Registry.SaveMain();
				Notebook.RefreshBook();
			}
			Log.Msg("今日安排完毕：新增 " + added + " 位（名额 " + quota + "，电话预约 " + phoneCount + "，档案熟客 " + Registry.RegularCount + " 位）");
			DestroyDuplicateNamedClients(manager);
		}
		catch (Exception ex)
		{
			Log.Error("主动刷新失败", ex);
		}
	}

	private static HashSet<string> SnapshotQueuedNames(StoreClientManager manager)
	{
		HashSet<string> set = new HashSet<string>(StringComparer.Ordinal);
		try
		{
			if (manager?.clientStack != null)
			{
				foreach (StoreClient client in manager.clientStack)
				{
					if (client != null && !string.IsNullOrEmpty(client.displayName))
					{
						set.Add(client.displayName);
					}
				}
			}
			StoreClient current = PlayerStore.Instance?.currentClientInstance?.GetClientBlueprint();
			if (current != null && !string.IsNullOrEmpty(current.displayName))
			{
				set.Add(current.displayName);
			}
		}
		catch
		{
		}
		return set;
	}

	private static int RegularQuota()
	{
		int count = Registry.RegularCount;
		int n = Mathf.Max(1, Settings.RegularsPerSlot);
		return Mathf.Max(1, (count + n - 1) / n);
	}

	internal static bool HasActiveBehavior(Profile p)
	{
		return p != null && ActiveBehaviorWeight(p) > 0;
	}

	private static int ActiveBehaviorWeight(Profile p)
	{
		if (p == null || !Jobs.CanActiveRefresh(p.jobId))
		{
			return 0;
		}
		int num = 0;
		if (!string.IsNullOrEmpty(p.jobId) && Jobs.Prototypes(p.jobId).Length > 0)
		{
			num += 2;
		}
		if (p.sideRevealed && HasActiveSide(p))
		{
			num += 2;
		}
		if (p.expRevealed && HasActiveExperience(p))
		{
			num += 1;
		}
		return num;
	}

	private static bool HasActiveSide(Profile p)
	{
		TraitDef def = Traits.Get(p.sideJobId);
		if (def == null)
		{
			return false;
		}
		if (def.Id == "side.celebrity" || def.Id == "side.whistleblower")
		{
			return false;
		}
		if (def.Id == "side.ration_worker" && !RationWorkerAvailable())
		{
			return false;
		}
		if (def.Id == "side.volunteer")
		{
			return HasShortage();
		}
		return Traits.IsNonVanilla(def.Id) || !string.IsNullOrEmpty(def.TemplateId);
	}

	private static bool HasShortage()
	{
		try
		{
			return StoreEventManager.GetShortageType("FOOD") >= 1 || StoreEventManager.GetShortageType("WATER") >= 1 || StoreEventManager.GetShortageType("MEDICAL") >= 1 || StoreEventManager.GetShortageType("ENERGY_CELL") >= 1;
		}
		catch
		{
			return false;
		}
	}

	private static bool RationWorkerAvailable()
	{
		try
		{
			return PlayerStore.Instance != null && PlayerStore.Instance.isStampIntroduced && !StartingPerk.IsBannedCommissary();
		}
		catch
		{
			return false;
		}
	}

	private static bool HasActiveExperience(Profile p)
	{
		TraitDef def = Traits.Get(p.experienceId);
		if (def == null || def.Id == "exp.fallen_noble")
		{
			return false;
		}
		return Traits.IsNonVanilla(def.Id) || !string.IsNullOrEmpty(def.TemplateId);
	}

	private static StoreClient BuildActiveBehaviorVisit(Profile p, out string behavior)
	{
		behavior = "";
		if (!Jobs.CanActiveRefresh(p.jobId))
		{
			return null;
		}
		int jobWeight = (!string.IsNullOrEmpty(p.jobId) && Jobs.Prototypes(p.jobId).Length > 0) ? 2 : 0;
		int sideWeight = (p.sideRevealed && HasActiveSide(p)) ? 2 : 0;
		int expWeight = (p.expRevealed && HasActiveExperience(p)) ? 1 : 0;
		int total = jobWeight + sideWeight + expWeight;
		if (total <= 0)
		{
			return null;
		}
		int roll = RNG.GetRandomInt(0, total - 1);
		if (roll < jobWeight)
		{
			behavior = "主业";
			return BuildPrimaryVisit(p);
		}
		roll -= jobWeight;
		if (roll < sideWeight)
		{
			TraitDef def = Traits.Get(p.sideJobId);
			behavior = "副业「" + Traits.NameOf(def.Id) + "」";
			return Traits.IsNonVanilla(def.Id) ? CustomVisit.Build(p, def) : BuildTemplateVisit(p, def.TemplateId, behavior);
		}
		TraitDef exp = Traits.Get(p.experienceId);
		behavior = "经历「" + Traits.NameOf(exp.Id) + "」";
		return Traits.IsNonVanilla(exp.Id) ? CustomVisit.Build(p, exp) : BuildTemplateVisit(p, exp.TemplateId, behavior);
	}

	private static Profile PickWeightedList(List<Profile> pool)
	{
		int total = 0;
		foreach (Profile p in pool)
		{
			total += Favor.Weight(p);
		}
		if (total <= 0)
		{
			return null;
		}
		int roll = RNG.GetRandomInt(0, total - 1);
		foreach (Profile p in pool)
		{
			roll -= Favor.Weight(p);
			if (roll < 0)
			{
				return p;
			}
		}
		return pool[pool.Count - 1];
	}

	private static void DestroyDuplicateNamedClients(StoreClientManager manager)
	{
		if (Settings.AllowDuplicateNames)
		{
			return;
		}
		try
		{
			List<StoreClient> list = manager?.GetClientStack();
			if (list == null || list.Count < 2)
			{
				return;
			}
			HashSet<string> hashSet = new HashSet<string>();
			List<StoreClient> list2 = new List<StoreClient>();
			foreach (StoreClient item in list)
			{
				if (item != null)
				{
					if (!string.IsNullOrEmpty(item.identifier) && item.identifier.StartsWith("rr_invite_", StringComparison.Ordinal))
					{
						continue;
					}
					Profile profile = ActiveVisits.Get(item) ?? ProfileFromClient(item);
					if (profile != null && !string.IsNullOrEmpty(profile.displayName) && !hashSet.Add(profile.displayName))
					{
						list2.Add(item);
					}
				}
			}
			if (list2.Count == 0)
			{
				return;
			}
			foreach (StoreClient item2 in list2)
			{
				list.Remove(item2);
				ActiveVisits.Unbind(item2);
				Log.Msg("重名客户已销毁：" + (item2.displayName ?? "?") + "（同名熟客已在前排，宁肯少人也不重名）");
			}
			Log.Msg("今日队列重名清理：" + list2.Count + " 位已移除");
		}
		catch (Exception ex)
		{
			if (Settings.Debug)
			{
				Log.Warn("重名清理失败：" + ex.Message);
			}
		}
	}

	private static bool QueueFront(StoreClientManager manager, StoreClient c)
	{
		try
		{
			manager.AddClient(c);
			int num = manager.clientStack.IndexOf(c);
			if (num < 0)
			{
				return false;
			}
			if (num > 0)
			{
				manager.clientStack.RemoveAt(num);
				manager.clientStack.Insert(0, c);
			}
			return true;
		}
		catch (Exception ex)
		{
			if (Settings.Debug)
			{
				Log.Warn("入队失败：" + ex.Message);
			}
			return false;
		}
	}

	internal static StoreClient PickAnyAdoptable(string faction)
	{
		return PickAdoptable(faction);
	}

	private static StoreClient PickAdoptable(string faction, string wantTags = null, string wantIntent = null)
	{
		try
		{
			RandomClientPool randomClientPool = StoreClientList.GetRandomClientPool(faction);
			int attractivenessTier = StoreClientManager.GetAttractivenessTier();
			if (randomClientPool != null && randomClientPool.entries != null && randomClientPool.entries.Count > 0)
			{
				List<StoreClient> list = new List<StoreClient>();
				List<int> weights = new List<int>();
				CollectCandidates(randomClientPool, attractivenessTier, respectTier: true, list, weights);
				if (list.Count == 0)
				{
					CollectCandidates(randomClientPool, attractivenessTier, respectTier: false, list, weights);
				}
				StoreClient storeClient = ChooseCandidate(list, weights, wantTags, wantIntent);
				if (storeClient != null)
				{
					return storeClient;
				}
			}
			if (faction == "FACTION_LOWER_LEVEL")
			{
				StoreClient storeClient2 = StoreClientList.CreateScavGeneral();
				if (IsConvertiblePrototype(storeClient2))
				{
					return storeClient2;
				}
			}
		}
		catch (Exception ex)
		{
			if (Settings.Debug)
			{
				Log.Warn("抽取可改造顾客失败：" + ex.Message);
			}
		}
		return null;
	}

	private static void CollectCandidates(RandomClientPool pool, int tier, bool respectTier, List<StoreClient> into, List<int> weights)
	{
		foreach (RandomClientPool.Entry entry in pool.entries)
		{
			try
			{
				int num;
				if (entry != null && entry.create != null)
				{
					num = 1;
					if (entry.tierWeights == null || tier < 0 || tier >= entry.tierWeights.Length)
					{
						goto IL_004e;
					}
					num = entry.tierWeights[tier];
					if (!respectTier || num > 0)
					{
						goto IL_004e;
					}
				}
				goto end_IL_0016;
				IL_004e:
				if (num <= 0)
				{
					num = 1;
				}
				StoreClient storeClient = entry.create();
				if (storeClient != null)
				{
					if (IsConvertiblePrototype(storeClient))
					{
						into.Add(storeClient);
						weights.Add(num);
					}
					else
					{
						Sanitize(storeClient);
					}
				}
				end_IL_0016:;
			}
			catch
			{
			}
		}
	}

	private static StoreClient ChooseCandidate(List<StoreClient> candidates, List<int> weights, string wantTags, string wantIntent)
	{
		if (candidates == null || candidates.Count == 0)
		{
			return null;
		}
		if (string.IsNullOrEmpty(wantTags))
		{
			return RollByWeight(candidates, weights);
		}
		StoreClient storeClient = null;
		int num = int.MinValue;
		List<StoreClient> list = new List<StoreClient>();
		List<int> list2 = new List<int>();
		for (int i = 0; i < candidates.Count; i++)
		{
			StoreClient storeClient2 = candidates[i];
			int total;
			int num2 = TagHits(storeClient2.clientBuyingTagList, wantTags, out total);
			bool flag = total > 0 && num2 == total;
			bool flag2 = IntentOk(storeClient2, wantIntent);
			if (flag && flag2)
			{
				return storeClient2;
			}
			int num3 = (flag ? 1000 : num2) * 2 + (flag2 ? 1 : 0);
			if (num3 > num)
			{
				num = num3;
				storeClient = storeClient2;
				list.Clear();
				list.Add(storeClient2);
				list2.Clear();
				list2.Add((i >= weights.Count) ? 1 : weights[i]);
			}
			else if (num3 == num)
			{
				list.Add(storeClient2);
				list2.Add((i >= weights.Count) ? 1 : weights[i]);
			}
		}
		if (list.Count > 1)
		{
			return RollByWeight(list, list2);
		}
		return storeClient ?? candidates[0];
	}

	private static StoreClient RollByWeight(List<StoreClient> list, List<int> weights)
	{
		if (list == null || list.Count == 0)
		{
			return null;
		}
		if (list.Count == 1)
		{
			return list[0];
		}
		int num = 0;
		for (int i = 0; i < list.Count; i++)
		{
			num += ((weights == null || i >= weights.Count || weights[i] <= 0) ? 1 : weights[i]);
		}
		int num2 = RNG.GetRandomInt(0, Math.Max(0, num - 1));
		for (int j = 0; j < list.Count; j++)
		{
			num2 -= ((weights == null || j >= weights.Count || weights[j] <= 0) ? 1 : weights[j]);
			if (num2 < 0)
			{
				return list[j];
			}
		}
		return list[list.Count - 1];
	}

	private static bool IntentOk(StoreClient c, string want)
	{
		if (string.IsNullOrEmpty(want) || c == null)
		{
			return true;
		}
		string text = c.clientIntent.ToString();
		if (text == want)
		{
			return true;
		}
		bool num = text == "SELL" || text == "SELLNBUY";
		bool flag = want == "SELL" || want == "SELLNBUY";
		return num && flag;
	}

	private static int TagHits(List<string> haveTags, string wantTags, out int total)
	{
		total = 0;
		if (haveTags == null || string.IsNullOrEmpty(wantTags))
		{
			return -1;
		}
		int num = 0;
		string[] array = wantTags.Split(',');
		for (int i = 0; i < array.Length; i++)
		{
			string text = array[i].Trim();
			if (text.Length != 0)
			{
				total++;
				if (haveTags.Contains(text))
				{
					num++;
				}
			}
		}
		return num;
	}

	internal static void Sanitize(StoreClient c)
	{
		if (c == null)
		{
			return;
		}
		try
		{
			if (c.barterOffer != null)
			{
				c.barterOffer = null;
			}
			if (c.clientIntent == StoreClient.ClientIntent.BARTER)
			{
				c.clientIntent = StoreClient.ClientIntent.BUY;
			}
			if (c.procurementData != null)
			{
				c.procurementData = null;
			}
		}
		catch (Exception ex)
		{
			if (Settings.Debug)
			{
				Log.Warn("清理顾客特殊状态失败：" + ex.Message);
			}
		}
	}

	private static string NameOf(string faction)
	{
		try
		{
			return Names.FactionDisplayName(faction);
		}
		catch
		{
			return faction;
		}
	}

	private static string PickNewFaceFaction()
	{
		try
		{
			string[] newFaceFactions = Const.NewFaceFactions;
			if (newFaceFactions == null || newFaceFactions.Length == 0)
			{
				return "FACTION_LOWER_LEVEL";
			}
			return newFaceFactions[RNG.GetRandomInt(0, newFaceFactions.Length - 1)];
		}
		catch
		{
			return "FACTION_LOWER_LEVEL";
		}
	}

	/// <summary>同一种原版原型里，优先让已经认识的熟客来（而不是随便一个同阵营熟客）。</summary>
	private static string ResolveSpecial(string id)
	{
		if (id == "RR_SUPPLY_BOX")
		{
			string[] array = new string[4] { "sec_box", "med_box", "eng_box", "service_box" };
			return array[RNG.GetRandomInt(0, array.Length - 1)];
		}
		if (id == "RR_KEYCARD")
		{
			string[] array2 = new string[4] { "sec_keycard", "med_keycard", "eng_keycard", "ser_keycard" };
			return array2[RNG.GetRandomInt(0, array2.Length - 1)];
		}
		return id;
	}

	internal static void GiveGift(Profile p)
	{
		try
		{
			int num = ((p.faction == "FACTION_UPPER_LEVEL") ? 1 : ((p.faction == "FACTION_SECURITY") ? RNG.GetRandomInt(1, 2) : RNG.GetRandomInt(1, 2)));
			for (int i = 0; i < num; i++)
			{
				GiveOneGift(p.faction, silent: true);
			}
			StoreUIManager.Instance.Notify(L10n.F("ui.66b99d8397af", p.displayName));
		}
		catch (Exception ex)
		{
			Log.Warn("免费赠送失败：" + ex.Message);
		}
	}

	internal static void GiveOneGift(string faction, bool silent)
	{
		try
		{
			GiftEntry[] pool;
			bool flag;
			switch (faction)
			{
			case "FACTION_LOWER_LEVEL":
				pool = GiftLower;
				flag = false;
				break;
			case "FACTION_UPPER_LEVEL":
				pool = GiftUpper;
				flag = false;
				break;
			case "FACTION_BLACK_MARKET":
				pool = GiftBlack;
				flag = true;
				break;
			case "FACTION_REVOLUTION":
				pool = GiftRev;
				flag = true;
				break;
			case "FACTION_SECURITY":
				pool = GiftSec;
				flag = false;
				break;
			default:
				pool = GiftLower;
				flag = false;
				break;
			}
			GiftEntry giftEntry = PickWeightedEntry(pool);
			if (string.IsNullOrEmpty(giftEntry.Id))
			{
				return;
			}
			int num = ((giftEntry.Max > giftEntry.Min) ? RNG.GetRandomInt(giftEntry.Min, giftEntry.Max) : giftEntry.Min);
			for (int i = 0; i < num; i++)
			{
				string text = ResolveSpecial(giftEntry.Id);
				if (string.IsNullOrEmpty(text))
				{
					continue;
				}
				GameItem gameItem = DirectoryMaster.Item(text, isOwned: false);
				if (gameItem != null)
				{
					if (flag)
					{
						StolenHelper.InitStolenItem(gameItem);
					}
					MarkOwned(gameItem);
					Drop.IntoStoreOrDiscard(gameItem, "赠礼 " + text);
					Log.Msg("赠礼：" + (faction ?? "?") + " → " + text + ((num > 1) ? ("（第 " + (i + 1) + "/" + num + " 件）") : ""));
				}
			}
		}
		catch (Exception ex)
		{
			if (Settings.Debug)
			{
				Log.Warn("发放赠礼失败：" + ex.Message);
			}
		}
	}

	private static GiftEntry PickWeightedEntry(GiftEntry[] pool)
	{
		if (pool == null || pool.Length == 0)
		{
			return default(GiftEntry);
		}
		if (pool.Length == 1)
		{
			return pool[0];
		}
		int num = 0;
		for (int i = 0; i < pool.Length; i++)
		{
			num += ((pool[i].Weight <= 0) ? 1 : pool[i].Weight);
		}
		if (num <= 0)
		{
			return pool[RNG.GetRandomInt(0, pool.Length - 1)];
		}
		int num2 = RNG.GetRandomInt(0, num - 1);
		for (int j = 0; j < pool.Length; j++)
		{
			num2 -= ((pool[j].Weight <= 0) ? 1 : pool[j].Weight);
			if (num2 < 0)
			{
				return pool[j];
			}
		}
		return pool[^1];
	}

	private static void MarkOwned(GameItem item)
	{
		try
		{
			GeneralHelper.SetItemOwned(item);
		}
		catch (Exception ex)
		{
			if (Settings.Debug)
			{
				Log.Warn("标记赠礼归属失败：" + ex.Message);
			}
		}
	}

	internal static void ReassertLockedSprite()
	{
		try
		{
			if (!TryCurrentCounter(out var c, out var p))
			{
				return;
			}
			string spriteName = p.spriteName;
			if (!string.IsNullOrEmpty(spriteName) && !(spriteName == "default"))
			{
				if (c.spriteName != spriteName)
				{
					Log.Msg("立绘守卫：" + p.displayName + " 的立绘被外部改动（" + c.spriteName + " → 恢复锁定 " + spriteName + "）");
					c.spriteName = spriteName;
				}
				RenderClientSprite(p);
			}
		}
		catch (Exception ex)
		{
			if (Settings.Debug)
			{
				Log.Warn("立绘守卫失败：" + ex.Message);
			}
		}
	}

	internal static string LockedSpriteOverride(string key)
	{
		try
		{
			if (!Hook.Armed || string.IsNullOrEmpty(key) || key == "default")
			{
				return null;
			}
			StoreClient storeClient = PlayerStore.Instance?.currentClientInstance?.GetClientBlueprint();
			if (storeClient == null)
			{
				return null;
			}
			if (!string.Equals(storeClient.spriteName, key, StringComparison.Ordinal))
			{
				return null;
			}
			Profile profile = ActiveVisits.Get(storeClient);
			if (profile == null)
			{
				profile = ProfileFromClient(storeClient) ?? Registry.FindByName(storeClient.displayName);
			}
			if (profile == null)
			{
				return null;
			}
			string spriteName = profile.spriteName;
			if (string.IsNullOrEmpty(spriteName) || spriteName == "default")
			{
				return null;
			}
			if (string.Equals(spriteName, key, StringComparison.Ordinal))
			{
				return null;
			}
			SpriteDict instance = SpriteDict.Instance;
			if (instance == null || instance.spriteDictionary == null || !instance.spriteDictionary.ContainsKey(spriteName))
			{
				return null;
			}
			return spriteName;
		}
		catch
		{
			return null;
		}
	}

	internal static void ClearRenderLock()
	{
		_renderLock.Clear();
	}

	internal static void LockRenderedSprite(SpriteDict dict, string key, ref Sprite result)
	{
		try
		{
			if (!Hook.Armed || result == null || dict == null || dict.spriteDictionary == null)
			{
				return;
			}
			PlayerStore instance = PlayerStore.Instance;
			if (instance == null || instance.currentClientInstance == null)
			{
				return;
			}
			StoreClient clientBlueprint = instance.currentClientInstance.GetClientBlueprint();
			if (clientBlueprint == null || !string.Equals(key, clientBlueprint.spriteName, StringComparison.Ordinal))
			{
				return;
			}
			Profile profile = ActiveVisits.Get(clientBlueprint) ?? ProfileFromClient(clientBlueprint) ?? Registry.FindByName(clientBlueprint.displayName);
			if (profile == null)
			{
				return;
			}
			string spriteName = profile.spriteName;
			if (string.IsNullOrEmpty(spriteName) || spriteName == "default")
			{
				return;
			}
			Sprite value;
			bool flag = dict.spriteDictionary.TryGetValue(spriteName, out value);
			if (flag && value == result)
			{
				return;
			}
			if (_renderLock.TryGetValue(profile.id, out var value2) && value2 != null)
			{
				if (result != value2)
				{
					result = value2;
				}
				return;
			}
			_renderLock[profile.id] = result;
			if (!flag)
			{
				string text = ReverseSpriteKey(dict, result);
				if (!string.IsNullOrEmpty(text))
				{
					profile.spriteName = text;
					Registry.SaveMain();
					Log.Msg("立绘落地：" + profile.displayName + " 的锁定键 " + spriteName + " 不在字典里，改用具体图 " + text);
					return;
				}
			}
			Log.Msg("立绘快照：" + profile.displayName + " → " + result.name + "（本次游戏内固定，重启后重取）");
		}
		catch (Exception ex)
		{
			if (Settings.Debug)
			{
				Log.Warn("立绘快照失败：" + ex.Message);
			}
		}
	}

	private static string ReverseSpriteKey(SpriteDict dict, Sprite s)
	{
		if (s == null)
		{
			return null;
		}
		foreach (KeyValuePair<string, Sprite> item in dict.spriteDictionary)
		{
			if (item.Value == s)
			{
				return item.Key;
			}
		}
		return null;
	}

	private static void RenderClientSprite(Profile p)
	{
		try
		{
			StoreClientMono instance = StoreClientMono.Instance;
			SpriteDict instance2 = SpriteDict.Instance;
			if (instance == null || instance.image == null || instance2 == null || instance2.spriteDictionary == null)
			{
				return;
			}
			if (p != null && _renderLock.TryGetValue(p.id, out var value) && value != null)
			{
				if (instance.image.sprite != value)
				{
					instance.image.sprite = value;
				}
				return;
			}
			string text = p?.spriteName;
			if (string.IsNullOrEmpty(text))
			{
				return;
			}
			if (!instance2.spriteDictionary.ContainsKey(text))
			{
				Log.Once("sprite_missing_" + text, "锁定立绘 \"" + text + "\" 不在立绘字典里（贴图未加载或被立绘 MOD 改动），本次不改渲染层——如反复出现请带此日志反馈");
			}
			else if (!(instance.image.sprite != null) || IsDictSprite(instance2, instance.image.sprite))
			{
				Sprite sprite = instance2.GetSprite(text);
				if (sprite != null && instance.image.sprite != sprite)
				{
					instance.image.sprite = sprite;
				}
			}
		}
		catch (Exception ex)
		{
			if (Settings.Debug)
			{
				Log.Warn("立绘重渲染失败：" + ex.Message);
			}
		}
	}

	private static bool IsDictSprite(SpriteDict dict, Sprite s)
	{
		if (s == null)
		{
			return true;
		}
		Dictionary<string, Sprite> spriteDictionary = dict.spriteDictionary;
		if (_dictSprites == null || _dictSpriteCount != spriteDictionary.Count)
		{
			_dictSprites = new HashSet<Sprite>(spriteDictionary.Values);
			_dictSpriteCount = spriteDictionary.Count;
		}
		return _dictSprites.Contains(s);
	}

	private static string PickJobPrototype(Profile p)
	{
		if (p == null)
		{
			return "";
		}
		string[] prototypes = Jobs.Prototypes(p.jobId);
		if (prototypes != null && prototypes.Length > 0)
		{
			return prototypes[RNG.GetRandomInt(0, prototypes.Length - 1)];
		}
		if (!string.IsNullOrEmpty(p.jobPrototypeId))
		{
			return p.jobPrototypeId;
		}
		if (!string.IsNullOrEmpty(p.jobId))
		{
			return "";
		}
		return p.prototypeId ?? "";
	}

	internal static StoreClient BuildPrimaryVisit(Profile p)
	{
		string preferred = PickJobPrototype(p);
		if (string.IsNullOrEmpty(preferred))
		{
			Log.Warn("主动主业刷新取消：职业没有可选原型（" + (p.jobId ?? "") + "）");
			return null;
		}
		StoreClient storeClient = CreateExactPrototype(preferred);
		if (storeClient == null)
		{
			Log.Warn("主动主业刷新取消：职业原型无法构造（" + preferred + "，职业 " + (p.jobId ?? "") + "）");
			return null;
		}
		Adopt(storeClient, p);
		TraitBehavior.OnPrimaryVisit(storeClient, p);
		return storeClient;
	}

	private static StoreClient CreateExactPrototype(string prototypeId)
	{
		if (string.IsNullOrEmpty(prototypeId))
		{
			return null;
		}
		try
		{
			StoreClient client = StoreClientListDict.CreateStoreClient(prototypeId);
			if (client != null && client.identifier == prototypeId)
			{
				return client;
			}
		}
		catch (Exception ex)
		{
			if (Settings.Debug)
			{
				Log.Warn("按职业表构造原型失败（" + prototypeId + "）：" + ex.Message);
			}
		}
		return null;
	}

	/// <summary>用原版原型（StoreClientListDict 的 id）造一位“换了名字/立绘的熟客”，行为与对话全走原版。</summary>
	/// <summary>委托发起人优先到店：用主业原型构造，但主线对话改成委托发起对话。</summary>
	internal static bool QueueCommissionVisit(StoreClientManager manager, Profile p)
	{
		try
		{
			if (manager == null || p == null)
			{
				return false;
			}
			StoreClient client = BuildPrimaryVisit(p);
			if (client == null)
			{
				return false;
			}
			client.clientIntent = StoreClient.ClientIntent.DIALOGUE;
			client.mainDialogue = CommissionSystem.BuildInitiateDialogue(p);
			client.isMainDialogueStarted = false;
			client.identifier = "dsfb_commission_" + p.id;
			client.dismissable = true;
			return QueueFront(manager, client);
		}
		catch (Exception ex)
		{
			Log.Warn("构建委托发起人到店失败：" + ex.Message);
			return false;
		}
	}

	internal static StoreClient BuildTemplateVisit(Profile p, string templateId, string reason)
	{
		try
		{
			if (p == null || string.IsNullOrEmpty(templateId))
			{
				return null;
			}
			if (!StoreClientListDict.storeClientDict.ContainsKey(templateId))
			{
				Log.Once("template_missing_" + templateId, "词条模板不存在：" + templateId + "（" + reason + "），回落到主业");
				return null;
			}
			StoreClient storeClient = StoreClientListDict.CreateStoreClient(templateId);
			if (storeClient == null || storeClient.identifier != templateId)
			{
				return null;
			}
			storeClient.displayName = p.displayName;
			storeClient.realName = p.displayName;
			ApplySprite(storeClient, p);
			SetUniqueIdentifier(storeClient, p);
			TraitBehavior.Apply(storeClient, p, templateId);
			p.visits++;
			p.lastVisitDay = Registry.Day();
			Registry.SaveMain();
			ActiveVisits.Bind(storeClient, p);
			Log.Msg(reason + "到店：" + p.displayName + "（模板 " + templateId + "，好感 " + p.favor + "）");
			return storeClient;
		}
		catch (Exception ex)
		{
			Log.Error("构建词条到店失败：" + p?.displayName + " / " + templateId, ex);
			return null;
		}
	}

	internal static StoreClient BuildExperienceVisit(Profile p)
	{
		if (p == null)
		{
			return null;
		}
		TraitDef traitDef = Traits.Get(p.experienceId);
		if (traitDef != null && Traits.IsNonVanilla(traitDef.Id))
		{
			StoreClient custom = CustomVisit.Build(p, traitDef);
			if (custom != null)
			{
				Log.Msg("经历「" + Traits.NameOf(traitDef.Id) + "」到店（自定义）：" + p.displayName);
				return custom;
			}
		}
		if (traitDef != null && !string.IsNullOrEmpty(traitDef.TemplateId))
		{
			StoreClient storeClient = BuildTemplateVisit(p, traitDef.TemplateId, "经历「" + Traits.NameOf(traitDef.Id) + "」");
			if (storeClient != null)
			{
				return storeClient;
			}
		}
		return BuildPrimaryVisit(p);
	}

	private static void TryQueueShopping(StoreClientManager manager, int day, ref int added)
	{
		try
		{
			int slots = PickShoppingSlots();
			if (slots <= 0)
			{
				return;
			}
			List<Profile> pool = new List<Profile>();
			foreach (Profile profile in Registry.All)
			{
				if (profile == null || profile.trades < 1 || profile.favor < 30 || profile.lastVisitDay == day || AlreadyScheduled(profile.id) || AlreadyQueued(manager, profile))
				{
					continue;
				}
				pool.Add(profile);
			}
			for (int i = 0; i < slots && pool.Count > 0; i++)
			{
				Profile profile2 = pool[RNG.GetRandomInt(0, pool.Count - 1)];
				pool.Remove(profile2);
				string templateId = ShoppingPrototypes.RandomId();
				StoreClient client = BuildTemplateVisit(profile2, templateId, "日用品补购");
				if (client == null)
				{
					continue;
				}
				int minIndex = (CommissionSystem.HasActive && manager.clientStack.Count > 0) ? 1 : 0;
				int index = manager.clientStack.Count <= minIndex ? manager.clientStack.Count : RNG.GetRandomInt(minIndex, manager.clientStack.Count);
				manager.clientStack.Insert(index, client);
				Favor.OnVisit(profile2);
				added++;
				profile2.lastVisitDay = day;
				MarkScheduled(profile2.id);
				Log.Msg("日用品补购：" + profile2.displayName + "（" + templateId + "）");
			}
		}
		catch (Exception ex)
		{
			Log.Warn("日用品补购排队失败：" + ex.Message);
		}
	}

	private static int PickShoppingSlots()
	{
		int roll = RNG.GetRandomInt(0, 9);
		if (roll == 0) return 0;
		if (roll <= 4) return 1;
		if (roll <= 8) return 2;
		return 3;
	}

	internal static void Adopt(StoreClient c, Profile p)
	{
		if (c == null || p == null)
		{
			return;
		}
		SetUniqueIdentifier(c, p);
		AlignBehaviorWithPrototype(c, p);
		Retitle(c, p.displayName);
		ApplyProfile(c, p);
		try
		{
			if (!string.IsNullOrEmpty(p.faction) && !string.IsNullOrEmpty(c.clientFaction) && c.clientFaction != p.faction)
			{
				Log.Once("faction_mismatch_" + c.identifier + "_" + p.faction, "阵营不一致：档案 " + p.faction + " / 原型 " + c.clientFaction + "（" + c.identifier + "）——违禁品的犯罪折算会按原型口径算");
			}
		}
		catch
		{
		}
		if (!string.IsNullOrEmpty(p.faction))
		{
			c.clientFaction = p.faction;
		}
		CommissionSystem.AttachCounterHandler(c, p);
	}

	internal static void AdoptReplacement(StoreClient c, Profile p)
	{
		if (c == null || p == null)
		{
			return;
		}
		SetUniqueIdentifier(c, p);
		c.displayName = p.displayName;
		c.realName = p.displayName;
		c.clientFaction = p.faction;
		ApplySprite(c, p);
		Retitle(c, p.displayName);
		ApplyProfile(c, p);
		CommissionSystem.AttachCounterHandler(c, p);
	}

	private static void AlignBehaviorWithPrototype(StoreClient c, Profile p)
	{
		try
		{
			string text = ((c.clientBuyingTagList == null) ? "" : string.Join(",", c.clientBuyingTagList.ToArray()));
			bool num = !SameTagSet(p.buyTags, text);
			bool flag = false;
			if (!string.IsNullOrEmpty(p.intent) && !IntentOk(c, p.intent))
			{
				p.intent = c.clientIntent.ToString();
				flag = true;
			}
			if (num || flag)
			{
				p.buyTags = text;
				Registry.SaveMain();
				Log.Msg("需求对齐：" + p.displayName + " 的档案需求改为原型 " + (string.IsNullOrEmpty(p.prototypeId) ? "?" : p.prototypeId) + " 的口径（" + ((p.buyTags.Length == 0) ? "无" : p.buyTags) + "）");
			}
		}
		catch (Exception ex)
		{
			if (Settings.Debug)
			{
				Log.Warn("套用锁定行为失败：" + ex.Message);
			}
		}
	}

	private static bool SameTagSet(string a, string b)
	{
		string[] array = SplitTags(a);
		string[] array2 = SplitTags(b);
		if (array.Length != array2.Length)
		{
			return false;
		}
		string[] array3 = array;
		foreach (string value in array3)
		{
			if (Array.IndexOf(array2, value) < 0)
			{
				return false;
			}
		}
		return true;
	}

	private static string[] SplitTags(string s)
	{
		if (string.IsNullOrEmpty(s))
		{
			return new string[0];
		}
		List<string> list = new List<string>();
		string[] array = s.Split(',');
		for (int i = 0; i < array.Length; i++)
		{
			string text = array[i].Trim();
			if (text.Length != 0 && !(text == "NARCOTIC"))
			{
				list.Add(text);
			}
		}
		return list.ToArray();
	}

	private static void CaptureBehavior(Profile p, StoreClient c)
	{
		if (p == null || c == null)
		{
			return;
		}
		try
		{
			if (string.IsNullOrEmpty(p.prototypeId))
			{
				p.prototypeId = c.identifier ?? "";
			}
			Jobs.Assign(p, c);
			if (string.IsNullOrEmpty(p.buyTags) && c.clientBuyingTagList != null && c.clientBuyingTagList.Count > 0)
			{
				p.buyTags = string.Join(",", c.clientBuyingTagList.ToArray());
			}
			if (string.IsNullOrEmpty(p.intent))
			{
				StoreClient.ClientIntent clientIntent = c.clientIntent;
				if (clientIntent == StoreClient.ClientIntent.BUY || clientIntent == StoreClient.ClientIntent.SELL || clientIntent == StoreClient.ClientIntent.SELLNBUY)
				{
					p.intent = clientIntent.ToString();
				}
			}
			Registry.SaveMain();
		}
		catch (Exception ex)
		{
			if (Settings.Debug)
			{
				Log.Warn("抓拍行为失败：" + ex.Message);
			}
		}
	}

	private static void ApplySprite(StoreClient c, Profile p)
	{
		if (c == null || p == null)
		{
			return;
		}
		try
		{
			string text3 = ConcreteSprite(p.spriteName, p.faction, p.Female);
			if (text3 != p.spriteName)
			{
				p.spriteName = text3;
				Registry.SaveMain();
			}
			c.spriteName = text3;
			try
			{
				c.possibleSprites?.Clear();
			}
			catch
			{
			}
		}
		catch (Exception ex)
		{
			if (Settings.Debug)
			{
				Log.Warn("锁定立绘失败：" + ex.Message);
			}
		}
	}

	private static void Retitle(StoreClient c, string name)
	{
		RetitleChain(c.mainDialogue, name);
		RetitleChain(c.acceptDealDialogue, name);
		RetitleChain(c.acceptDealDialogueLastLine, name);
		RetitleChain(c.allDoneDialogue, name);
		RetitleChain(c.repeatDialogue, name);
	}

	private static void RetitleChain(Dialogue d, string name)
	{
		int num = 0;
		while (d != null && num++ < 200)
		{
			try
			{
				d.title = name;
			}
			catch
			{
			}
			d = d.nextDialogue;
		}
	}

	internal static void ApplyProfile(StoreClient c, Profile p)
	{
		c.displayName = p.displayName;
		c.realName = p.displayName;
		ApplySprite(c, p);
		p.bargainFailsThisVisit = 0;
		p.visitToastShown = false;
		p.budgetBoosted = false;
		p.visits++;
		p.lastVisitDay = Registry.Day();
		Registry.SaveMain();
		Notebook.RefreshBook();
		ActiveVisits.Bind(c, p);
	}

	internal static void TryDeliverPendingGift()
	{
		try
		{
			if (!TryCurrentCounter(out var c, out var p))
			{
				return;
			}
			if (p != null && p.pendingGift)
			{
				p.pendingGift = false;
				Registry.SaveMain();
				GiveGift(p);
			}
		}
		catch (Exception ex)
		{
			if (Settings.Debug)
			{
				Log.Warn("发放待领赠礼失败：" + ex.Message);
			}
		}
	}

}
