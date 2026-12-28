using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeepSpaceFriendBook;

/// <summary>
/// 可电话订货、也会主动到店卖货的副业通用模板。
/// 货池、数量、到店总数、赃物/加价/批发参数都在这里统一配置。
/// </summary>
internal static class SideJobTemplates
{
	internal sealed class PoolItem
	{
		internal string Id;
		internal string Label;

		internal PoolItem(string id, string label)
		{
			Id = id;
			Label = label;
		}
	}

	internal sealed class Template
	{
		internal string SideJobId;
		internal string Title;
		internal bool IsMainJob;
		internal List<PoolItem> Items = new List<PoolItem>();
		internal int OrderMax = 10;
		internal int VisitPickCount = 2;
		internal Func<int, int> VisitTotalCount = DefaultVisitTotal;
		internal int StolenHeat;
		internal int MarkupPercent;
		internal int WholesaleDiscount;
	}

	internal sealed class CatalogLine
	{
		internal string Code;
		internal string Label;

		internal CatalogLine(string code, string label)
		{
			Code = code;
			Label = label;
		}
	}

	internal sealed class CatalogSection
	{
		internal string SideJobId;
		internal string Title;
		internal string Note;
		internal List<CatalogLine> Lines = new List<CatalogLine>();
	}

	private static Dictionary<string, Template> _templates;

	private static Dictionary<string, Template> Templates
	{
		get
		{
			if (_templates == null)
			{
				_templates = Build();
			}
			return _templates;
		}
	}

	internal static Template Get(string sideJobId)
	{
		if (string.IsNullOrEmpty(sideJobId))
		{
			return null;
		}
		return Templates.TryGetValue(sideJobId, out var value) ? value : null;
	}

	internal static bool HasOrder(string sideJobId)
	{
		Template template = Get(sideJobId);
		return template != null && template.Items.Count > 0;
	}

	internal static Template GetMainJob(string jobId)
	{
		if (string.IsNullOrEmpty(jobId))
		{
			return null;
		}
		Template template = Get(jobId);
		return (template != null && template.IsMainJob) ? template : null;
	}

	internal static List<Template> OrdersFor(Profile p)
	{
		List<Template> list = new List<Template>();
		if (p == null)
		{
			return list;
		}
		Template main = GetMainJob(p.jobId);
		if (main != null && main.Items.Count > 0)
		{
			list.Add(main);
		}
		if (p.sideRevealed)
		{
			Template side = Get(p.sideJobId);
			if (side != null && !side.IsMainJob && side.Items.Count > 0)
			{
				list.Add(side);
			}
		}
		return list;
	}

	internal static IEnumerable<Template> All()
	{
		return Templates.Values;
	}

	internal static GameItem Create(PoolItem item)
	{
		return ItemSpawner.Spawn(item.Id, owned: false);
	}

	internal static int DefaultVisitTotal(int day)
	{
		int min = 5;
		int max = 6;
		if (day >= 60)
		{
			min = 8;
			max = 9;
		}
		else if (day >= 40)
		{
			min = 7;
			max = 8;
		}
		else if (day >= 20)
		{
			min = 6;
			max = 7;
		}
		return RNG.GetRandomInt(min, max);
	}

	internal static List<CatalogSection> Catalog()
	{
		List<CatalogSection> list = new List<CatalogSection>();
		foreach (Template template in Templates.Values)
		{
			CatalogSection section = new CatalogSection
			{
				SideJobId = template.SideJobId,
				Title = !string.IsNullOrEmpty(template.Title) ? template.Title : Traits.NameOf(template.SideJobId),
				Note = L10n.F("side.templates.order_note", template.OrderMax)
			};
			for (int i = 0; i < template.Items.Count; i++)
			{
				section.Lines.Add(new CatalogLine(PhoneDtmfBridge.OrderRootKey + "-" + (i + 1).ToString("D2"), template.Items[i].Label));
			}
			list.Add(section);
		}
		return list;
	}

