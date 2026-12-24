using System;
using HarmonyLib;
using UnityEngine;

namespace DeepSpaceFriendBook;

/// <summary>
/// 在 F11 模组菜单的“姓名”分区末尾加入“重新随机名字”按钮。
/// 按钮直接执行，不需要点下方的应用；但当前姓名池设置若尚未应用，会先使用已应用的值。
/// </summary>
[HarmonyPatch(typeof(ModConfigWindow), "BuildEntry", new Type[]
{
	typeof(CustomUIBuilder),
	typeof(ModConfig),
	typeof(ConfigEntry)
})]
internal static class PatchNameRerollButton
{
	private const string LabelId = "label_reroll_names";

	private const string ButtonId = "reroll_names";

	[HarmonyPostfix]
	private static void Postfix(CustomUIBuilder b, ModConfig config, ConfigEntry entry)
	{
		try
		{
			if (b == null || config == null || entry == null || !string.Equals(config.ModId, Const.ModId, StringComparison.Ordinal))
			{
				return;
			}
			string nameSection = null;
			foreach (ConfigEntry item in config.Entries)
			{
				if (item != null && item.Key == "mod_name_pool")
				{
					nameSection = item.Section;
					break;
				}
			}
			if (nameSection == null || entry.Section != nameSection)
			{
				return;
			}
			bool seenCurrent = false;
			foreach (ConfigEntry item2 in config.Entries)
			{
				if (ReferenceEquals(item2, entry))
				{
					seenCurrent = true;
					continue;
				}
				if (seenCurrent && item2.Section == nameSection)
				{
					return;
				}
			}
			if (!seenCurrent)
			{
				return;
			}
			string linkId = "modcfg:" + Const.ModId + ":reroll_names";
			TMPIconHover.CustomLinks[linkId] = () => L10n.T("settings.reroll_names.desc");
			string label = L10n.T("settings.reroll_names.label") + " <link=\"" + linkId + "\"><sprite name=\"info\" tint=1></link>";
			CustomUIWindow window = b.Handle;
			b.BeginRow(4f, TextAnchor.MiddleLeft);
			b.AddLabel(label, LabelId);
			b.AddFlexibleSpace();
			b.AddButton(L10n.T("settings.reroll_names.button"), delegate
			{
				ApplyNameSettings(window, config, nameSection);
				NameReroll.Run();
			}, ButtonId);
			b.Last?.SetFixedWidth(220f);
			b.End();
		}
		catch (Exception ex)
		{
			Log.Warn("添加重新随机名字按钮失败：" + ex.Message);
		}
	}

	private static void ApplyNameSettings(CustomUIWindow window, ModConfig config, string nameSection)
	{
		try
		{
			if (window == null || config == null || nameSection == null)
			{
				return;
			}
			foreach (ConfigEntry entry in config.Entries)
			{
				if (entry == null || entry.Section != nameSection || entry.ValueType != typeof(bool))
				{
					continue;
				}
				CustomUIElement element = window.Get(entry.Key);
				if (element == null || !element.IsAlive)
				{
					continue;
				}
				if (entry is ConfigEntry<bool> boolEntry)
				{
					boolEntry.Set(element.GetBool());
				}
			}
		}
		catch (Exception ex)
		{
			Log.Warn("应用姓名设置失败：" + ex.Message);
		}
	}
}
