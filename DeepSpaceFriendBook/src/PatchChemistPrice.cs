using System;
using System.Collections.Generic;
using HarmonyLib;

namespace DeepSpaceFriendBook;

/// <summary>
/// 化学爱好者收购纯试剂时，以纯水价值换算的自定义基价替换原版的沟渠水估值。
/// 临时停用容器的水纯度条件（纯试剂原版必为沟渠水 -90%），其余价格特征正常生效，
/// 因此折扣、议价、神经活性香水等加成会按原版规则作用在该基价上。
/// </summary>
[HarmonyPatch(typeof(GameItem), "GetNegociatedValue")]
internal static class PatchChemistPrice
{
	private sealed class PriceRestore
	{
		internal long UnitValue;

		internal ItemFeature WaterFeature;

		internal bool WaterFeatureWasDisabled;
	}

	[ThreadStatic]
	private static Dictionary<GameItem, Stack<PriceRestore>> Pending;

	[HarmonyPrefix]
	internal static void Prefix(GameItem __instance)
	{
		try
		{
			if (__instance == null)
			{
				return;
			}
			StoreClientInstance current = PlayerStore.Instance?.currentClientInstance;
			if (current == null)
			{
				return;
			}
			StoreClient client = current.GetClientBlueprint();
			if (!ChemistRules.IsActiveClient(client))
			{
				return;
			}
			long basePrice;
			if (!ChemistRules.TryGetPrice(__instance, out basePrice))
			{
				return;
			}
			ItemFeature waterFeature = __instance.FindItemFeatureByCategory("CATEGORY_WATER_PURITY");
			PriceRestore state = new PriceRestore
			{
				UnitValue = __instance.unitValue,
				WaterFeature = waterFeature,
				WaterFeatureWasDisabled = waterFeature != null && waterFeature.isDisabled
			};
			if (Pending == null)
			{
				Pending = new Dictionary<GameItem, Stack<PriceRestore>>();
			}
			if (!Pending.TryGetValue(__instance, out Stack<PriceRestore> stack))
			{
				stack = new Stack<PriceRestore>();
				Pending[__instance] = stack;
			}
			stack.Push(state);
			__instance.unitValue = basePrice;
			if (waterFeature != null)
			{
				waterFeature.isDisabled = true;
			}
		}
		catch (Exception ex)
		{
			Log.Warn("化学爱好者定价失败：" + ex.Message);
		}
	}

	[HarmonyFinalizer]
	internal static Exception Finalizer(GameItem __instance, Exception __exception)
	{
		try
		{
			if (__instance != null && Pending != null && Pending.TryGetValue(__instance, out Stack<PriceRestore> stack) && stack.Count > 0)
			{
				PriceRestore state = stack.Pop();
				if (stack.Count == 0)
				{
					Pending.Remove(__instance);
				}
				__instance.unitValue = state.UnitValue;
				if (state.WaterFeature != null)
				{
					state.WaterFeature.isDisabled = state.WaterFeatureWasDisabled;
				}
			}
		}
		catch (Exception ex)
		{
			Log.Warn("化学爱好者定价恢复失败：" + ex.Message);
		}
		return __exception;
	}
}
