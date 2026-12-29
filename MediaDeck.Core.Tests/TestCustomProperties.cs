using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.State.Model.Objects;
using MediaDeck.Core.Models.CustomProperties;
using MediaDeck.Core.Services.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests;

/// <summary>
/// テスト用のカスタムプロパティを作るヘルパー。
/// </summary>
internal static class TestCustomProperties {
	/// <summary>
	/// カスタムプロパティの設定の管理クラスを作ります。
	/// </summary>
	/// <param name="dbFactory">データベースファクトリ。カスタムプロパティを使わないテストでは省略できる</param>
	/// <param name="searchDefinitions">並べ替え条件の設定（省略時は空の設定）</param>
	/// <param name="displayItems">表示する項目の設定（省略時は既定の設定）</param>
	/// <returns>管理クラス</returns>
	public static CustomPropertiesManager CreateManager(
		IDbContextFactory<MediaDeckDbContext>? dbFactory = null,
		SearchDefinitionsConfigModel? searchDefinitions = null,
		DisplayItemsConfigModel? displayItems = null) {
		return new CustomPropertiesManager(
			dbFactory ?? Mock.Of<IDbContextFactory<MediaDeckDbContext>>(),
			new DatabaseWriteCoordinator(),
			searchDefinitions ?? CreateSearchDefinitions(),
			displayItems ?? new DisplayItemsConfigModel());
	}

	/// <summary>
	/// 並べ替え条件の設定を作ります。
	/// </summary>
	/// <returns>並べ替え条件の設定</returns>
	public static SearchDefinitionsConfigModel CreateSearchDefinitions() {
		var services = new ServiceCollection();
		services.AddTransient<SortObject>(sp => new SortObject(sp));
		services.AddTransient<SortItemObject>();
		return new SearchDefinitionsConfigModel(services.BuildServiceProvider(), new StubStringProvider());
	}

	/// <summary>
	/// 値を読み書きするクラスを作ります。
	/// </summary>
	/// <param name="dbFactory">データベースファクトリ</param>
	/// <returns>値を読み書きするクラス</returns>
	public static CustomPropertyValueEditor CreateEditor(IDbContextFactory<MediaDeckDbContext> dbFactory) {
		return new CustomPropertyValueEditor(dbFactory, new DatabaseWriteCoordinator());
	}

	/// <summary>
	/// カスタムプロパティを追加します。
	/// </summary>
	/// <param name="manager">管理クラス</param>
	/// <param name="name">名前</param>
	/// <param name="valueType">値の種類</param>
	/// <param name="isArray">複数の値を入れられるか否か</param>
	/// <param name="choices">選択肢の名前</param>
	/// <returns>追加したカスタムプロパティ</returns>
	public static async Task<CustomPropertyDefinition> AddPropertyAsync(
		CustomPropertiesManager manager,
		string name,
		CustomPropertyValueType valueType,
		bool isArray = false,
		params string[] choices) {
		var id = (await manager.AddAsync(name, valueType)).ShouldNotBeNull().Id;
		if (isArray) {
			(await manager.SetIsArrayAsync(id, true)).ShouldBeTrue();
		}
		foreach (var choice in choices) {
			(await manager.AddChoiceAsync(id, choice)).ShouldNotBeNull();
		}
		return manager.Find(id).ShouldNotBeNull();
	}
}