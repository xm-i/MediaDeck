using Microsoft.Extensions.DependencyInjection;

namespace MediaDeck.MediaItemTypes.Base;

/// <summary>
/// 依存関係を DI コンテナから受け取りつつ、DI スコープに追跡されないインスタンスを生成します。
/// </summary>
/// <remarks>
/// 破棄可能なオブジェクトを <c>GetRequiredService</c> で生成すると、スコープは自身が破棄されるまで参照を持ち続けます。
/// 一覧のファイルのように、スコープ（タブ）より短い寿命で大量に作り直すオブジェクトでは、破棄してもメモリが解放されません。
/// ここで生成したインスタンスは、呼び出し側が責任を持って破棄します。
/// </remarks>
/// <typeparam name="T">生成する型</typeparam>
internal static class UntrackedInstance<T> where T : class, IDisposable {
	private static readonly ObjectFactory<T> Factory = ActivatorUtilities.CreateFactory<T>(Type.EmptyTypes);

	/// <summary>
	/// 新しいインスタンスを生成します。
	/// </summary>
	/// <param name="serviceProvider">コンストラクターの依存関係を解決するサービスプロバイダー</param>
	/// <returns>生成したインスタンス。破棄の責任は呼び出し元にあります。</returns>
	public static T Create(IServiceProvider serviceProvider) {
		return Factory(serviceProvider, null);
	}
}