# victus-ctl

**OMEN Gaming Hub yerine hafif, reklamsız bir kontrol uygulaması — HP Victus dizüstüler için.**
*A lightweight, ad-free replacement for OMEN Gaming Hub on HP Victus laptops (Windows 11, .NET 8).*

Performans modu, fan eğrisi, OMEN tuşu ve oyun içi overlay; hepsi tek bir pencerede, hesap girişi ve reklam olmadan.

> ⚠️ **Resmî bir HP ürünü değildir.** HP, OMEN ve Victus, HP Inc.'in ticari markalarıdır. Bu proje HP ile bağlantılı değildir.
> Fan kontrolü donanımı doğrudan yönetir: yanlış kullanım bilgisayarı aşırı ısıtabilir. **Kullanım riski tamamen size aittir.**

---

## Özellikler

| Özellik | Ne yapar |
|---|---|
| **4 mod** | Eco · Quiet · Default · Performance — BIOS termal modu, Windows güç planı ve NVIDIA durumunu birlikte ayarlar |
| **OMEN tuşu** | Tek bas: Default ↔ Performance. Shift+OMEN: Quiet. Ctrl+OMEN: Eco. Alt+OMEN: oyun overlay'i aç/kapa. Numpad / + OMEN: fan Max ↔ Oto |
| **OMEN Hub'ı engelleme** | OMEN tuşu artık OMEN Hub'ı açmaz (isteğe bağlı) |
| **OMEN Hub'ı tamamen kapat** | Hub'ın arka plan programlarını ve HPOmenCap servisini durdurur (~390 MB RAM). Hub penceresini açınca geri çalışır |
| **Fan eğrisi** | Sıcaklık ve yüke göre otomatik fan; noktaları sürükleyerek düzenlenen eğri; manuel %0–100 |
| **Güvenlik** | 95 °C'de fanlar tam hıza çıkar; sıcaklık okunamazsa fanlar tam hıza çıkar; 50 °C üstünde fan %20'nin altına inmez |
| **Mod yazısı** | Mod değişince ekranda animasyonlu kısa bir yazı çıkar |
| **Oyun overlay'i** | CPU %/°C, GPU %/°C ve FPS; taşınabilir, tıklamaları geçirir |
| **Tepsi + pencere** | Tepsi simgesine tek tık: küçük panel. Çift tık: tam pencere |
| **Eco modu** | NVIDIA ekran kartını kapatıp pil ömrünü uzatır |
| **Simge seçimi** | **Ayarlar → Simge**: Gösterge (varsayılan) veya Victus. Seçim tepsi, görev çubuğu ve panelin hepsine uygulanır |

## Uyumluluk

