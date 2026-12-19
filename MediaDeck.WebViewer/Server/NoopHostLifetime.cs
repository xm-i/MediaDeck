using Microsoft.Extensions.Hosting;

namespace MediaDeck.WebViewer.Server;

/// <summary>
/// 何もしないホストの有効期間管理。
/// </summary>
/// <remarks>
/// 既定のコンソール用の有効期間管理は Ctrl+C やプロセス終了のイベントを購読し、終了時にホストの停止を待ってプロセスの終了を遅らせるため、
/// アプリ本体の終了処理と競合しないよう、開始・停止はアプリ側から明示的に行います。
/// </remarks>
internal sealed class NoopHostLifetime : IHostLifetime {
	/// <inheritdoc />
	public Task WaitForStartAsync(CancellationToken cancellationToken) {
		return Task.CompletedTask;
	}

	/// <inheritdoc />
	public Task StopAsync(CancellationToken cancellationToken) {
		return Task.CompletedTask;
	}
}