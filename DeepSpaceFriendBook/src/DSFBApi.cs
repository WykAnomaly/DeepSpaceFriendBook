using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeepSpaceFriendBook;

public sealed class NightTraitView
{
	public string Id;
	public NightTraitSource Source;
	public int Level;
	public int Experience;
	public int RequiredExperience;
	public string Name;
	public string Description;
	public string[] Locations;
	public int CooldownDays;
}

public sealed class ProfileView
{
	public string Id;
	public string DisplayName;
	public string Faction;
	public string JobId;
	public string SideJobId;
	public string ExperienceId;
	/// <summary>旧版整数快照（向下取整），保留给既有子模组。</summary>
	public int Favor;
	public bool SideRevealed;
	public bool ExperienceRevealed;
	public bool Friend;
	public bool Female;
	public int PhoneNumber;
	public List<NightTraitView> NightTraits = new List<NightTraitView>();

	/// <summary>完整好感值，可含小数。</summary>
	public float FavorValue;
}

public sealed class NightLocationView
{
	public string Id;
	public string Title;
}

public sealed class NightInviteView
{
	public string ProfileId;
	public string DisplayName;
	public int Day;
	public string LocationId;
	public string LocationTitle;
	public bool Active;
}

public sealed class NightOutingResult
{
	public string LocationId;
	public string LocationTitle;
	public int Day;
	public List<ProfileView> Profiles = new List<ProfileView>();
}

public sealed class OutingPerfumeView
{
	/// <summary>1 = 神经活性香水，2 = 费洛蒙香水。</summary>
	public int Influence;

	/// <summary>本次外出夜间赴约好感倍率：1.5 或 2。</summary>
	public float FavorGainMultiplier;
}

public sealed class NightTraitExperienceGain
{
	public ProfileView Profile;
	public NightTraitSource Source;
	public string TraitId;
	public string TraitName;
	public int Amount;
	public int OldLevel;
	public int NewLevel;
	public int OldExperience;
	public int NewExperience;
	public bool LeveledUp;
}

public sealed class NightTraitRegistration
{
	public string Id;
	public string NameKey;
	public string DescriptionKey;
	public string[] Jobs = Array.Empty<string>();
	public string[] SideJobs = Array.Empty<string>();
	public string[] Experiences = Array.Empty<string>();
	public string[] Locations = Array.Empty<string>();
	public int CooldownDays;
}

/// <summary>
/// 主模组对子模组开放的稳定接口。子模组只通过这里读写夜间数据。
/// 交易相关特质由主模组直接生效；外出特质效果、经验增加、零元购由子模组监听事件后处理。
/// </summary>
public static class DSFBApi
{
	public const int ApiVersion = 1;

	static DSFBApi()
	{
		NightOuting.ArrivedInternal += OnArrived;
		NightOuting.ArrivedAllInternal += OnArrivedAll;
		NightOuting.CompletedInternal += OnCompleted;
		NightOuting.MissedInternal += OnMissed;
		NightOuting.FavorGainedInternal += OnFavorGained;
		OutingPerfume.ActiveChanged += OnOutingPerfumeChanged;
	}

	public static event Action<NightOutingResult> NightOutingCompleted;
	public static event Action<ProfileView, NightLocationView> NightOutingArrived;
	public static event Action<string, List<ProfileView>> NightOutingArrivedAll;
	public static event Action<ProfileView, string> NightOutingMissed;
	public static event Action<NightTraitExperienceGain> NightTraitExperienceGained;
	public static event Action<ProfileView, int> NightFavorGained;

	/// <summary>本次外出香水状态发生变化时触发；可用 GetActiveOutingPerfume 读取最新值。</summary>
	public static event Action OutingPerfumeChanged;

	/// <summary>统一物品生成桥接入口：按 id 使用模组预设并映射到原版工厂。owned 默认与原版 ItemSpawner 一致。</summary>
	public static GameItem SpawnItem(string id, bool owned = true, ItemSpawnOptions options = null)
	{
		return ItemSpawner.Spawn(id, owned, options);
	}

