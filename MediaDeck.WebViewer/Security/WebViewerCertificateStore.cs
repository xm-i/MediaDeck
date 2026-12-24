using System.Security.Cryptography.X509Certificates;

namespace MediaDeck.WebViewer.Security;

/// <summary>
/// HTTPS で使う証明書を、現在のユーザーの Windows 証明書ストア（個人）に保存・取得するストア
/// </summary>
/// <remarks>
/// 秘密鍵をファイルやアプリの設定に平文で残さないよう、証明書ストアに保存して設定には拇印だけを記録します。
/// </remarks>
[Inject(InjectServiceLifetime.Singleton)]
internal sealed class WebViewerCertificateStore {
	/// <summary>
	/// MediaDeck が保存した証明書に付けるフレンドリ名。置き換えたときに削除してよい証明書かどうかの判定に使う
	/// </summary>
	public const string FriendlyName = "MediaDeck Web Viewer";

	/// <summary>
	/// 拇印で証明書を探します。
	/// </summary>
	/// <param name="thumbprint">拇印</param>
	/// <returns>秘密鍵付きの証明書。見つからない、または秘密鍵がない場合は <c>null</c></returns>
	public X509Certificate2? Find(string thumbprint) {
		if (string.IsNullOrWhiteSpace(thumbprint)) {
			return null;
		}
		using var store = new X509Store(StoreName.My, StoreLocation.CurrentUser);
		store.Open(OpenFlags.ReadOnly | OpenFlags.OpenExistingOnly);
		var found = store.Certificates.Find(X509FindType.FindByThumbprint, thumbprint, false);
		X509Certificate2? result = null;
		foreach (var certificate in found) {
			if (result == null && certificate.HasPrivateKey) {
				result = certificate;
			} else {
				certificate.Dispose();
			}
		}
		return result;
	}

	/// <summary>
	/// 証明書を秘密鍵ごと保存します。同じ証明書が秘密鍵付きですでにある場合はそのまま使います。
	/// </summary>
	/// <param name="certificate">秘密鍵付きの証明書</param>
	/// <returns>保存した証明書の拇印</returns>
	public string Install(X509Certificate2 certificate) {
		// PEM から読み込んだ鍵や一時的な鍵は Windows の TLS（SChannel）で使えないため、PFX を経由して永続化する
		var pfx = certificate.Export(X509ContentType.Pkcs12);
		using var persisted = X509CertificateLoader.LoadPkcs12(pfx, null, X509KeyStorageFlags.PersistKeySet | X509KeyStorageFlags.UserKeySet);
		using var store = new X509Store(StoreName.My, StoreLocation.CurrentUser);
		store.Open(OpenFlags.ReadWrite);
		var existing = store.Certificates.Find(X509FindType.FindByThumbprint, persisted.Thumbprint, false);
		var isNew = existing.Count == 0;
		var hasKeyedCopy = existing.Any(x => x.HasPrivateKey);
		foreach (var item in existing) {
			item.Dispose();
		}
		if (hasKeyedCopy) {
			return persisted.Thumbprint;
		}
		// 利用者が元から持っていた証明書（秘密鍵なし）に鍵を付け直す場合は、削除対象にしないようフレンドリ名を付けない
		if (isNew && OperatingSystem.IsWindows()) {
			persisted.FriendlyName = FriendlyName;
		}
		store.Add(persisted);
		return persisted.Thumbprint;
	}

	/// <summary>
	/// MediaDeck が保存した証明書であれば削除します。利用者が元から持っていた証明書は削除しません。
	/// </summary>
	/// <param name="thumbprint">拇印</param>
	public void RemoveIfOwned(string thumbprint) {
		if (string.IsNullOrWhiteSpace(thumbprint)) {
			return;
		}
		using var store = new X509Store(StoreName.My, StoreLocation.CurrentUser);
		store.Open(OpenFlags.ReadWrite | OpenFlags.OpenExistingOnly);
		var found = store.Certificates.Find(X509FindType.FindByThumbprint, thumbprint, false);
		foreach (var certificate in found) {
			if (OperatingSystem.IsWindows() && certificate.FriendlyName == FriendlyName) {
				store.Remove(certificate);
			}
			certificate.Dispose();
		}
	}
}