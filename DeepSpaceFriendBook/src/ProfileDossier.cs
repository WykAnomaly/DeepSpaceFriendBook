using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DeepSpaceFriendBook;

/// <summary>档案簿中的顾客证件页，使用与档案簿相同的 PaperUI 实现。</summary>
internal static class ProfileDossier
{
	private const string WindowPrefix = "dsfb_dossier_";
	private const float Width = 1000f;
	private const float Height = 630f;
	private const float DefaultWidth = 1000f;
	private const float DefaultHeight = 630f;

	private sealed class PortraitCacheEntry
	{
		internal Sprite Source;

		internal string Key;
	}

	private sealed class FramePortraitCacheEntry
	{
		internal Sprite Source;

		internal Sprite Sprite;
	}

	private static readonly Dictionary<string, PaperUI> OpenWindows = new Dictionary<string, PaperUI>(StringComparer.Ordinal);
	private static readonly Dictionary<string, PortraitCacheEntry> PortraitKeys = new Dictionary<string, PortraitCacheEntry>(StringComparer.Ordinal);
	private static readonly Dictionary<string, FramePortraitCacheEntry> FramePortraitCache = new Dictionary<string, FramePortraitCacheEntry>(StringComparer.Ordinal);
	private static string _watermarkKey;
	private static bool _watermarkTried;
	private static Sprite _frameSprite;
	private static string _stampKey;
	private static bool _stampTried;

	private static readonly string[] Page1Ids =
	{
		"dossier_p1_name",
		"dossier_p1_gender",
		"dossier_p1_faction",
		"dossier_p1_job",
		"dossier_p1_phone",
		"dossier_call"
	};

	private static readonly string[] Page2Ids =
	{
		"dossier_p2_side",
		"dossier_p2_experience",
		"dossier_p2_met",
		"dossier_p2_visits",
		"dossier_p2_song",
		"dossier_p2_trades",
		"dossier_p2_favor",
		"dossier_p2_grace",
		"dossier_p2_friend"
	};

	private static readonly string[] Page3Ids =
	{
		"dossier_p3_title",
		"dossier_p3_job",
		"dossier_p3_side",
		"dossier_p3_exp",
		"dossier_p3_job_detail",
		"dossier_p3_side_detail",
		"dossier_p3_exp_detail",
		"dossier_p3_salon_points"
	};

