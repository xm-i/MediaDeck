using MediaDeck.Composition.Enum;
using MediaDeck.Core.Services.MetadataKeys;
using MediaDeck.ViewModels.Dialogs;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Dialogs;

/// <summary>
/// <see cref="MetadataComparisonDialogViewModel"/> のユニットテストクラスです。
/// </summary>
public class MetadataComparisonDialogViewModelTests {
	/// <summary>
	/// <see cref="MetadataComparisonDialogViewModel.LoadKeysAsync"/> 後に候補が件数順・部分一致・最大 50 件で絞り込まれることを確認します。
	/// </summary>
	[Fact]
	public async Task LoadKeysAsync_FiltersByPartialMatchAndCapsAt50() {
		var keys = Enumerable.Range(1, 60)
			.Select(i => new MetadataKeyCount { Key = $"Exif/Tag{i:D2}", Count = 100 - i })
			.ToArray();
		var provider = new Mock<IMetadataKeyProvider>();
		provider.Setup(x => x.GetKeysAsync(It.IsAny<CancellationToken>()))
			.ReturnsAsync(keys);

		using var vm = new MetadataComparisonDialogViewModel(new StubStringProvider(), provider.Object);
		await vm.LoadKeysAsync();

		vm.IsLoadingKeys.Value.ShouldBeFalse();
		vm.KeySuggestions.Value.Count.ShouldBe(50);
		vm.KeySuggestions.Value[0].ShouldBe("Exif/Tag01");
		vm.KeySuggestions.Value[49].ShouldBe("Exif/Tag50");

		vm.KeyText.Value = "tag5";
		vm.KeySuggestions.Value.ShouldBe([
			"Exif/Tag50",
			"Exif/Tag51",
			"Exif/Tag52",
			"Exif/Tag53",
			"Exif/Tag54",
			"Exif/Tag55",
			"Exif/Tag56",
			"Exif/Tag57",
			"Exif/Tag58",
			"Exif/Tag59",
		]);
	}

	/// <summary>
	/// <see cref="MetadataComparisonDialogViewModel.TryConfirm"/> が空の値を拒否し、確定時にキーをトリムすることを確認します。
	/// </summary>
	[Fact]
	public void TryConfirm_ValidatesValueAndTrimsKey() {
		var provider = new Mock<IMetadataKeyProvider>();
		using var vm = new MetadataComparisonDialogViewModel(new StubStringProvider(), provider.Object);

		vm.ValueText.Value = "   ";
		vm.TryConfirm(out var error).ShouldBeFalse();
		error.ShouldBe("PropertyComparisonDialog_Error_EnterValue");

		vm.KeyText.Value = "  Exif IFD0/Make  ";
		vm.SelectedOperator.Value = vm.OperatorItems.First(x => x.Value == SearchTypeComparison.Equal);
		vm.ValueText.Value = "Canon";

		vm.TryConfirm(out var okError).ShouldBeTrue();
		okError.ShouldBeNull();
		vm.ConfirmedKey.ShouldBe("Exif IFD0/Make");
		vm.ConfirmedOperator.ShouldBe(SearchTypeComparison.Equal);
		vm.ConfirmedValue.ShouldBe("Canon");
	}

	/// <summary>
	/// <see cref="MetadataComparisonDialogViewModel.LoadKeysAsync"/> の待機中に <see cref="MetadataComparisonDialogViewModel.Dispose"/> しても例外が発生せず、
	/// 渡された <see cref="CancellationToken"/> がキャンセルされ、二重破棄も安全であることを確認します。
	/// </summary>
	[Fact]
	public async Task LoadKeysAsync_DisposeWhileLoading_CancelsAndDoesNotThrow() {
		var tcs = new TaskCompletionSource<IReadOnlyList<MetadataKeyCount>>(TaskCreationOptions.RunContinuationsAsynchronously);
		CancellationToken capturedToken = default;
		var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

		var provider = new Mock<IMetadataKeyProvider>();
		provider.Setup(x => x.GetKeysAsync(It.IsAny<CancellationToken>()))
			.Returns((CancellationToken ct) => {
				capturedToken = ct;
				started.TrySetResult();
				return tcs.Task;
			});

		var vm = new MetadataComparisonDialogViewModel(new StubStringProvider(), provider.Object);
		var loadTask = vm.LoadKeysAsync();
		await started.Task.WaitAsync(TimeSpan.FromSeconds(5));

		vm.Dispose();
		capturedToken.IsCancellationRequested.ShouldBeTrue();

		// 待機中タスクが結果を返しても、破棄済みオブジェクトへアクセスして例外にならない
		tcs.SetResult([new MetadataKeyCount { Key = "Exif IFD0/Make", Count = 1 }]);
		await loadTask.WaitAsync(TimeSpan.FromSeconds(5));

		// 二重 Dispose でも例外にならない
		vm.Dispose();
	}
}