- **Test edildiği cihaz:** HP Victus 16-e0xxx (Ryzen 5 5600H + RTX 3050 Ti), Windows 11.
- Diğer Victus / OMEN modelleri aynı HP BIOS arayüzünü (`hpqBIntM`) kullanıyorsa çalışabilir, **ama test edilmedi.**
- Önce [donanım testini](#donanım-testi-probe) çalıştırın.

### Neler doğrulandı, neler henüz değil

| Doğrulandı (gerçek donanımda) | Henüz denenmedi |
|---|---|
| OMEN tuşu; Shift, Ctrl, Alt ile | Numpad / + OMEN (fan Max) |
| Mod değiştirme, mod yazısı | Eco modunda uzun süreli kullanım |
| OMEN Hub'ı engelleme | Başka cihaz modelleri |
| Fan kontrolü ve kalibrasyon (≈4500 rpm tavan) | |
| CPU/GPU sıcaklık ve yük okuma | |
| FPS ölçümü (tarayıcıda ve oyunda) | |
| Eco modu: NVIDIA kapanıp geri açılıyor | |

## Kurulum

**Gerekenler:** Windows 11 (Windows 10 denenmedi), [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0), yönetici hakları. WebView2 Windows 11'de hazır gelir.

```powershell
git clone https://github.com/ahmetdanis99/victus-ctl.git
cd victus-ctl
dotnet build src/VictusCtl -c Release
Start-Process .\src\VictusCtl\bin\Release\net8.0-windows\victus-ctl.exe
```

Program yönetici izniyle açılır (BIOS'a yazmak için gerekli). Windows izin isterse **Evet** deyin.

**Windows ile başlatmak:** Panelde **Ayarlar → Windows ile başlat**'ı açın. Program açılışta gizli olarak tepsiye yerleşir.

## Kullanım

### Kısayollar

| Tuşlar | Ne yapar |
|---|---|
| OMEN | Default ↔ Performance |
| Shift + OMEN | Quiet |
| Ctrl + OMEN | Eco (NVIDIA kapanır, açık programlar varsa önce sorar) |
| Alt + OMEN | Oyun overlay'ini aç / kapat |
| Numpad / + OMEN | Fan Max ↔ Oto (fan kontrolü açıkken; önce / basılı, sonra OMEN) |

### Modlar

| Mod | BIOS termal modu | NVIDIA | Fan eğrisi | Güç planı |
|---|---|---|---|---|
| Eco | Quiet | **Kapalı** | Sessiz | Güç tasarrufu |
| Quiet | Quiet | Açık | Sessiz | Dengeli |
| Default | Default | Açık | Normal | Dengeli |
| Performance | Performance | Açık | Agresif | Yüksek performans |

### Fan kontrolü

Fan kontrolü **varsayılan olarak kapalıdır**; kapalıyken fanları BIOS yönetir.

Açmak için: pencerede **Fan kontrolü** anahtarı → uyarıyı onaylayın. Ardından:

- **Oto:** Seçili modun eğrisi kullanılır. Grafikteki noktaları fareyle veya ok tuşlarıyla taşıyın.
- **Manuel:** Fan hızını kaydırıcıyla sabitleyin.
- **Max:** Fanlar tam hızda (≈4500 rpm).

Güvenlik kuralları her zaman açıktır:

- **95 °C** → fanlar tam hız; 85 °C'nin altına inince normale döner.
- **50 °C altı** → fan durabilir. **50 °C üstü** → en az %20.
- Sıcaklık okunamazsa veya bir hata olursa → fanlar tam hız.
- Programdan **Çıkış** yapınca → fanlar tam hız (BIOS'a güvenli geri dönüş henüz doğrulanmadı; yeniden başlatınca normale döner).

> ❗ Fan kontrolü açıkken programı Görev Yöneticisi'nden **zorla kapatmayın**: fanlar son ayarda kalır.

### Oyun overlay'i

**Alt + OMEN** ile açın. Taşımak için: **Ayarlar → Overlay'i taşı** → sürükleyin → çift tıklayın. Saydamlık: **Ayarlar → Opaklık**.

Sınırlar: FPS yalnızca DirectX 9/11/12 oyunlarında ölçülür (Vulkan/OpenGL değil). Overlay, *exclusive* tam ekran oyunlarda görünmez; pencereli veya kenarlıksız tam ekranda görünür.

## Donanım testi (probe)

Yeni bir cihazda önce bunu çalıştırın. Bilgisayar **boştayken** ve sıcaklık **80 °C'nin altındayken** yapın.

```powershell
victus-ctl.exe probe status   # sadece okur: fan hızı, sıcaklık (güvenli)
victus-ctl.exe probe key      # OMEN tuşunun sinyalini test eder (güvenli)
victus-ctl.exe probe fps      # FPS ölçümünü test eder (güvenli)
victus-ctl.exe probe fancal   # fan kalibrasyonu: fanları 2000–5000 rpm'e ayarlar
victus-ctl.exe probe          # tam test (BIOS'a yazar)
```

Sonuçlar exe'nin yanındaki `probe-log.txt` dosyasına yazılır. Yazma testleri sıcaklık okunamıyorsa veya 80 °C'yi geçiyorsa çalışmaz.

## Ayarlar ve dosyalar

| Dosya | İçerik |
|---|---|
| `%APPDATA%\victus-ctl\config.json` | Mod, fan eğrileri, overlay konumu, ayarlar |
| `%APPDATA%\victus-ctl\fan.log` | Gönderilen fan komutlarının kaydı |

## Kaldırma

1. Panelde **Windows ile başlat**'ı kapatın (veya: `schtasks /delete /tn victus-ctl /f`).
2. Tepsi simgesi → **Çıkış**.
3. Klasörü ve `%APPDATA%\victus-ctl` klasörünü silin.
4. Bilgisayarı yeniden başlatın (fanlar BIOS kontrolüne döner).

## Geliştirme

```powershell
dotnet test
```

```
src/VictusCtl/
  Core/      modlar, fan kontrolü, eğriler, ayarlar (donanımsız, testli)
  Hardware/  HP BIOS (WMI), sensörler, NVIDIA, FPS, probe
  Input/     OMEN tuşu dinleyicisi
  UI/        tepsi, pencere (WebView2), mod yazısı, overlay
  Web/       panel.html (arayüz)
tests/VictusCtl.Tests/
```

Arayüz tek bir `panel.html` dosyasıdır; tarayıcıda sahte verilerle açılabilir: `panel.html?mock`.

## Teşekkür

HP BIOS komutları, Linux `hp-wmi` sürücüsü ve [OmenMon](https://github.com/OmenMon/OmenMon) projesindeki çalışmalardan öğrenildi.

