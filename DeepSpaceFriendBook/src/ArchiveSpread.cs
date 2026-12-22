using System;
using UnityEngine;

namespace DeepSpaceFriendBook;

/// <summary>档案簿的双开页背景与书籍尺寸。</summary>
internal static class ArchiveSpread
{
	private const string BackgroundKeyName = "dsfb_archive_spread";

	private const string SourceBackgroundKey = "notebook_manual";

	private static string _backgroundKey;

	private static bool _backgroundTried;

	internal static void Configure(PaperBookData data)
	{
		if (data == null)
		{
			return;
		}
		string text = EnsureBackground();
		if (!string.IsNullOrEmpty(text))
		{
			data.background = text;
		}
		data.designWidth = ArchiveSpreadLayout.SpreadWidth;
		data.designHeight = ArchiveSpreadLayout.SpreadHeight;
		data.width = ArchiveSpreadLayout.SpreadWidth * ArchiveSpreadLayout.DisplayScale;
		data.height = ArchiveSpreadLayout.SpreadHeight * ArchiveSpreadLayout.DisplayScale;
		data.border = null;
		data.chrome = PaperStarters.DefaultChrome(new Vector2(ArchiveSpreadLayout.SpreadWidth, ArchiveSpreadLayout.SpreadHeight), ArchiveSpreadLayout.DisplayScale);
	}

	private static string EnsureBackground()
	{
		if (_backgroundTried)
		{
			return _backgroundKey;
		}
		_backgroundTried = true;
		try
		{
			LoadedMod mod = ModLoader.Mods.Find((LoadedMod m) => m != null && m.Manifest != null && m.Manifest.ID == Const.ModId);
			if (mod != null && mod.PaperSprites.TryGetValue(BackgroundKeyName, out Sprite value) && value != null)
			{
				_backgroundKey = BackgroundKeyName;
				return _backgroundKey;
			}
			Sprite sprite = PaperAssets.Resolve(SourceBackgroundKey, Const.ModId, quiet: true);
			Texture2D texture = ((sprite != null && sprite.texture != null) ? Mirror(sprite) : null);
			if (texture == null)
			{
				texture = Fallback();
			}
			if (texture == null)
			{
				return null;
			}
			float pixelsPerUnit = ((sprite != null) ? sprite.pixelsPerUnit : 100f);
			Sprite result = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), pixelsPerUnit, 0u, SpriteMeshType.FullRect);
			result.name = BackgroundKeyName;
			if (mod != null)
			{
				mod.PaperSprites[BackgroundKeyName] = result;
			}
			else if (SpriteDict.Instance != null)
			{
				SpriteDict.Instance.spriteDictionary[BackgroundKeyName] = result;
			}
			else
			{
				Log.Warn("档案簿双开页背景：找不到 Mod 或 SpriteDict，无法登记");
				return null;
			}
			_backgroundKey = BackgroundKeyName;
			Log.Msg("档案簿双开页背景已生成：" + texture.width + "x" + texture.height);
			return _backgroundKey;
		}
		catch (Exception ex)
		{
			Log.Warn("生成档案簿双开页背景失败：" + ex.Message);
			return null;
		}
	}

	private static Texture2D Mirror(Sprite source)
	{
		Texture2D texture = source.texture;
		Rect textureRect = source.textureRect;
		int sx = Mathf.Clamp(Mathf.RoundToInt(textureRect.x), 0, Mathf.Max(0, texture.width - 1));
		int sy = Mathf.Clamp(Mathf.RoundToInt(textureRect.y), 0, Mathf.Max(0, texture.height - 1));
		int sw = Mathf.Clamp(Mathf.RoundToInt(textureRect.width), 1, Mathf.Max(1, texture.width - sx));
		int sh = Mathf.Clamp(Mathf.RoundToInt(textureRect.height), 1, Mathf.Max(1, texture.height - sy));
		Color[] pixels = ReadPixels(texture);
		if (pixels == null || pixels.Length < texture.width * texture.height)
		{
			return null;
		}
		int num = sw * 2;
		Color[] array = new Color[num * sh];
		for (int i = 0; i < sh; i++)
		{
			int num2 = (sy + i) * texture.width + sx;
			int num3 = i * num;
			for (int j = 0; j < sw; j++)
			{
				Color color = pixels[num2 + j];
				array[num3 + (sw - 1 - j)] = color;
				array[num3 + sw + j] = color;
			}
		}
		Texture2D texture2D = new Texture2D(num, sh, TextureFormat.RGBA32, mipChain: false);
		texture2D.filterMode = FilterMode.Bilinear;
		texture2D.wrapMode = TextureWrapMode.Clamp;
		texture2D.SetPixels(array);
		texture2D.Apply(updateMipmaps: false, makeNoLongerReadable: false);
		return texture2D;
	}

	private static Texture2D Fallback()
	{
		int num = (int)ArchiveSpreadLayout.SpreadWidth;
		int num2 = (int)ArchiveSpreadLayout.SpreadHeight;
		Color color = new Color32(196, 196, 176, byte.MaxValue);
		Color color2 = new Color32(41, 34, 52, byte.MaxValue);
		Color[] array = new Color[num * num2];
		for (int i = 0; i < num2; i++)
		{
			for (int j = 0; j < num; j++)
			{
				bool flag = j == num / 2 - 1 || j == num / 2 || j == 0 || j == num - 1 || i == 0 || i == num2 - 1;
				array[i * num + j] = (flag ? color2 : color);
			}
		}
		Texture2D texture2D = new Texture2D(num, num2, TextureFormat.RGBA32, mipChain: false);
		texture2D.SetPixels(array);
		texture2D.Apply(updateMipmaps: false, makeNoLongerReadable: false);
		return texture2D;
	}

	private static Color[] ReadPixels(Texture2D texture)
	{
		if (texture.isReadable)
		{
			return texture.GetPixels();
		}
		RenderTexture previous = RenderTexture.active;
		RenderTexture temporary = RenderTexture.GetTemporary(texture.width, texture.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
		Color[] result = null;
		try
		{
			Graphics.Blit(texture, temporary);
			RenderTexture.active = temporary;
			Texture2D texture2D = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, mipChain: false);
			texture2D.ReadPixels(new Rect(0f, 0f, texture.width, texture.height), 0, 0);
			texture2D.Apply(updateMipmaps: false, makeNoLongerReadable: false);
			result = texture2D.GetPixels();
			UnityEngine.Object.Destroy(texture2D);
		}
		finally
		{
			RenderTexture.active = previous;
			RenderTexture.ReleaseTemporary(temporary);
		}
		return result;
	}
}
