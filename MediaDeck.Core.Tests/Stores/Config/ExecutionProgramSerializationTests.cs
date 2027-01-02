using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using GenJsonConfig;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.MediaItemTypes.Base.Models;
using MediaDeck.MediaItemTypes.FolderGroup.Models;
using MediaDeck.Store.SerializerContext;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.Stores.Config;

/// <summary>
/// 外部プログラム設定の保存・復元のテストです。
/// </summary>
public sealed class ExecutionProgramSerializationTests : IDisposable {
	private readonly ServiceProvider _serviceProvider;

	private readonly JsonSerializerOptions _options = new() {
		TypeInfoResolver = ConfigJsonSerializerContext.Default.WithAddedModifier(ForJsonConverterRegistry.ApplyPolymorphism)
	};

	/// <summary>
	/// 復元に使うモデルを登録したサービスプロバイダーを用意します。
	/// </summary>
	public ExecutionProgramSerializationTests() {
		var mediaItemTypeService = new Mock<IMediaItemTypeService>();
		mediaItemTypeService.Setup(x => x.CreateExecutionProgramObjectModel(It.IsAny<MediaType>()))
			.Returns<MediaType>(x => new DefaultExecutionProgramObjectModel { MediaType = x });
		var services = new ServiceCollection();
		services.AddSingleton(mediaItemTypeService.Object);
		services.AddSingleton<ExecutionConfigModel>();
		services.AddTransient<DefaultExecutionProgramObjectModel>();
		services.AddTransient<FolderGroupExecutionProgramObjectModel>();
		this._serviceProvider = services.BuildServiceProvider();
	}

	/// <inheritdoc />
	public void Dispose() {
		this._serviceProvider.Dispose();
	}

	/// <summary>
	/// フォルダグループの設定が、基底クラスの項目も含めてすべて保存・復元されることを検証します。
	/// </summary>
	[Theory]
	[InlineData(ExecutionType.Internal)]
	[InlineData(ExecutionType.External)]
	public void FolderGroup_RoundTrip_KeepsAllProperties(ExecutionType executionType) {
		var model = new FolderGroupExecutionProgramObjectModel();
		SetCommonProperties(model);
		model.ExecutionType.Value = executionType;

		var restored = this.RoundTrip(model).ShouldBeOfType<FolderGroupExecutionProgramObjectModel>();

		restored.MediaType.ShouldBe(MediaType.FolderGroup);
		restored.ExecutionType.Value.ShouldBe(executionType);
		ShouldHaveCommonProperties(restored);
	}

	/// <summary>
	/// 標準の設定も、すべての項目が保存・復元されることを検証します。
	/// </summary>
	/// <param name="executionType">実行方法。</param>
	[Theory]
	[InlineData(ExecutionType.Internal)]
	[InlineData(ExecutionType.External)]
	public void Default_RoundTrip_KeepsAllProperties(ExecutionType executionType) {
		var model = new DefaultExecutionProgramObjectModel { MediaType = MediaType.Video };
		SetCommonProperties(model);
		model.ExecutionType.Value = executionType;

		var restored = this.RoundTrip(model).ShouldBeOfType<DefaultExecutionProgramObjectModel>();

		restored.MediaType.ShouldBe(MediaType.Video);
		restored.ExecutionType.Value.ShouldBe(executionType);
		ShouldHaveCommonProperties(restored);
	}

	/// <summary>
	/// 「実行方法」がない以前の設定は、外部プログラムのまま読み込むことを検証します。
	/// </summary>
	[Fact]
	public void Default_Deserialize_WithoutExecutionType_IsExternal() {
		const string json = """
			{
			  "ExecutionPrograms": [
			    {
			      "___Type": "default",
			      "MediaType": 1,
			      "Name": "Tool",
			      "IsDefault": true,
			      "Path": "C:\\Tools\\tool.exe",
			      "Args": "",
			      "PositionArgs": ""
			    }
			  ]
			}
			""";

		var restored = this.Deserialize(json).ShouldBeOfType<DefaultExecutionProgramObjectModel>();

		restored.ExecutionType.Value.ShouldBe(ExecutionType.External);
		restored.IsInternal.ShouldBeFalse();
		restored.HasPath.ShouldBeTrue();
	}

	/// <summary>
	/// 以前の版が「実行方法」以外を null で保存した設定ファイルも、既定値のまま読み込めることを検証します。
	/// </summary>
	[Fact]
	public void FolderGroup_Deserialize_LegacyJsonWithNulls() {
		const string json = """
			{
			  "ExecutionPrograms": [
			    {
			      "___Type": "folder_group",
			      "ExecutionType": 1,
			      "MediaType": null,
			      "Name": null,
			      "IsDefault": null,
			      "Path": null,
			      "Args": null,
			      "PositionArgs": null
			    }
			  ]
			}
			""";

		var restored = this.Deserialize(json).ShouldBeOfType<FolderGroupExecutionProgramObjectModel>();

		restored.MediaType.ShouldBe(MediaType.FolderGroup);
		restored.ExecutionType.Value.ShouldBe(ExecutionType.Internal);
		restored.Name.Value.ShouldBe(string.Empty);
		restored.IsDefault.Value.ShouldBeFalse();
		restored.Path.Value.ShouldBeNull();
		restored.Args.Value.ShouldBeNull();
		restored.PositionArgs.Value.ShouldBe(string.Empty);
	}

