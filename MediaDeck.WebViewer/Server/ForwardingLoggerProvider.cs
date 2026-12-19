using Microsoft.Extensions.Logging;

namespace MediaDeck.WebViewer.Server;

/// <summary>
/// Web サーバー内部のログを、アプリ本体のロガー（Serilog）へ転送するプロバイダー
/// </summary>
/// <remarks>
/// サーバーの破棄時にこのプロバイダーも破棄されますが、アプリ本体のロガーファクトリーは破棄しません。
/// </remarks>
/// <param name="loggerFactory">転送先のロガーファクトリー</param>
internal sealed class ForwardingLoggerProvider(ILoggerFactory loggerFactory) : ILoggerProvider {
	/// <inheritdoc />
	public ILogger CreateLogger(string categoryName) {
		return loggerFactory.CreateLogger(categoryName);
	}

	/// <inheritdoc />
	public void Dispose() {
		// 転送先のロガーファクトリーはアプリ本体が管理するため、ここでは破棄しない
	}
}