	internal static void Open(string profileId, int initialPage = 1)
	{
		try
		{
			if (string.IsNullOrEmpty(profileId))
			{
				return;
			}
			Profile profile = Registry.Get(profileId);
			if (profile == null)
			{
				return;
			}
			// 打开档案卡同步副业/经历槽，并给尚未解锁的第 1 槽补抽；第 1 槽已有词条时不会改动。
			NightTraits.Sync(profile);
			NightTraits.TryUnlockJobTrait(profile);
			string windowId = WindowPrefix + profile.id;
			if (OpenWindows.TryGetValue(windowId, out PaperUI existing) && existing != null && existing.IsAlive)
			{
				existing.Close();
			}
			PaperUI ui = PaperUI.Create(windowId, GetFrameKey(), DefaultWidth, DefaultHeight, Const.ModId);
			if (ui == null)
			{
				return;
			}
			ui.Data.designWidth = Width;
			ui.Data.designHeight = Height;
			ui.SetChrome(close: false, zoom: false, flip: false, pageIndicator: false);
			ui.AddPage("Dossier");
			AddWatermark(ui);
			AddStamp(ui);

			// 日历窗口的黄色内区大约从边框内缩 60px；内容整体向中心收。
			ui.AddText(0f, 90f, Width, 50f, L10n.T("ui.dossier.title"), "stamp", "dossier_title", "center", 49.5f);
			ui.AddText(0f, 90f, Width, 50f, L10n.T("ui.dossier.id_card_title"), "stamp", "dossier_title_first", "center", 45f);

			string portraitKey = PortraitKey(profile);
			if (!string.IsNullOrEmpty(portraitKey))
			{
				ui.AddImage(157f, 147f, 240f, 336f, portraitKey, "fit", "dossier_portrait");
			}

			Field(ui, "dossier_p1_name", 420f, 225f, 550f, "ui.dossier.name", profile.displayName, "handwritten", 32f);
			Field(ui, "dossier_p1_gender", 420f, 270f, 550f, "ui.dossier.gender", profile.female ? L10n.T("ui.dossier.female") : L10n.T("ui.dossier.male"), "handwritten", 32f);
			Field(ui, "dossier_p1_faction", 420f, 315f, 550f, "ui.dossier.faction", Names.FactionDisplayName(profile.faction), "handwritten", 32f);
			Field(ui, "dossier_p1_job", 420f, 360f, 550f, "ui.dossier.job", Jobs.Name(profile.jobId), "handwritten", 32f);
			Field(ui, "dossier_p1_phone", 420f, 405f, 550f, "ui.dossier.phone", profile.phoneNumber > 0 ? profile.phoneNumber.ToString() : Unknown(), "handwritten", 32f);

			if (profile.phoneNumber > 0)
			{
				ui.AddButton(772f, 460f, 90f, 30f, L10n.T("ui.dossier.call_short"), delegate
				{
					Call(profile, ui);
				}, "dossier_call");
			}

			float y = 235f;
			float row = 40f;
			Field(ui, "dossier_p2_side", 420f, y, 250f, "ui.dossier.side", profile.sideRevealed ? Traits.NameOf(profile.sideJobId) : Unknown(), "body", 20f);
			Field(ui, "dossier_p2_experience", 420f, y + row, 250f, "ui.dossier.experience", profile.expRevealed ? Traits.NameOf(profile.experienceId) : Unknown(), "body", 20f);
			Field(ui, "dossier_p2_met", 420f, y + row * 2f, 250f, "ui.dossier.met", profile.metDay > 0 ? L10n.F("ui.dossier.day", profile.metDay) : Unknown(), "body", 20f);
			Field(ui, "dossier_p2_visits", 420f, y + row * 3f, 250f, "ui.dossier.visits", profile.visits.ToString(), "body", 20f);
			if (profile.favoriteSongKnown && !string.IsNullOrEmpty(profile.favoriteSongId))
			{
				Field(ui, "dossier_p2_song", 420f, y + row * 4f, 550f, "ui.dossier.song", SongCatalog.DisplayName(profile.favoriteSongId), "body", 20f);
			}

			Field(ui, "dossier_p2_trades", 690f, y, 280f, "ui.dossier.trades", profile.trades.ToString(), "body", 20f);
			Field(ui, "dossier_p2_favor", 690f, y + row, 280f, "ui.dossier.favor", Favor.Format(profile.favor), "body", 20f);
			Field(ui, "dossier_p2_grace", 690f, y + row * 2f, 280f, "ui.dossier.grace", profile.gracePoints.ToString(), "body", 20f);
			Field(ui, "dossier_p2_friend", 690f, y + row * 3f, 280f, "ui.dossier.friend", profile.friend ? L10n.T("ui.dossier.yes") : Unknown(), "body", 20f);

			bool hasNightPage = NightTraits.HasAny(profile);
			if (hasNightPage)
			{
				ui.AddText(420f, 205f, 550f, 24f, L10n.T("ui.dossier.night_traits"), "caption", "dossier_p3_title", "left", 22f);
				AddNightTraitField(ui, profile, NightTraitSource.Job, "dossier_p3_job", 235f, "ui.dossier.night_job", NightTraits.DisplayLine(profile, NightTraitSource.Job));
				AddNightTraitField(ui, profile, NightTraitSource.SideJob, "dossier_p3_side", 280f, "ui.dossier.night_side", NightTraits.DisplayLine(profile, NightTraitSource.SideJob));
				AddNightTraitField(ui, profile, NightTraitSource.Experience, "dossier_p3_exp", 325f, "ui.dossier.night_exp", NightTraits.DisplayLine(profile, NightTraitSource.Experience));
				ui.AddText(420f, 372f, 550f, 24f, L10n.F("ui.dossier.salon_points", profile.salonTraitPoints), "body", "dossier_p3_salon_points", "left", 20f);
			}

			int page = Mathf.Clamp(initialPage, 1, hasNightPage ? 3 : 2);
			ui.AddButton(Width - 200f, Height - 120f, 45f, 34f, "›", delegate
			{
				page = Mathf.Min(hasNightPage ? 3 : 2, page + 1);
				ShowPage(ui, page, hasNightPage);
			}, "dossier_next");
			ui.AddButton(Width - 255f, Height - 120f, 45f, 34f, "‹", delegate
			{
				page = Mathf.Max(1, page - 1);
				ShowPage(ui, page, hasNightPage);
			}, "dossier_prev");

			ui.AddText(0f, 510f, Width, 18f, L10n.T("ui.dossier.issuer_cn"), "stamp", "dossier_issuer_cn", "center", 19.5f);
			ui.AddText(0f, 532f, Width, 15f, L10n.T("ui.dossier.issuer_en"), "caption", "dossier_issuer_en", "center", 13.5f);

			bool expanded = false;
			ui.AddButton(Width - 80f, 10f, 28f, 28f, "+", delegate
			{
				expanded = !expanded;
				ui.Data.width = expanded ? Width : DefaultWidth;
				ui.Data.height = expanded ? Height : DefaultHeight;
				ui.Data.posX = 0f;
				ui.Data.posY = 0f;
				ui.Rebuild();
				ShowPage(ui, page, hasNightPage);
			}, "dossier_resize");
			ui.AddButton(Width - 40f, 10f, 28f, 28f, "×", delegate
			{
				ui.Close();
			}, "dossier_close");

			ui.Closed += delegate
			{
				OpenWindows.Remove(windowId);
			};
			OpenWindows[windowId] = ui;
			ui.Show();
			ShowPage(ui, page, hasNightPage);
		}
		catch (Exception ex)
		{
			Log.Warn("打开顾客档案失败：" + ex.Message);
		}
	}

