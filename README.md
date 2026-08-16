# AquaTest

Siemens S7-1200 PLC'ye bağlı bir su hattının **debisini ve basıncını** canlı izleyen bir Windows masaüstü uygulaması. PLC'den okunan değerleri gerçek zamanlı olarak gösterir, ölçümü PLC üzerinden başlatıp durdurur ve grafikleri yazıcıya bastırabilir.

Uygulamanın çekirdeği (PLC haberleşmesi) eskiden beri C# WinForms. Arayüzü ise sonradan sıfırdan HTML/CSS ile yeniden yazıp uygulamanın içine bir WebView2 penceresi olarak gömdüm — sebebini aşağıda anlattım.

## Ekran görüntüsü

<img width="1899" height="918" alt="arayuz" src="https://github.com/user-attachments/assets/1634e86b-77f9-4a23-aaa0-957352359c8e" />


## Ne yapıyor

- S7-1200'e bağlanır, PLC'nin bellek alanından debi / basınç / toplam değerlerini periyodik okur.
- Değerleri LED tarzı göstergelerde ve üç ayrı kanalın canlı grafiğinde gösterir.
- Ölçümü başlat / durdur (komutu PLC'ye yazar), setpoint (Min / Max / Bar) gönderir.
- Grafik 1/2/3'ten hangi kanalların görüneceğini seçtirir.
- Bağlantı koparsa "Otomatik Bağlantı" ile arka planda yeniden dener.
- Seçili yazıcıdan grafikleri bastırır.

## PLC bağlantısı

| | |
|---|---|
| Marka / model | Siemens **S7-1200** |
| Protokol | Native S7 (ISO-on-TCP / RFC1006), **TCP port 102** |
| Varsayılan | IP `192.168.0.1`, rack `0`, slot `1` |

IP adresi uygulama içinden (**Ayarlar**) değiştirilebilir; `plc-ip.txt` dosyasına yazılır. S7 sürücüsü dışarıdan bir kütüphane değil, projenin içindeki kendi sınıfı (`AquaTest.Profinet.PLC`) — ham socket ile 102 portuna bağlanıp S7 telegramlarını kendisi kuruyor.

Değerler PLC'nin Merker (M) alanından okunuyor:

| Adres | Anlam |
|-------|-------|
| `MW100` | Debi (Lt/s) |
| `MW200` | Basınç (÷10 → Bar) |
| `MW300` | Toplam (m³) |
| `MW400` | Durum / komut bayrağı (0 boşta, 1 ölçüm, 2 reset) |
| `MD1004` / `MD1018` | Boşaltma / Doldurma süresi (ms) |
| `MW420` / `MW422` | Debi max / Basınç max |
| `MW414` / `MW416` / `MW424` | Setpoint'ler (arayüzden yazılır) |

## Arayüz neden WebView2?

Eski hâli WinForms + DevExpress grafiklerdi. İstediğim görünümü (krom/cam kaplama, neon LED'ler, osiloskop tarzı grafikler) WinForms'ta tek tek çizmek çok zahmetliydi; HTML/CSS ile çok daha rahat oluyor.

Çözüm: pencereyi tamamen dolduran bir **WebView2** kontrolü. İş bölümü şöyle:

- **C# tarafı** PLC'ye bağlanıp değerleri okur ve sayfaya `PostWebMessageAsJson` ile yollar.
- **Web tarafı** (`AquaTest/aquatest.html`) gelen veriyi LED'lere / grafiklere basar; Bağlan, Başlat, Gönder gibi butonlara basınca `postMessage` ile C#'a komut döner.

Yani haberleşme ve tüm iş mantığı C#'ta kaldı, sadece görsel katman web'e taşındı. Arayüz tek bir HTML dosyası: fontlar (Michroma, Rajdhani) ve ikonlar base64 olarak gömülü, LED göstergeler SVG ile çizilen gerçek 7-segment. Dışarıya CDN / internet bağımlılığı yok.

## Kurulum ve çalıştırma

Gerekenler:
- .NET SDK (proje `net48` hedefliyor)
- [WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/) (güncel Windows'larda Edge ile birlikte zaten kurulu)

```bash
git clone https://github.com/<kullanici>/AquaTest-su-debi-izleme.git
cd AquaTest-su-debi-izleme
dotnet build -c Release
```

Çıktı: `bin/Release/net48/AquaTest.exe`. Uygulama tam ekran açılır; **Bağlan**'a basınca ayarlardaki IP'ye bağlanmayı dener (PLC yoksa "bulunamadı" der, normal).

## Proje yapısı

```
AquaTest/            Ana pencere (Form1) + gömülü web arayüzü (aquatest.html)
AquaTest.Profinet/   S7-1200 haberleşme sürücüsü (PLC, CPU_Type, VarType ...)
AquaTest.Types/      S7 veri tipi dönüşümleri (Word, DWord, Int, Real ...)
AquaTest.Entity/     Basit veri modeli
AquaTest.Properties/ Ayarlar / kaynaklar
Favicon/             Uygulama ikonu ve logo
```

## Teknolojiler

.NET Framework 4.8 · WinForms (host) · WebView2 · saf HTML/CSS/JS arayüz · System.Windows.Forms.DataVisualization (yazdırma için).
