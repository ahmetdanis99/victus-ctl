## victus-ctl 1.0.8 — Windows

OMEN Gaming Hub yerine hafif, reklamsız kontrol uygulaması (HP Victus).

### Yenilikler (1.0.8)
- **OMEN Hub'ı tamamen kapat** ayarı: Hub'ın arka plan programlarını ve HPOmenCap servisini durdurur (~390 MB RAM). Hub penceresini açınca geri çalışır
- Oyun overlay'i görev çubuğunun üstünde titremeden durur (masaüstünde ve oyunda)
- Fan eğrisindeki canlı noktanın yanında gerçek değer yazar (ör. "83° + 15 yük")
- Masaüstü ve Başlat menüsü kısayol simgesi seçilen logoya göre değişir

### Kurulum (Windows 11, x64)
1. Aşağıdan **victus-ctl-setup-1.0.8.exe** dosyasını indirin.
2. Çalıştırın. Windows "bilinmeyen yayımcı" uyarısı gösterirse: **Ek bilgi → Yine de çalıştır** (dosya imzasız).
3. Kurulum yönetici izni ister (BIOS erişimi için gerekli).

.NET kurulu olmasına gerek yok; her şey exe'nin içinde.

### Neler var
- 4 mod: Eco · Quiet · Default · Performance
- OMEN tuşu: Default ↔ Performance · Shift: Quiet · Ctrl: Eco · Alt: oyun overlay'i
- OMEN tuşu OMEN Hub'ı açmaz
- Sıcaklık ve yüke göre fan eğrisi (sürüklenerek düzenlenir), manuel fan, 95 °C güvenlik kuralı
- Oyun overlay'i: CPU/GPU yük ve sıcaklık, FPS (taşınabilir)
- Simge seçimi: Gösterge veya Victus

### Bilinen sınırlar
- Yalnızca HP Victus 16-e0xxx üzerinde test edildi.
- Eco modu (NVIDIA kapatma) ve FPS'in oyunlarda ölçülmesi henüz test edilmedi.
- Fan kontrolü deneyseldir ve varsayılan olarak kapalıdır. Kullanım riski size aittir.

Resmî bir HP ürünü değildir. HP, OMEN ve Victus, HP Inc.'in ticari markalarıdır.


