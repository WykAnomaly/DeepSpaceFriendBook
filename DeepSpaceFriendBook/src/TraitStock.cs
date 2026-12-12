namespace DeepSpaceFriendBook;

/// <summary>按天数递增的库存数量，口径照原版 scavCrate：基础区间，20/40/60 天各 +1。</summary>
internal static class TraitStock
{
	internal static int Count(int min, int max)
	{
		int dayCounter = StoreStation.GetDayCounter();
		int num = ((dayCounter >= 60) ? 3 : ((dayCounter >= 40) ? 2 : ((dayCounter >= 20) ? 1 : 0)));
		return RNG.GetRandomInt(min + num, max + num);
	}
}