	/// <summary>从原版物品表抽取一个物品 id 后，经统一桥接生成物品。</summary>
	public static GameItem SpawnItemFromTable(string tableId, bool owned = true, ItemSpawnOptions options = null)
	{
		return ItemSpawner.SpawnFromTable(tableId, owned, options);
	}

	public static ProfileView GetProfile(string profileId)
	{
		Registry.EnsureLoaded();
		return ToView(Registry.Get(profileId));
	}

	public static List<ProfileView> GetProfiles()
	{
		Registry.EnsureLoaded();
		List<ProfileView> list = new List<ProfileView>();
		foreach (Profile profile in Registry.All)
		{
			if (profile != null)
			{
				list.Add(ToView(profile));
			}
		}
		return list;
	}

	public static List<NightTraitView> GetNightTraits(string profileId)
	{
		Profile profile = Registry.Get(profileId);
		if (profile == null)
		{
			return new List<NightTraitView>();
		}
		return TraitsOf(profile);
	}

	public static bool TryAddNightTraitExperience(string profileId, NightTraitSource source, int amount)
	{
		try
		{
			Profile profile = Registry.Get(profileId);
			if (profile == null || amount <= 0)
			{
				return false;
			}
			NightTraits.GetSlot(profile, source, out string traitId, out int oldLevel, out int oldExp, out _);
			NightTraitDef def = NightTraits.GetDef(traitId);
			if (def == null)
			{
				return false;
			}
			if (!NightTraits.TryAddExperience(profile, source, amount))
			{
				return false;
			}
			NightTraits.GetSlot(profile, source, out _, out int newLevel, out int newExp, out _);
			NightTraitExperienceGained?.Invoke(new NightTraitExperienceGain
			{
				Profile = ToView(profile),
				Source = source,
				TraitId = traitId,
				TraitName = L10n.T(def.NameKey),
				Amount = amount,
				OldLevel = Math.Max(1, oldLevel),
				NewLevel = Math.Max(1, newLevel),
				OldExperience = oldExp,
				NewExperience = newExp,
				LeveledUp = newLevel > oldLevel
			});
			return true;
		}
		catch (Exception ex)
		{
			Log.Warn("API 增加特质经验失败：" + ex.Message);
			return false;
		}
	}

	public static bool TrySetNightTrait(string profileId, NightTraitSource source, string traitId, int level)
	{
		Profile profile = Registry.Get(profileId);
		if (profile == null)
		{
			return false;
		}
		return NightTraits.SetTrait(profile, source, traitId, level);
	}

	/// <summary>档案卡使用的原版日历边框 Sprite；不可用时返回 null。</summary>
	public static Sprite GetDossierFrameSprite()
	{
		return ProfileDossier.GetFrameSprite();
	}

	/// <summary>顾客透明背景立绘（不裁切）；Portrait Studio 启用时走其替换结果。</summary>
	public static Sprite GetProfilePortraitSprite(string profileId)
	{
		Profile profile = Registry.Get(profileId);
		if (profile == null)
		{
			return null;
		}
		string sourceKey = Sprites.Concrete(profile.spriteName, profile.faction, profile.female);
		if (string.IsNullOrEmpty(sourceKey))
		{
			return null;
		}
		return PortraitStudioCompat.Resolve(sourceKey, showClient: false);
	}

	/// <summary>按档案卡证件照方式裁切、保持 5:7 比例的透明背景立绘，用于头像框。</summary>
	public static Sprite GetProfilePortraitForFrame(string profileId)
	{
		Profile profile = Registry.Get(profileId);
		return profile == null ? null : ProfileDossier.GetPortraitForFrame(profile);
	}

	/// <summary>替换单个熟客文本占位符：{name}/{companion_name}、{pronoun}/{companion_pronoun}、{pronoun_cap}/{companion_pronoun_cap}。</summary>
	public static string FormatCompanionPlaceholders(string text, string profileId)
	{
		return FormatCompanionPlaceholders(text, profileId, null);
	}

