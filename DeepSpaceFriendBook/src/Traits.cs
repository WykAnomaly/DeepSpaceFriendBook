using System;
using System.Collections.Generic;

namespace DeepSpaceFriendBook;

internal enum TraitKind
{
	Experience,
	SideJob
}

internal sealed class TraitDef
{
	internal string Id;

	internal TraitKind Kind;

	/// <summary>空 = 通用；否则只在这些阵营出现。</summary>
	internal string[] Factions;

	/// <summary>到店时套用的原版原型 id（空 = 只做被动效果，不换模板）。</summary>
	internal string TemplateId;

	internal TraitDef(string id, TraitKind kind, string template = null, params string[] factions)
	{
		Id = id;
		Kind = kind;
		TemplateId = template;
		Factions = factions;
	}
}

/// <summary>
/// 词条系统：每个熟客最多一个副业 + 一个经历，按固定顺序在好感 40 / 60 揭示；80 变成朋友。
/// 目前只做数据、分配、揭示与档案簿展示；到店行为由 Visit 层消费 TemplateId。
/// </summary>
internal static class Traits
{
	internal const int RevealExperience = 60;

	internal const int RevealSideJob = 40;

	internal const int FriendFavor = 80;

	private const string F_LOWER = "FACTION_LOWER_LEVEL";

	private const string F_UPPER = "FACTION_UPPER_LEVEL";

	private const string F_SEC = "FACTION_SECURITY";

	private const string F_BM = "FACTION_BLACK_MARKET";

	private const string F_REV = "FACTION_REVOLUTION";

	private static readonly List<TraitDef> Defs = new List<TraitDef>
	{
		new TraitDef("side.mod_enthusiast", TraitKind.SideJob, "stationEngineer"),
		new TraitDef("side.info_broker", TraitKind.SideJob, "shadyCustomerInformation"),
		new TraitDef("side.breeder", TraitKind.SideJob, null, F_LOWER, F_UPPER, F_SEC),
		new TraitDef("side.chemist", TraitKind.SideJob, null, F_LOWER, F_UPPER, F_BM, F_REV),
		new TraitDef("exp.addict", TraitKind.Experience, null),
		new TraitDef("exp.sentinel", TraitKind.Experience, "sickLowers"),
		new TraitDef("exp.meat_eater", TraitKind.Experience, null),
		new TraitDef("exp.animal_friend", TraitKind.Experience, null),
		new TraitDef("exp.clumsy", TraitKind.Experience, null),

		new TraitDef("side.luxury_trader", TraitKind.SideJob, "offDutyOfficerStoryTreat", F_LOWER),
		new TraitDef("side.righteous_thief", TraitKind.SideJob, "thief", F_LOWER),
		new TraitDef("side.scrap_master", TraitKind.SideJob, "scavHaul", F_LOWER),
		new TraitDef("exp.fallen_noble", TraitKind.Experience, null, F_LOWER),
		new TraitDef("side.ration_worker", TraitKind.SideJob, "scavStamp", F_LOWER),

		new TraitDef("side.volunteer", TraitKind.SideJob, "", F_UPPER),
		new TraitDef("side.hospital_exec", TraitKind.SideJob, null, F_UPPER),
		new TraitDef("side.hydra_exec", TraitKind.SideJob, null, F_UPPER),
		new TraitDef("side.celebrity", TraitKind.SideJob, null, F_UPPER),
		new TraitDef("side.junk_collector", TraitKind.SideJob, "touristJunkSouvenirBuyer", F_UPPER),
		new TraitDef("exp.playboy", TraitKind.Experience, null, F_UPPER),
		new TraitDef("exp.party_animal", TraitKind.Experience, null, F_UPPER),
		new TraitDef("exp.fitness", TraitKind.Experience, null, F_UPPER, F_SEC),

		new TraitDef("side.whistleblower", TraitKind.SideJob, null, F_SEC),
		new TraitDef("side.investigator", TraitKind.SideJob, null, F_SEC),
		new TraitDef("side.justice_man", TraitKind.SideJob, null, F_SEC),

		new TraitDef("side.master_thief", TraitKind.SideJob, "thief", F_BM),
		new TraitDef("side.box_supplier", TraitKind.SideJob, "supplier", F_BM),
		new TraitDef("exp.music_lover", TraitKind.Experience, null, F_BM),

		new TraitDef("side.field_medic", TraitKind.SideJob, "clinicNurse", F_REV),
		new TraitDef("side.soldier", TraitKind.SideJob, "ul_gun_buyer", F_REV),
	};

