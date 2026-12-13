# Türkçe hukuk araştırması · 100 soruluk değerlendirme

## 13 Aralık · 100 yeni doğal dil sorusu

`natural-100.txt` ayrı bir kümedir. Her satırda beklenen kanun, beklenen madde ve soru bulunur. İki adres alanı yalnız puanlamada kullanılır. Önceki soru kümesi ile çakışma ve dosya özeti çalışma başında kontrol edilir.

```powershell
node benchmarks/LegalQuality/natural-100.mjs $exe $state
node benchmarks/LegalQuality/natural-100.mjs $exe $state "$out/before.jsonl" $incelenenOzet
node benchmarks/LegalQuality/natural-100.mjs $aday $state
node benchmarks/LegalQuality/natural-100.mjs $aday $state "$out/after.jsonl" $adayOzet
node benchmarks/LegalQuality/natural-report.mjs "$out/before.jsonl" "$out/after.jsonl" "$out/hukuk-mcp-dogal-dil-100"
```

İlk ve üçüncü komut ağsız önizlemedir. Her önizlemeyi inceleyip o sürümün ürettiği özeti ilgili canlı komuta verin. Sadece açık test soruları kullanılır. Her iki sürümde aynı kaynak bütçesini kullanın. Bekleme yanıtında test durur. Süre dolunca aynı sürüm ve JSONL ile devam edildiğinde kaydedilmiş sorular yeniden gönderilmez. Her sürüm için ayrı çıktı yolu seçin. Onaylı arama oluşmadığında soru paydada kalır. Rapor için iki turda da 100 satır gerekir.

## Doğal dil ile madde bulma

Proje kökünden `node benchmarks/LegalQuality/article-flow.mjs ADAY_EXE ORTAK_DURUM` komutu sabit 42 soruyu yalnızca yerel MCP planlayıcısına verir. Sorguları inceleyin. Aynı komuta iki ek argüman olarak yeni JSONL dosya yolunu ve ekrandaki özeti eklediğinizde canlı ölçüm başlar. Her soru ayrı stdio oturumunda yalnız planlanan tek sorguyla çalışır. Kaynak bütçesi ortaktır. Doğru adresler aramaya girdi olarak verilmez. Sıra, kanun numarası ve madde adresi birlikte karşılaştırılarak hesaplanır. Sonuçlar ilk sayfa içindir.

## Plan karşılaştırması

Komutları proje kökünden çalıştırın. `$exe` yerel aday, `$state` mevcut ortak durum dizini, `$baseline` önceki ölçümün hukuk-mcp-kalite-100.json dosyası, `$out` ayrı çıktı dizinidir.

```powershell
node benchmarks/LegalQuality/verify-questions.mjs $exe $state
node benchmarks/LegalQuality/verify-mixed.mjs $exe $state
node benchmarks/LegalQuality/compare-plans.mjs $exe $state $baseline "$out/plans.json"
node benchmarks/LegalQuality/paired-live.mjs $exe $state
```

Son komut yalnız önizleme yapar. Aynı 20 hedefin incelenmiş sorgu ve filtrelerini doğrular. Canlı ölçüm için bu komutun sonuna yeni bir çıktı dosyası ekleyin. Yalnız o durumda sorgulara yerel onay verilir. Bir plan değişirse test onaydan önce durur. Canlı karşılaştırma belirli hedef kaynağı seçtiğinden ilk sıradaki kaynağın başarısını ölçmez.

Birleşik sorgu deneyi 12 sorunun her dalını inceler. Yaz dönemi gibi sınırları belirsiz bir ifadede yalnız tutanak için tarih istenir. Açık tarih aralığıyla yeniden planlandığında o dal da sorgu üretir. Bu durum ilk planın tam parametre puanını düşürür. EKAP bülteninde seçili yerel PDF gereksinimi korunur. Mevzuat aramasında bağlamdan önerilen kanun filtresi kapsam uyarısı taşır. Önerilen kanun ile maddelerin listede bulunması, hukuki yorumun doğrulanması anlamına gelmez.

Bu test yerel MCP sunucusuyla stdio üzerinden konuşur. Haricî model, masaüstü uygulaması veya üçüncü taraf hukuk MCP’si kullanmaz. Soru kümesi sentetiktir. Kişisel belge, hesap ve giriş gerektiren kaynak kullanmayın.

## Sabit ve bağımsız ölçüm