	private static void AddWatermark(PaperUI ui)
	{
		string key = WatermarkKey();
		if (string.IsNullOrEmpty(key))
		{
			return;
		}
		Sprite source = FindLogoSprite();
		if (source == null)
		{
			return;
		}
		float maxWidth = Width * 0.5f;
		float maxHeight = Height * 0.5f;
		float scale = Mathf.Min(maxWidth / source.rect.width, maxHeight / source.rect.height);
		float watermarkWidth = source.rect.width * scale;
		float watermarkHeight = source.rect.height * scale;
		float x = (Width - watermarkWidth) * 0.5f;
		float y = (Height - watermarkHeight) * 0.5f;
		ui.AddImage(x, y, watermarkWidth, watermarkHeight, key, "stretch", "dossier_watermark");
	}

	private static Sprite FindLogoSprite()
	{
		try
		{
			if (RepublicLogoUIManager.Instance != null && RepublicLogoUIManager.Instance.image != null)
			{
				Sprite sprite = RepublicLogoUIManager.Instance.image.sprite;
				if (sprite != null)
				{
					return sprite;
				}
			}
		}
		catch
		{
		}
		try
		{
			if (CustomUIManager.Instance != null)
			{
				Sprite sprite = CustomUIManager.Instance.GetSprite("logo_checker", true);
				if (sprite != null)
				{
					return sprite;
				}
			}
		}
		catch
		{
		}
		try
		{
			if (SpriteDict.Instance != null && SpriteDict.Instance.spriteDictionary != null)
			{
				Sprite sprite;
				if (SpriteDict.Instance.spriteDictionary.TryGetValue("logo_checker", out sprite))
				{
					return sprite;
				}
			}
		}
		catch
		{
		}
		return null;
	}

	private static string WatermarkKey()
	{
		if (_watermarkTried)
		{
			return _watermarkKey;
		}
		_watermarkTried = true;
		try
		{
			Sprite source = FindLogoSprite();
			if (source == null || source.texture == null)
			{
				return _watermarkKey;
			}
			Texture2D texture = source.texture;
			Rect rect = source.textureRect;
			int sx = Mathf.Clamp(Mathf.RoundToInt(rect.x), 0, texture.width - 1);
			int sy = Mathf.Clamp(Mathf.RoundToInt(rect.y), 0, texture.height - 1);
			int sw = Mathf.Clamp(Mathf.RoundToInt(rect.width), 1, texture.width - sx);
			int sh = Mathf.Clamp(Mathf.RoundToInt(rect.height), 1, texture.height - sy);
			Color[] pixels = ReadPixels(texture);
			if (pixels == null || pixels.Length < texture.width * texture.height)
			{
				return _watermarkKey;
			}
			// 找到区域内最常见的非透明颜色，作为深色背景色。
			Dictionary<Color32, int> counts = new Dictionary<Color32, int>();
			Color32 background = default(Color32);
			int best = 0;
			for (int y = 0; y < sh; y++)
			{
				for (int x = 0; x < sw; x++)
				{
					Color c = pixels[(sy + y) * texture.width + sx + x];
					if (c.a <= 0.1f)
					{
						continue;
					}
					Color32 key = c;
					int count;
					counts.TryGetValue(key, out count);
					count++;
					counts[key] = count;
					if (count > best)
					{
						best = count;
						background = key;
					}
				}
			}
			Color[] output = new Color[sw * sh];
			for (int y = 0; y < sh; y++)
			{
				for (int x = 0; x < sw; x++)
				{
					Color c = pixels[(sy + y) * texture.width + sx + x];
					bool isBackground = Mathf.Abs(c.r - background.r / 255f) < 0.03f &&
						Mathf.Abs(c.g - background.g / 255f) < 0.03f &&
						Mathf.Abs(c.b - background.b / 255f) < 0.03f;
					output[y * sw + x] = isBackground ? new Color(c.r, c.g, c.b, 0f) : new Color(c.r, c.g, c.b, c.a * 0.1f);
				}
			}
			Texture2D watermarkTexture = new Texture2D(sw, sh, TextureFormat.RGBA32, false);
			watermarkTexture.SetPixels(output);
			watermarkTexture.Apply(false, false);
			Sprite result = Sprite.Create(watermarkTexture, new Rect(0f, 0f, sw, sh), new Vector2(0.5f, 0.5f), source.pixelsPerUnit, 0u, SpriteMeshType.FullRect);
			result.name = "dossier_logo_watermark";
			LoadedMod mod = ModLoader.Mods.Find((LoadedMod m) => m != null && m.Manifest != null && m.Manifest.ID == Const.ModId);
			if (mod == null)
			{
				return _watermarkKey;
			}
			_watermarkKey = "dossier_logo_watermark";
			mod.PaperSprites[_watermarkKey] = result;
			Log.Msg("档案底纹：logo_checker " + sw + "x" + sh + "，背景色 " + background + "，透明度 10%");
		}
		catch (Exception ex)
		{
			Log.Warn("生成档案底纹失败：" + ex.Message);
		}
		return _watermarkKey;
	}