	/// <summary>
	/// 「実行方法」で MediaDeck を既定にしていた以前の設定を読み込むと、既定も外部プログラムもそのまま使えることを検証します。
	/// </summary>
	[Fact]
	public void Deserialize_LegacyInternalDefault_KeepsDefaultAndPrograms() {
		const string json = """
			{
			  "ExecutionPrograms": [
			    { "___Type": "default", "ExecutionType": 0, "MediaType": 1, "Name": "Tool", "IsDefault": false, "Path": "C:\\Tools\\tool.exe", "Args": null, "PositionArgs": "" },
			    { "___Type": "default", "ExecutionType": 1, "MediaType": 1, "Name": "内部", "IsDefault": true, "Path": null, "Args": null, "PositionArgs": "" }
			  ]
			}
			""";

		var config = this.DeserializeConfig(json);

		config.GetPrograms((MediaType)1).Select(x => (x.Name.Value, x.ExecutionType.Value))
			.ShouldBe([("Tool", ExecutionType.External), ("内部", ExecutionType.Internal)]);
		config.GetDefaultProgram((MediaType)1)!.Name.Value.ShouldBe("内部");
	}

	/// <summary>
	/// 外部プログラムを登録したときに自動で残す「MediaDeck 内で開く」の項目が、外部プログラムの項目と同じ形で保存され、読み直しても既定が MediaDeck のままであることを検証します。
	/// 保存する項目の種類を増やしていないことの確認も兼ねています。
	/// </summary>
	[Fact]
	public void AddProgram_MediaDeckEntry_IsSavedInExistingShape() {
		var config = new ExecutionConfigModel(this._serviceProvider);
		var program = new DefaultExecutionProgramObjectModel { MediaType = MediaType.Video };
		SetCommonProperties(program);
		program.IsDefault.Value = false;
		config.AddProgram(program);

		var json = JsonSerializer.Serialize(ExecutionConfigModelForJson.CreateJson(config), this._options);

		using var document = JsonDocument.Parse(json);
		var entries = document.RootElement.GetProperty("ExecutionPrograms").EnumerateArray().ToList();
		entries.Count.ShouldBe(2);
		foreach (var entry in entries) {
			entry.EnumerateObject().Select(x => x.Name).Where(x => !x.StartsWith("___", StringComparison.Ordinal))
				.ShouldBe(["MediaType", "Name", "IsDefault", "ExecutionType", "Path", "Args", "PositionArgs"], ignoreOrder: true);
		}
		var restored = this.DeserializeConfig(json);
		restored.GetPrograms(MediaType.Video).Count.ShouldBe(2);
		restored.GetDefaultProgram(MediaType.Video)!.ExecutionType.Value.ShouldBe(ExecutionType.Internal);
	}

	/// <summary>
	/// メディアタイプによらない共通の項目に、既定値と異なる値を設定します。
	/// </summary>
	/// <param name="model">設定先。</param>
	private static void SetCommonProperties(DefaultExecutionProgramObjectModel model) {
		model.Name.Value = "Tool";
		model.IsDefault.Value = true;
		model.Path.Value = @"C:\Tools\tool.exe";
		model.Args.Value = "\"{path}\"";
		model.PositionArgs.Value = "\"{path}\" --page {page}";
	}

	/// <summary>
	/// <see cref="SetCommonProperties"/> で設定した値が保たれていることを検証します。
	/// </summary>
	/// <param name="model">検証対象。</param>
	private static void ShouldHaveCommonProperties(DefaultExecutionProgramObjectModel model) {
		model.Name.Value.ShouldBe("Tool");
		model.IsDefault.Value.ShouldBeTrue();
		model.Path.Value.ShouldBe(@"C:\Tools\tool.exe");
		model.Args.Value.ShouldBe("\"{path}\"");
		model.PositionArgs.Value.ShouldBe("\"{path}\" --page {page}");
	}

	/// <summary>
	/// 設定を JSON に保存し、読み直したものを返します。
	/// </summary>
	/// <param name="model">保存する設定。</param>
	/// <returns>読み直した設定。</returns>
	private IExecutionProgramObjectModel RoundTrip(IExecutionProgramObjectModel model) {
		var config = new ExecutionConfigModel(this._serviceProvider);
		config.ExecutionPrograms.Add(model);
		return this.Deserialize(JsonSerializer.Serialize(ExecutionConfigModelForJson.CreateJson(config), this._options));
	}

	/// <summary>
	/// 設定が 1 件だけの JSON を読み込みます。
	/// </summary>
	/// <param name="json">JSON 文字列。</param>
	/// <returns>読み込んだ設定。</returns>
	private IExecutionProgramObjectModel Deserialize(string json) {
		return this.DeserializeConfig(json).ExecutionPrograms.ShouldHaveSingleItem();
	}

	/// <summary>
	/// JSON を設定モデルに読み込みます。
	/// </summary>
	/// <param name="json">JSON 文字列。</param>
	/// <returns>設定モデル。</returns>
	private ExecutionConfigModel DeserializeConfig(string json) {
		var dto = JsonSerializer.Deserialize<ExecutionConfigModelForJson>(json, this._options);
		return ExecutionConfigModelForJson.CreateModel(dto!, this._serviceProvider);
	}
}