`frozen.mjs` 100 geliştirme sorusunu ve ayrı hazırlanmış 36 soruyu SHA-256 ile sabitler. Soru veya beklenti değişikliği yeni bir ölçüm gerektirir. H01–H20 adres, H21–H24 konu, H25–H28 korunacak ifade, H29–H32 açıklama gereksinimi, H33–H34 olmayan madde senaryosu, H35–H36 geçersiz tarih testleridir. Bunlar insan tarafından doğrulanmış alaka etiketleri değildir. H33–H34 için doğru adresin planlanması, resmî kayıtta yokluk kanıtı sayılmaz.

Çevrimdışı kontrolleri bu klasörde Node ile çalıştırın. Çıktı dosyaları yeni olmalıdır.

- `node --test quality.test.mjs relevance.test.mjs` sözcük, konum, kimlik ve ölçülemeyen kayıtları sınar.
- `node blind-review.mjs ESKİ_EXE ADAY_EXE DURUM_DİZİNİ ÇIKTI_KÖKÜ` iki sürümde yalnızca plan üretir ve insan incelemesi için boş form oluşturur. Raporlayıcı için çıktı kökü olarak sonuç klasöründeki `hukuk-mcp-insan-incelemesi` adını kullanın.
- `node privacy-check.mjs ADAY_EXE TEST_DİZİNİ` onaysız bir oturumda sentetik işaretlerin sorgu ve toplu arama aracından reddedildiğini denetler.
- `node question-flow.mjs ADAY_EXE ORTAK_DURUM` yalnızca plan özetini gösterir.

Canlı ölçümü yalnız kamu sorguları ve onaylı kimliklerle çalıştırın. Aynı ağ günlüğüne başka süreçlerin yazması istek sayısını etkiler. Erişim engelinde durum dizinini değiştirmeyin.

- `node question-flow.mjs ADAY_EXE ORTAK_DURUM question-flow.jsonl ONAYLI_KARARLAR.jsonl` incelenmiş sorgu özeti eşleşirse ilk sayfaları çağırır. Son parametre daha önce görülen kamu kararlarının soru bazlı kimlik listesidir. Yalnız aynı sorunun ilk okunabilir kartı onay listesinde ise açılır. Aynı dosyayla devam edildiğinde kayıtlı sorular tekrar çağrılmaz.
- `node follow-up.mjs ADAY_EXE ORTAK_DURUM question-flow.jsonl ONAY.json EK_SONUÇ.jsonl` ilk turdan sonra incelenen kimlikleri aynı sorguda tekrar görmeden açmaz. Onay dosyası id ve gerekiyorsa key alanlı nesneler dizisidir. Kimliksiz tekrar yalnız süre aşımı veya geçici erişim hatası içindir.
- `node flow-report.mjs ÖLÇÜM_DİZİNİ SONUÇ_DİZİNİ` ilk dizindeki question-flow.jsonl ile ikinci dizindeki hukuk-mcp-ak-ikinci-tur.json ve hukuk-mcp-insan-incelemesi.json girdilerini birleştirir. Süreler yalnız ilk tura aittir. Ek denemeleri ilk tur yerine koymayın.

Sıra ölçümünde doğru belge ve madde adresini birlikte arayın. Sözcük işaretleri yalnız yardımcı sinyaldir. Kısmi ve engelli yanıtları kendiliğinden olumsuz saymayın. İnsan değerlendirmesinde beklenen kayıt, belge adresi, bağlam ve olumsuzlukları ayrı değerlendirin. Geliştirmeye geri beslenen örnekler sonraki ölçümde bağımsız kabul edilmez.

## Karar okuma ve sıralama

`node decision-evidence.mjs <exe> <ortak-durum-dizini> <yeni-sonuc.jsonl>` canlı kamu istekleri gönderir. K04, K14, S10, S11 ve S12 için kaynak sırasındaki ilk üç karttan yalnız testte tanımlı ve aramada görünen kimlikleri açar. Kimlik doğrulanamazsa metnin dönmediğini denetler ve sıradaki ayrı onaylı kartı dener. Hız sınırında durur. Metinleri çıktı dosyasına kaydetmez. Geçerli künye ile değiştirilmiş karar numarası aynı oturumda karşılaştırılır.

İkinci toplu çağrı aynı adayları oturum önbelleğinden almalıdır. `evidence[].publisherPage` ve `publisherRank` her kaynakta filtre sonrası sayfa ve sırayı gösterir. `session-read` onayla açılmış metnin incelendiğini, `inflected-terms` ekli sözcük eşleşmesini, `invalid-decision-date` tarih sorununu belirtir. İlk 20.000 karakterdeki sözcük eşleşmesi kararın soruyu hukuken yanıtladığını kanıtlamaz. Tarih veya kimlik için tahmin yapılmaz.

