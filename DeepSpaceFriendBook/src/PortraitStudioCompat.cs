using System;
using UnityEngine;
using UnityEngine.UI;

namespace DeepSpaceFriendBook;

/// <summary>
/// Portrait Studio 没有公开取图 API，且不允许反射调用它。
/// 原版立绘的替换走 UnityEngine.UI.Image.sprite 赋值的 Harmony 修复；
/// 这里用一次标准的 Image.sprite 赋值触发它的替换路径并取回结果，未启用时回退原版。
/// </summary>
internal static class PortraitStudioCompat
{
	private const string PortraitStudioModId = "PortraitStudio";

	internal static Sprite Resolve(string spriteKey, bool showClient = true)
	{
		Sprite original = null;
		try
		{
			SpriteDict dict = SpriteDict.Instance;
			if (dict == null || string.IsNullOrEmpty(spriteKey))
			{
				return null;
			}
			original = showClient ? dict.ShowClientSprite(spriteKey) : dict.GetSprite(spriteKey);
			if (original == null || !IsAvailable())
			{
				return original;
			}
			GameObject probe = new GameObject("DSFB_PortraitResolve", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
			try
			{
				Image image = probe.GetComponent<Image>();
				if (image == null)
				{
					return original;
				}
				image.raycastTarget = false;
				image.sprite = original;
				Sprite resolved = image.sprite;
				if (resolved == null)
				{
					return original;
				}
				Log.Once("portraitstudio_resolve", "立绘：已通过 Portrait Studio 的替换路径取图");
				return resolved;
			}
			finally
			{
				UnityEngine.Object.Destroy(probe);
			}
		}
		catch (Exception ex)
		{
			if (Settings.Debug)
			{
				Log.Warn("Portrait Studio 取图失败，回退原版：" + ex.Message);
			}
			return original;
		}
	}

	private static bool IsAvailable()
	{
		try
		{
			if (ModLoader.Mods == null)
			{
				return false;
			}
			foreach (LoadedMod mod in ModLoader.Mods)
			{
				if (mod == null || mod.Manifest == null)
				{
					continue;
				}
				if (!string.Equals(mod.Manifest.ID, PortraitStudioModId, StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}
				return mod.IsEnabled && string.IsNullOrEmpty(mod.LoadError);
			}
		}
		catch
		{
		}
		return false;
	}
}
