namespace MediaDeck.Composition.Tables.Metadata;

/// <summary>
/// メタデータから読み取った撮影情報（撮影日時・カメラ・レンズ）。
/// </summary>
/// <param name="TakenTime">撮影日時（ローカル時刻）。読み取れない場合は <c>null</c>。</param>
/// <param name="CameraMake">カメラのメーカー。読み取れない場合は <c>null</c>。</param>
/// <param name="CameraModel">カメラの機種。読み取れない場合は <c>null</c>。</param>
/// <param name="LensModel">レンズの機種。読み取れない場合は <c>null</c>。</param>
public sealed record MediaCaptureInfo(DateTime? TakenTime, string? CameraMake, string? CameraModel, string? LensModel);