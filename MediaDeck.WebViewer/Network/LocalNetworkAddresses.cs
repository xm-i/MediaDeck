using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace MediaDeck.WebViewer.Network;

/// <summary>
/// LAN 内のアドレスの判定と、この PC の LAN 内アドレスの取得を行うヘルパー
/// </summary>
internal static class LocalNetworkAddresses {
	/// <summary>
	/// IPv6 のアドレスのうち、同じネットワークかどうかを表す先頭部分（/64）のバイト数
	/// </summary>
	private const int IPv6SubnetPrefixByteLength = 8;

	/// <summary>
	/// 接続元のアドレスが同一 LAN 内（プライベートアドレス・リンクローカル・ループバック）かどうかを判定します。
	/// IPv6 では LAN 内の端末どうしでもグローバルアドレスで通信することがあるため、接続を受けたこの PC のアドレスと同じネットワークのものも LAN 内とみなします。
	/// </summary>
	/// <remarks>
	/// ルーターのポート開放などでインターネット側から届いた接続を拒否するために使います。
	/// </remarks>
	/// <param name="address">接続元のアドレス</param>
	/// <param name="receivedAddress">接続を受けたこの PC のアドレス</param>
	/// <returns>LAN 内のアドレスであれば true</returns>
	public static bool IsLocalNetworkAddress(IPAddress? address, IPAddress? receivedAddress) {
		if (address == null) {
			return false;
		}
		if (address.IsIPv4MappedToIPv6) {
			address = address.MapToIPv4();
		}
		if (IPAddress.IsLoopback(address)) {
			return true;
		}
		return address.AddressFamily switch {
			AddressFamily.InterNetwork => IsPrivateIPv4(address) || IsLinkLocalIPv4(address),
			AddressFamily.InterNetworkV6 => address.IsIPv6LinkLocal || address.IsIPv6UniqueLocal || address.IsIPv6SiteLocal || IsSameIPv6Subnet(address, receivedAddress),
			_ => false
		};
	}

	/// <summary>
	/// 2 つの IPv6 アドレスの先頭 64 ビットが同じ（同じネットワークにある）かどうかを判定します。
	/// </summary>
	/// <remarks>
	/// Teredo（IPv4 のネットワークを越えて IPv6 を使う仕組み）では、離れた場所の端末どうしでも先頭 64 ビットが同じになるため除きます。
	/// </remarks>
	/// <param name="address">IPv6 アドレス</param>
	/// <param name="other">比べるアドレス</param>
	/// <returns>同じネットワークであれば true</returns>
	private static bool IsSameIPv6Subnet(IPAddress address, IPAddress? other) {
		if (other is not { AddressFamily: AddressFamily.InterNetworkV6 } || address.IsIPv6Teredo) {
			return false;
		}
		return address.GetAddressBytes().AsSpan(0, IPv6SubnetPrefixByteLength).SequenceEqual(other.GetAddressBytes().AsSpan(0, IPv6SubnetPrefixByteLength));
	}

	/// <summary>
	/// IPv4 のプライベートアドレス（10.0.0.0/8、172.16.0.0/12、192.168.0.0/16）かどうかを判定します。
	/// </summary>
	/// <param name="address">IPv4 アドレス</param>
	/// <returns>プライベートアドレスであれば true</returns>
	public static bool IsPrivateIPv4(IPAddress address) {
		if (address.AddressFamily != AddressFamily.InterNetwork) {
			return false;
		}
		var bytes = address.GetAddressBytes();
		return bytes[0] == 10
			|| (bytes[0] == 172 && bytes[1] is >= 16 and <= 31)
			|| (bytes[0] == 192 && bytes[1] == 168);
	}

	/// <summary>
	/// IPv4 のリンクローカルアドレス（169.254.0.0/16）かどうかを判定します。
	/// </summary>
	/// <param name="address">IPv4 アドレス</param>
	/// <returns>リンクローカルアドレスであれば true</returns>
	private static bool IsLinkLocalIPv4(IPAddress address) {
		var bytes = address.GetAddressBytes();
		return bytes[0] == 169 && bytes[1] == 254;
	}

	/// <summary>
	/// この PC の LAN 内の IPv4 アドレスを、接続先として使われやすい順に取得します。
	/// </summary>
	/// <remarks>
	/// 仮想マシン用などの内部ネットワークのアダプターより、既定のゲートウェイを持つアダプター（家庭の LAN につながっているもの）を優先します。
	/// </remarks>
	/// <returns>IPv4 アドレスの一覧。見つからない場合は空</returns>
	public static IReadOnlyList<IPAddress> GetLanIPv4Addresses() {
		var candidates = new List<(IPAddress Address, bool HasGateway, int InterfaceOrder)>();
		NetworkInterface[] interfaces;
		try {
			interfaces = NetworkInterface.GetAllNetworkInterfaces();
		} catch (NetworkInformationException) {
			return [];
		}

		for (var i = 0; i < interfaces.Length; i++) {
			var networkInterface = interfaces[i];
			if (networkInterface.OperationalStatus != OperationalStatus.Up
				|| networkInterface.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) {
				continue;
			}
			IPInterfaceProperties properties;
			try {
				properties = networkInterface.GetIPProperties();
			} catch (NetworkInformationException) {
				continue;
			}
			var hasGateway = properties.GatewayAddresses.Any(x => x.Address.AddressFamily == AddressFamily.InterNetwork && !x.Address.Equals(IPAddress.Any));
			foreach (var unicast in properties.UnicastAddresses) {
				if (IsPrivateIPv4(unicast.Address)) {
					candidates.Add((unicast.Address, hasGateway, i));
				}
			}
		}

		return OrderCandidates(candidates);
	}

	/// <summary>
	/// アドレスの候補を、ゲートウェイを持つアダプターのものを先にして並べ、重複を除きます。
	/// </summary>
	/// <param name="candidates">候補（アドレス・ゲートウェイの有無・アダプターの列挙順）</param>
	/// <returns>並べ替えたアドレスの一覧</returns>
	internal static IReadOnlyList<IPAddress> OrderCandidates(IEnumerable<(IPAddress Address, bool HasGateway, int InterfaceOrder)> candidates) {
		return candidates
			.OrderByDescending(x => x.HasGateway)
			.ThenBy(x => x.InterfaceOrder)
			.Select(x => x.Address)
			.Distinct()
			.ToList();
	}
}