	private static void AddStamp(PaperUI ui)
	{
		string key = StampKey();
		if (string.IsNullOrEmpty(key))
		{
			return;
		}
		// 120×64 的印章放大为 240×128；在当前基础上再向左 120px、向上 60px。
		float x = Width - 60f - 120f - 60f - 120f + 10f;
		float y = Height - 60f - 64f - 60f - 60f + 10f;
		ui.AddImage(x, y, 240f, 128f, key, "stretch", "dossier_stamp_watermark");
	}

	private static string StampKey()
	{
		if (_stampTried)
		{
			return _stampKey;
		}
		_stampTried = true;
		try
		{
			Sprite source = FindSprite("guide_logo");
			if (source == null || source.texture == null)
			{
				Log.Warn("档案右下印章：找不到 guide_logo Sprite");
				return _stampKey;
			}
			Texture2D texture = source.texture;
			Rect rect = source.textureRect;
			int cropW = 120;
			int cropH = 64;
			int sx = Mathf.Clamp(Mathf.RoundToInt(rect.x + rect.width - cropW), 0, Mathf.Max(0, texture.width - 1));
			int sy = Mathf.Clamp(Mathf.RoundToInt(rect.y), 0, Mathf.Max(0, texture.height - 1));
			int sw = Mathf.Clamp(cropW, 1, texture.width - sx);
			int sh = Mathf.Clamp(cropH, 1, texture.height - sy);
			Color[] pixels = ReadPixels(texture);
			if (pixels == null || pixels.Length < texture.width * texture.height)
			{
				return _stampKey;
			}
			Color[] output = new Color[sw * sh];
			for (int y = 0; y < sh; y++)
			{
				for (int x = 0; x < sw; x++)
				{
					Color c = pixels[(sy + y) * texture.width + sx + x];
					output[y * sw + x] = new Color(c.r, c.g, c.b, c.a * 0.6f);
				}
			}
			Texture2D stampTexture = new Texture2D(sw, sh, TextureFormat.RGBA32, false);
			stampTexture.SetPixels(output);
			stampTexture.Apply(false, false);
			Sprite result = Sprite.Create(stampTexture, new Rect(0f, 0f, sw, sh), new Vector2(0.5f, 0.5f), source.pixelsPerUnit, 0u, SpriteMeshType.FullRect);
			result.name = "dossier_stamp_watermark";
			LoadedMod mod = ModLoader.Mods.Find((LoadedMod m) => m != null && m.Manifest != null && m.Manifest.ID == Const.ModId);
			if (mod == null)
			{
				return _stampKey;
			}
			_stampKey = "dossier_stamp_watermark";
			mod.PaperSprites[_stampKey] = result;
			Log.Msg("档案右下印章底纹：guide_logo 裁切 " + sw + "x" + sh + "，透明度 60%");
		}
		catch (Exception ex)
		{
			Log.Warn("生成档案右下印章失败：" + ex.Message);
		}
		return _stampKey;
	}

	private static Sprite FindSprite(string key)
	{
		try
		{
			if (CustomUIManager.Instance != null)
			{
				Sprite sprite = CustomUIManager.Instance.GetSprite(key, true);
				if (sprite != null)
				{
					return sprite;
				}
			}
		}
		catch
		{
		}
		try
		{
			PaperAssetCatalog.Entry entry = PaperAssets.FindInCatalog(key);
			if (entry != null)
			{
				return entry.sprite;
			}
		}
		catch
		{
		}
		try
		{
			// guide_logo 是场景内指南页使用的 Sprite，不在 PaperAssets 目录里。
			foreach (Sprite sprite in Resources.FindObjectsOfTypeAll<Sprite>())
			{
				if (sprite != null && sprite.name == key)
				{
					return sprite;
				}
			}
		}
		catch
		{
		}
		return null;
	}

	private static void Field(PaperUI ui, string id, float x, float y, float width, string labelKey, string value, string style, float fontSize)
	{
		if (string.IsNullOrEmpty(value))
		{
			value = Unknown();
		}
		ui.AddText(x, y, width, 24f, L10n.F("ui.dossier.field", L10n.T(labelKey), value), style, id, "left", fontSize);
	}

	private static void AddNightTraitField(PaperUI ui, Profile profile, NightTraitSource source, string id, float y, string labelKey, string value)
	{
		bool hasTrait = !string.IsNullOrEmpty(value);
		if (!hasTrait)
		{
			value = "—";
		}
		string display = L10n.F("ui.dossier.night_trait_field", L10n.T(labelKey), value);
		ui.AddText(420f, y, 480f, 24f, display, "body", id, "left", 22f);
		if (hasTrait)
		{
			// 按实际文本宽度放详情按钮，再固定向右留 16px；不再固定在最右侧。
			float textWidth = MeasureTextWidth(ui, id, display, 22f);
			float buttonX = Mathf.Clamp(420f + textWidth + 16f, 420f, 885f);
			ui.AddButton(buttonX, y, 55f, 24f, L10n.T("ui.dossier.trait_detail_button"), delegate
			{
				OpenTraitDetail(profile, source);
			}, id + "_detail");
		}
	}

