using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeepSpaceFriendBook;

/// <summary>
/// 只查找立绘不透明区域的顶部，不裁剪贴图。
/// 原版立绘贴图不可读时，先 GPU 拷贝到临时 RenderTexture 再读 alpha。
/// </summary>
internal static class PortraitAlpha
{
	private const float FallbackTopFraction = 0.25f;

	private static readonly Dictionary<int, float> TopFractions = new Dictionary<int, float>();

	private static readonly Dictionary<int, bool> FallbackFlags = new Dictionary<int, bool>();

	private struct OpaqueVerticalRange
	{
		internal float Top;

		internal float Bottom;

		internal bool Valid;
	}

	private static readonly Dictionary<int, OpaqueVerticalRange> OpaqueRanges = new Dictionary<int, OpaqueVerticalRange>();

	internal static bool TryGetOpaqueRange(Sprite sprite, out float topFraction, out float bottomFraction)
	{
		topFraction = 0f;
		bottomFraction = 0f;
		if (sprite == null)
		{
			return false;
		}
		int id = sprite.GetInstanceID();
		if (OpaqueRanges.TryGetValue(id, out OpaqueVerticalRange cached))
		{
			if (!cached.Valid)
			{
				return false;
			}
			topFraction = cached.Top;
			bottomFraction = cached.Bottom;
			return true;
		}
		float top = 0f;
		float bottom = 0f;
		bool valid = false;
		try
		{
			valid = MeasureOpaqueRange(sprite, out top, out bottom);
		}
		catch (Exception ex)
		{
			Log.Warn("读取立绘不透明区域失败，改用完整立绘高度：" + ex.Message);
		}
		OpaqueRanges[id] = new OpaqueVerticalRange
		{
			Top = top,
			Bottom = bottom,
			Valid = valid
		};
		if (!valid)
		{
			return false;
		}
		topFraction = top;
		bottomFraction = bottom;
		return true;
	}

	private static bool MeasureOpaqueRange(Sprite sprite, out float topFraction, out float bottomFraction)
	{
		topFraction = 0f;
		bottomFraction = 0f;
		Texture2D texture = sprite.texture;
		if (texture == null)
		{
			return false;
		}
		Rect trimRect = sprite.textureRect;
		Rect fullRect = sprite.rect;
		if (fullRect.width < trimRect.width || fullRect.height < trimRect.height)
		{
			fullRect = trimRect;
		}
		int width = texture.width;
		int height = texture.height;
		int xMin = Mathf.Clamp(Mathf.RoundToInt(trimRect.x), 0, width - 1);
		int xMax = Mathf.Clamp(Mathf.RoundToInt(trimRect.x + trimRect.width), xMin + 1, width);
		int yMin = Mathf.Clamp(Mathf.RoundToInt(trimRect.y), 0, height - 1);
		int yMax = Mathf.Clamp(Mathf.RoundToInt(trimRect.y + trimRect.height), yMin + 1, height);
		Color32[] pixels;
		if (texture.isReadable)
		{
			pixels = texture.GetPixels32();
		}
		else
		{
			pixels = ReadViaRenderTexture(texture, width, height);
		}
		if (pixels == null || pixels.Length < width * height)
		{
			return false;
		}
		int trimHeight = yMax - yMin;
		int topRows = TransparentRows(pixels, width, xMin, xMax, yMin, yMax, fromTop: true);
		int bottomRows = TransparentRows(pixels, width, xMin, xMax, yMin, yMax, fromTop: false);
		if (topRows >= trimHeight || bottomRows >= trimHeight)
		{
			return false;
		}
		int fullHeight = Mathf.Max(1, Mathf.RoundToInt(fullRect.height));
		int fullTop = Mathf.RoundToInt(fullRect.y + fullRect.height) - 1;
		int fullBottom = Mathf.RoundToInt(fullRect.y);
		int contentTop = yMax - 1 - topRows;
		int contentBottom = yMin + bottomRows;
		float top = Mathf.Clamp((float)(fullTop - contentTop) / (float)fullHeight, 0f, 1f);
		float bottom = Mathf.Clamp((float)(contentBottom - fullBottom) / (float)fullHeight, 0f, 1f);
		if (top + bottom >= 0.98f)
		{
			return false;
		}
		topFraction = top;
		bottomFraction = bottom;
		return true;
	}

	internal static float TopFraction(Sprite sprite, out bool fallback)
	{
		fallback = true;
		if (sprite == null)
		{
			return FallbackTopFraction;
		}
		int id = sprite.GetInstanceID();
		if (TopFractions.TryGetValue(id, out var fraction))
		{
			FallbackFlags.TryGetValue(id, out fallback);
			return fraction;
		}
		float result = FallbackTopFraction;
		bool measured = false;
		try
		{
			result = Measure(sprite, out measured);
		}
		catch (Exception ex)
		{
			Log.Warn("读取立绘透明顶部失败，使用估算值：" + ex.Message);
		}
		fallback = !measured;
		TopFractions[id] = result;
		FallbackFlags[id] = fallback;
		return result;
	}

