using System;
using System.Collections.Generic;

namespace DeepSpaceFriendBook;

/// <summary>补齐原版有工厂、但没有登记进 StoreClientListDict 的原型，供职业主动到店与补购模板创建。</summary>
internal static class VanillaPrototypeFactories
{
	internal static void Register()
	{
		try
		{
			Dictionary<string, Func<StoreClient>> dict = StoreClientListDict.storeClientDict;
			if (dict == null)
			{
				return;
			}
			bool added = false;
			if (!dict.ContainsKey("offDutyOfficerStoryTreat"))
			{
				dict["offDutyOfficerStoryTreat"] = StoreClientListStory.CreateOffDutyOfficier;
				added = true;
			}
			if (!dict.ContainsKey("offDutyOfficerStoryBeer"))
			{
				dict["offDutyOfficerStoryBeer"] = StoreClientListStory.CreateOffDutyOfficerBeer;
				added = true;
			}
			if (!dict.ContainsKey("lower_level_flexi_buyer"))
			{
				dict["lower_level_flexi_buyer"] = StoreClientList.CreateFlexiBuyer;
				added = true;
			}
			if (added)
			{
				Log.Msg("原版缺失顾客原型工厂已补齐。");
			}
		}
		catch (Exception ex)
		{
			Log.Warn("补注册原版顾客原型工厂失败：" + ex.Message);
		}
	}
}