	private static float MeasureTextWidth(PaperUI ui, string id, string text, float fontSize)
	{
		try
		{
			CustomUIElement element = ui.Get(id);
			TextMeshProUGUI label = element != null ? element.text : null;
			if (label != null)
			{
				label.ForceMeshUpdate();
				float width = label.GetPreferredValues(text).x;
				if (width > 0f)
				{
					return width;
				}
			}
		}
		catch
		{
		}
		// 测量失败时按“中文约 1 字宽、英文约半字宽”的保守估算。
		float estimate = 0f;
		foreach (char c in text)
		{
			estimate += c < 128 ? fontSize * 0.55f : fontSize;
		}
		return estimate;
	}

	private static void OpenTraitDetail(Profile profile, NightTraitSource source)
	{
		try
		{
			NightTraits.GetSlot(profile, source, out string id, out int level, out int exp, out _);
			NightTraitDef def = NightTraits.GetDef(id);
			if (def == null || CustomUIManager.Instance == null)
			{
				return;
			}
			string traitName = L10n.T(def.NameKey);
			CustomUIBuilder builder = CustomUIManager.Instance.CreateWindow("dsfb_night_trait_detail", traitName, "meta").SetCloseOnEscape();
			builder.AddHeader(L10n.F("ui.dossier.trait_detail_header", traitName, level, exp, NightTraits.RequiredForDisplay(level)));
			builder.AddLabel(NightTraits.DescriptionOf(profile, source));
			if (string.Equals(id, TradeTraits.ImmunityId, StringComparison.Ordinal))
			{
				builder.AddLabel(L10n.F("ui.dossier.immunity_remaining", TraitDaily.ImmunityRemaining(NightTraits.TotalLevel(id))));
			}
			builder.AddLabel(L10n.F("salon.trait.points", profile.salonTraitPoints));
			builder.AddLabel(L10n.F("salon.trait.available", SalonSystem.TraitRerollTokens, SalonSystem.TraitChoiceTokens));
			if (profile.salonTraitPoints > 0 && level < 3)
			{
				builder.AddButton(L10n.T("salon.trait.spend_point"), delegate
				{
					SalonUI.Confirm("dsfb_salon_confirm_trait", L10n.T("salon.confirm.generic_title"), L10n.F("salon.trait.confirm_point", traitName), L10n.T("ui.0b47b71bf895"), L10n.T("ui.20053d1c8e1b"), delegate
					{
						if (SalonSystem.TrySpendTraitPoint(profile, source))
						{
							RefreshSalonTraitPage(profile);
							OpenTraitDetail(profile, source);
						}
						else
						{
							SalonUI.Notify(L10n.T("salon.trait.no_points"));
						}
					});
				});
			}
			if (SalonSystem.TraitRerollTokens > 0)
			{
				builder.AddButton(L10n.T("salon.trait.reroll"), delegate
				{
					try
					{
						if (NightTraits.SalonCandidates(profile, source).Count == 0)
						{
							SalonUI.Notify(L10n.T("salon.trait.no_candidates"));
							return;
						}
						SalonUI.Confirm("dsfb_salon_confirm_trait", L10n.T("salon.confirm.generic_title"), L10n.F("salon.trait.confirm_reroll", traitName), L10n.T("ui.0b47b71bf895"), L10n.T("ui.20053d1c8e1b"), delegate
						{
							if (SalonSystem.TryRerollTrait(profile, source))
							{
								Open(profile.id, 3);
								OpenTraitDetail(profile, source);
							}
							else
							{
								SalonUI.Notify(L10n.T("salon.trait.no_candidates"));
							}
						});
					}
					catch (Exception ex)
					{
						Log.Warn("准备重掷特质失败：" + ex.Message);
					}
				});
			}
			if (SalonSystem.TraitChoiceTokens > 0)
			{
				builder.AddButton(L10n.T("salon.trait.choose"), delegate
				{
					OpenTraitChoice(profile, source);
				});
			}
			builder.Show();
		}
		catch (Exception ex)
		{
			Log.Warn("打开特质详情失败：" + ex.Message);
		}
	}

	private static void RefreshSalonTraitPage(Profile profile)
	{
		try
		{
			string windowId = WindowPrefix + profile.id;
			if (!OpenWindows.TryGetValue(windowId, out PaperUI ui) || ui == null || !ui.IsAlive)
			{
				return;
			}
			SetTraitPageLine(ui, profile, NightTraitSource.Job, "dossier_p3_job", "ui.dossier.night_job");
			SetTraitPageLine(ui, profile, NightTraitSource.SideJob, "dossier_p3_side", "ui.dossier.night_side");
			SetTraitPageLine(ui, profile, NightTraitSource.Experience, "dossier_p3_exp", "ui.dossier.night_exp");
			if (ui.Has("dossier_p3_salon_points"))
			{
				ui.SetText("dossier_p3_salon_points", L10n.F("ui.dossier.salon_points", profile.salonTraitPoints));
			}
		}
		catch (Exception ex)
		{
			Log.Warn("刷新档案特质显示失败：" + ex.Message);
		}
	}

