using System;
using System.Globalization;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace DeepSpaceFriendBook;

/// <summary>
/// 给本 Mod 的数值设置项补上当前值标签，布局仿照原版 GameOptionUIManager。
/// </summary>
[HarmonyPatch(typeof(ModConfigWindow), "BuildEntry", new Type[]
{
	typeof(CustomUIBuilder),
	typeof(ModConfig),
	typeof(ConfigEntry)
})]
internal static class PatchModConfigValueDisplay
{
	internal static void Postfix(CustomUIBuilder b, ModConfig config, ConfigEntry entry)
	{
		try
		{
			if (b == null || config == null || entry == null)
			{
				return;
			}
			if (!string.Equals(config.ModId, Const.ModId, StringComparison.Ordinal))
			{
				return;
			}
			if (!entry.HasRange || (entry.ValueType != typeof(int) && entry.ValueType != typeof(float)))
			{
				return;
			}
			CustomUIElement slider = b.Last;
			if (slider == null || slider.slider == null)
			{
				return;
			}
			float initial = Convert.ToSingle(entry.BoxedValue, CultureInfo.InvariantCulture);
			b.AddLabel(FormatValue(entry, initial), "value_" + entry.Key);
			CustomUIElement valueLabel = b.Last;
			valueLabel.SetFixedWidth(56f);
			if (valueLabel.text != null)
			{
				valueLabel.text.alignment = TextAlignmentOptions.Right;
				valueLabel.text.enableWordWrapping = false;
				valueLabel.text.overflowMode = TextOverflowModes.Overflow;
			}
			slider.SetFixedWidth(168f);
			slider.OnSlider(delegate(float value)
			{
				valueLabel.SetText(FormatValue(entry, value));
			});
		}
		catch (Exception ex)
		{
			Log.Warn("设置值标签创建失败：" + ex.Message);
		}
	}

	[HarmonyPatch(typeof(ModConfigWindow), "ResetWidgets", new Type[]
	{
		typeof(CustomUIWindow),
		typeof(ModConfig)
	})]
	internal static class ResetPostfix
	{
		internal static void Postfix(CustomUIWindow window, ModConfig config)
		{
			try
			{
				if (window == null || config == null || !string.Equals(config.ModId, Const.ModId, StringComparison.Ordinal))
				{
					return;
				}
				foreach (ConfigEntry entry in config.Entries)
				{
					if (!entry.HasRange || (entry.ValueType != typeof(int) && entry.ValueType != typeof(float)))
					{
						continue;
					}
					CustomUIElement slider = window.Get(entry.Key);
					CustomUIElement label = window.Get("value_" + entry.Key);
					if (slider != null && label != null)
					{
						label.SetText(FormatValue(entry, slider.GetFloat()));
					}
				}
			}
			catch (Exception ex)
			{
				Log.Warn("设置值标签重置失败：" + ex.Message);
			}
		}
	}

	private static string FormatValue(ConfigEntry entry, float value)
	{
		if (entry.ValueType == typeof(int))
		{
			return Mathf.RoundToInt(value).ToString(CultureInfo.InvariantCulture);
		}
		return ConfigEntry.Format(value);
	}
}