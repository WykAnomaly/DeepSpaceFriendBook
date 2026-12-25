using System;

namespace DeepSpaceFriendBook;

/// <summary>立绘池查名字。原 Nightly.SpriteFor / Arrival.ConcreteSprite 的独立版本，不依赖任何事件系统。</summary>
internal static class Sprites
{
	internal static string For(string faction, bool female)
	{
		try
		{
			return faction switch
			{
				"FACTION_UPPER_LEVEL" => female ? SpriteDict.GetRandomUpperFemaleSpriteName() : SpriteDict.GetRandomUpperMaleSpriteName(),
				"FACTION_BLACK_MARKET" => female ? SpriteDict.GetRandomBMFemaleSpriteName() : SpriteDict.GetRandomBMMaleSpriteName(),
				"FACTION_REVOLUTION" => female ? SpriteDict.GetRandomRevFemaleSpriteName() : SpriteDict.GetRandomRevMaleSpriteName(),
				"FACTION_SECURITY" => female ? SpriteDict.GetRandomSecFemaleSpriteName() : SpriteDict.GetRandomSecMaleSpriteName(),
				_ => female ? SpriteDict.GetRandomLowerFemaleSpriteName() : SpriteDict.GetRandomLowerMaleSpriteName(),
			};
		}
		catch
		{
			try
			{
				return female ? SpriteDict.GetRandomLowerFemaleSpriteName() : SpriteDict.GetRandomLowerMaleSpriteName();
			}
			catch
			{
				return "default";
			}
		}
	}

	internal static string Concrete(string sprite, string faction, bool female)
	{
		if (!string.IsNullOrEmpty(sprite) && sprite != "default")
		{
			return sprite;
		}
		return For(faction, female);
	}

	private static bool Usable(string sprite)
	{
		if (string.IsNullOrEmpty(sprite) || sprite == "default")
		{
			return false;
		}
		SpriteDict instance = SpriteDict.Instance;
		return instance != null && instance.spriteDictionary != null && instance.spriteDictionary.ContainsKey(sprite);
	}

	/// <summary>修复旧存档里已失效的立绘键，并写回档案；否则 SpriteDict 每次都会随机取替身。</summary>
	internal static int RepairAll()
	{
		try
		{
			SpriteDict instance = SpriteDict.Instance;
			if (instance == null || instance.spriteDictionary == null)
			{
				return 0;
			}
			int count = 0;
			foreach (Profile profile in Registry.All)
			{
				if (profile == null || Usable(profile.spriteName))
				{
					continue;
				}
				string fallback = For(profile.faction, profile.Female);
				if (!Usable(fallback))
				{
					continue;
				}
				string old = profile.spriteName ?? "";
				profile.spriteName = fallback;
				count++;
				Log.Msg("修复失效立绘：" + profile.displayName + " " + old + " → " + fallback);
			}
			if (count > 0)
			{
				Registry.SaveMain();
			}
			return count;
		}
		catch (Exception ex)
		{
			Log.Warn("修复失效立绘失败：" + ex.Message);
			return 0;
		}
	}
}
