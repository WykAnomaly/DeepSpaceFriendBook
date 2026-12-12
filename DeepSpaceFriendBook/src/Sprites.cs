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
}
