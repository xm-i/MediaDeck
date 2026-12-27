using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Core.Services.ThumbnailFolder;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.Services.ThumbnailFolder;

/// <summary>
/// <see cref="ThumbnailFolderRelocationService"/> のテストクラス。
/// </summary>
public sealed class ThumbnailFolderRelocationServiceTests : IDisposable {
	private readonly string _root = Directory.CreateTempSubdirectory("ThumbnailFolderRelocationServiceTests_").FullName;
	private readonly PathConfigModel _pathConfig = new();

	private string Previous {
		get {
			return Path.Combine(this._root, "previous");
		}
	}

	private string Current {
		get {
			return Path.Combine(this._root, "current");
		}
	}

	/// <inheritdoc />
	public void Dispose() {
		TestFiles.DeleteDirectory(this._root);
	}

	/// <summary>
	/// 前の保存先にサムネイルが残っていない場合、確認せずに今の保存先に合わせ、その内容を知らせられることを検証します。
	/// </summary>
	/// <param name="hasCurrent">今の保存先にサムネイルがある場合は <c>true</c>。</param>
	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task Resolve_WithoutPreviousThumbnails_FollowsWithoutConfirmation(bool hasCurrent) {
		this.SetSavedFolders(this.Previous);
		// 空のフォルダーだけが残っていても、サムネイルは無いものとして扱う
		Directory.CreateDirectory(ThumbnailsOf(this.Previous));
		if (hasCurrent) {
			AddThumbnail(this.Current);
		}
		using var sut = this.CreateSut(this.Current);

		await sut.ResolveAsync(_ => throw new InvalidOperationException("確認してはいけない"));

		this.ShouldUse(ThumbnailsOf(this.Current), this.Current, false);
		sut.AutomaticRelocation.ShouldBe(new ThumbnailFolderRelocation(ThumbnailsOf(this.Previous), ThumbnailsOf(this.Current), false, hasCurrent));
	}

	/// <summary>
	/// 前の保存先にサムネイルが残っている場合、利用者に確認し、選んだ場所を使うことを検証します。
	/// 一時ファイルのフォルダは、どちらを選んでも今の保存先に合わせます。
	/// </summary>
	/// <param name="hasCurrent">今の保存先にサムネイルがある場合は <c>true</c>。</param>
	/// <param name="keepsPrevious">前の保存先のものを使い続けることを選ぶ場合は <c>true</c>。</param>
	[Theory]
	[InlineData(true, true)]
	[InlineData(true, false)]
	[InlineData(false, true)]
	[InlineData(false, false)]
	public async Task Resolve_WithPreviousThumbnails_UsesChosenFolder(bool hasCurrent, bool keepsPrevious) {
		this.SetSavedFolders(this.Previous);
		AddThumbnail(this.Previous);
		if (hasCurrent) {
			AddThumbnail(this.Current);
		}
		using var sut = this.CreateSut(this.Current);
		ThumbnailFolderRelocation? confirmed = null;

		await sut.ResolveAsync(x => {
			confirmed = x;
			return Task.FromResult<bool?>(keepsPrevious);
		});

		confirmed.ShouldBe(new ThumbnailFolderRelocation(ThumbnailsOf(this.Previous), ThumbnailsOf(this.Current), true, hasCurrent));
		this.ShouldUse(ThumbnailsOf(keepsPrevious ? this.Previous : this.Current), this.Current, keepsPrevious);
		sut.AutomaticRelocation.ShouldBeNull();
	}

	/// <summary>
	/// 確認できなかった場合は設定を変えず、次の起動でもう一度確認することを検証します。
	/// </summary>
	[Fact]
	public async Task Resolve_WhenNotConfirmed_AsksAgainNextTime() {
		this.SetSavedFolders(this.Previous);
		AddThumbnail(this.Previous);
		using var sut = this.CreateSut(this.Current);

		await sut.ResolveAsync(_ => Task.FromResult<bool?>(null));

		this.ShouldUse(ThumbnailsOf(this.Previous), this.Previous, false);
		(await this.IsConfirmedAsync(this.Current)).ShouldBeTrue();
	}

	/// <summary>
	/// 前の保存先のものを使い続けることを選んだあとは、保存先がまた変わっても、そのサムネイルがある間は確認しないことを検証します。
	/// 見つからなくなった場合は、もう一度確認します。
	/// </summary>
	[Fact]
	public async Task Resolve_AfterKeepingPrevious_AsksOnlyWhenPreviousIsMissing() {
		this.SetSavedFolders(this.Previous);
		AddThumbnail(this.Previous);
		using (var sut = this.CreateSut(this.Current)) {
			await sut.ResolveAsync(_ => Task.FromResult<bool?>(true));
		}
		var next = Path.Combine(this._root, "next");

		(await this.IsConfirmedAsync(this.Current)).ShouldBeFalse();
		(await this.IsConfirmedAsync(next)).ShouldBeFalse();
		this.ShouldUse(ThumbnailsOf(this.Previous), next, true);

		TestFiles.DeleteDirectory(ThumbnailsOf(this.Previous));
		(await this.IsConfirmedAsync(next)).ShouldBeTrue();
	}

