# Kelvin 2.0 — Tasarım Belgesi

Tarih: 2026-12-12 · Durum: kullanıcı onayladı (görsel yön ve kapsam); bağımsız okuma yapıldı, sorular işlendi; belge son onay bekliyor
Önceki tasarım: `docs/2026-12-03-donanim-kontrol-tasarim.md` (bu belgede değiştirilmeyen her şey orada geçerli).
Proje yeri: `C:\Users\HASAN\Desktop\proje\hasan 1\kelvin` (eski `claoud ortam\DonanimKontrol` kopyası; dal `gelistirme`).

## 1. Neden — kullanıcının iki günlük deneyimi

Kullanıcı Kelvin 1.0'ı iki gün kullandı: "sıcaklıklar doğru okunmuyor, sürekli dalgalanıyor; ışıklar ve fanlar kendi kendine artıyor, renkler değişiyor; görsel çok basit; bana ayar imkânı tanımıyor."

Ölçümle bulunan kök nedenler (12.12.2026, `deneme/olcum*.csv`):

1. **Kablolar yer değiştirmiş.** Kullanıcı fan temizliği ve macun yenileme için sistemi söküp yanlış taktı: pompa artık `CPU Fan` girişinde, radyatör fanları `Pump Fan` girişinde. Kelvin 1.0 rolü girişin adından çıkarıyordu (`ChannelRoles.RoleOf`), bu yüzden **pompayı radyatör eğrisiyle %20–30'a düşürdü**, radyatör fanlarını "pompa" diye %100'de tuttu. Pompa yavaşlayınca sıvı ısındı: boşta Tctl 63–78 °C. Kullanıcı kabloları bilerek şimdilik düzeltmiyor — yeni uyarıyı görmek istiyor.
2. **Ryzen Tctl sıçrar.** Ölçülen en büyük 1 saniyelik sıçrama 10,1 °C (yük %3 → %27). 5 saniyelik ortalama yetmiyor; fanlar ve ışık her sıçramaya tepki veriyor.
3. **Işık fazla hassas.** 55→70 °C arası 15 °C'ye bütün mavi→sarı ton aralığı sığdırılmıştı; 1 °C ≈ 14° ton farkı, eşik 4° → ışık neredeyse her saniye değişiyordu.
4. **Ayar eksikliği.** Güç modu profile gömülü; "Performans güç + Dengeli fan" yapılamıyor. Renk eşikleri ve renkler kullanıcı tarafından değiştirilebilir olmalı.
5. **Görünüm sade ama sıradan.** Kullanıcı yüklü tasarım eklentisinin (ui-ux-pro-max) kullanılmasını istiyor.

Ölçülen donanım imzaları (rol tanıma için dayanak):

