# SplitWire-Turkey Linux (`.deb`) — Detaylı Mimari ve Geçiş Dokümanı

Bu doküman, Windows için **C# (.NET 8) + WPF** ile geliştirilmiş **SplitWire-Turkey** projesinin; **C# (.NET 8) + Avalonia UI** arayüzü ve Linux-native arka plan motorlarıyla (`.deb` paketi olarak) Debian/Ubuntu tabanlı dağıtımlara taşınması için **uçtan uca teknik spesifikasyonu**, **split-tunneling kurallarını**, **paketleme mimarisini** ve **AI destekli geliştirme takvimini** içerir.

---

## 1. Kapsam, Hedef ve Kırmızı Çizgiler

1. **Arayüz Teknolojisi:** C# (.NET 8) + **Avalonia UI** (`net8.0`, X11 ve Wayland uyumlu).
2. **Katı Split-Tunneling (Yalnızca Discord Odaklı):**
   * Sistemin genel internet trafiği **asla** tünele sokulmaz.
   * **Oyun trafiği** (Steam, CS2, Valorant, LoL, Roblox oyun sunucuları vb.) tünele veya DPI kuyruğuna dahil edilmez; oyunlarda **+0 ms** gecikme korunur.
   * Yalnızca **Discord** (masaüstü uygulaması + ses UDP trafiği) ve kullanıcının açıkça işaretlediği **tarayıcılar** kapsama alınır.
3. **Çift Motorlu Arka Plan:**
   * **Motor 1 — `sing-box` + `wgcf` (WARP Split-Tunnel):** İSS fark etmeksizin Discord metin + ses kanallarını kesin açan, izole `tun` tabanlı tünel.
   * **Motor 2 — `Zapret` (`nfqws` + `nftables`):** Ekstra sunucu/tünel gecikmesi (**0 ms**) olmadan doğrudan paket manipülasyonu yapan DPI aşım motoru.
4. **Hedef Dağıtımlar:** Debian 12+, Ubuntu 22.04/24.04+, Linux Mint 21+, Pop!_OS, Pardus 23+ (`amd64` / `x86_64`).

---

## 2. Solution Mimarisi ve Mevcut Kodun Ayrıştırılması