## Ölçüm

- `routes.mjs` tüm soruları kaynak ipucu vermeden `public_source_list` aracına gönderir. Kaynak önerisi ve doğrudan arama argümanı ayrı ölçülür.
- `articles.mjs` 42 maddeyi kanun numarası, madde adresi ve sözcük başlangıçlarıyla sınar. Beş madde için ayrıca atıf doğrulaması yapar.
- `courts.mjs` 20 sorguda ilk üç kartı sırayla açmayı dener. Arama sonucu gösterilen, biçimi doğrulanmış resmî karar kimlikleriyle yeni onay oturumu açar ve o oturumda görünmeyen kartı okumaz. İlk karttan gelen atıf argümanını olduğu gibi ve değiştirilmiş karar numarasıyla dener.
- `other.mjs` diğer 26 aramada belge veya konu işaretlerini sınar. İnsan adımı isteyen kaynakta otomatik erişim denenmez.
- `natural.mjs` seçili kaynaklarda planlayıcının ürettiği ve soruda aynen bulunan sorguyu karşılaştırır. İstenen kaynak zaten doğru adaylar arasında olmalıdır. Aynı arama iki kez gönderilmez. Bu eşlenmiş alt küme rastgele bir örneklem değildir.
- 12 bileşik soruda, hedef kaynakların tamamı ve her alt sorgunun sonucu gerekir. Alt sonuçlar 88 bağımsız aramadan alınır. Birleşik sorgu gecikmesi hesaplanmaz.

Her satırın alanları `kod | sorgu | beklenti | soru | kaynak | filtreler` sırasındadır. Madde dosyasında varsayılan kaynak `kanun` olur. Bileşik dosyanın alanları `kod | alt kodlar | soru` biçimindedir. Sözcük kontrolü Türkçe harfleri sadeleştirir. Tüm sözcük başlangıçlarını aynı metin parçasında arar. Sayılar tam eşleşir. Bir mahkeme kararının istenen yönde olup olmadığı insan incelemesi gerektirir.

## Tekrar çalıştırma

Windows, Node.js 22.23 ve yerel EXE ile proje kökünden çalıştırın. Çevrimdışı test için ilk komut yeterlidir. Canlı komutlar sabit kamu sorgularına arama onayı verir. Önce metin dosyalarını ve kapsamı gözden geçirin. `$exe`, `$state` ve `$version` değerleri ölçülecek dağıtımı ve mevcut ortak durum klasörünü göstermelidir. Çıktı dizini her çalışmada yeni, hız sınırı dizini ise aynı kalmalıdır.

```powershell
node --test benchmarks/LegalQuality/quality.test.mjs
$dir = "benchmarks/LegalQuality"
$exe = "../distribution/HukukMcp.exe"
$state = "../../live-source-budget"
$version = "v0.2.0"
$out = "../../kalite-$(Get-Date -Format yyyyMMdd-HHmmss)"
New-Item -ItemType Directory -Path $out
node "$dir/routes.mjs" $exe $state "$out/kalite100-plan.jsonl"
node "$dir/articles.mjs" $exe $state "$out/kalite100-madde.jsonl"
node "$dir/courts.mjs" $exe $state "$out/kalite100-karar.jsonl"
node "$dir/other.mjs" $exe $state "$out/kalite100-diger.jsonl"
node "$dir/natural.mjs" $exe $state "$out/kalite100-dogal.jsonl"
node "$dir/report.mjs" $out $exe $version (Get-Date -Format yyyy-MM-dd)
```

Karar turu bekleme yanıtında durur. Bekleme bittikten sonra aynı dosyayla yeniden çalıştırıldığında kaydedilmiş soruları atlar. Engellenen okumayı otomatik tekrar etmez. Diğer çalıştırıcılar var olan sonuç dosyalarına yazmaz. Markdown ve JSON raporları yeni ölçüm olmadan da aynı girdilerle üretilebilir. Ham belge metinleri saklanmaz.

Sonuçları aynı EXE özeti, tarih, soru kümesi ve kaynaklar üzerinden karşılaştırın. İlk sayfada beklenen sözcükleri bulamamak tüm arşivde kayıt olmadığı anlamına gelmez. Resmî sitelerin değişmesi, kısmi metin, hız sınırı ve yerel önbellek sonuçları etkileyebilir.