| Cihaz | %100'de devir | Not |
|---|---|---|
| Pompa | ~3850 | %30 civarında ~2000, BIOS düşük hızda ~2300 |
| Radyatör fanları | ~1950 | %60'ta ~1305 |
| Kasa fanları (System Fan #1) | ~1250–1300 (%60–65) | %100 ölçülmedi |
| Boş giriş | 0 | |

Ek gözlemler (12.12.2026, `deneme/pompa_giris_testi.txt`, `deneme/olcum_birakma_sonrasi.csv`):
- `Pump Fan` girişi yazılımla yavaşlatılabiliyor: %60 komutunda 870 → 1284 devir. Yani mevcut kablo düzeninde radyatör fanları Kelvin açıkken eğriye indirilebilir.
- Kontrol `SetDefault()` ile bırakıldığında (Kelvin çıkışı) bu kartta `Pump Fan` girişi BIOS'un açılıştaki hâline (870) değil **%100'e (~1945)** gidiyor. Kelvin kapalıyken bu kablo düzeninde radyatör fanları tam hızda döner. Doğru kablo düzeninde bu pompa için zararsızdır. Yazılımla Kelvin kapalıyken düzeltilemez (kullanıcıya söylendi). Bırakma davranışı değişmez: çıkışta denetimi BIOS'a vermek, sabit bir değerde bırakmaktan güvenlidir.

## 2. Hedefler

1. **Kablo hatalarına dayanıklılık (seçilen yaklaşım C):** Kelvin her açılışta hangi girişte pompa olduğunu ölçerek bulur; pompa gibi davranan bir giriş, adı ne olursa olsun, asla %80'in altına indirilmez. Kayıtlı düzenle uyuşmazlık varsa kapatılamayan bir **KABLO** uyarısı çıkar; kullanıcı "Doğru, kaydet" ya da "Elle düzelt" der.
2. **Sakin sıcaklık:** Fanlar ve ışık yumuşatılmış sıcaklığı kullanır; kısa sıçramalara tepki vermez. Güvenlik kuralları ham değeri kullanmaya devam eder.
3. **Sakin ışık, kullanıcı renkleri:** Üç renk bölgesi; varsayılan 65 °C mavi, 75 °C sarı, 85 °C kırmızı. Her bölgenin sıcaklığı ve rengi Ayarlar'dan değiştirilir. Renk yalnızca bölge değişip yeni bölgede kalınca, yumuşak bir geçişle değişir.
4. **Güç ve fan sesi ayrı:** Ana ekranda iki bağımsız seçim: **Güç** (Tasarruf / Dengeli / Performans) ve **Fan sesi** (Sessiz / Dengeli / Performans). Her fan sesi modunun eğrileri düzenlenebilir.
5. **Yeni görünüm "Teknik HUD":** Kullanıcının seçtiği A yönü + C'deki gibi GPU'nun da kendi göstergesi. Onaylı taslak: `docs/superpowers/specs/2026-12-12-kelvin-v2-taslak.html`.
6. **Windows ile başlama varsayılan kapalı.** Ayarlar'da anahtar.
7. **Kapatılamayan uyarılar:** KABLO ve SICAKLIK uyarıları ayarla kapatılamaz.

## 3. Kapsam dışı

- Kelvin kapalıyken fan davranışı (BIOS'un işi; değiştirilemez).
- BIOS ayarlarını Windows'tan değiştirmek.
- Kullanıcı profilleri (1.0'daki "Yeni profil" kopyaları) — bkz. §7, kaldırılıyor.
- Ekran kartı RGB'si, ekran kartı fan kontrolü (1.0'daki gibi).
- Açık tema. Uygulama her zaman koyu HUD temasında.

## 4. Kesinlikle olmaması gerekenler

- Pompanın, hangi girişe takılı olursa olsun, %80'in altına inmesi (Kelvin açıkken).
- Bir uyarının kullanıcı onaylamadan kaybolması ya da ayarla kapatılabilmesi.
- Işığın saniyelik gidip gelmesi; fanların kısa sıçramalarla inip kalkması.
- Ana ekranın kalabalıklaşması (en fazla 4 sayfa kuralı sürer).
- İnternetten font/yazı tipi indirmek (fontlar uygulamaya gömülü olur).

## 5. Yaklaşımlar (kablo tanıma)

| | Yaklaşım | Artı | Eksi |
|---|---|---|---|
| A | Yalnızca elle rol seçimi | En basit | Yanlış kabloyu yine fark etmez — kullanıcının yaşadığı sorun tekrarlar |
| B | Tam otomatik tanıma | Kullanıcı bir şey yapmaz | Farklı pompa/fan takılırsa yanlış tahmin; düzeltme şansı yok |
| **C** | **Otomatik tanıma + kullanıcı onayı (seçildi)** | Hata otomatik yakalanır, son söz kullanıcıda | Biraz daha fazla iş |

Kullanıcı C'yi seçti: "c olsun".

## 6. Kablo/rol tanıma (yeni)

**Roller** artık girişin adından değil ayardan gelir: her giriş (`CPU Fan`, `Pump Fan`, `System Fan #1…#6`) için `Pompa / Radyatör fanları / Kasa fanları / Boş`. Bu atama genel ayardır (fan sesi moduna bağlı değil).

**Açılış ölçümü (probe)** *(benim kararım)*: Motor ilk turda, eğri uygulamadan önce, yönetilebilen bütün girişleri **%100'e** alır, 6 saniye bekler, son 2 saniyedeki en yüksek devri okur. Sınıflandırma:
- `devir ≥ 2600` → **pompa gibi**
- `0 < devir < 2600` → **fan**
- `devir = 0` (2 sn boyunca) → **boş**

Gerekçe: Tam hız her zaman güvenli; ölçülen pompa (~3850) ile en hızlı fan (~1950) arasında geniş boşluk var. Bedeli: her açılışta ~6 sn tam hız uğultusu (ilk açılış penceresinde "Donanım tanınıyor…" yazar). 2600 eşiği tek bir sabit (`SafetyLimits` yanında) olarak tutulur.

**Okunamayan ölçüm:** Bir girişin devri ölçüm boyunca okunamazsa (null/NaN), o giriş için ölçüm "belirsiz" sayılır ve kayıtlı rolü korunur. Hiçbir giriş okunamazsa ölçüm başarısızdır: kayıtlı roller korunur, bütün fanlar %100 kalır, donanım hatası şeridi gösterilir (1.0'daki HardwareFault yolu) ve ölçüm 30 sn sonra yeniden denenir. *(Benim kararım: belirsizlikte en güvenli yol tam hız.)*

**Pompa bulunamazsa:** Ölçümde hiçbir giriş pompa gibi değilse (pompanın devir sinyali yok, pompa bozuk ya da kablo çıkmış), kayıtlı Pompa girişi korunmaya devam eder (%100) ve KABLO uyarısı "Pompa bulunamadı — pompa kablosunu kontrol et" der. Bu durumda öneri üretilmez; "Doğru, kaydet" düğmesi yoktur, yalnızca "Elle düzelt". *(Benim kararım.)*

**Karşılaştırma:**
- **1.0'dan geçiş:** 1.0'ın addan çıkan rolleri kayıtlı atama olarak yazılır (`CPU Fan` = Radyatör, `Pump Fan` = Pompa, `System Fan #1..#6` = Kasa). Böylece bugünkü yanlış kablo düzeninde ilk 2.0 açılışında **KABLO uyarısı çıkar** — kullanıcı tam olarak bunu görmek istiyor.
- **Kayıtlı atama yoksa (temiz kurulum):** Öneri üretilir — pompa gibi girişler → Pompa; boş → Boş; kalan fanlardan `CPU Fan` ve `Pump Fan` adlı girişler → Radyatör; `System Fan #n` → Kasa. Öneri hemen uygulanır ve mavi bir bilgi şeridi "Donanım tanındı, doğru mu?" ile onay ister (bu ilk kurulum şeridi KABLO uyarısı değildir).
- **Kayıtlı atamayla uyuşuyorsa:** Sessizce devam.
- **Uyuşmuyorsa** (pompa gibi bir giriş Pompa değil, ya da Pompa olarak kayıtlı giriş pompa gibi değil): **KABLO** uyarısı. Önerilen yeni atama (yukarıdaki kurallarla; iki girişin yer değiştirmesi en yaygın durum — o zaman rolleri takas edilmiş öneri) **hemen uygulanır**, çünkü güvenli olan budur. Kayıtlı atama, kullanıcı "Doğru, kaydet" diyene kadar değişmez; uyarı kullanıcı karar verene kadar ekranda kalır ve her açılışta tekrar çıkar.
- "Elle düzelt" → Fanlar sayfası açılır, rol açılır listeleri vurgulanır. Kurallar *(benim kararım)*:
  - Pompa gibi ölçülen bir girişin listesinde yalnızca **Pompa** seçilebilir; diğerleri soluk ve "Bu girişte pompa var (≈3850 devir)" açıklamalı.
  - Fan gibi ölçülen bir giriş Pompa yapılabilir (≥%80'de tutulur), ama sürekli kontrol 3 bu durumda uyarıyı sürdürür.
  - Boş ölçülen giriş Boş dışında bir role atanabilir (fan sonradan takılabilir), etkisi olmaz.

**Çalışırken sürekli kontrol** *(benim kararım)*:
1. Pompa olmayan bir giriş `≥ 2600` devre çıkarsa → o giriş hemen pompa korumasına alınır (%100) ve KABLO uyarısı.
2. Pompa olarak atanmış giriş art arda **5 sn** `0` devir okursa → kırmızı **POMPA DURDU** uyarısı, bütün fanlar %100, tepsi bildirimi. (Ölçümde tek seferlik `0` okuma görüldü; bu yüzden 5 sn.)
3. Pompa olarak atanmış giriş ≥%80 komutla 10 sn boyunca `< 1500` devir okursa → KABLO uyarısı ("Pompa girişinde fan var gibi görünüyor").

Kontrol 1 veya 3 tetiklenince *(benim kararım)*: ilgili giriş hemen %100'e alınır ve **açılış ölçümü yeniden çalıştırılır** (6 sn tam hız). Ardından açılıştaki karşılaştırma aynen uygulanır; uyarının önerisi ve "Doğru, kaydet" bu yeni ölçümden gelir.

Uyku dönüşünde ölçüm tekrarlanmaz (uykuda kablo değişmez); sürekli kontrol devam eder.

## 7. Fan sesi ve güç — profil modelinin sadeleşmesi

1.0'da "profil" = fan eğrileri + pompa + güç modu + ışık. 2.0'da ayrılıyor:

- **Fan sesi modu** (Sessiz / Dengeli / Performans): her mod iki eğri tutar — **Radyatör** eğrisi ve **Kasa** eğrisi. Eğriler artık **role** bağlıdır, girişe değil: Kasa rolündeki bütün girişler Kasa eğrisini izler. Böylece kablo değişince eğri doğru cihaza gider. Hazır değerler 1.0 tablosuyla aynı. Her mod düzenlenebilir, "Varsayılana dön" ile sıfırlanır.
- **Güç** (Tasarruf / Dengeli / Performans): bağımsız seçim; Windows güç modu (1.0 §10 aynen).
- **Pompa hızı** (%80 / %100): genel ayar.
- **Işık** (efekt, statik renk, parlaklık): genel ayar.
- Kullanıcı profilleri kaldırılır *(benim kararım: kullanıcının ihtiyacı iki bağımsız seçimle karşılanıyor; ayar dosyasında yalnızca üç hazır profil var)*.

**1.0 ayar dosyasından geçiş:** `ActiveProfile` → Fan sesi = aynı adlı mod, Güç = o profilin `PowerMode`'u. Her hazır profilin `CPU Fan` eğrisi → o modun Radyatör eğrisi; `System Fan #1` eğrisi → Kasa eğrisi. Pompa ve ışık etkin profilden alınır. Renk durakları taşınmaz, **65/75/85 varsayılanına** ayarlanır (kullanıcı bu değerleri açıkça istedi; 1.0'ın 55/70/85'i 2.0'da farklı anlama gelirdi). Kullanıcı profilleri varsa yok sayılır (yedek dosya bırakılır). Geçiş öncesi dosya `ayarlar.v1.json` olarak saklanır. Rol ataması yoktur → §6 ilk açılış yolu.

Tepsi menüsü: "Fan sesi ▸" ve "Güç ▸" alt menüleri (işaretli), Aç, Çıkış.

## 8. Sıcaklık yumuşatma

- Fanlar: ham sıcaklık → **üstel ortalama (EMA)**. Zaman sabiti Ayarlar'daki **Tepki** seçimine bağlı: *Sakin* 30 sn, *Normal* 15 sn (varsayılan), *Hızlı* 6 sn. *(Benim kararım.)*
- Fan hızı değişimi: artışta saniyede en fazla %5 (1.0 gibi), **azalışta saniyede en fazla %2** (yeni; inişler fark edilmesin). 3 °C düşüş gecikme payı sürer.
- Işık: kendi, daha yavaş EMA'sı — 20 sn, Tepki ayarından bağımsız.
- Ekranda büyük rakam = fanların kullandığı yumuşatılmış CPU değeri; altında küçük "ANLIK" = ham değer. GPU için aynısı.
- Güvenlik (acil durum 95/88 °C 3 sn, sensör kaybı) **ham** değerle çalışır — değişmez.

## 9. Işık — renk bölgeleri

- Üç durak, her biri `sıcaklık + renk`; varsayılan **65 °C mavi (#3B82F6), 75 °C sarı (#FACC15), 85 °C kırmızı (#EF4444)**. Kullanıcı üçünün de sıcaklığını ve rengini değiştirebilir; "Varsayılana dön" var.
- Durak sıcaklığı bölgenin **merkezidir**; sınırlar iki durağın ortasıdır (varsayılanda 70 ve 80 °C). Yani: < 70 mavi, 70–80 sarı, ≥ 80 kırmızı. *(Benim kararım: "65 mavi, 75 sarı, 85 kırmızı" en doğal böyle okunuyor ve aradaki istenmeyen yeşil/gri tonlar oluşmuyor.)*
- Bölge değişimi için ışık EMA'sı sınırı **2 °C** geçmeli ve yeni bölgede **10 sn** kalmalı. Sonra renk ~1,5 sn içinde 5–6 adımda yumuşak geçer.
- Doğrulama: duraklar artan sırada, aralarında en az 5 °C.
- Ana ekrandaki CPU halkasının rengi = ışığın o anki rengi. GPU halkası aynı ölçekle GPU'nun yumuşatılmış sıcaklığına göre boyanır (ışığı etkilemez).
- Statik / Nefes / Kapalı efektleri 1.0'daki gibi.

## 10. Uyarılar (kapatılamaz)

| Uyarı | Koşul | Davranış |
|---|---|---|
| **KABLO** (amber) | §6 uyuşmazlıkları | Pompa koruması anında; şerit + tepsi bildirimi; "Doğru, kaydet" / "Elle düzelt" |
| **POMPA DURDU** (kırmızı) | Pompa 5 sn 0 devir | Bütün fanlar %100; şerit + bildirim; devir dönünce kendiliğinden kalkar |
| **SICAKLIK** (kırmızı) | Ham CPU ≥ 90 °C veya GPU ≥ 85 °C, 10 sn | Şerit + bildirim (her olayda bir kez); 5 °C soğuyunca kalkar. Fanlara dokunmaz (eğriler zaten yüksek). Fanları %100'e alan yalnızca acil durumdur (95/88, 1.0 kuralı); o sırada şerit "Acil durum: bütün fanlar %100" der. Onaylı taslaktaki "91° … bütün fanlar %100" metni bu yüzden "91° — 10 sn'dir yüksek" olarak uygulanır. |
| İlk tanıma (mavi) | §6 ilk açılış | "Donanım tanındı, doğru mu?" |

**Kalkma kuralı (kullanıcı kararı: "Kendiliğinden kalksın"):** POMPA DURDU ve SICAKLIK şeritleri koşul geçince kendiliğinden kalkar. Her uyarı olayı ana ekrandaki **"Son uyarılar"** listesine saatiyle yazılır (en yeni üstte, son 20 olay, ayar dosyasında değil bellekte + günlükte). KABLO uyarısı ise ancak kullanıcı "Doğru, kaydet" ya da "Elle düzelt" ile karar verince kalkar; kablolar oturum sırasında doğru düzene dönerse (yeniden ölçüm kayıtlı atamayla uyuşursa) o da kendiliğinden kalkar.

Ayarlar'da bu satırlar kilit simgesiyle "Her zaman açık" görünür. Tepsi simgesinin ipucu etkin uyarıyı da yazar.

## 11. Arayüz — "Teknik HUD"

Kaynak: ui-ux-pro-max tasarım sistemi önerisi (HUD / Sci-Fi FUI) + kullanıcı seçimi.

- **Renkler:** zemin `#0B0B10` + 22 px aralıklı çok soluk mavi ızgara; kart/çizgi `#1E293B`; metin `#F8FAFC`, ikincil `#94A3B8`, sönük `#64748B`; vurgu `#3B82F6` (seçili düğmede iç parıltı); pompa çubuğu `#22D3EE`; amber `#F59E0B`; kırmızı `#EF4444`.
- **Yazı:** başlık ve rakamlar **Exo**, etiket ve değerler **Roboto Mono** (büyük harf, geniş harf aralığı). İkisi de açık lisanslı; uygulamaya gömülür.
- **Şekiller:** keskin köşeli ince çerçeveler (yuvarlak köşe yok), göstergelerde hafif renkli parıltı. Mica kapatılır, tema sabit koyu.
- Hareket: değer değişimlerinde 150–300 ms geçiş; Windows "animasyonları azalt" açıksa parıltı ve geçişler kapanır.
- Erişilebilirlik: metin kontrastı ≥ 4.5:1, klavye odak çerçevesi görünür, renk tek başına bilgi taşımaz (bölge adı yazılır: "SARI BÖLGE").

**Ana sayfa (onaylı taslak):**
```
KELVIN // CANLI                     FAN SESİ: DENGELİ · GÜÇ: PERFORMANS
[KABLO] Pompa artık CPU_FAN girişinde… [Doğru, kaydet] [Elle düzelt]
[SICAKLIK] İşlemci 91° — 10 sn'dir yüksek…
┌ İŞLEMCİ ─────────┐ ┌ EKRAN KARTI ─────┐
│   ◯ 72°          │ │   ◯ 48°          │   halka = bölge rengi
│ ANLIK 79 · %38   │ │ ANLIK 49 · %21   │
│   SARI BÖLGE     │ │   MAVİ BÖLGE     │
└──────────────────┘ └──────────────────┘
Pompa            [CPU_FAN]  ████████  %100  3850 rpm
Radyatör fanları [PUMP_FAN] ████      %48   1120 rpm
Kasa fanları     [SYS_FAN1] ███       %40    860 rpm
GÜÇ [TASARRUF][DENGELİ][PERFORMANS]   FAN SESİ [SESSİZ][DENGELİ][PERFORMANS]
```
1.0'daki 60 sn mini grafik (Sparkline) her göstergenin altında ince bir çizgi olarak kalır *(benim kararım)*.

**Fanlar:** Üstte "Düzenlenen: [Sessiz|Dengeli|Performans]" seçici. Giriş listesi: her satırda ad, giriş adı, **rol açılır listesi**, hız, devir. Altta iki sekme: Radyatör eğrisi / Kasa eğrisi (1.0 eğri editörü HUD görünümünde). Pompa satırında %80/%100.

**Işık:** Efekt seçimi, parlaklık, renk bölgeleri editörü (taslaktaki gibi: renk ölçeği çubuğu, üç kutu — renk karesine tıklayınca renk seçici, derece kutusu).

**Ayarlar:** Windows açılınca başlat (varsayılan kapalı; altında "Kelvin kapalıyken fanları anakart yönetir" notu), pencereyi kapatınca tepsiye küçült, Tepki (Sakin/Normal/Hızlı), kasa fanlarının izlediği sıcaklık, uyarı satırları (kilitli), ışıkları ilk hâline döndür, hakkında.

## 12. Başlangıç ve kurulum

- `AppSettings.StartWithWindows` varsayılanı **false**. Ayarlar'daki anahtar Görev Zamanlayıcı görevini açar/kapatır (1.0 XML yöntemi aynen).
- Kurulum programı artık `--baslangic-ac` çalıştırmaz; yükseltmede `--baslangic-kapat` çalıştırır (kullanıcı "kendi başlamasın" dedi). Sürüm 2.0.0.
- 1.0 kaldırılmadan üzerine kurulur (aynı AppId).

## 13. Test

- Core birim testleri: rol sınıflandırma ve öneri (ilk açılış, takas, boş giriş, elle "pompa→kasa" reddi), sürekli kontroller (pompa gibi fan, pompa durdu 5 sn, tek seferlik 0 okuma tetiklemez), EMA ve asimetrik rampa, renk bölgeleri (sınır, 2 °C pay, 10 sn bekleme, geçiş adımları), durak doğrulama, 1.0 → 2.0 ayar geçişi (gerçek `ayarlar.json` örneğiyle), uyarı koşulları.
- Elle donanım testi (kablolar şu anki yanlış düzende — kullanıcının istediği gibi): açılış ölçümünde KABLO uyarısının çıktığı, pompanın %100'de kaldığı, "Doğru, kaydet" sonrası uyarının kalktığı ve radyatör fanlarının eğriye indiği görülecek. Kablolar sonradan düzeltilince uyarının yeniden çıktığı görülecek.

## 14. Uygulayıcıya bırakılanlar

- Fontların gömülme yöntemi, renk seçici bileşeni, halka göstergenin çizimi.
- Açılış ölçümünün ilerleme göstergesi.
- Ayar dosyası şema sürümü alanının adı.
- 1.0 eğri editörünün yeniden stillenmesinin ayrıntıları.