	/// <summary>替换熟客文本占位符；额外传入特质触发者时，支持 {triggerer_name}、{triggerer_pronoun}、{triggerer_pronoun_cap}。</summary>
	public static string FormatCompanionPlaceholders(string text, string profileId, string triggererProfileId)
	{
		if (string.IsNullOrEmpty(text))
		{
			return text ?? "";
		}
		Profile profile = Registry.Get(profileId);
		if (profile == null)
		{
			return text;
		}
		string name = profile.displayName ?? "";
		string pronoun = Pron.He(profile);
		string pronounCap = Pron.HeCap(profile);
		string result = text.Replace("{name}", name).Replace("{companion_name}", name)
			.Replace("{pronoun}", pronoun).Replace("{companion_pronoun}", pronoun)
			.Replace("{pronoun_cap}", pronounCap).Replace("{companion_pronoun_cap}", pronounCap);
		if (!string.IsNullOrEmpty(triggererProfileId))
		{
			Profile triggerer = Registry.Get(triggererProfileId);
			if (triggerer != null)
			{
				string triggererName = triggerer.displayName ?? "";
				result = result.Replace("{triggerer_name}", triggererName)
					.Replace("{triggerer_pronoun}", Pron.He(triggerer))
					.Replace("{triggerer_pronoun_cap}", Pron.HeCap(triggerer));
			}
		}
		return result;
	}

	/// <summary>返回本次外出已生效的香水；没有则返回 null。待生效标记不属于“本次外出”。</summary>
	public static OutingPerfumeView GetActiveOutingPerfume()
	{
		int influence = OutingPerfume.ActiveInfluence;
		if (influence == OutingPerfume.None)
		{
			return null;
		}
		return new OutingPerfumeView
		{
			Influence = influence,
			FavorGainMultiplier = OutingPerfume.FavorGainMultiplier
		};
	}

	public static int GetDay()
	{
		return Registry.Day();
	}

	public static List<NightLocationView> GetNightLocations()
	{
		List<NightLocationView> list = new List<NightLocationView>();
		foreach (NightLocation location in NightOuting.Locations())
		{
			list.Add(new NightLocationView { Id = location.Id, Title = location.Title });
		}
		return list;
	}

	public static NightInviteView GetNightInvitation(string profileId)
	{
		Profile profile = Registry.Get(profileId);
		if (profile == null)
		{
			return null;
		}
		NightLocation location = NightOuting.FindLocation(profile.nightInviteLocation);
		return new NightInviteView
		{
			ProfileId = profile.id,
			DisplayName = profile.displayName,
			Day = profile.nightInviteDay,
			LocationId = profile.nightInviteLocation ?? "",
			LocationTitle = location != null ? location.Title : "",
			Active = profile.nightInviteActive
		};
	}

	public static bool TryReserveNightOuting(string profileId, string locationId, out string error)
	{
		Profile profile = Registry.Get(profileId);
		if (profile == null)
		{
			error = L10n.T("ui.night.invalid");
			return false;
		}
		error = NightOuting.Reserve(profile, locationId);
		return error == null;
	}

	public static bool CancelNightOuting(string profileId)
	{
		return NightOuting.Cancel(Registry.Get(profileId));
	}

	public static void RegisterNightTrait(NightTraitRegistration registration)
	{
		if (registration == null || string.IsNullOrEmpty(registration.Id))
		{
			return;
		}
		NightTraits.RegisterDefinition(new NightTraitDef
		{
			Id = registration.Id,
			NameKey = registration.NameKey,
			DescriptionKey = registration.DescriptionKey,
			Jobs = registration.Jobs ?? Array.Empty<string>(),
			SideJobs = registration.SideJobs ?? Array.Empty<string>(),
			Experiences = registration.Experiences ?? Array.Empty<string>(),
			Locations = registration.Locations ?? Array.Empty<string>(),
			CooldownDays = Math.Max(0, registration.CooldownDays)
		});
		foreach (Profile profile in Registry.All)
		{
			NightTraits.Sync(profile);
		}
	}