	private static readonly Dictionary<string, TraitDef> ById = BuildIndex();
	private static readonly HashSet<string> NonVanillaIds = new HashSet<string>(StringComparer.Ordinal)
	{
		"side.mod_enthusiast", "exp.sentinel", "side.luxury_trader", "side.scrap_master",
		"side.hospital_exec", "side.hydra_exec", "side.junk_collector", "exp.playboy", "side.volunteer",
		"exp.party_animal", "side.investigator", "side.master_thief", "side.box_supplier", "side.breeder", "exp.music_lover", "exp.meat_eater", "exp.addict",
		"side.chemist", "side.justice_man", "exp.animal_friend", "exp.fitness", "exp.clumsy"
	};

	internal static bool IsNonVanilla(string id)
	{
		return !string.IsNullOrEmpty(id) && NonVanillaIds.Contains(id);
	}


	private static int _celebrityDay;

	internal static bool CelebrityBoost => _celebrityDay > 0 && Registry.Day() == _celebrityDay;

	internal static void NoteCelebrityVisit()
	{
		_celebrityDay = Registry.Day() + 1;
	}

	private static Dictionary<string, TraitDef> BuildIndex()
	{
		Dictionary<string, TraitDef> dictionary = new Dictionary<string, TraitDef>(StringComparer.Ordinal);
		foreach (TraitDef def in Defs)
		{
			dictionary[def.Id] = def;
		}
		return dictionary;
	}

	internal static TraitDef Get(string id)
	{
		if (!string.IsNullOrEmpty(id) && ById.TryGetValue(id, out var value))
		{
			return value;
		}
		return null;
	}

	internal static string NameOf(string id)
	{
		TraitDef traitDef = Get(id);
		if (traitDef == null)
		{
			return "";
		}
		return L10n.T("trait." + traitDef.Id + ".name");
	}

	internal static List<TraitDef> All(TraitKind kind)
	{
		List<TraitDef> list = new List<TraitDef>();
		foreach (TraitDef def in Defs)
		{
			if (def.Kind == kind)
			{
				list.Add(def);
			}
		}
		return list;
	}

	internal static List<TraitDef> ForFaction(TraitKind kind, string faction)
	{
		List<TraitDef> list = new List<TraitDef>();
		foreach (TraitDef def in Defs)
		{
			if (def.Kind != kind)
			{
				continue;
			}
			if (def.Factions == null || def.Factions.Length == 0)
			{
				list.Add(def);
				continue;
			}
			if (!string.IsNullOrEmpty(faction))
			{
				for (int i = 0; i < def.Factions.Length; i++)
				{
					if (def.Factions[i] == faction)
					{
						list.Add(def);
						break;
					}
				}
			}
		}
		return list;
	}

	/// <summary>给还没有词条的档案补词条（新档 / 旧档迁移都走这里）。</summary>
	internal static bool Assign(Profile p)
	{
		if (p == null)
		{
			return false;
		}
		Jobs.EnsureJob(p);
		bool flag = false;
		if (string.IsNullOrEmpty(p.experienceId))
		{
			p.experienceId = Pick(TraitKind.Experience, p.faction);
			flag = true;
		}
		if (string.IsNullOrEmpty(p.sideJobId))
		{
			p.sideJobId = Pick(TraitKind.SideJob, p.faction);
			flag = true;
		}
		if (flag)
		{
			EnsureDistinct(p);
			NightTraits.Sync(p);
			Registry.SaveMain();
			Log.Msg("词条分配：" + p.displayName + " → 经历「" + NameOf(p.experienceId) + "」/ 副业「" + NameOf(p.sideJobId) + "」");
		}
		else
		{
			NightTraits.Sync(p);
		}
		return flag;
	}

