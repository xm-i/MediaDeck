using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.MediaItemTypes.Base.Models;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.Stores.Config;

/// <summary>
/// <see cref="ExecutionConfigModel"/> の、外部プログラムの登録・削除と既定の開き方のテストです。
/// </summary>
public sealed class ExecutionConfigModelTests : IDisposable {
	private readonly ServiceProvider _serviceProvider;
	private readonly ExecutionConfigModel _config;

	/// <summary>
	/// 設定モデルを用意します。
	/// </summary>
	public ExecutionConfigModelTests() {
		var mediaItemTypeService = new Mock<IMediaItemTypeService>();
		mediaItemTypeService.Setup(x => x.CreateExecutionProgramObjectModel(It.IsAny<MediaType>()))
			.Returns<MediaType>(x => new DefaultExecutionProgramObjectModel { MediaType = x });
		this._serviceProvider = new ServiceCollection()
			.AddSingleton(mediaItemTypeService.Object)
			.BuildServiceProvider();
		this._config = new ExecutionConfigModel(this._serviceProvider);
	}

	/// <inheritdoc />
	public void Dispose() {
		this._serviceProvider.Dispose();
	}

	/// <summary>
	/// 何も登録していない種別に外部プログラムを登録しても、既定は MediaDeck のままで、そのことが種別ごとに 1 件だけ残ることを検証します。
	/// </summary>
	[Fact]
	public void AddProgram_KeepsMediaDeckAsDefault() {
		this._config.AddProgram(CreateProgram("a"));
		this._config.AddProgram(CreateProgram("b"));

		this.Describe().ShouldBe("MediaDeck*,a,b");
		this.GetDefaultName().ShouldBe("MediaDeck");
	}

	/// <summary>
	/// 既定が外部プログラムのときは、ほかの外部プログラムを登録しても既定が変わらず、MediaDeck の項目も増えないことを検証します。
	/// </summary>
	/// <param name="hasDefaultMark">既定の印があるかどうか。以前の設定には、印がないことがある。</param>
	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void AddProgram_KeepsExternalDefault(bool hasDefaultMark) {
		this._config.ExecutionPrograms.Add(CreateProgram("a", hasDefaultMark));

		this._config.AddProgram(CreateProgram("b"));

		this.Describe().ShouldBe(hasDefaultMark ? "a*,b" : "a,b");
		this.GetDefaultName().ShouldBe("a");
	}

	/// <summary>
	/// 既定の外部プログラムを削除すると、残りの外部プログラムではなく MediaDeck が既定になることを検証します。
	/// </summary>
	/// <param name="hasDefaultMark">既定の印があるかどうか。</param>
	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void RemoveProgram_Default_ReturnsToMediaDeck(bool hasDefaultMark) {
		var program = CreateProgram("a", hasDefaultMark);
		this._config.ExecutionPrograms.AddRange([program, CreateProgram("b")]);

		this._config.RemoveProgram(program);

		this.Describe().ShouldBe("b,MediaDeck*");
		this.GetDefaultName().ShouldBe("MediaDeck");
	}

	/// <summary>
	/// 既定の外部プログラムを削除したときに MediaDeck の項目があれば、作り直さずに使うことを検証します。
	/// </summary>
	[Fact]
	public void RemoveProgram_Default_ReusesMediaDeckEntry() {
		var program = CreateProgram("a", isDefault: true);
		this._config.ExecutionPrograms.AddRange([CreateMediaDeck(), program]);

		this._config.RemoveProgram(program);

		this.Describe().ShouldBe("MediaDeck*");
	}

	/// <summary>
	/// 最後の外部プログラムを削除すると、MediaDeck の項目を作らずに、何も登録していない状態に戻ることを検証します。
	/// </summary>
	[Fact]
	public void RemoveProgram_Last_LeavesNothing() {
		var program = CreateProgram("a", isDefault: true);
		this._config.ExecutionPrograms.Add(program);

		this._config.RemoveProgram(program);

		this.Describe().ShouldBeEmpty();
		this._config.GetDefaultProgram(MediaType.Video).ShouldBeNull();
	}