	private static float Measure(Sprite sprite, out bool measured)
	{
		measured = false;
		Texture2D texture = sprite.texture;
		if (texture == null)
		{
			return FallbackTopFraction;
		}
		Rect trimRect = sprite.textureRect;
		Rect fullRect = sprite.rect;
		if (fullRect.width < trimRect.width || fullRect.height < trimRect.height)
		{
			fullRect = trimRect;
		}
		int width = texture.width;
		int height = texture.height;
		int xMin = Mathf.Clamp(Mathf.RoundToInt(trimRect.x), 0, width - 1);
		int xMax = Mathf.Clamp(Mathf.RoundToInt(trimRect.x + trimRect.width), xMin + 1, width);
		int yMin = Mathf.Clamp(Mathf.RoundToInt(trimRect.y), 0, height - 1);
		int yMax = Mathf.Clamp(Mathf.RoundToInt(trimRect.y + trimRect.height), yMin + 1, height);
		Color32[] pixels;
		if (texture.isReadable)
		{
			pixels = texture.GetPixels32();
		}
		else
		{
			pixels = ReadViaRenderTexture(texture, width, height);
		}
		if (pixels == null || pixels.Length < width * height)
		{
			return FallbackTopFraction;
		}
		int trimHeight = yMax - yMin;
		int topRows = TransparentRows(pixels, width, xMin, xMax, yMin, yMax, fromTop: true);
		int bottomRows = TransparentRows(pixels, width, xMin, xMax, yMin, yMax, fromTop: false);
		if (topRows >= trimHeight || bottomRows >= trimHeight)
		{
			return FallbackTopFraction;
		}
		int fullHeight = Mathf.Max(1, Mathf.RoundToInt(fullRect.height));
		int fullTop = Mathf.RoundToInt(fullRect.y + fullRect.height) - 1;
		int fullBottom = Mathf.RoundToInt(fullRect.y);
		int contentTop = yMax - 1 - topRows;
		int contentBottom = yMin + bottomRows;
		float top = Mathf.Clamp((float)(fullTop - contentTop) / (float)fullHeight, 0f, 1f);
		float bottom = Mathf.Clamp((float)(contentBottom - fullBottom) / (float)fullHeight, 0f, 1f);
		float fraction = Mathf.Max(top, bottom);
		bool valid = fraction > 0.001f && fraction < 0.8f;
		Log.Msg(string.Format("[HomePortraitAlpha] sprite={0} tex={1}x{2} readable={3} trim=({4},{5},{6},{7}) full=({8},{9},{10},{11}) top={12:F4} bottom={13:F4} result={14:F4} fallback={15}", sprite.name, width, height, texture.isReadable, xMin, yMin, xMax - xMin, yMax - yMin, Mathf.RoundToInt(fullRect.x), Mathf.RoundToInt(fullRect.y), Mathf.RoundToInt(fullRect.width), Mathf.RoundToInt(fullRect.height), top, bottom, fraction, !valid));
		measured = valid;
		return valid ? fraction : FallbackTopFraction;
	}

	private static int TransparentRows(Color32[] pixels, int width, int xMin, int xMax, int yMin, int yMax, bool fromTop)
	{
		int count = yMax - yMin;
		for (int i = 0; i < count; i++)
		{
			int y = fromTop ? (yMax - 1 - i) : (yMin + i);
			int row = y * width;
			for (int x = xMin; x < xMax; x++)
			{
				if (pixels[row + x].a > 0)
				{
					return i;
				}
			}
		}
		return count;
	}

	private static Color32[] ReadViaRenderTexture(Texture2D texture, int width, int height)
	{
		RenderTexture renderTexture = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
		RenderTexture previous = RenderTexture.active;
		try
		{
			Graphics.Blit(texture, renderTexture);
			RenderTexture.active = renderTexture;
			Texture2D copy = new Texture2D(width, height, TextureFormat.RGBA32, mipChain: false, linear: true);
			try
			{
				copy.ReadPixels(new Rect(0f, 0f, width, height), 0, 0, recalculateMipMaps: false);
				copy.Apply(updateMipmaps: false, makeNoLongerReadable: false);
				return copy.GetPixels32();
			}
			finally
			{
				UnityEngine.Object.Destroy(copy);
			}
		}
		finally
		{
			RenderTexture.active = previous;
			RenderTexture.ReleaseTemporary(renderTexture);
		}
	}
}
