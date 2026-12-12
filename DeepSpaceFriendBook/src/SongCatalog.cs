using System;
using System.Collections.Generic;

namespace DeepSpaceFriendBook;

/// <summary>
/// 可点曲目表。默认只列原版 14 首完整曲目；其他模组可调用 RegisterTrack 追加。
/// 损坏/腐蚀磁带的 trackNl / trackNd 会归一化到 trackN。
/// </summary>
public static class SongCatalog
{
	internal sealed class Song
	{
		internal string Id;
		internal Func<string> DisplayName;
	}

	private static readonly List<Song> Songs = Build();

	internal static IReadOnlyList<Song> All => Songs;

	internal static string RandomId()
	{
		if (Songs.Count == 0)
		{
			return "";
		}
		return Songs[RNG.GetRandomInt(0, Songs.Count - 1)].Id;
	}

	internal static string RandomOther(string excludedId)
	{
		string canonical = Canonical(excludedId);
		List<string> candidates = new List<string>();
		foreach (Song song in Songs)
		{
			if (!string.Equals(song.Id, canonical, StringComparison.Ordinal))
			{
				candidates.Add(song.Id);
			}
		}
		if (candidates.Count == 0)
		{
			return string.IsNullOrEmpty(canonical) ? RandomId() : canonical;
		}
		return candidates[RNG.GetRandomInt(0, candidates.Count - 1)];
	}

	internal static string Canonical(string trackId)
	{
		if (string.IsNullOrEmpty(trackId))
		{
			return "";
		}
		string baseId = trackId;
		if (trackId.Length > 1 && (trackId[trackId.Length - 1] == 'l' || trackId[trackId.Length - 1] == 'd'))
		{
			baseId = trackId.Substring(0, trackId.Length - 1);
		}
		return Find(baseId) != null ? baseId : trackId;
	}

	internal static string DisplayName(string trackId)
	{
		Song song = Find(Canonical(trackId));
		if (song == null)
		{
			return trackId ?? "";
		}
		try
		{
			string name = song.DisplayName != null ? song.DisplayName() : "";
			return string.IsNullOrEmpty(name) ? song.Id : name;
		}
		catch
		{
			return song.Id;
		}
	}

	/// <summary>扩展入口：注册一首可用作点歌的曲目。</summary>
	public static void RegisterTrack(string trackId, Func<string> displayName)
	{
		if (string.IsNullOrEmpty(trackId))
		{
			return;
		}
		Song existing = Find(trackId);
		if (existing != null)
		{
			existing.DisplayName = displayName;
			return;
		}
		Songs.Add(new Song { Id = trackId, DisplayName = displayName });
	}

	private static Song Find(string id)
	{
		if (string.IsNullOrEmpty(id))
		{
			return null;
		}
		foreach (Song song in Songs)
		{
			if (string.Equals(song.Id, id, StringComparison.Ordinal))
			{
				return song;
			}
		}
		return null;
	}

	private static List<Song> Build()
	{
		List<Song> list = new List<Song>();
		Add(list, "track1", "item_cassette_track_perseverance");
		Add(list, "track2", "item_cassette_track_datasphere");
		Add(list, "track3", "item_cassette_track_high_stakes");
		Add(list, "track4", "item_cassette_track_stardust");
		Add(list, "track5", "item_cassette_track_afterglow");
		Add(list, "track6", "item_cassette_track_spaceflight");
		Add(list, "track7", "item_cassette_track_dark_matter");
		Add(list, "track8", "item_cassette_track_a_bao_a_qu");
		Add(list, "track9", "item_cassette_track_the_wailing");
		Add(list, "track10", "item_cassette_track_long_star_river");
		Add(list, "track11", "item_cassette_track_deluge");
		Add(list, "track12", "item_cassette_track_spellsinger");
		Add(list, "track13", "item_cassette_track_golden_lotus");
		Add(list, "track14", "item_cassette_track_junkyard_jockey");
		return list;
	}

	private static void Add(List<Song> list, string id, string nameKey)
	{
		list.Add(new Song
		{
			Id = id,
			DisplayName = delegate
			{
				return LocHelper.GetLocalizedItem(nameKey);
			}
		});
	}
}