	public static void RegisterLocalization(string id, string zh, string en)
	{
		Localization.Register(id, zh, en);
	}

	public static string Localize(string id)
	{
		return L10n.T(id);
	}

	private static ProfileView ToView(Profile profile)
	{
		if (profile == null)
		{
			return null;
		}
		return new ProfileView
		{
			Id = profile.id,
			DisplayName = profile.displayName,
			Faction = profile.faction,
			JobId = profile.jobId,
			SideJobId = profile.sideJobId,
			ExperienceId = profile.experienceId,
			Favor = (int)profile.favor,
			FavorValue = profile.favor,
			SideRevealed = profile.sideRevealed,
			ExperienceRevealed = profile.expRevealed,
			Friend = profile.friend,
			Female = profile.female,
			PhoneNumber = profile.phoneNumber,
			NightTraits = TraitsOf(profile)
		};
	}

	private static List<NightTraitView> TraitsOf(Profile profile)
	{
		List<NightTraitView> list = new List<NightTraitView>();
		AddTrait(list, profile, NightTraitSource.Job);
		AddTrait(list, profile, NightTraitSource.SideJob);
		AddTrait(list, profile, NightTraitSource.Experience);
		return list;
	}

	private static void AddTrait(List<NightTraitView> list, Profile profile, NightTraitSource source)
	{
		NightTraits.GetSlot(profile, source, out string id, out int level, out int exp, out _);
		NightTraitDef def = NightTraits.GetDef(id);
		if (def == null)
		{
			return;
		}
		list.Add(new NightTraitView
		{
			Id = id,
			Source = source,
			Level = level,
			Experience = exp,
			RequiredExperience = NightTraits.RequiredForDisplay(level),
			Name = L10n.T(def.NameKey),
			Description = L10n.T(def.DescriptionKey),
			Locations = def.Locations,
			CooldownDays = def.CooldownDays
		});
	}

	private static void OnArrived(string locationId, List<Profile> profiles)
	{
		NightLocation location = NightOuting.FindLocation(locationId);
		NightLocationView view = new NightLocationView
		{
			Id = locationId,
			Title = location != null ? location.Title : locationId
		};
		foreach (Profile profile in profiles)
		{
			NightOutingArrived?.Invoke(ToView(profile), view);
		}
	}

	private static void OnArrivedAll(string locationId, List<Profile> profiles)
	{
		if (profiles == null)
		{
			return;
		}
		List<ProfileView> views = new List<ProfileView>();
		foreach (Profile profile in profiles)
		{
			if (profile != null)
			{
				views.Add(ToView(profile));
			}
		}
		NightOutingArrivedAll?.Invoke(locationId, views);
	}

	private static void OnCompleted(string locationId, List<Profile> profiles)
	{
		NightLocation location = NightOuting.FindLocation(locationId);
		NightOutingResult result = new NightOutingResult
		{
			LocationId = locationId,
			LocationTitle = location != null ? location.Title : locationId,
			Day = Registry.Day()
		};
		foreach (Profile profile in profiles)
		{
			result.Profiles.Add(ToView(profile));
		}
		NightOutingCompleted?.Invoke(result);
	}

	private static void OnFavorGained(Profile profile, int amount)
	{
		if (profile != null && amount > 0)
		{
			NightFavorGained?.Invoke(ToView(profile), amount);
		}
	}

	private static void OnOutingPerfumeChanged()
	{
		try
		{
			OutingPerfumeChanged?.Invoke();
		}
		catch (Exception ex)
		{
			Log.Warn("通知外出香水变化失败：" + ex.Message);
		}
	}

	private static void OnMissed(Profile profile, string locationId)
	{
		NightOutingMissed?.Invoke(ToView(profile), locationId);
	}
}
