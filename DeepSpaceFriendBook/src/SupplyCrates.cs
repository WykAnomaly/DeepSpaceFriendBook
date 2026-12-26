namespace DeepSpaceFriendBook;

/// <summary>供箱者与回礼用的战利品箱。原版裸箱子工厂只生成空容器，需要走预装战利品的创建路径。</summary>
internal static class SupplyCrates
{
	internal static GameItem Create(string id)
	{
		switch (id)
		{
		case "sec_box":
			return PreBuiltItemHelper.LootCrateSecurity();
		case "med_box":
			return PreBuiltItemHelper.LootCrateMedical();
		case "eng_box":
			return PreBuiltItemHelper.LootCrateEngineering();
		case "service_box":
			return PreBuiltItemHelper.LootCrateService();
		default:
			return null;
		}
	}
}