	/// <summary>
	/// 前の保存先のものを使い続けたあとで、その保存先に戻った場合、確認せずに一時ファイルのフォルダも戻ることを検証します。
	/// </summary>
	[Fact]
	public async Task Resolve_AfterKeepingPrevious_WhenMovedBack_RestoresDefault() {
		this.SetSavedFolders(this.Previous);
		AddThumbnail(this.Previous);
		using (var sut = this.CreateSut(this.Current)) {
			await sut.ResolveAsync(_ => Task.FromResult<bool?>(true));
		}

		(await this.IsConfirmedAsync(this.Previous)).ShouldBeFalse();

		this.ShouldUse(ThumbnailsOf(this.Previous), this.Previous, false);
	}

	/// <summary>
	/// 今の保存先を選んだあとは、確認しないことを検証します。
	/// </summary>
	[Fact]
	public async Task Resolve_AfterFollowing_DoesNotAskAgain() {
		this.SetSavedFolders(this.Previous);
		AddThumbnail(this.Previous);
		using (var sut = this.CreateSut(this.Current)) {
			await sut.ResolveAsync(_ => Task.FromResult<bool?>(false));
		}

		(await this.IsConfirmedAsync(this.Current)).ShouldBeFalse();
	}

	/// <summary>
	/// 今の保存先を指している場合と、利用者が指定したフォルダの場合は、確認も変更もしないことを検証します。
	/// </summary>
	/// <param name="thumbnailFolder">保存されていたサムネイルのフォルダ。</param>
	/// <param name="temporaryFolder">保存されていた一時フォルダ。</param>
	[Theory]
	[InlineData("current/thumbs", "current/temp")]
	[InlineData("previous/my-thumbs", "previous/temp")]
	[InlineData("previous/other/thumbs", "previous/temp")]
	public async Task Resolve_WithCurrentOrCustomFolder_ChangesNothing(string thumbnailFolder, string temporaryFolder) {
		var thumbnails = Path.Combine(this._root, thumbnailFolder);
		var temporary = Path.Combine(this._root, temporaryFolder);
		this._pathConfig.ThumbnailFolderPath.Value = thumbnails;
		this._pathConfig.TemporaryFolderPath.Value = temporary;
		Directory.CreateDirectory(Path.Combine(thumbnails, "300"));
		using var sut = this.CreateSut(this.Current);

		await sut.ResolveAsync(_ => throw new InvalidOperationException("確認してはいけない"));

		this._pathConfig.ThumbnailFolderPath.Value.ShouldBe(thumbnails);
		this._pathConfig.TemporaryFolderPath.Value.ShouldBe(temporary);
		sut.AutomaticRelocation.ShouldBeNull();
	}

	private static string ThumbnailsOf(string baseDirectory) {
		return Path.Combine(baseDirectory, "thumbs");
	}

	private static void AddThumbnail(string baseDirectory) {
		Directory.CreateDirectory(Path.Combine(ThumbnailsOf(baseDirectory), "300"));
	}

	private void SetSavedFolders(string baseDirectory) {
		this._pathConfig.FollowBaseDirectory(baseDirectory);
	}

	private void ShouldUse(string thumbnailFolder, string temporaryBaseDirectory, bool keepsPrevious) {
		this._pathConfig.ThumbnailFolderPath.Value.ShouldBe(thumbnailFolder);
		this._pathConfig.TemporaryFolderPath.Value.ShouldBe(Path.Combine(temporaryBaseDirectory, "temp"));
		this._pathConfig.KeepsPreviousThumbnails.Value.ShouldBe(keepsPrevious);
	}

	private async Task<bool> IsConfirmedAsync(string baseDirectory) {
		var isConfirmed = false;
		using var sut = this.CreateSut(baseDirectory);
		await sut.ResolveAsync(_ => {
			isConfirmed = true;
			return Task.FromResult<bool?>(null);
		});
		return isConfirmed;
	}

	private ThumbnailFolderRelocationService CreateSut(string baseDirectory) {
		return new(this._pathConfig, Mock.Of<IAppPathProvider>(x => x.BaseDirectory == baseDirectory), NullLogger<ThumbnailFolderRelocationService>.Instance);
	}
}