	private static void SetTraitPageLine(PaperUI ui, Profile profile, NightTraitSource source, string id, string labelKey)
	{
		if (ui == null || !ui.Has(id))
		{
			return;
		}
		string value = NightTraits.DisplayLine(profile, source);
		if (string.IsNullOrEmpty(value))
		{
			value = "—";
		}
		ui.SetText(id, L10n.F("ui.dossier.night_trait_field", L10n.T(labelKey), value));
	}

	private static void OpenTraitChoice(Profile profile, NightTraitSource source)
	{
		try
		{
			NightTraits.GetSlot(profile, source, out string currentId, out int level, out int exp, out _);
			NightTraitDef current = NightTraits.GetDef(currentId);
			List<NightTraitDef> candidates = NightTraits.SalonCandidates(profile, source);
			if (current == null || candidates.Count == 0 || CustomUIManager.Instance == null)
			{
				SalonUI.Notify(L10n.T("salon.trait.no_candidates"));
				return;
			}
			CustomUIBuilder builder = CustomUIManager.Instance.CreateWindow("dsfb_salon_trait_choice", L10n.T("salon.trait.choose_title"), "meta").SetCloseOnEscape();
			builder.AddLabel(L10n.F("salon.trait.choose_current", L10n.T(current.NameKey), "Lv" + level, exp, NightTraits.RequiredForDisplay(level)));
			builder.AddLabel(L10n.F("salon.trait.choose_hint", L10n.T(current.NameKey)));
			builder.BeginScroll(360f);
			foreach (NightTraitDef candidate in candidates)
			{
				NightTraitDef chosen = candidate;
				if (chosen == null || string.IsNullOrEmpty(chosen.Id))
				{
					continue;
				}
				string label = L10n.T(chosen.NameKey);
				builder.AddButton(label, delegate
				{
					ConfirmTraitChoice(profile, source, chosen);
				}, "salon_choice_" + chosen.Id);
			}
			builder.End();
			builder.Show();
		}
		catch (Exception ex)
		{
			Log.Warn("打开特质自选列表失败：" + ex.Message);
		}
	}

	private static void ConfirmTraitChoice(Profile profile, NightTraitSource source, NightTraitDef candidate)
	{
		try
		{
			if (candidate == null)
			{
				return;
			}
			NightTraits.GetSlot(profile, source, out string currentId, out _, out _, out _);
			NightTraitDef current = NightTraits.GetDef(currentId);
			if (current == null)
			{
				return;
			}
			string currentName = L10n.T(current.NameKey);
			string newName = L10n.T(candidate.NameKey);
			SalonUI.Confirm("dsfb_salon_confirm_trait", L10n.T("salon.confirm.generic_title"), L10n.F("salon.trait.confirm_choose", currentName, newName), L10n.T("ui.0b47b71bf895"), L10n.T("ui.20053d1c8e1b"), delegate
			{
				if (SalonSystem.TryChooseTrait(profile, source, candidate.Id))
				{
					SalonUI.CloseWindow("dsfb_salon_trait_choice");
					Open(profile.id, 3);
					OpenTraitDetail(profile, source);
				}
				else
				{
					SalonUI.Notify(L10n.T("salon.trait.no_tokens"));
				}
			});
		}
		catch (Exception ex)
		{
			Log.Warn("确认自选特质失败：" + ex.Message);
		}
	}

	private static void ShowPage(PaperUI ui, int page, bool hasNightPage)
	{
		if (ui == null)
		{
			return;
		}
		int maxPage = hasNightPage ? 3 : 2;
		if (page < 1)
		{
			page = 1;
		}
		if (page > maxPage)
		{
			page = maxPage;
		}
		foreach (string id in Page1Ids)
		{
			ui.SetVisible(id, page == 1);
		}
		foreach (string id in Page2Ids)
		{
			ui.SetVisible(id, page == 2);
		}
		if (hasNightPage)
		{
			foreach (string id in Page3Ids)
			{
				ui.SetVisible(id, page == 3);
			}
		}
		ui.SetVisible("dossier_title", page != 1);
		ui.SetVisible("dossier_title_first", page == 1);
		ui.SetVisible("dossier_next", page < maxPage);
		ui.SetVisible("dossier_prev", page > 1);
	}

	private static string GetFrameKey()
	{
		try
		{
			Sprite frame = FindCalendarFrame();
			if (frame == null)
			{
				return "dossier_paper";
			}
			LoadedMod mod = ModLoader.Mods.Find((LoadedMod m) => m != null && m.Manifest != null && m.Manifest.ID == Const.ModId);
			if (mod == null)
			{
				return "dossier_paper";
			}
			const string key = "dossier_calendar_frame";
			mod.PaperSprites[key] = frame;
			return key;
		}
		catch (Exception ex)
		{
			Log.Warn("读取日历窗口边框失败：" + ex.Message);
			return "dossier_paper";
		}
	}

	private static Sprite FindCalendarFrame()
	{
		Sprite sprite = FindFrameSprite(AdvCalendarUIManager.Instance?.UIPanel);
		if (sprite != null)
		{
			return sprite;
		}
		return FindFrameSprite(StartOfDayUIManager.Instance?.UIPanel);
	}