	private static Dictionary<string, Template> Build()
	{
		Dictionary<string, Template> dictionary = new Dictionary<string, Template>(StringComparer.Ordinal);
		Template hospital = new Template
		{
			SideJobId = "side.hospital_exec",
			OrderMax = 10
		};
		Add(hospital, "zyanide_pill", LocHelper.GetLocalizedItem("item_zyanide_pill_name"));
		Add(hospital, "phagimycin_pill", LocHelper.GetLocalizedItem("item_phagimycin_pill_name"));
		Add(hospital, "box_tampon", LocHelper.GetLocalizedItem("item_box_tampon_name"));
		Add(hospital, "blue_blood_bag", LocHelper.GetLocalizedItem("item_blue_blood_bag_name"));
		Add(hospital, "pink_injector", LocHelper.GetLocalizedItem("item_pink_injector_name"));
		Add(hospital, "large_purple_injector", LocHelper.GetLocalizedItem("item_large_purple_injector_name"));
		Add(hospital, "pure_white_injector", LocHelper.GetLocalizedItem("item_pure_white_injector_name"));
		dictionary[hospital.SideJobId] = hospital;

		Template hydra = new Template
		{
			SideJobId = "side.hydra_exec",
			OrderMax = 3
		};
		Add(hydra, "portable_water_purifier", LocHelper.GetLocalizedItem("item_portable_water_purifier_name"));
		Add(hydra, "water_filter_adv", LocHelper.GetLocalizedItem("item_water_filter_adv_name"));
		dictionary[hydra.SideJobId] = hydra;

		Template scrap = new Template { SideJobId = "side.scrap_master", WholesaleDiscount = -15 };
		Add(scrap, "common_electronic", LocHelper.GetLocalizedItem("item_common_electronic_name"));
		Add(scrap, "energy_drink", LocHelper.GetLocalizedItem("item_energy_drink_name"));
		Add(scrap, "soda_red", LocHelper.GetLocalizedItem("item_soda_red_name"));
		Add(scrap, "common_chemical", LocHelper.GetLocalizedItem("item_common_chemical_name"));
		Add(scrap, "processed_meat", LocHelper.GetLocalizedItem("item_processed_meat_name"));
		Add(scrap, "red_beer", LocHelper.GetLocalizedItem("item_red_beer_name"));
		Add(scrap, "birth_control_pill", LocHelper.GetLocalizedItem("item_birth_control_pill_name"));
		Add(scrap, "pack_condom", LocHelper.GetLocalizedItem("item_pack_condom_name"));
		Add(scrap, "zerochew", LocHelper.GetLocalizedItem("item_zerochew_name"));
		Add(scrap, "wine_bottle", LocHelper.GetLocalizedItem("item_wine_bottle_name"));
		dictionary[scrap.SideJobId] = scrap;

		Template thief = new Template
		{
			SideJobId = "side.master_thief",
			StolenHeat = 100,
			MarkupPercent = 10
		};
		Add(thief, "skincare_cream", LocHelper.GetLocalizedItem("item_skincare_cream_name"));
		Add(thief, "neuroactive_perfume", LocHelper.GetLocalizedItem("item_neuroactive_perfume_name"));
		Add(thief, "pheromone_perfume", LocHelper.GetLocalizedItem("item_pheromone_perfume_name"));
		Add(thief, "raw_meat", LocHelper.GetLocalizedItem("item_raw_meat_name"));
		Add(thief, "small_raw_meat", LocHelper.GetLocalizedItem("item_small_raw_meat_name"));
		Add(thief, "bottled_water_premium", LocHelper.GetLocalizedItem("item_bottled_water_premium_name"));
		Add(thief, "black_injector", LocHelper.GetLocalizedItem("item_black_injector_name"));
		Add(thief, "pure_white_injector", LocHelper.GetLocalizedItem("item_pure_white_injector_name"));
		Add(thief, "large_purple_injector", LocHelper.GetLocalizedItem("item_large_purple_injector_name"));
		Add(thief, "turbo_booster", LocHelper.GetLocalizedItem("item_turbo_booster_name"));
		Add(thief, "scratcher", LocHelper.GetLocalizedItem("item_scratcher_name"));
		Add(thief, "restricted_chemical", LocHelper.GetLocalizedItem("item_restricted_chemical_name"));
		dictionary[thief.SideJobId] = thief;

		Template scrapDismantler = new Template
		{
			SideJobId = "artisan_scrapper",
			Title = Jobs.Name("artisan_scrapper"),
			IsMainJob = true,
			OrderMax = 30,
			MarkupPercent = 10
		};
		Add(scrapDismantler, "scrap_metal", LocHelper.GetLocalizedItem("item_scrap_metal_name"));
		Add(scrapDismantler, "junk", LocHelper.GetLocalizedItem("item_junk_name"));
		Add(scrapDismantler, "nuts_metal", LocHelper.GetLocalizedItem("item_nuts_metal_name"));
		Add(scrapDismantler, "common_electronic", LocHelper.GetLocalizedItem("item_common_electronic_name"));
		Add(scrapDismantler, "wire", LocHelper.GetLocalizedItem("item_wire_name"));
		Add(scrapDismantler, "printer_plastic", LocHelper.GetLocalizedItem("item_printer_plastic_name"));
		dictionary[scrapDismantler.SideJobId] = scrapDismantler;
		return dictionary;
	}

	private static void Add(Template template, string id, string label)
	{
		template.Items.Add(new PoolItem(id, label));
	}
}
