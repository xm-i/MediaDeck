using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Tables.Metadata;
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

		vm.UpdateKeyFilter("tag5");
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
		vm.SelectedOperator.Value = vm.OperatorItems.Value.First(x => x.Value == SearchTypeComparison.Equal);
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

	/// <summary>
	/// 選択したキーに応じて演算子・入力 UI モード・単位が切り替わり、各型で <see cref="MetadataComparisonDialogViewModel.TryConfirm"/> が検証を行うことを確認します。
	/// </summary>
	[Fact]
	public void KeyChange_SwitchesInputModeOperatorsAndValidation() {
		var provider = new Mock<IMetadataKeyProvider>();
		using var vm = new MetadataComparisonDialogViewModel(new StubStringProvider(), provider.Object);

		// 初期状態はテキスト
		vm.CurrentValueKind.Value.ShouldBe(MetadataValueKind.Text);
		vm.IsTextInput.Value.ShouldBeTrue();
		vm.OperatorItems.Value.Select(x => x.Value).ShouldBe([SearchTypeComparison.Contains, SearchTypeComparison.Equal]);

		// 整数キー（ISO）
		vm.KeyText.Value = "Exif SubIFD/ISO Speed Ratings";
		vm.CurrentValueKind.Value.ShouldBe(MetadataValueKind.Integer);
		vm.IsNumberInput.Value.ShouldBeTrue();
		vm.IsTextInput.Value.ShouldBeFalse();
		vm.HasUnit.Value.ShouldBeFalse();
		vm.OperatorItems.Value.Select(x => x.Value).ShouldContain(SearchTypeComparison.GreaterThanOrEqual);

		vm.NumberValue.Value = 1.5;
		vm.TryConfirm(out var intError).ShouldBeFalse();
		intError.ShouldBe("MetadataComparisonDialog_Error_CannotParseInteger");

		vm.NumberValue.Value = 1600;
		vm.SelectedOperator.Value = vm.OperatorItems.Value.First(x => x.Value == SearchTypeComparison.GreaterThanOrEqual);
		vm.TryConfirm(out _).ShouldBeTrue();
		vm.ConfirmedValue.ShouldBe("1600");

		// 単位付き小数キー（Focal Length）
		vm.KeyText.Value = "Exif SubIFD/Focal Length";
		vm.CurrentValueKind.Value.ShouldBe(MetadataValueKind.Decimal);
		vm.IsNumberInput.Value.ShouldBeTrue();
		vm.HasUnit.Value.ShouldBeTrue();
		vm.UnitText.Value.ShouldBe("mm");
		// 直前の演算子 >= が維持される
		vm.SelectedOperator.Value?.Value.ShouldBe(SearchTypeComparison.GreaterThanOrEqual);

		// シャッター速度キー（Exposure Time）
		vm.KeyText.Value = "Exif SubIFD/Exposure Time";
		vm.CurrentValueKind.Value.ShouldBe(MetadataValueKind.ExposureTime);
		vm.IsExposureTimeInput.Value.ShouldBeTrue();
		vm.ValueText.Value = "invalid";
		vm.TryConfirm(out var expError).ShouldBeFalse();
		expError.ShouldBe("MetadataComparisonDialog_Error_CannotParseExposureTime");
		vm.ValueText.Value = "1/250";
		vm.TryConfirm(out _).ShouldBeTrue();
		vm.ConfirmedValue.ShouldBe("1/250");

		// 日時キー
		vm.KeyText.Value = "Exif SubIFD/Date/Time Original";
		vm.CurrentValueKind.Value.ShouldBe(MetadataValueKind.DateTime);
		vm.IsDateTimeInput.Value.ShouldBeTrue();
		vm.TryConfirm(out var dateError).ShouldBeFalse();
		dateError.ShouldBe("MetadataComparisonDialog_Error_CannotParseDate");
		vm.DateTimeValue.Value = new DateTimeOffset(2024, 5, 1, 0, 0, 0, TimeSpan.Zero);
		vm.TryConfirm(out _).ShouldBeTrue();
		vm.ConfirmedValue.ShouldBe("2024-05-01");
	}

	/// <summary>
	/// テキスト型の既知キーを選んだときに値候補を取得・絞り込みできることを確認します。
	/// </summary>
	[Fact]
	public async Task TextKnownKey_LoadsAndFiltersValueSuggestions() {
		var provider = new Mock<IMetadataKeyProvider>();
		provider.Setup(x => x.GetKeysAsync(It.IsAny<CancellationToken>()))
			.ReturnsAsync([
				new MetadataKeyCount { Key = "Exif IFD0/Make", Count = 10 },
				new MetadataKeyCount { Key = "Exif SubIFD/ISO Speed Ratings", Count = 10 },
			]);

		var tcs = new TaskCompletionSource<IReadOnlyList<MetadataValueCount>>(TaskCreationOptions.RunContinuationsAsynchronously);
		provider.Setup(x => x.GetValuesAsync("Exif IFD0/Make", It.IsAny<CancellationToken>()))
			.Returns(tcs.Task);

		using var vm = new MetadataComparisonDialogViewModel(new StubStringProvider(), provider.Object);
		await vm.LoadKeysAsync();

		// 一致しない途中入力では値クエリを走らせない
		vm.KeyText.Value = "Exif IFD0/Ma";
		provider.Verify(x => x.GetValuesAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);

		// テキスト型の完全一致キーで読み込みが始まる
		vm.KeyText.Value = "Exif IFD0/Make";
		vm.IsLoadingValues.Value.ShouldBeTrue();

		tcs.SetResult([
			new MetadataValueCount { Value = "Canon", Count = 8 },
			new MetadataValueCount { Value = "NIKON CORPORATION", Count = 2 },
		]);
		// LoadValuesAsync の継続完了を待つ
		var deadline = DateTime.UtcNow.AddSeconds(5);
		while (vm.IsLoadingValues.Value && DateTime.UtcNow < deadline) {
			await Task.Delay(10);
		}

		vm.IsLoadingValues.Value.ShouldBeFalse();
		vm.ValueSuggestions.Value.ShouldBe(["Canon", "NIKON CORPORATION"]);

		vm.UpdateValueFilter("nik");
		vm.ValueSuggestions.Value.ShouldBe(["NIKON CORPORATION"]);

		// ValueText だけの変更では候補が絞り込まれないことを確認する
		vm.UpdateValueFilter(string.Empty);
		vm.ValueSuggestions.Value.ShouldBe(["Canon", "NIKON CORPORATION"]);
		vm.ValueText.Value = "Canon";
		vm.ValueSuggestions.Value.ShouldBe(["Canon", "NIKON CORPORATION"]);

		// 数値キーへ切り替えると値候補はクリアされ、GetValuesAsync は呼ばれない
		vm.KeyText.Value = "Exif SubIFD/ISO Speed Ratings";
		vm.ValueSuggestions.Value.ShouldBeEmpty();
		provider.Verify(x => x.GetValuesAsync("Exif SubIFD/ISO Speed Ratings", It.IsAny<CancellationToken>()), Times.Never);
	}

	/// <summary>
	/// 矢印キーによる候補ハイライト等で <see cref="MetadataComparisonDialogViewModel.KeyText"/> のみが変更された場合、
	/// <see cref="MetadataComparisonDialogViewModel.KeySuggestions"/> が再絞り込みされないことを確認します。
	/// </summary>
	[Fact]
	public async Task KeyTextChangeWithoutUserInput_DoesNotNarrowSuggestions() {
		var provider = new Mock<IMetadataKeyProvider>();
		provider.Setup(x => x.GetKeysAsync(It.IsAny<CancellationToken>()))
			.ReturnsAsync([
				new MetadataKeyCount { Key = "Exif IFD0/Make", Count = 10 },
				new MetadataKeyCount { Key = "Exif IFD0/Model", Count = 8 },
				new MetadataKeyCount { Key = "Exif SubIFD/ISO Speed Ratings", Count = 5 },
			]);
		provider.Setup(x => x.GetValuesAsync("Exif IFD0/Make", It.IsAny<CancellationToken>()))
			.ReturnsAsync([]);

		using var vm = new MetadataComparisonDialogViewModel(new StubStringProvider(), provider.Object);
		await vm.LoadKeysAsync();

		vm.KeySuggestions.Value.ShouldBe([
			"Exif IFD0/Make",
			"Exif IFD0/Model",
			"Exif SubIFD/ISO Speed Ratings",
		]);

		// KeyText 変更（矢印キー選択相当）では候補リストが維持される
		vm.KeyText.Value = "Exif IFD0/Make";
		vm.KeySuggestions.Value.ShouldBe([
			"Exif IFD0/Make",
			"Exif IFD0/Model",
			"Exif SubIFD/ISO Speed Ratings",
		]);

		// ユーザー入力相当の UpdateKeyFilter を呼ぶと絞り込まれる
		vm.UpdateKeyFilter("model");
		vm.KeySuggestions.Value.ShouldBe(["Exif IFD0/Model"]);
	}
}