Mevcut [SplitWireTurkey.csproj](file:///home/rico/Desktop/SplitWire-Turkey_V.deb/src/SplitWireTurkey/SplitWireTurkey.csproj) `net8.0-windows` hedeflediği için solution iki ana projeye bölünür:

```text
src/
├── SplitWireTurkey.Core/               # <TargetFramework>net8.0</TargetFramework> (Platform-bağımsız)
│   ├── Localization/
│   │   └── LanguageManager.cs          # Mevcut JSON dil yükleyici (tr, en, ru, es)
│   ├── Diagnostics/
│   │   ├── DiscordConnectionTester.cs  # MainWindow.DiscordConnectionTest.cs'den çıkarılacak
│   │   └── DnsHealthChecker.cs         # DoH (1.1.1.1 / 8.8.8.8) vs Sistem DNS karşılaştırması
│   ├── Config/
│   │   ├── SingBoxConfigBuilder.cs     # Yalnızca Discord split-tunnel JSON üreticisi
│   │   ├── WgcfManager.cs              # WARP kayıt / WARP+ lisans bağlama
│   │   └── ZapretProfileStore.cs       # XDG uyumlu profil & yıldızlı preset yönetimi
│   └── Helpers/
│       └── VersionHelper.cs
│
├── SplitWireTurkey.Linux/              # <TargetFramework>net8.0</TargetFramework> + Avalonia UI
│   ├── Views/                          # MainWindow.axaml ve alt görünümler
│   ├── ViewModels/                     # MVVM katmanı (ReactiveUI / CommunityToolkit.Mvvm)
│   ├── Services/
│   │   ├── LinuxServiceManager.cs      # systemctl & pkexec sarmalayıcısı
│   │   ├── SingBoxLinuxService.cs      # Motor 1 yaşam döngüsü
│   │   └── ZapretLinuxService.cs       # Motor 2 yaşam döngüsü
│   └── Assets/                         # İkonlar, Poppins & Montserrat fontları, res/Languages/
│
└── SplitWireTurkey.Tests/              # Birim & config doğrulama testleri (net8.0)
```

### Mevcut Dosyaların Dosya Bazlı Akıbeti

| Mevcut Dosya / Klasör | Durum | Linux Portundaki Karşılığı |
| :--- | :--- | :--- |
| [LanguageManager.cs](file:///home/rico/Desktop/SplitWire-Turkey_V.deb/src/SplitWireTurkey/LanguageManager.cs) | **Korunur** | `Core/Localization/` içine taşınır; `Resources/Languages/{tr,en,ru,es}.json` doğrudan kullanılır. |
| [VersionHelper.cs](file:///home/rico/Desktop/SplitWire-Turkey_V.deb/src/SplitWireTurkey/VersionHelper.cs) | **Korunur** | `Core/Helpers/` içine taşınır. |
| [MainWindow.DiscordConnectionTest.cs](file:///home/rico/Desktop/SplitWire-Turkey_V.deb/src/SplitWireTurkey/MainWindow.DiscordConnectionTest.cs) | **Taşınır** | `System.Windows` bağımlılığı kaldırılıp `Core/Diagnostics/` altına alınır. `discord.com`, `updates.discord.com`, `gateway.discord.gg` ve `162.159.x.x` kontrolü aynen çalışır. |
| [MainWindow.ZapretProfiles.cs](file:///home/rico/Desktop/SplitWire-Turkey_V.deb/src/SplitWireTurkey/MainWindow.ZapretProfiles.cs) | **Uyarlanır** | Kayıt yolu `%LOCALAPPDATA%\SplitWire-Turkey\Profiles` yerine `$XDG_CONFIG_HOME/splitwire-turkey/profiles/` (`~/.config/splitwire-turkey/profiles/`) yapılır. |
| [MainWindow.SingBoxTun.cs](file:///home/rico/Desktop/SplitWire-Turkey_V.deb/src/SplitWireTurkey/MainWindow.SingBoxTun.cs) | **Yeniden Yazılır** | `KnownDnsBlockIps` (`195.175.254.2`), `DiscordRanges` (`162.159.128.0/17`) ve `DetectDnsBlockIps` mantığı korunur; `sing-box.exe` + Windows Task Scheduler yerine Linux `sing-box` + `systemd` kullanılır. |
| [WireSockService.cs](file:///home/rico/Desktop/SplitWire-Turkey_V.deb/src/SplitWireTurkey/Services/WireSockService.cs) & `WireGuardService.cs` | **Kaldırılır** | WireSock (Windows NDIS driver) Linux'ta yoktur. İşlevi `SingBoxConfigBuilder` + `wgcf` tarafından devralınır. |
| `DroverShim/`, `Resources/goodbyedpi/`, `Resources/proxifyre/` | **Kaldırılır** | Windows DLL hijacking (`version.dll`) ve WinDivert Linux'ta geçersizdir. |
| `Resources/reset_dns_settings.ps1`, `*.bat` | **Kaldırılır** | Yerine `scripts/sw-singbox-start.sh` ve `scripts/sw-zapret-nft.sh` bash scriptleri gelir. |

---

## 3. Motor 1: `sing-box` + `wgcf` (WARP Split-Tunnel) Teknik Tasarımı

Bu modun amacı, Windows'taki **WireSock** deneyimini (sadece Discord tünellensin, oyunlar etkilenmesin) Linux'ta tek bir native binary (`sing-box`) ile birebir sağlamaktır.

### 3.1. `wgcf` ile WARP Profili Üretimi
1. Uygulama ilk kurulumda `~/.config/splitwire-turkey/wgcf/` dizininde `wgcf register --accept-tos` çalıştırır.
2. Opsiyonel olarak kullanıcı **WARP+ lisans anahtarı** girerse `wgcf-account.toml` içindeki `license_key` güncellenip `wgcf update` tetiklenir.
3. `wgcf generate` çıktısı olan `wgcf-profile.conf` ayrıştırılarak şu 4 alan alınır:
   * `PrivateKey`
   * `Address` (IPv4 `172.16.0.2/32` ve IPv6)
   * `Endpoint` (`engage.cloudflareclient.com:2408`)
   * `PublicKey` (Cloudflare peer public key)

### 3.2. Discord-Only `sing-box` Config Şablonu
Kritik nokta: `sing-box` TUN arayüzü (`sw-tun0`) açılır ama **varsayılan ağ geçidini (0.0.0.0/0) üzerine almaz**. Bunun yerine `inet4_route_address` ile yalnızca Discord IP bloğu + sahte/engel DNS IP'leri TUN'a çekilir, ayrıca `process_name` kuralıyla süreç bazlı filtreleme yapılır:

```json
{
  "log": { "level": "info", "output": "/var/log/splitwire-turkey/singbox.log" },
  "dns": {
    "servers": [
      { "tag": "dns-doh", "address": "https://1.1.1.1/dns-query", "detour": "warp-out" },
      { "tag": "dns-local", "address": "local", "detour": "direct-out" }
    ],
    "rules": [
      {
        "domain_suffix": ["discord.com", "discord.gg", "discordapp.com", "discordapp.net", "discord.media", "discordcdn.com"],
        "server": "dns-doh"
      }
    ],
    "final": "dns-local"
  },
  "inbounds": [
    {
      "type": "tun",
      "tag": "tun-in",
      "interface_name": "sw-tun0",
      "inet4_address": "172.19.0.1/30",
      "mtu": 1280,
      "auto_route": true,
      "strict_route": false,
      "inet4_route_address": [
        "162.159.128.0/17",
        "195.175.254.2/32"
      ],
      "stack": "system",
      "sniff": true
    }
  ],
  "outbounds": [
    {
      "type": "wireguard",
      "tag": "warp-out",
      "server": "engage.cloudflareclient.com",
      "server_port": 2408,
      "local_address": ["172.16.0.2/32"],
      "private_key": "<WGCF_PRIVATE_KEY>",
      "peer_public_key": "<WGCF_PEER_PUBLIC_KEY>",
      "mtu": 1280
    },
    { "type": "direct", "tag": "direct-out" },
    { "type": "dns", "tag": "dns-out" }
  ],
  "route": {
    "auto_detect_interface": true,
    "rules": [
      { "protocol": "dns", "outbound": "dns-out" },
      {
        "process_name": ["Discord", "DiscordPTB", "DiscordCanary", "vesktop", "armcord", "webcord"],
        "outbound": "warp-out"
      },
      {
        "domain_suffix": ["discord.com", "discord.gg", "discordapp.com", "discordapp.net", "discord.media", "discordcdn.com"],
        "outbound": "warp-out"
      },
      {
        "ip_cidr": ["162.159.128.0/17"],
        "outbound": "warp-out"
      }
    ],
    "final": "direct-out"
  }
}
```

> **Neden Oyunlar Etkilenmez?**
> 1. `inet4_route_address` sadece Discord Cloudflare aralığını (`162.159.128.0/17`) ve İSS DNS engel IP'sini (`195.175.254.2/32`) kernel routing tablosundan TUN'a çeker; diğer hiçbir IP bloğu TUN'a girmez.
> 2. `route.final` değeri `direct-out` olduğu için listede olmayan her süreç (Steam, CS2, Valorant, LoL vb.) doğrudan kullanıcının kendi ağ arayüzünden çıkar.
> 3. **Flatpak / Snap Discord Uyarısı:** Bazı sistemlerde sandbox içindeki Discord'un `process_name` alanı farklı görünebilir; `ip_cidr` (`162.159.128.0/17`) ve `domain_suffix` kuralları yedek olarak her türlü Discord paketini yakalar.

---

## 4. Motor 2: `Zapret` (`nfqws` + `nftables`) Teknik Tasarımı — *0 ms Modu*

Tünel/VPN kullanmadan doğrudan İSS DPI cihazını atlatmak için Zapret'in Linux-native **`nfqws`** daemon'ı kullanılır.

### 4.1. `nftables` Kural İzolasyonu
Tüm sistem trafiğini `NFQUEUE`'ya sokmak yerine, `scripts/sw-zapret-nft.sh` tarafından izole bir `inet splitwire` tablosu oluşturulur:
* Yalnızca **TCP 80, 443** ve **UDP 443, 50000-65535** (Discord ses aralığı) veya Zapret `hostlist` / `ipset` eşleşmeleri `queue num 200 bypass` kuyruğuna atılır.
* `bypass` bayrağı sayesinde `nfqws` servisi durduğunda veya çöktüğünde internet bağlantısı **asla kesilmez**.
* Servis durdurulduğunda (`ExecStopPost`) `nft delete table inet splitwire` çalıştırılarak sistem tamamen temizlenir.
* Oyun sunucularının UDP paketleri `nfqws` içinde ilk birkaç paket (cutoff) sonrası veya IP/port kuralıyla işlenmediği için **0 ms ek gecikme** oluşur.

### 4.2. Otomatik Kurulum (`blockcheck`) ve Profiller
* Hazır İSS profilleri (Türk Telekom, Superonline, Vodafone, Türksat Kablonet vb.) `nfqws` parametre formatıyla tanımlanır.
* Kullanıcı "Otomatik Kurulum" dediğinde her profil sırayla başlatılıp `DiscordConnectionTester` (`discord.com`, `gateway.discord.gg` TLS + DNS testi) çalıştırılır; ilk çalışan profil `~/.config/splitwire-turkey/profiles/` altına kaydedilir ve yıldızlanır.

---

## 5. Sistem Servisleri, Polkit Yetkilendirme ve XDG Standartları

### 5.1. `systemd` Birimleri (`/etc/systemd/system/`)
İki servis birbirini dışlayacak (`Conflicts=`) şekilde tanımlanır; kullanıcı bir modu başlattığında diğeri otomatik durdurulur:

* **`splitwire-singbox.service`:**
  * `Conflicts=splitwire-zapret.service`
  * `After=network-online.target`
  * `ExecStart=/usr/lib/splitwire-turkey/bin/sing-box run -c /etc/splitwire-turkey/singbox.json`
  * `Restart=on-failure`
* **`splitwire-zapret.service`:**
  * `Conflicts=splitwire-singbox.service`
  * `After=network-online.target`
  * `ExecStartPre=/usr/lib/splitwire-turkey/scripts/sw-zapret-nft.sh start`
  * `ExecStart=/usr/lib/splitwire-turkey/bin/nfqws --qnum=200 <PROFİL_PARAMETRELERİ>`
  * `ExecStopPost=/usr/lib/splitwire-turkey/scripts/sw-zapret-nft.sh stop`

### 5.2. Polkit (`pkexec`) Güvenlik Modeli
Wayland oturumlarında GUI'nin root olarak açılması ekran izin hatalarına yol açar. Bu nedenle:
* **Avalonia GUI** her zaman **normal kullanıcı haklarıyla** çalışır.
* Yalnızca `/etc/splitwire-turkey/` dizinine config yazma ve `systemctl start/stop/enable splitwire-*` işlemleri `/usr/lib/splitwire-turkey/scripts/sw-ctl.sh` üzerinden **`pkexec`** ile tetiklenir.
* `/usr/share/polkit-1/actions/com.splitwire.turkey.policy` dosyası ile kullanıcıya anlaşılır Türkçe/İngilizce yetki istemi gösterilir.

---

## 6. `.deb` Paket Yapısı ve Derleme Pipeline'ı

```text
splitwire-turkey_1.6.0_amd64/
├── DEBIAN/
│   ├── control        # Depends: systemd, iproute2, nftables, policykit-1, libfontconfig1, libx11-6
│   ├── postinst       # systemctl daemon-reload, /etc/splitwire-turkey ve /var/log/splitwire-turkey oluşturma
│   ├── prerm          # Kaldırma öncesi splitwire-singbox ve splitwire-zapret servislerini durdur/disable et
│   └── postrm         # purge durumunda /etc/splitwire-turkey temizliği
├── etc/systemd/system/
│   ├── splitwire-singbox.service
│   └── splitwire-zapret.service
├── usr/bin/
│   └── splitwire-turkey -> /usr/lib/splitwire-turkey/SplitWireTurkey.Linux
├── usr/lib/splitwire-turkey/
│   ├── SplitWireTurkey.Linux (+ .NET 8 self-contained dosyaları)
│   ├── res/Languages/{tr,en,ru,es}.json
│   ├── bin/{sing-box, wgcf, nfqws}
│   └── scripts/{sw-ctl.sh, sw-zapret-nft.sh}
└── usr/share/
    ├── applications/splitwire-turkey.desktop
    ├── icons/hicolor/128x128/apps/splitwire-turkey.png
    └── polkit-1/actions/com.splitwire.turkey.policy
```

Derleme komutu:
```bash
dotnet publish src/SplitWireTurkey.Linux/SplitWireTurkey.Linux.csproj -c Release -r linux-x64 --self-contained true -o dist/linux-x64
dpkg-deb --build --root-owner-group dist/deb-pkg dist/splitwire-turkey_1.6.0_amd64.deb
```

---

## 7. AI-Destekli Hızlı Geliştirme Takvimi ve Commit Yol Haritası

Kodlama ve paketleme kısımları AI yardımıyla hızla üretileceği için gerçekçi toplam süre **2 – 4 gün** olarak planlanmıştır:
* **1 – 2 Gün:** Kodlama, Avalonia UI dönüşümü, servis/config üreticileri ve `.deb` paketleme.
* **1 – 2 Gün:** Farklı İSS'lerde canlı Discord (metin + ses UDP), Flatpak/deb Discord ve oyun pingi (CS2/Valorant/LoL) saha testleri.

### Commit Bazlı Yol Haritası

| Faz | Commit | Mesaj & Kapsam | Kabul Kriteri (Done) | AI + Test Süresi |
| :--- | :--- | :--- | :--- | :--- |
| **Faz 1** | **C1** | `chore: split platform-agnostic logic into SplitWireTurkey.Core (net8.0)`<br>`LanguageManager`, `VersionHelper`, `DiscordConnectionTester`, profil modelleri Core'a taşınır. | `dotnet build` Linux'ta hatasız derlenir. | ~1 saat |
| **Faz 1** | **C2** | `feat(ui): scaffold SplitWireTurkey.Linux with Avalonia UI (.NET 8)`<br>Avalonia projesi, `Poppins`/`Montserrat` fontları, Dark/Light tema, çoklu dil bağlaması. | Pencere X11 ve Wayland'da açılır, TR/EN/RU/ES dil geçişi çalışır. | ~2 saat |
| **Faz 2** | **C3** | `feat(linux): add LinuxServiceManager with pkexec and systemd control`<br>`sw-ctl.sh` ve Polkit `.policy` dosyası yazılır. | GUI normal kullanıcıyla açılıp `pkexec` ile servis başlatabilir. | ~1.5 saat |
| **Faz 2** | **C4** | `feat(warp): implement WgcfManager for WARP/WARP+ provisioning on Linux`<br>`~/.config/splitwire-turkey/wgcf/` altında kayıt ve `wgcf-profile.conf` parse. | Geçerli WireGuard `PrivateKey`, `Address`, `PublicKey` üretilir. | ~1.5 saat |
| **Faz 2** | **C5** | `feat(singbox): add Discord-only SingBoxConfigBuilder and systemd unit`<br>Yalnızca Discord process/IP/domainlerini `warp-out`'a, kalan her şeyi `direct-out`'a atan config ve `splitwire-singbox.service`. | Discord metin + ses açılır; `curl ifconfig.me` kendi İSS IP'ni gösterir, oyun pingi +0 ms kalır. | ~3 saat |
| **Faz 3** | **C6** | `feat(zapret): add nftables queue script (sw-zapret-nft.sh) and nfqws service`<br>`inet splitwire` tablosu, `Conflicts=splitwire-singbox.service`, temiz `ExecStopPost`. | `nfqws` çalışırken ve durduğunda internet kopmaz; kurallar temiz silinir. | ~2 saat |
| **Faz 3** | **C7** | `feat(zapret): port ISP presets and automated Discord connection tester`<br>Hazır İSS profillerini deneyip çalışanı yıldızlı profil olarak kaydeden akış. | En az bir İSS profili otomatik testten geçip kalıcı kaydedilir. | ~2 saat |
| **Faz 4** | **C8** | `feat(ui): implement WARP Split-Tunnel, Zapret and Browser-list views`<br>Ana sekmeler, tarayıcı ekleme/çıkarma (Chrome, Firefox, Brave, Vivaldi), WARP+ key alanı. | Tüm butonlar arka plan servislerini ve config'i eksiksiz tetikler. | ~3 saat |
| **Faz 4** | **C9** | `feat(ui): add live systemd status polling, log viewer and DNS/Discord health check`<br>Aktif servis göstergesi, `/var/log/splitwire-turkey/` okuyucu ve onarım testi. | Kullanıcı tek ekranda servis durumunu ve test sonucunu görür. | ~1.5 saat |
| **Faz 5** | **C10** | `build(deb): add build-deb.sh, DEBIAN scripts, desktop entry and icons`<br>`sing-box`, `wgcf`, `nfqws` binary'leri + self-contained Avalonia çıktısı `.deb` yapılır. | `sudo apt install ./splitwire-turkey_*.deb` hatasız kurulur ve menüden açılır. | ~2 saat |
| **Faz 5** | **C11** | `ci: add GitHub Actions workflow to build and attach .deb artifacts`<br>`ubuntu-latest` üzerinde otomatik `.deb` derleme workflow'u. | Push/tag sonrası `.deb` artifact'ı üretilir. | ~1 saat |
| **Faz 5** | **C12** | `test: end-to-end verification on Ubuntu/Debian/Mint (voice, reboot, uninstall)`<br>Reboot sonrası otomatik başlangıç, oyun ping testi, `apt remove` temizliği. | Tüm saha testleri geçer, artık kural/servis kalmaz. | ~1 – 2 gün (canlı test) |