	internal static Sprite GetFrameSprite()
	{
		if (_frameSprite != null)
		{
			return _frameSprite;
		}
		Sprite frame = FindCalendarFrame();
		if (frame == null)
		{
			try
			{
				foreach (Sprite sprite in Resources.FindObjectsOfTypeAll<Sprite>())
				{
					if (sprite != null && sprite.name == "calendar_stripped")
					{
						frame = sprite;
						break;
					}
				}
			}
			catch
			{
			}
		}
		_frameSprite = frame;
		return _frameSprite;
	}

	private static Sprite FindFrameSprite(GameObject panel)
	{
		if (panel == null)
		{
			return null;
		}
		Sprite best = null;
		float bestArea = 0f;
		foreach (Image image in panel.GetComponentsInChildren<Image>(true))
		{
			Sprite candidate = image != null ? image.sprite : null;
			if (candidate == null)
			{
				continue;
			}
			if (candidate.name == "calendar_stripped")
			{
				return candidate;
			}
			float area = candidate.rect.width * candidate.rect.height;
			if (area > bestArea)
			{
				best = candidate;
				bestArea = area;
			}
		}
		return best;
	}

	private static string PortraitKey(Profile profile)
	{
		string sourceKey = Sprites.Concrete(profile.spriteName, profile.faction, profile.female);
		if (string.IsNullOrEmpty(sourceKey))
		{
			return sourceKey;
		}
		try
		{
			Sprite source = PortraitStudioCompat.Resolve(sourceKey, showClient: false);
			if (source == null)
			{
				return sourceKey;
			}
			if (PortraitKeys.TryGetValue(sourceKey, out PortraitCacheEntry cached) && cached != null && cached.Source == source && !string.IsNullOrEmpty(cached.Key))
			{
				return cached.Key;
			}
			Sprite cropped = CropPortrait(source, useBlueBackground: true);
			Sprite display = cropped ?? source;
			string key = "dsfb_dossier_portrait_" + Sanitize(sourceKey) + "_" + source.GetInstanceID();
			LoadedMod mod = ModLoader.Mods.Find((LoadedMod m) => m != null && m.Manifest != null && m.Manifest.ID == Const.ModId);
			if (mod != null)
			{
				mod.PaperSprites[key] = display;
			}
			else if (SpriteDict.Instance != null)
			{
				SpriteDict.Instance.spriteDictionary[key] = display;
			}
			else
			{
				return sourceKey;
			}
			PortraitKeys[sourceKey] = new PortraitCacheEntry
			{
				Source = source,
				Key = key
			};
			return key;
		}
		catch (Exception ex)
		{
			Log.Warn("裁切顾客立绘失败：" + ex.Message);
			if (PortraitKeys.ContainsKey(sourceKey))
			{
				PortraitKeys.Remove(sourceKey);
			}
			return sourceKey;
		}
	}

	internal static Sprite GetPortraitForFrame(Profile profile)
	{
		if (profile == null)
		{
			return null;
		}
		string sourceKey = Sprites.Concrete(profile.spriteName, profile.faction, profile.female);
		if (string.IsNullOrEmpty(sourceKey))
		{
			return null;
		}
		try
		{
			Sprite source = PortraitStudioCompat.Resolve(sourceKey, showClient: false);
			if (source == null)
			{
				return null;
			}
			if (FramePortraitCache.TryGetValue(sourceKey, out FramePortraitCacheEntry cached) && cached != null && cached.Source == source && cached.Sprite != null)
			{
				return cached.Sprite;
			}
			Sprite cropped = CropPortrait(source, useBlueBackground: false);
			if (cropped != null)
			{
				FramePortraitCache[sourceKey] = new FramePortraitCacheEntry { Source = source, Sprite = cropped };
			}
			return cropped;
		}
		catch (Exception ex)
		{
			Log.Warn("裁切终端头像失败：" + ex.Message);
			return null;
		}
	}