	private static void EnsureDistinct(Profile p)
	{
		if (p == null || string.IsNullOrEmpty(p.prototypeId))
		{
			return;
		}
		TraitDef side = Get(p.sideJobId);
		if (side != null && (side.TemplateId == p.jobPrototypeId || Jobs.IsJobPrototype(p.jobId, side.TemplateId)))
		{
			p.sideJobId = Pick(TraitKind.SideJob, p.faction, p.experienceId);
		}
		TraitDef experience = Get(p.experienceId);
		if (experience != null && (experience.TemplateId == p.jobPrototypeId || Jobs.IsJobPrototype(p.jobId, experience.TemplateId)))
		{
			p.experienceId = Pick(TraitKind.Experience, p.faction, p.sideJobId);
		}
	}

	private static string Pick(TraitKind kind, string faction, string excludeId = null)
	{
		List<TraitDef> list = ForFaction(kind, faction);
		if (!string.IsNullOrEmpty(excludeId))
		{
			list.RemoveAll((TraitDef d) => d.Id == excludeId);
		}
		if (list.Count == 0)
		{
			return "";
		}
		return list[RNG.GetRandomInt(0, list.Count - 1)].Id;
	}

	/// <summary>只在当前阵营允许的经历中重抽，排除指定经历（瘾君子戒断时排除自己）。</summary>
	internal static string RerollExperience(Profile p, string excludeId)
	{
		if (p == null)
		{
			return "";
		}
		List<TraitDef> list = ForFaction(TraitKind.Experience, p.faction);
		if (!string.IsNullOrEmpty(excludeId))
		{
			list.RemoveAll((TraitDef d) => d.Id == excludeId);
		}
		if (list.Count == 0)
		{
			return "";
		}
		return list[RNG.GetRandomInt(0, list.Count - 1)].Id;
	}

	internal static void AssignMissing()
	{
		Registry.BeginBatch();
		try
		{
			foreach (Profile item in Registry.All)
			{
				if (item != null && item.trades > 0)
				{
					Assign(item);
				}
			}
		}
		finally
		{
			Registry.EndBatch();
		}
	}

	internal static void Refresh(Profile p)
	{
		if (p == null)
		{
			return;
		}
		bool flag = p.expRevealed;
		bool flag2 = p.sideRevealed;
		bool flag3 = p.friend;
		p.expRevealed = p.favor >= RevealExperience;
		p.sideRevealed = p.favor >= RevealSideJob;
		p.friend = p.favor >= FriendFavor;
		try
		{
			if (p.favor >= 30)
			{
				Phone.EnsureContact(p);
			}
		}
		catch
		{
		}
		NightTraits.Sync(p);
		if (flag != p.expRevealed || flag2 != p.sideRevealed || flag3 != p.friend)
		{
			Registry.SaveMain();
			Notebook.RefreshBook();
			if (p.expRevealed && !flag)
			{
				Log.Msg("词条揭示（经历）：" + p.displayName + " → " + NameOf(p.experienceId));
			}
			if (p.sideRevealed && !flag2)
			{
				Log.Msg("词条揭示（副业）：" + p.displayName + " → " + NameOf(p.sideJobId));
			}
			if (p.friend && !flag3)
			{
				Log.Msg("成为朋友：" + p.displayName + "（好感 " + p.favor + "）");
			}
		}
	}

	internal static void RefreshAll()
	{
		Registry.BeginBatch();
		try
		{
			foreach (Profile item in Registry.All)
			{
				Refresh(item);
			}
		}
		finally
		{
			Registry.EndBatch();
		}
	}

	/// <summary>档案簿用：未揭示返回 null。</summary>
	internal static string DisplayLine(Profile p)
	{
		if (p == null)
		{
			return null;
		}
		string text = (p.expRevealed ? NameOf(p.experienceId) : "？？？");
		string text2 = (p.sideRevealed ? NameOf(p.sideJobId) : "？？？");
		string text3 = (p.friend ? L10n.T("ui.121851fb068a") : "");
		return L10n.F("ui.f358277dc6cd", text, text2) + text3;
	}
}
