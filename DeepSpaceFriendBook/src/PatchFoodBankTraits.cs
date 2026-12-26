using System;
using HarmonyLib;

namespace DeepSpaceFriendBook;

/// <summary>标记正在执行一次成交声望结算，供“慈善家”在同一次结算中放大正向声望。</summary>
internal static class PhilanthropistTradeScope
{
	[ThreadStatic]
	private static int _depth;

	[ThreadStatic]
	private static int _level;

	internal static bool Active => _depth > 0 && _level > 0;

	internal static int Level => _level;

	internal static void Enter()
	{
		if (_depth == 0)
		{
			try
			{
				_level = NightTraits.TotalLevel(TradeTraits.PhilanthropistId);
			}
			catch
			{
				_level = 0;
			}
		}
		_depth++;
	}

	internal static void Exit()
	{
		if (_depth > 0)
		{
			_depth--;
		}
		if (_depth == 0)
		{
			_level = 0;
		}
	}
}

/// <summary>标记正在执行顾客识破商品伪劣/标签不符的流程。</summary>
internal static class ImmuneExposeScope
{
	[ThreadStatic]
	private static int _depth;

	internal static bool Active => _depth > 0;

	internal static void Enter()
	{
		_depth++;
	}

	internal static void Exit()
	{
		if (_depth > 0)
		{
			_depth--;
		}
	}
}

/// <summary>慈善家：成交时，对应阵营的声望获取额外 +5*Lv%。</summary>
[HarmonyPatch(typeof(StoreReputation), "OnItemTraded")]
internal static class PatchPhilanthropistTradeScope
{
	private static void Prefix()
	{
		PhilanthropistTradeScope.Enter();
	}

	[HarmonyFinalizer]
	private static void Finalizer(Exception __exception)
	{
		PhilanthropistTradeScope.Exit();
	}
}

/// <summary>放大成交中 StoreReputation.ModReputation(double) 的正向声望；其他来源的声望不变。</summary>
[HarmonyPatch(typeof(StoreReputation), "ModReputation", new[] { typeof(double) })]
internal static class PatchPhilanthropistReputation
{
	private static void Prefix(ref double modValue)
	{
		if (modValue <= 0.0 || !PhilanthropistTradeScope.Active)
		{
			return;
		}
		int level = PhilanthropistTradeScope.Level;
		if (level > 0)
		{
			modValue *= 1.0 + 0.05 * (double)level;
		}
	}
}

/// <summary>在顾客识破商品并在 ClientExposeFeature 中扣除声望时，建立可被“豁免权”拦截的作用域。</summary>
[HarmonyPatch(typeof(StoreClient), "ClientExposeFeature", new[] { typeof(GameItem) })]
internal static class PatchImmunityExposeScope
{
	private static void Prefix()
	{
		ImmuneExposeScope.Enter();
	}

	[HarmonyFinalizer]
	private static void Finalizer(Exception __exception)
	{
		ImmuneExposeScope.Exit();
	}
}

/// <summary>豁免权：在顾客识破商品导致声望下降时消耗一次每日次数并拦截此次下降。</summary>
[HarmonyPatch(typeof(StoreReputation), "ModReputation", new[] { typeof(string), typeof(int), typeof(bool) })]
internal static class PatchImmunityReputation
{
	private static bool Prefix(int value)
	{
		if (value >= 0 || !ImmuneExposeScope.Active)
		{
			return true;
		}
		return !TraitDaily.TryUseImmunity();
	}
}