	private static Sprite CropPortrait(Sprite source, bool useBlueBackground = true)
	{
		if (source == null || source.texture == null)
		{
			return null;
		}
		Texture2D texture = source.texture;
		Rect rect = source.textureRect;
		int sx = Mathf.Clamp(Mathf.RoundToInt(rect.x), 0, texture.width - 1);
		int sy = Mathf.Clamp(Mathf.RoundToInt(rect.y), 0, texture.height - 1);
		int sw = Mathf.Clamp(Mathf.RoundToInt(rect.width), 1, texture.width - sx);
		int sh = Mathf.Clamp(Mathf.RoundToInt(rect.height), 1, texture.height - sy);
		Color[] pixels = ReadPixels(texture);
		if (pixels == null || pixels.Length < texture.width * texture.height)
		{
			return null;
		}
		int minX = sw;
		int minY = sh;
		int maxX = -1;
		int maxY = -1;
		for (int y = 0; y < sh; y++)
		{
			for (int x = 0; x < sw; x++)
			{
				if (pixels[(sy + y) * texture.width + sx + x].a <= 0.1f)
				{
					continue;
				}
				if (x < minX) minX = x;
				if (y < minY) minY = y;
				if (x > maxX) maxX = x;
				if (y > maxY) maxY = y;
			}
		}
		if (maxX < minX || maxY < minY)
		{
			return null;
		}
		int pad = 1;
		minX = Mathf.Max(0, minX - pad);
		minY = Mathf.Max(0, minY - pad);
		maxX = Mathf.Min(sw - 1, maxX + pad);
		maxY = Mathf.Min(sh - 1, maxY + pad);
		int width = maxX - minX + 1;
		int height = maxY - minY + 1;
		Log.Msg("立绘裁切：" + source.name + " sprite=" + sw + "x" + sh + " content=" + width + "x" + height);
		int targetWidth = Mathf.Max(1, Mathf.RoundToInt(height * 5f / 7f));
		int sourceWidth = width;
		int sourceX = minX;
		if (sourceWidth > targetWidth)
		{
			sourceX += (sourceWidth - targetWidth) / 2;
			sourceWidth = targetWidth;
		}
		Color backgroundColor = new Color32(67, 142, 219, 255);
		Color[] croppedPixels = new Color[targetWidth * height];
		if (useBlueBackground)
		{
			for (int i = 0; i < croppedPixels.Length; i++)
			{
				croppedPixels[i] = backgroundColor;
			}
		}
		int destX = (targetWidth - sourceWidth) / 2;
		for (int y = 0; y < height; y++)
		{
			for (int x = 0; x < sourceWidth; x++)
			{
				Color c = pixels[(sy + minY + y) * texture.width + sx + sourceX + x];
				if (useBlueBackground)
				{
					float a = Mathf.Clamp01(c.a);
					croppedPixels[y * targetWidth + destX + x] = new Color(c.r * a + backgroundColor.r * (1f - a), c.g * a + backgroundColor.g * (1f - a), c.b * a + backgroundColor.b * (1f - a), 1f);
				}
				else
				{
					croppedPixels[y * targetWidth + destX + x] = c;
				}
			}
		}
		Texture2D croppedTexture = new Texture2D(targetWidth, height, TextureFormat.RGBA32, false);
		croppedTexture.SetPixels(croppedPixels);
		croppedTexture.Apply(false, false);
		Sprite result = Sprite.Create(croppedTexture, new Rect(0f, 0f, targetWidth, height), new Vector2(0.5f, 0.5f), source.pixelsPerUnit, 0u, SpriteMeshType.FullRect);
		result.name = (useBlueBackground ? "DSFB_IDPhoto_" : "DSFB_FramePhoto_") + source.GetInstanceID();
		Log.Msg((useBlueBackground ? "立绘证件照：" : "终端头像：") + "source=" + source.name + " target=" + targetWidth + "x" + height);
		return result;
	}

	private static Color[] ReadPixels(Texture2D texture)
	{
		if (texture.isReadable)
		{
			return texture.GetPixels();
		}
		RenderTexture previous = RenderTexture.active;
		RenderTexture temporary = RenderTexture.GetTemporary(texture.width, texture.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
		Color[] pixels = null;
		try
		{
			Graphics.Blit(texture, temporary);
			RenderTexture.active = temporary;
			Texture2D copy = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false);
			copy.ReadPixels(new Rect(0f, 0f, texture.width, texture.height), 0, 0);
			copy.Apply(false, false);
			pixels = copy.GetPixels();
			UnityEngine.Object.Destroy(copy);
		}
		finally
		{
			RenderTexture.active = previous;
			RenderTexture.ReleaseTemporary(temporary);
		}
		return pixels;
	}

	private static string Sanitize(string value)
	{
		char[] chars = value.ToCharArray();
		for (int i = 0; i < chars.Length; i++)
		{
			if (!char.IsLetterOrDigit(chars[i]) && chars[i] != '_')
			{
				chars[i] = '_';
			}
		}
		return new string(chars);
	}

	private static bool IsUpper(Profile profile)
	{
		uint hash = 2166136261u;
		foreach (char c in profile.id ?? "")
		{
			hash ^= c;
			hash *= 16777619u;
		}
		return (hash & 1u) == 0;
	}

	private static string District(Profile profile, bool chinese)
	{
		bool upper = IsUpper(profile);
		if (chinese)
		{
			return L10n.T(upper ? "ui.dossier.district.upper.cn" : "ui.dossier.district.lower.cn");
		}
		return L10n.T(upper ? "ui.dossier.district.upper.en" : "ui.dossier.district.lower.en");
	}

	private static string Unknown()
	{
		return L10n.T("ui.dossier.unknown");
	}

	private static void Call(Profile profile, PaperUI ui)
	{
		try
		{
			if (profile == null || profile.phoneNumber <= 0 || PhoneUIManager.Instance == null)
			{
				return;
			}
			Phone.EnsureContact(profile);
			if (profile.phoneNumber <= 0)
			{
				return;
			}
			ui?.Close();
			PhoneUIManager.Instance.OpenUI();
			PhoneUIManager.Instance.AutoCall(profile.phoneNumber);
		}
		catch (Exception ex)
		{
			Log.Warn("档案快捷拨号失败：" + ex.Message);
		}
	}
}










