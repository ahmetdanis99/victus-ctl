## victus-ctl 1.0.13 — Windows

OMEN Gaming Hub yerine hafif, reklamsız kontrol uygulaması (HP Victus).

### Düzeltmeler (1.0.13)
- CPU yüzdesi işlemcinin saat hızına göre yanlış gösteriliyordu; artık gerçek kullanımı gösteriyor

### Yenilikler (1.0.12)
- **Fan Max:** Oto ve Manuel'in yanında Max düğmesi. Kısayolu: **numpad / basılıyken OMEN** (Max ↔ Oto)
- **Ayarlar menüsü:** ayarlar artık sol alttaki düğmeyle açılıp kapanıyor, simge seçimi de içinde
- **Overlay opaklığı:** Ayarlar'dan %20–100 arası ayarlanır

### Düzeltmeler (1.0.12)
- Overlay oyunda FPS'i yanlış gösteriyordu; artık gerçek kare hızını gösteriyor
- Program Eco modunda takılı kalabiliyordu
- Manuel fandan Oto'ya dönünce fanlar eski hızda takılı kalıyordu

### Kurulum (Windows 11, x64)
1. Aşağıdan **victus-ctl-setup-1.0.13.exe** dosyasını indirin.
2. Çalıştırın. Windows "bilinmeyen yayımcı" uyarısı gösterirse: **Ek bilgi → Yine de çalıştır** (dosya imzasız).
3. Kurulum yönetici izni ister (BIOS erişimi için gerekli).

.NET kurulu olmasına gerek yok; her şey exe'nin içinde.

### Neler var
- 4 mod: Eco · Quiet · Default · Performance
- OMEN tuşu: Default ↔ Performance · Shift: Quiet · Ctrl: Eco · Alt: oyun overlay'i · Numpad /: fan Max
- OMEN tuşu OMEN Hub'ı açmaz
- Sıcaklık ve yüke göre fan eğrisi (sürüklenerek düzenlenir), manuel fan, 95 °C güvenlik kuralı
- Oyun overlay'i: CPU/GPU yük ve sıcaklık, FPS (taşınabilir)
- Simge seçimi: Gösterge veya Victus

### Bilinen sınırlar
- Yalnızca HP Victus 16-e0xxx üzerinde test edildi.
- Eco modunda uzun süreli kullanım test edilmedi. Oyun açıkken Eco'ya geçmeyin.
- FPS yalnızca DirectX 9/11/12 oyunlarında ölçülür.
- Fan kontrolü deneyseldir ve varsayılan olarak kapalıdır. Kullanım riski size aittir.

Resmî bir HP ürünü değildir. HP, OMEN ve Victus, HP Inc.'in ticari markalarıdır.