	/// <summary>
	/// 既定ではない外部プログラムを削除しても、既定が変わらないことを検証します。
	/// </summary>
	[Fact]
	public void RemoveProgram_NotDefault_KeepsDefault() {
		var program = CreateProgram("b");
		this._config.ExecutionPrograms.AddRange([CreateProgram("a", isDefault: true), program]);

		this._config.RemoveProgram(program);

		this.Describe().ShouldBe("a*");
	}

	/// <summary>
	/// 既定を切り替えると印が 1 つだけになり、MediaDeck に戻したときに項目が増えないことを検証します。
	/// 以前の画面で MediaDeck の項目を 2 件以上作っていた設定でも、削除せずに 1 件だけに印を付けます。
	/// </summary>
	[Fact]
	public void SetDefaultProgram_MarksOnlyOne() {
		var program = CreateProgram("a");
		this._config.ExecutionPrograms.AddRange([program, CreateMediaDeck(), CreateMediaDeck(isDefault: true)]);

		this._config.SetDefaultProgram(MediaType.Video, program);
		this.Describe().ShouldBe("a*,MediaDeck,MediaDeck");

		this._config.SetDefaultProgram(MediaType.Video, null);
		this.Describe().ShouldBe("a,MediaDeck*,MediaDeck");
	}

	/// <summary>
	/// 登録・既定の変更・削除が、ほかのメディア種別の設定に影響しないことを検証します。
	/// </summary>
	[Fact]
	public void Changes_DoNotAffectOtherMediaTypes() {
		var image = CreateProgram("image", isDefault: true, mediaType: MediaType.Image);
		var video = CreateProgram("video");
		this._config.ExecutionPrograms.Add(image);

		this._config.AddProgram(video);
		this._config.SetDefaultProgram(MediaType.Video, video);
		this._config.RemoveProgram(video);

		this._config.GetPrograms(MediaType.Image).ShouldBe([image]);
		image.IsDefault.Value.ShouldBeTrue();
	}

	/// <summary>
	/// 外部プログラムの設定を作ります。
	/// </summary>
	/// <param name="name">名前。</param>
	/// <param name="isDefault">既定の印を付けるかどうか。</param>
	/// <param name="mediaType">メディア種別。</param>
	/// <returns>外部プログラムの設定。</returns>
	private static DefaultExecutionProgramObjectModel CreateProgram(string name, bool isDefault = false, MediaType mediaType = MediaType.Video) {
		var program = new DefaultExecutionProgramObjectModel { MediaType = mediaType };
		program.Name.Value = name;
		program.Path.Value = "tool.exe";
		program.IsDefault.Value = isDefault;
		return program;
	}

	/// <summary>
	/// 「MediaDeck 内で開く」の設定を作ります。
	/// </summary>
	/// <param name="isDefault">既定の印を付けるかどうか。</param>
	/// <returns>「MediaDeck 内で開く」の設定。</returns>
	private static DefaultExecutionProgramObjectModel CreateMediaDeck(bool isDefault = false) {
		var program = new DefaultExecutionProgramObjectModel { MediaType = MediaType.Video };
		program.ExecutionType.Value = ExecutionType.Internal;
		program.IsDefault.Value = isDefault;
		return program;
	}

	/// <summary>
	/// 動画の既定の開き方の名前を返します。
	/// </summary>
	/// <returns>名前。</returns>
	private string? GetDefaultName() {
		return this._config.GetDefaultProgram(MediaType.Video) is { } program ? GetName(program) : null;
	}

	/// <summary>
	/// 登録されている設定を、順番どおりに並べた文字列を返します。既定の印があるものには * を付けます。
	/// </summary>
	/// <returns>設定の並び。</returns>
	private string Describe() {
		return string.Join(',', this._config.ExecutionPrograms.Select(x => GetName(x) + (x.IsDefault.Value ? "*" : string.Empty)));
	}

	private static string GetName(IExecutionProgramObjectModel program) {
		return program.ExecutionType.Value == ExecutionType.Internal ? "MediaDeck" : program.Name.Value;
	}
}