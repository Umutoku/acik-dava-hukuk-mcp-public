# Bağımsız MCP iş listesi ve kabul matrisi

## Araç sözleşmeleri

`mcp-arac-sozlesmeleri.json` mevcut giriş şemalarını ve MCP ipuçlarını saklar. Çıktılar ve hata durumları port edilen her araçta gerçek masaüstü çağrı örnekleriyle karşılaştırılır. Her profilde yalnız kendi hazır araçları listelenir. Hazır olmayan araç adıyla doğrudan çağrı reddedilir.

| Profil | Araç | Eski davranışın korunacak kabulü |
|---|---|---|
| research | `public_source_list` | Katalog ve kaynak dizini. |
| research | `public_search` | Arama sorgusu, filtre, kaynak, sayfa, sonuçlar ve kapsam. |
| research | `public_search_batch` | Ek araç. Kaynak bazında onay, sonuç durumu ve tekilleştirilmiş kaynak kartları. |
| research | `public_search_refine` | Ek araç. Ağsız sorgu değişikliği önizlemesi ve yeniden arama argümanları. |
| research | `public_read` | Kaynak, metin parçası, offset/sonraki offset, bütünlük ve künye. |
| research | `public_article_metadata` | Makale ID, DOI, tarih, dil ve resmî bağlantı. |
| research | `public_eu_legislation_metadata` | CELEX/ELI, İngilizce başlık, tarih ve resmî bağlantı. |
| research | `public_court_metadata` | En çok altı künye; dil, tür, kayıt kimliği, bağlantı. |
| research | `public_official_preview` | Ek araç. HUDOC, KVKK, Rekabet ve KİK önizlemesi, TBMM kanun künyesi ve TCMB tarihli gösterge kuru. |
| research | `public_citation_verify` | Ek araç. Altı resmî künye, kaynak pasajı ve hash ile kanıta dayalı yönlü atıf zinciri. |
| research | `public_local_search` | Ek araç. Açıkça onaylanmış kamu belgelerinde yerel sözcük veya vektör araması, kaynak etiketi, pasaj, konum ve belge hash’i. |
| research | `public_local_reference` | Parametresiz, süreli açık onaya bağlı yerel künye paketi. |
| research | `public_cache_list` | İsteğe bağlı sorguyla kalıcı yerel künye dizisi ve MCP kaynak kartı structuredContent. |
| private | `case_list` | En çok 20 dava. |
| private | `document_search` | En çok 30 sonuç; gerekiyorsa izinli caseId. |
| private | `document_read` | 20.000 karakterlik parçalar; bölüm/sayfa, nextOffset ve metin hashı. |
| private | `petition_compare` | Sol/sağ künye, özet, değişen alanlar ve en çok 20 fark satırı. Yerel komut ve açık paylaşım onaylı ayrı özel stdio profili. |
| quotes | `quote_list` | İmzalı bağlantı onayındaki alıntı kimliği, kaynak, konum ve kullanılabilirlik. |
| quotes | `quote_read` | Onaylanmış pasaj ve kaynak kanıtı. Kasa sürümü veya onay değişince eski izin düşer. |

## Uygulama sırası

7 Aralık 2026 itibarıyla **14/14 ana iş ve 43/43 yayın kapsamı kabulü tamamlandı (%100)**. EK-40–EK-48 kapsamında sekiz doğrudan kaynak canlı kabulden geçti. EK-46, direktife özel resmî tarayıcı bağlantısı ve onaylı yerel PDF arama yolu olarak kabul edildi. EK-03, EK-05, EK-31 ve EK-46’nın otomatik erişimi ayrı issue takibinde. [Kalan erişim konuları](#github-için-yerel-issue-taslakları)

26 ortak filtre alanının kaynak bazında örnekleri, beş yeni canlı tekrar ve sonraki resmî yayın adayları ayrı matriste kayıtlı. [Filtre testleri ve kaynak adayları](filtre-test-matrisi.md)

Yayın adayı tekrarında iki kaynak erişim değişikliği görüldü. Doğrudan Yargıtay servisi 403 verdi. Bedesten alternatifi çalıştı. Eski Kamu İhale Bülteni formu 302 verdi. Bu yol tarayıcı yönlendirmesi ve onaylı yerel PDF araması olarak sunuluyor. [Son canlı tekrar](filtre-test-matrisi.md#yayın-adayı-son-canlı-tekrar)

| İş | Teslimat | Kabul ve test | Durum |
|---|---|---|---|
| 01 | .NET 10, resmî C# SDK, stdio, açık kaynak lisansı ve katalog | Masaüstü kurulumuna ve sürecine bağımlılık olmadan initialize/list/call, doğru keşif, yanlış parametre ve araç reddi. Katalog resmî HTTPS URL, eşsiz kimlik, çalışma durumu, çıktı ve tarihsel kapsam taşır. | Tamamlandı. 119 katalog girişi ve 20 stdio sözleşmesi doğrulandı. Varsayılan paket profilinde 14 araç açılıyor. |
| 02 | Bağımsız yerel kamu önbelleği ve onaylanmış künye deposu | `public_cache_list` ve `public_local_reference` ağsız. Kullanıcı hedefi, eski kayıt, atomik güncelleme, bozuk kayıt, tekrar ve iptal denemeleri. Kart görünümü ve erişilebilir durum bildirimi sınanır. | Tamamlandı. Ayrı MCP süreçlerinde kalıcılık, kısmi yazının görünmemesi, bozuk kayıtların atlanması ve onarım geçti. Güncel açık onay, tek kullanım, iptal ve sona erme sınandı. |
| 03 | Kullanıcının seçtiği klasörler ve bağımsız şifreli özel kasa | `case_list`, `document_search`, `document_read`, `petition_compare` için sentetik belgeler. Yol kaçışı, reparse/symlink, dosya değişmesi, yeniden açış, bozuk dosya ve başka profil erişimi testleri. | Tamamlandı. Seçilen dosyaların şifreli kopyası ve sürüme bağlı dava izinleri yerel stdio profilinde çalışıyor. |
| 04 | Seçili alıntı ve dış modele veri onayı | `quote_list` / `quote_read`. Bağlantı ve belge hashına bağlı geri alınabilir izin. Dosya değişince ret, iptalden sonra açık oturumda ret ve dış paylaşım kapalı testi. Dış model riskinde onay belirteci istemci metninden üretilmez. | Tamamlandı. Ayrı yerel stdio profili, imzalı ve süreli pasaj izni, açık dış model onayı ve geri alma sentetik belgelerle geçti. |
| 05 | Kamu ağ erişimi için yerel onay ve ilk adaptörler | Sabit resmî hedef, sorgu/kimlik/filtre/sayfa bazlı onay, süre/iptal, erişim engelinde durma, redakte günlük, sentetik taşıma ve kaynak bazlı kamu örneği. | Tamamlandı. Bedesten, Mevzuat ve Açık Dava’dan taşınan yedi yolun önceki canlı kabulü ile kalıcı ağ günlüğünün sentetik kabulü geçti. |
| 06 | İkinci kurum grubu ve filtreler | Yargıtay/Danıştay/UYAP Emsal/KYB, AYM norm ve BB, Uyuşmazlık, Sayıştay; ayrı kaynak seçicisi, gerçek künye ve ilk el bağlantı, desteklenmeyen filtreyi açık bildirme. | Tamamlandı. On arama kapsamı ortak rate limit ile canlı geçti. Gelişmiş sunucu filtreleri ve portal özelinde metin okuma karşılaştırma listesinden izlenir. |
| 07 | Mevzuat, Resmî Gazete ve TBMM | Kanun ve ikincil belge türü/madde, teklif-gerekçe-komisyon-tutanak, tarihsel metin ve RG değişiklik zinciri. Yayım, kabul, yürürlük ve seçilen sürüm tarihleri ayrılır. Kapsam dışı tarihler açıkça bildirilir. | Tamamlandı. Esas komisyon raporu, seçili kanunda madde konumu, CBK/KHK/mülga kayıt ve HMK 127/1 ile 346/2 tarihçe zincirleri canlı geçti. İlk yayım birincil HTML, değişiklik sayıları resmî PDF üzerinden doğrulandı. |
| 08 | Kurum ve ihale adaptörleri | Matris P2/P3. SPK, Reklam Kurulu ve Sigorta Tahkim bülteni içi arama, KİK karar no, EKAP İKN ve günlük bülten ayrı. Giriş/doğrulama gereken akış geçerli kamu çıktısıyla sınırlandırılır. | Tamamlandı. Kamu İhale Bülteni, SPK, Reklam Kurulu ve Sigorta Tahkim yayımları canlı geçti. KİK karar numarası, tam İKN ilan kronolojisi ve klasik tekil EKAP kaydı doğrulandı. EKAP v2 genel arama EK-03 issue taslağında. |
| 09 | Çok kaynaklı araştırma ve yeniden arama | Sorgu ve değişiklik önizlemesi, kullanıcının onayıyla kaynak bazında tekrar. Çapraz kurum tekilleştirme, farklı kayıtların korunması, kaynak kartları, oran/sonuç ve kısmi hata gösterimi. | Tamamlandı. Üç kaynak kapsamı, kaynak bazlı yeniden onay, kısmi sonuç ve ağsız önbellek tekrarı canlı geçti. Canlı kapsam çakışması 10 kaydı 9 karta indirdi. Çapraz portal tam künye ve çelişen kayıt testi çevrimdışı geçti. |
| 10 | Atıf doğrulama ve zinciri | Esas/karar/tarih/kurum, CELEX/ELI/ECLI, madde/sürüm ve kaynak pasajı. Çelişkili künye, çözümlenemeyen atıf, döngü, farklı metin hashı ve çeviri statüsü regresyonu. | Tamamlandı. Ortak rate limit ile altı künye ve karar → HMK m. 371 bağlantısı canlı doğrulandı. Çelişki ve kanıtsız bağlantı canlı, döngü ve eksik kanıt çevrimdışı sınandı. |
| 11 | İsteğe bağlı yerel RAG | Yerel sözcüksel arama ve isteğe bağlı yerel vektör. Kamu/özel indeksler ve kaynak etiketleri ayrılır. Model çağrısı kapalı mod, izin iptali ve yeniden indeksleme testleri geçer. | Tamamlandı. Kamu MCP ve özel yerel komut, ayrı izin listelerinden indekslenir. Model kapalıyken iki arama modu ve izin iptali geçti. |
| 12 | Karşılaştırma, kaynaklı Word/PDF raporu ve taslak | Kullanıcı önizleme ve açık yerel hedef onayı verir. Dosya çakışması/yeniden deneme, kaynak kartı, belge sürümü, sayfa ve doğrulanabilir kaynakça sınanır. | Tamamlandı. Özel kıyaslama, kaynaklı DOCX/PDF rapor ve taslak, önizleme bağı, hedef onayı ve izin iptali sentetik belgelerle geçti. |
| 13 | Paketleme ve istemci kabulü | Mevcut Windows bilgisayarında yalıtılmış dizinde Windows x64 EXE ve yerel .NET araç paketi, MCP istemcisi, sürüm, bağımlılık listesi ve kaldırma. Yayın ayrı yetkilendirme ile. | Tamamlandı. Yerel NuGet paketinden manifest ve `--tool-path` kurulumları, resmî C# MCP istemcisi ve kaldırma yeniden doğrulandı. |
| 14 | Resmî hedef başına istek hızı | Ortak taşıma ve hız sınırı kodu. Her hedef alan adı için ayrı süreçler arası kilit, dört saniye aralığı ve `Retry-After`. | Tamamlandı. 90 resmî HTTPS hedefi ayrı bütçeye sahiptir. Aynı hedef için süreçler arası ve yeniden başlatma sonrası koruma geçerli. |

Tasarım tercihi MIT lisansı ve Açık Dava ile aynı 2.3.1 SDK. Katalog durumları arama, kimlikle çağrı ve tarayıcı bağlantısı olarak gösterilir. Yayın son aşamada. [Deneme ve yayın listesi](resmi-erisim-ve-yayin-plani.md) · [Ağ isteği envanteri](ag-istekleri.md) · [Açık kaynak kapsam karşılaştırması](kaynak-kapsami-karsilastirma.md)

## Açık Dava kaynak eşitliği

Masaüstünün mevcut C# çağrı yolları incelendi. Aşağıdaki alt işler 05, 06, 07 ve 08’e bağlıdır. Her canlı adaptör kendi onay kapsamı, ortak rate limit’i, olumlu örnek, hatalı veya boş örnek ve resmî bağlantı doğrulamasıyla kabul edilir. Masaüstü kodunda var olan yolun bağımsız paketteki canlı kabulü ayrıca kaydedilir.

| İş | Kaynak | Masaüstünde doğrulanan çağrı yolu | Bağımsız paket teslimatı |
|---|---|---|---|
| 05a | DergiPark | MCP `public_article_metadata` ile OAI `GetRecord`; sayısal ID, sınırlı künye | Aynı kimlik, DOI/tarih/dil/bağlantı sözleşmesi ve canlı künye kabulü |
| 05b | EUR-Lex | MCP `public_eu_legislation_metadata` ile CELLAR; tam CELEX/ELI | Ayrı onay, AB mevzuat künyesi, dil ve resmî bağlantı |
| 05c | AİHM HUDOC künye | MCP `public_court_metadata` ile HUDOC RSS; başvuru veya basın kimliği | Dil ve belge türünü koruyan künye, sınırlı sonuç |
| 05d | ABAD / InfoCuria | Aynı MCP aracıyla CELLAR; ECLI veya dava numarası | ABAD künyesi, InfoCuria/EUR-Lex bağlantısı, doğru tür ve dil |
| 05e | AİHM HUDOC karar PDF’i | Masaüstünde `/official/preview` üzerinden resmî HUDOC belge kimliği ile PDF | Kimlikle izinli PDF önizlemesi; künye RSS akışından ayrı, sayfa ve metin kanıtı |
| 05f | KVKK karar özeti | Masaüstü `/official/preview` ile resmî içerik ID ve karar numarasına bağlı HTML | Kimlikle resmî özet okuyucu; kaynak görünümü özet türünü korur |
| 05g | Rekabet Kurulu kararı | Masaüstü `/official/preview` ile resmî karar GUID’sine bağlı PDF | Kimlikle resmî karar okuyucu; PDF künye ve metin doğrulaması |
| 06a | AYM, Uyuşmazlık, Sayıştay | Yerel künye araması ve resmî portal bağlantısı | Önce yerel künye eşitliği. Ardından AYM norm/bireysel, Uyuşmazlık ve Sayıştay daire/temyiz/Genel Kurul için ayrı canlı portal kabulü |
| 06b | Yargıtay ve Danıştay portalları, UYAP Emsal, KYB | Resmî portal bağlantıları ve yerel Bedesten künye eşleme | Her portala özgü kamu araması veya yayımlanmış açık erişim yolu. Bedesten aramasının üstüne ek kapsam açıkça kaydedilir |
| 07a | Resmî Gazete ve TBMM | Yerel yayın künyeleri ve tarihsel mevzuat iş akışları | Resmî sayı/mükerrer, TBMM kanun/teklif/gerekçe/tutanak için ayrı canlı adaptör ve kanıt |
| 08a | KİK, EKAP, BTK, BDDK, SPK, GİB ve diğer katalog kurumları | Kuruma göre yerel kayıt ve/veya resmî tarayıcı bağlantısı | KİK kararı, EKAP ilanı ve ihale bülteni ayrı. Kalan her kurum için kaynak matrisindeki filtre ve çıktı kabulü |

Kod kontrolü `backend/SecurityPolicy.cs`, `backend/Api/Research/PublicResearchEndpoints.cs`, `backend/OfficialPublicReader.cs`, `backend/Api/Research/Clients/OfficialInstitutionClient.cs`, `backend/Infrastructure/Research/Clients/OfficialInstitutionAddresses.cs` ve `backend/Application/Research/OfficialReferences/OfficialReferenceSearch.cs` üzerinden yapıldı. Masaüstü davranışının bu turdaki kanıtı çağrı yollarıdır.

### Bağımsız paketin canlı kabulü

| İş | Resmî örnek | Sonuç |
|---|---|---|
| 05a | DergiPark makale 1633975 | Geçti. Türkçe künye ve resmî makale bağlantısı. |
| 05b | EUR-Lex CELEX 32016R0679 | Geçti. İngilizce künye ve belge tarihi. |
| 05c | HUDOC RSS 43835/11 ENG | Geçti. İngilizce özet ve bir ilişkili künye. |
| 05d | ABAD C-311/18 | Geçti. Karar ve iki ilişkili künye. |
| 05e | HUDOC PDF S.A.S. / Fransa, 43835/11 | Geçti. Künye ve 12.000 karakterlik önizleme. |
| 05f | KVKK 2022/1358 | Geçti. 2022-12-23 tarihli karar özeti, 8.639 karakter. |
| 05g | Rekabet 24-27/653-272 | Geçti. 2024-06-27 tarihli PDF künye ve 12.000 karakterlik önizleme. |
| 07a | TBMM kanun künyesi 6098 | Geçti. Kabul tarihi 2011-01-11 ve Resmî Gazete sayı 27836. |
| 08b | TCMB 2024-06-28 USD | Kodda eklendi. Aynı resmî XML adresindeki iki canlı çağrı zaman aşımına uğradı; canlı kabul açık. |

Başarılı örneklerin her birinde oturum tekrarı aynı hash ile ağsız döndü. CELLAR ve HUDOC’un paylaşılan host bütçeleri uygulandı.

### Doğrudan mahkeme araması kabulü

| Kaynak | Resmî deneme | Sonuç |
|---|---|---|
| AYM norm denetimi | mülkiyet | 5 künye; ilk kayıt 2025/237 E., 2026/130 K. Kaynağın bildirdiği toplam 1.022. |
| AYM bireysel başvuru | mülkiyet | 5 künye; ilk başvuru 2021/833. Kaynağın bildirdiği toplam 5.036. |
| Uyuşmazlık Mahkemesi | kamulaştırma | İlk form sayfasından 20 künye. İlk kayıt 2026/371 E., 2026/403 K. Toplam sayı bildirilmedi. |
| Sayıştay Daire | ihale | 5 künye. Kaynağın bildirdiği toplam 6.232. |
| Sayıştay Temyiz Kurulu | ihale | 5 künye. Kaynağın bildirdiği toplam 5.881. İlk satır tutanak numarası taşımadı. |
| Sayıştay Genel Kurul | ihale | 4 künye, kaynak toplamı 4. İlk karar no 5415/1. |
| Yargıtay portalı | kira bedeli · 6. Hukuk Dairesi, 2015 | Dönen sayfaya uygulanan filtre E. 2014/10412, K. 2015/7871, 05.10.2015 künyesini verdi. [Resmî karar](https://karararama.yargitay.gov.tr/kararlar/2668869c-f68e-4c42-8968-2acf11e9d1fd) |
| Danıştay portalı | idari işlem | İlk kümede 10 kayıt. Dokuzunda esas, karar ve tarih alanları dolu. İlk kayıtta esas numarası boş, K. 2013/6135, 11.09.2013. [Resmî karar](https://karararama.danistay.gov.tr/karar/75266000) |
| UYAP Emsal | işe iade | İlk kümede 10 künye. İlk tam künye E. 2026/4954, K. 2026/1757, 06.11.2026. Genel «kira bedeli» denemesinde bazı eski kayıtların E./K. alanları boş geldi. [Resmî karar](https://emsal.uyap.gov.tr/karar/1236564200) |
| KYB | hakaret | Form ve sonuç listesi canlı geçti. 101 sonuçtan ilk 10 künye, örnek E. 2016/13712, K. 2016/15982, 17.10.2016. Sentetik CAPTCHA yanıtında sonuç çağrısı yapılmadan 24 saat bekleme doğrulandı. [Resmî karar](https://kyb.uyap.gov.tr/getDokuman?id=273770700) |

Her örnekte sonuç tekrarı oturum önbelleğinden geldi. AYM’nin iki sorgusu aynı host bütçesinden, Sayıştay’ın üç sorgusu aynı host bütçesinden geçti. Uyuşmazlık formunda GET ve POST ayrı istek olarak sayıldı. AYM sonuçları künye ve resmî arama bağlantısı düzeyinde. Uyuşmazlık’ta ilk sayfa açıktır. [Çalışma zamanı ağ envanteri](ag-istekleri.md)

29 Kasım 2026 kabulünde Danıştay ve UYAP Emsal aynı Bedesten host kilidini paylaştı. Eski Bedesten aramasının yöntemi `searchDocuments`, bu iki portalın form yöntemi `getEmsalKarar`. KYB’nin iki adımı aynı hostta dört saniye arayla çalıştı. Katalog/şema eşitliği, onaysız çağrı, geçersiz KYB sorgusu, desteklenmeyen sayfa ve tarihsel mevzuat filtresi çevrimdışı geçti.

Dört örneğin kimliği resmî detay servisinde de yanıt verdi. Yargıtay, Danıştay ve KYB örneklerinde karar numarası detay içeriğinde eşleşti. UYAP Emsal örneğinde karar numarası arama künyesinde doğrulandı, detay içeriğindeki eşleştirme açık. Portal bazlı detay ve tam metin kabulü kaynak kapsamı karşılaştırmasında izleniyor.

Açık Dava’da SRC-04 ve SRC-05, Yargıtay ve Danıştay sonuçlarını Bedesten üzerinden canlı doğrulamıştı. SRC-21, dört resmî portalın bağlantısını açmayı ve kullanıcıya dönen yerel künye eşlemesini doğrulamıştı. Bu kabul bağımsız MCP’nin eklediği dört arama seçicisini, bunların kullandığı uç noktaları ve ortak istek bütçesini kapsar. Yargıtay kendi yeni portalını 25 Kasım 2026’da duyurdu. [Yargıtay duyurusu](https://www.yargitay.gov.tr/index.php/sayfa/yeni-karar-arama-portali-kamunun-kullanimina-acilmistir/1887)

### Resmî Gazete ve TBMM canlı kabulü

| Akış | Deneme | Sonuç |
|---|---|---|
| Resmî Gazete tarih | 2026-11-03 | 33419 numaralı ana sayı. Tarih ve sayı PDF’den doğrulandı. [Resmî PDF](https://resmigazete.gov.tr/eskiler/2026/11/20261103.pdf) |
| Resmî Gazete sayı filtresi | 2026-11-03 ve 33419 | Bir eşleşme. |
| Resmî Gazete tarihsel arşiv | Yalnız 23359 | PDF künyesinden 01.06.1998 ve 23359 doğrulandı. Son dönem için sayı filtresi yayım tarihiyle kullanılabilir. [Resmî PDF](https://resmigazete.gov.tr/arsiv/23359.pdf) |
| Resmî Gazete mükerrer | 2026-10-27, 33413, mükerrer 1 | Yayım tarihi, sayı ve mükerrer ibaresi PDF’de eşleşti. [Resmî PDF](https://resmigazete.gov.tr/eskiler/2026/10/20261027M1.pdf) |
| TBMM teklif | 2/2239 | Bir teklif kaydı, geliş tarihi 26.06.2024. [Resmî teklif](https://www.tbmm.gov.tr/Yasama/KanunTeklifi/cc07c843-0c29-4bf5-9187-019054a60bee) |
| TBMM teklif metin sorgusu | «öğretmenlik mesleği» | Güncel dönem aramasında 8 kayıt, ilk künye 2/3941. [Resmî teklif](https://www.tbmm.gov.tr/Yasama/KanunTeklifi/6c796a3c-b26a-4900-af0e-01a11ff0b137) |
| TBMM gerekçe | 2/2239 teklifi, «eğitim sistemimizin» | Yerel ifade araması, gerekçenin PDF 12. sayfası, belge SHA-256 değeri. [Resmî PDF](https://cdn.tbmm.gov.tr/KKBSPublicFile/D28/Y2/T2/WebOnergeMetni/48b39fc1-3ada-4ff7-8ec9-4392eac77642.pdf) |
| TBMM Genel Kurul tutanağı | «öğretmenlik mesleği», 28. dönem, Haziran–Temmuz 2024 | Kaynak toplamı 125, ilk sayfada 10 kayıt. Örnek 111. birleşim, 28.07.2024, s. 78. [Resmî tutanak](https://www.tbmm.gov.tr/Tutanaklar/Tutanak?Id=e0f262f8-5db6-4c02-bea9-0190f91e0b61&BaslangicSayfa=78&BitisSayfa=78) |

Her başarılı örnekte oturum tekrarı ağsız döndü. İstekler aynı kalıcı host bütçesiyle sırayla sınandı. TBMM gerekçe yalnız seçilen teklif PDF’sinde aranır. Kurum genelinde gerekçe dizini ve görüntü tabanlı PDF’ler için OCR açık. [Ağ isteği envanteri](ag-istekleri.md)

### Komisyon, tarihsel mevzuat ve Resmî Gazete değişiklik zinciri

| Akış | Canlı kabul |
|---|---|
| TBMM esas komisyon raporu | 28. dönem, 143 sıra sayısı, 09.07.2024 tarihli tek rapor künyesi ve resmî PDF. [Rapor](https://cdn.tbmm.gov.tr/KKBSPublicFile/D28/Y2/T2/DosyaKomisyonRaporunuVerdi/044a4ca3-051e-4498-9cbb-f5f60a315f18.pdf) |
| HMK 127/1 tarihsel sürümü | 27.07.2020 ve 28.07.2020 sorguları farklı hüküm metinleri döndürdü. TBMM’deki ilk metin ve 7251 m. 12 ile m. 63 birlikte denetlendi. [7251 metni](https://cdn.tbmm.gov.tr/KKBSPublicFile/D27/Y3/T2/KanunMetni/989acdac-0135-4f4f-94e1-7983607a2aeb.html) |
| HMK 127/1 değişiklik zinciri | İki kayıt. 7251 için kabul 22.07.2020, yayım ve yürürlük 28.07.2020. 31199 sayısı Resmî Gazete PDF’sinde doğrulandı. [Resmî Gazete](https://resmigazete.gov.tr/eskiler/2020/07/20200728.pdf) |
| HMK 346/2 değişiklik zinciri | İki kayıt. 7499 için kabul 02.03.2024, yayım 12.03.2024, yürürlük 01.06.2024. 37/10-ç, 40/1-b ve geçiş hükmü TBMM metninde, 32487 sayısı Resmî Gazete PDF’sinde doğrulandı. [Resmî Gazete](https://resmigazete.gov.tr/eskiler/2024/03/20240312.pdf) |
| HMK 346/2 tarihsel sürümü | 01.06.2024 sorgusunda iki haftalık metin ve karar tarihine bağlı geçiş kaydı döndü. [7499 kabul metni](https://cdn.tbmm.gov.tr/KKBSPublicFile/D28/Y2/KanunMetni/48c107c3-a4dc-468e-bcf2-f7c8c24af1b0.htm) |
| İlk yayım | Doğrudan tarihli ve sayılı PDF rotaları sonuç vermedi. Zincir, birincil 27836 sayılı HTML nüshasında 04.02.2011 yayım tarihini, 6100’ün ilgili hükmünü ve m. 451 yürürlük hükmünü doğruladı. [İlk yayım](https://www.resmigazete.gov.tr/eskiler/2011/02/20110204-2.htm) |
| Madde konumu | 6098 sayılı Kanun’da ifade araması, madde 49 ve PDF sayfa 9 olarak döndü. [Mevzuat PDF’i](https://www.mevzuat.gov.tr/MevzuatMetin/1.5.6098.pdf) |
| Ek mevzuat türleri | Mevzuat Bilgi Sistemi üzerinden 1 sayılı CBK, 375 sayılı KHK ve 818 sayılı mülga Borçlar Kanunu kendi türleriyle canlı döndü. [Mevzuat Bilgi Sistemi](https://www.mevzuat.gov.tr/) |

Tarihçe kataloğu HMK 127/1 ve 346/2 için 19.11.2026’ya kadar doğrulanan kapsamı sunar. Katalog dışında durum inceleme gerektirir. OfficialTransport ilk ve devam çağrılarını, RequestBudget süreçler arası bekleme süresini ve Retry-After sınırını uygular. Resmî Gazete alan adı varyantları aynı bütçe anahtarına bağlıdır. **Genel kalan oran 11/14 (%78,6)**.

### KİK, EKAP ihale ilanı ve Kamu İhale Bülteni

| Kaynak | Resmî canlı deneme | Sonuç |
|---|---|---|
| KİK Kurul kararı | 2026/UM.IV-2866 | Arama servisi HTTP 429 döndürdü. Resmî kararın kamu nüshasında karar no ve 18.11.2026 tarihi görüldü. MCP üzerinden canlı arama kabulü açık. [Karar](https://ekap.kik.gov.tr/EKAP/Vatandas/KurulKararGoster.aspx?KararId=2814c6ad735a7d8bc949edc8ed0e1efa1ec7da8bae1bb66f19de2787d1c5e9c6) |
| EKAP ihale ilanı | 2026/1621650 | İKN arama servisi bağımsız denemede HTTP 429 döndürdü. İlan listesinin canlı kabulü açık. Çevrimdışı test, yalnız İKN’si eşleşen ihalenin ilan listesini çağırdığını ve sonuç ilanını dışarıda bıraktığını doğruladı. [Kamu araması](https://ekapv2.kik.gov.tr/ekap/search/2026_1621650) |
| Kamu İhale Bülteni | 26.11.2026, Hizmet | Canlı geçti. Bir ilan PDF’i ve bir sonuç PDF’i ayrı kayıtlarda, dosya adı, sayfa sayısı ve SHA-256 ile döndü. Oturum tekrarı önbellekten geldi. [Bülten arşivi](https://ekap.kik.gov.tr/ekap/ilan/bultenindirme.aspx) |

EKAP ve EKAP v2 aynı süreçler arası istek bütçesini kullanıyor. HTTP 429 sonrasında bekleme dolmadan sonuç servisine veya bülten formuna istek gönderilmedi. Kurul ve ilan ayrıştırması çevrimdışı geçti. Bülten formu tarih ve türle çalışır. PDF içi İKN konumu seçili belgeyle sınırlıdır. 08 kısmi kaldığı için genel kalan oran **11/14 (%78,6)**. [Ağ isteği envanteri](ag-istekleri.md)

### 08 yeniden deneme ve kurum bültenleri

| Kaynak | Canlı deneme | Kabul |
|---|---|---|
| KİK Kurul kararı | 2026/UM.IV-2866, önceki bekleme dolduktan sonra | HTTP 429 tekrarlandı. Kaynağın yeni bekleme zamanı 20.16.23 (Türkiye saati). Sonuç kabulü açık. |
| EKAP ihale ilanı | 2026/1621650, KİK denemesinin ortak beklemesi dolduktan sonra | HTTP 429 tekrarlandı. Kaynağın yeni bekleme zamanı 20.17.16 (Türkiye saati). İlan adımına ulaşılamadı. |
| SPK | 2026/86, «sermaye artırımı» | 27.11.2026 tarihli 19 sayfalık PDF. Fiziksel PDF sayfası 1 eşleşti. [Bülten](https://spk.gov.tr/data/6b09e5fe8f95db29b4c8c2c9/2026-86.pdf) |
| SPK ikinci dizin sayfası | 2026/55, «pay satış bilgi formu» | 31.08.2026 tarihli PDF’de sayfa 1 eşleşti. [Bülten](https://spk.gov.tr/data/6a959d0c8f95db2178a69d38/2026-55.pdf) |
| Reklam Kurulu | 373. toplantı, «İletişim Hizmetleri» | 10.09.2026 toplantısı, 91 sayfalık PDF. Fiziksel PDF sayfaları 1, 3, 4, 11, 13, 15 eşleşti. [Bülten](https://ticaret.gov.tr/data/5d1c9edd13b87615344cd4c8/_373_Reklam_Kurulu_Basin_Bulteni.pdf) |
| Sigorta Tahkim E-Bülteni | 67, «Hakem Listesi» | Tek sayfalık PDF’de sayfa 1 eşleşti. [E-Bülten](https://www.sigortatahkim.org/content/CmsFiles/bulten67.pdf) |
| Sigorta Tahkim Hakem Karar Dergisi | 66, K-2026/343892 | 97 sayfalık PDF’de içerik dizini ve kararın ilk sayfası, fiziksel PDF sayfaları 2 ve 3 eşleşti. [Dergi](https://www.sigortatahkim.org/content/CmsFiles/karardrgs66.pdf) |

Başarılı sorgular resmî dizini ve tek seçili PDF’yi ortak bütçeyle açtı. Beş sorgunun oturum tekrarı ağsız döndü. PDF içi ifade ve karar numarası yerelde arandı. SPK’da sonuç seçilen yıllık dizin sayfasıyla sınırlı. **Genel kalan iş 11/14 (%78,6)**. KİK ve EKAP canlı sonuç kabulü açık olduğu için 08 kapanmadı.

### 09 çok kaynaklı arama ve yeniden arama kabulü

| Akış | Sonuç |
|---|---|
| İlk toplu arama | Mevzuat 6098 m. 49, Bedesten ve Bedesten’in Yargıtay kapsamı, kaynaklar için 1 + 5 + 5 kayıt döndürdü. Ortak Bedesten hostu iki çağrıyı aynı süreçler arası bütçeyle sıraladı. [Mevzuat PDF’i](https://www.mevzuat.gov.tr/MevzuatMetin/1.5.6098.pdf) · [Bedesten](https://mevzuat.adalet.gov.tr/) |
| Sorgu iyileştirme ve kısmi sonuç | Ağsız önizleme, iki karar sorgusunda «kira» ifadesini «kira bedelinin tespiti» olarak değiştirdi. Mevzuat kimliği korundu. Yeni onay verilmeden iki değiştirilmiş sorgu `needs-review`, Mevzuat önbellek sonucu döndürdü. |
| Onaylı yeniden arama | Yeni yerel onayla üç kapsam da geçti ve 11 künye döndü. Aynı oturumda tekrar üç önbellek isabeti verdi. |
| Canlı tekilleştirme | Bedesten ve Yargıtay süzgeci aynı karar için iki kaynak kaydı verdi. 10 sonuç, 9 karta indi. Birleştirilen kart iki kaynak kapsamını da korudu. |
| Çapraz portal ve çelişki kontrolleri | Sentetik Yargıtay portalı ve Bedesten kayıtlarında, tam eşleşen kurum, daire ve E./K./tarih tek kart oldu. Farklı daire, tarih, belge hash’i ve aynı PDF’deki başka madde ayrı kaldı. |

Toplu arama en çok beş farklı kaynak kullanır. Önizleme ve tekilleştirme ağsızdır. Tekilleştirme farklı kimlikli kararlar için yalnız güvenilir ve tam eşleşen künye kullanır. KİK ve EKAP’a bu turda istek gönderilmedi. Yayın son aşamaya bırakıldı.

### 10 resmî atıf doğrulama ve zincir kabulü

Canlı betik `test-live-citation.mjs` resmî kaynaklara mevcut yerel onaylarla ve ortak `RequestBudget` üzerinden erişir. `links`, pasaj ve hash karşılaştırmaları yerelde değerlendirilir.

| Akış | Kanıt |
|---|---|
| Karar künyesi | Yargıtay 9. Hukuk Dairesi, E. 2026/5764, K. 2026/10588, 10.11.2026. Künye ve resmî tam metin Bedesten üzerinden doğrulandı. [Karar](https://mevzuat.adalet.gov.tr/ictihat/1238641400) |
| Karardan maddeye zincir | Karar pasajındaki 6100 sayılı Kanun m. 371, resmî PDF’nin 88. sayfasıyla eşleşti. Ters yön, pasaj kanıtı bulunamadığı için `unresolved` döndü. [Mevzuat PDF’i](https://www.mevzuat.gov.tr/MevzuatMetin/1.5.6100.pdf) |
| Tarihsel madde | HMK m. 127/1, 28.07.2020 itibarıyla TBMM’deki ilk metin ve 7251 sayılı değişiklik metninden doğrulandı. Yayım künyesi Resmî Gazete bağlantısıyla döndü. [TBMM değişiklik metni](https://cdn.tbmm.gov.tr/KKBSPublicFile/D27/Y3/T2/KanunMetni/989acdac-0135-4f4f-94e1-7983607a2aeb.html) · [Resmî Gazete](https://resmigazete.gov.tr/eskiler/2020/07/20200728-14.htm) |
| AB künyesi | 32016R0679 CELEX ve ELI ile aynı tüzüğe çözüldü. ECLI:EU:C:2020:559, CELLAR’dan 62018CJ0311 kararına çözüldü. AB sonuçları İngilizce künye ve `translationStatus: unverified` taşır. [ELI](https://eur-lex.europa.eu/eli/reg/2016/679/oj) · [Karar](https://eur-lex.europa.eu/legal-content/EN/TXT/?uri=CELEX:62018CJ0311) |
| Çelişki ve regresyon | Aynı kararda yanlış karar numarası ve SHA-256 birlikte `conflict` döndü. Canlı pasaj tekrarı geçti. Çevrimdışı testler yönlü döngüyü, eksik ya da eskimiş kanıtı, madde numarası sınırını, çeviri statüsünü ve onaysız çağrıyı sınadı. Derleme, stdio ve ortak bütçe regresyonları geçti. |

Kapsam, Bedesten’de okunabilen kararlar, numarayla açılan kanunlar, katalogdaki tarihsel hükümler ve AB künye rotalarıdır. Bir çağrıda en çok altı atıf doğrulanır. Zincir bu küme içinde kurulur. AB rotalarında tam metin ve çeviri ayrı kabul gerektirir. Portal bazında diğer karar metinleri kaynak kapsamı işlerinden izlenir.

### 11 yerel arama indeksi kabulü

| Akış | Sonuç |
|---|---|
| Kapsam ayrımı | Kamu MCP araması yalnız kamu izin listesini, özel CLI yalnız özel izin listesini kullandı. Ters kapsamdaki izin listeleri reddedildi. Özel sentetik terim kamu MCP’de sonuç vermedi. |
| Model kapalı ve kaynak etiketi | Her iki kapsamda sözcük ve isteğe bağlı karakter üçlüsü vektör araması `modelEnabled: false` ile geçti. Türkçe sorgu, yazım varyantı, kaynak etiketi, etiket filtresi ve belge SHA-256 kontrol edildi. TXT, Markdown ve tek sayfalı metin katmanlı PDF sentetik dosyalarla sınandı. |
| İzin iptali | Açık kamu MCP oturumunda izin girdisi kaldırılınca önceki pasaj sözcük ve vektör sonuçlarından çıktı. Süreç içi C# denemesinde aynı işlem sıcak özel indeks ve vektör için geçti. Diğer kapsam etkilenmedi. |
| Dosya değişikliği | İçerik değiştiğinde eski hash ile dosya sonuçtan çıkarıldı. Yeni hash onayıyla yeni pasaj geldi. Bozuk veya silinen izin listesi ve dizin dışı yol reddedildi. |
| Regresyon | Derleme, C# testleri, 19 sözleşmeli stdio ve özel komut/kamu MCP uçtan uca testi geçti. |

İndeksler oturum belleğinde tutulur. Kamu önbelleği, kalıcı özel kasa ve özel belge izinlerinin MCP istemcisine aktarımı 02–04 kapsamındadır.

### 12 dilekçe kıyaslama ve yerel çıktı kabulü

| Akış | Sonuç |
|---|---|
| Özel kıyaslama | Sentetik iki dilekçedeki tarih ve tutar değişiklikleri satır konumlarıyla çıktı. Açık paylaşım onayıyla başlatılan ayrı özel MCP yalnız `petition_compare` sundu. Açık oturumda belge izni kaldırılınca kıyas reddedildi. |
| Önizleme ve kaydetme onayı | Önizleme dosya yazmadı. Kaydetme açık hedef onayı ve o hedefe, türe, kaynak sürümlerine ve içeriğe bağlı SHA-256 gerektirdi. Eksik onay, farklı hedef veya tür, değişen belge ve iptal edilen özel veya kamu izni sınandı. |
| Çakışma ve yeniden deneme | Her dört çıktıda mevcut hedefe ikinci yazma reddedildi ve ilk çıktı byte düzeyinde korundu. Denemelerden sonra geçici dosya kalmadı. |
| Kaynakça | Özel kaynak etiketleri, satır, fiziksel PDF sayfası ve belge SHA-256 ile ilişkilendirildi. Seçili kamu pasajı yerel izinli metinde birebir arandı. Kaynakta bulunmayan pasaj reddedildi. Onaylı HTTPS künye bağlantısı kaynakçaya taşındı. |
| Çıktı doğrulaması | Sentetik rapor ve taslak DOCX ve PDF olarak üretildi. DOCX ve PDF yeniden belge olarak okundu. İki DOCX Word ile, iki PDF Poppler ile render edilip sayfa düzeni ve Türkçe karakterler görsel olarak kontrol edildi. Derleme, C# ve stdio regresyonları geçti. |

### 13 paket ve istemci kabulü

| Akış | Sonuç |
|---|---|
| Yerel çıktılar | [Windows x64 tek dosya](https://github.com/Umutoku/acik-dava-hukuk-mcp-public/releases/download/v0.1.0/HukukMcp.exe) ve [AcikDava.HukukMcp 0.1.0 NuGet paketi](https://github.com/Umutoku/acik-dava-hukuk-mcp-public/releases/download/v0.1.0/AcikDava.HukukMcp.0.1.0.nupkg) .NET SDK 10.0.404 ile üretildi. [SHA-256](https://github.com/Umutoku/acik-dava-hukuk-mcp-public/releases/download/v0.1.0/SHA256SUMS.txt) · [Bağımlılıklar](https://github.com/Umutoku/acik-dava-hukuk-mcp-public/releases/download/v0.1.0/dependencies.json) |
| Tek dosya | EXE boş bir dizine kopyalandı. `dotnet` PATH’ten çıkarılıp paylaşılan çalışma zamanı yolları boş bir konuma yönlendirildi. Host izi gömülü .NET 10.0.15’i seçtiğini gösterdi. Kopya test sonunda kaldırıldı. |
| Yerel .NET aracı | Ayrı CLI profili, boş NuGet önbellekleri ve çevrimdışı yerel paket kaynağı kullanıldı. Proje manifesti ve `--tool-path` kurulumları sınandı. Kaldırma sonrası manifest boşaldı, yerel komut çalışmadı ve shim dosyası silindi. |
| MCP istemcisi | Resmî C# SDK istemcisi EXE, manifestli yerel araç ve tool-path shim’ine stdio üzerinden bağlandı. 29.11.2026 yeniden testinde her üçünde sürüm 0.1.0, 13 kamu aracı ve 64 kaynak doğrulandı. `public_local_search` beklenen sentetik belgeyi döndürdü. Test betiği süreçleri doğrudan başlatıp SDK’yı stdio akışlarına bağladı. |
| Bu bilgisayarda son kabul | `Test-WindowsPackages.ps1`, yeni bir test dizininde yerel paketlerin SHA-256 özetlerini kontrol etti. Kurulum ve kaldırma iki araç kipinde geçti. Manifest girdisi kaldırıldı, komut artık başlatılamadı ve shim dosyası silindi. Betik 0 çıkış koduyla bitti. .NET iş yükü doğrulama uyarısına karşın tüm kontroller geçti. |

Kabul kapsamı kullanıcının isteğiyle mevcut Windows bilgisayarı olarak belirlendi. Temiz Windows konuğu ve diğer işletim sistemleri bu kabulün kapsamı dışında. Paketler yerel çalışma alanında hazır. Yayın yapılmadı.

### 14 ortak istek bütçesi kabulü

| Akış | Sonuç |
|---|---|
| Kaynak kapsamı | Ağ envanterindeki 45 rotanın 23 HTTPS hostu taşıma katmanındaki izinli adreslerle eşleşti. 19 bütçe grubu üzerinden her host için sentetik istek ve dört saniyelik engel sınandı. Kayıtsız host, HTTP ve beklenmeyen port ağ katmanına ulaşmadan reddedildi. |
| Süreçler arası bütçe | Farklı süreçler aynı kaynakta çakışmadı. Bir kaynak beklerken boş yuva üzerinden başka kaynak çalıştı. İki etkin yuvada üçüncü kaynak reddedildi. 31. istek, ilgili host boş olsa da 60 saniyelik kayan pencere dolduğu için reddedildi ve pencere açılınca kabul edildi. |
| 429 ve `Retry-After` | Saniye ve HTTP tarihi biçimleri başka süreçte ve EKAP adres varyantında korundu. Bekleme bitene kadar ağ işleyicisi çağrılmadı. Eksik, bozuk ve çift değer 24 saatlik ara verdi. Sıfır ve geçmiş tarih, mevcut dört saniyelik aralığı kısaltmadı. 503 ve 403 davranışları da sınandı. |
| Devam ve önbellek | TBMM portalı ile CDN aynı bütçeyi paylaştı. Eski CDN beklemesi korunup ortak devam isteğine dört saniye uygulandı. Eşzamanlı onaylı aynı sorgu tek istek yaptı. Geçerli önbellek tekrarında ağ isteği yapılmadı. |
| Paket regresyonu | Güncellenen yerel EXE ve NuGet aracı yeniden üretildi. Yalıtılmış Windows ana makine testinde üç stdio başlatma biçimi ve kaldırma yeniden geçti. Temiz Windows konuğu kabulü 13’te açık. |

HTTP durumları ve başlıklar sentetik yanıtlarla sınandı. Bu kabul sırasında KİK ve EKAP’a canlı istek gönderilmedi.

### 02 kalıcı yerel kamu önbelleği kabulü

| Akış | Sonuç |
|---|---|
| Yerel kalıcılık | Sentetik kamu araması ve karar okuması ilk MCP sürecinde kullanıcı dizinine iki künye yazdı. Standart stdio sunucusu canlı izin almadan yeniden başlatıldı. İki künye, karar sürümü ve SHA-256 ile listelendi. Belge gövdesi ve arama sorgusu dosyalarda yer almadı. |
| Bozuk kayıt ve onarım | Geçersiz JSON, sağlama özeti uyuşmazlığı ve yanlış dosya anahtarı atlandı. Yarım kalmış geçici dosya görünmedi. Sağlam kayıt okunmaya devam etti. Sonraki onaylı sonuç bozuk kaydı atomik olarak yeniledi. Eski gözlem daha güncel künyenin üzerine yazmadı. |
| Yerel paylaşım onayı | Parametresiz araç, seçilen künyelerin güncel önizleme özeti ve süreli onayla bir oturumda bir kez döndü. Değişen paket, kaldırılan dosya, yeniden başlatma sonrası kaldırılmış onay, süresi dolmuş onay ve aynı oturumdaki tekrar reddedildi. |
| Kaynak kartları | MCP kaynak URI’si, yapılandırılmış kartlar ve boş ağ alanı kısıtı stdio üzerinden görüldü. Playwright denemesinde iframe el sıkışması, erişilebilir canlı durum, 360 piksel genişliğe sığan kart ve HTML benzeri başlığın düz metin olarak gösterilmesi geçti. |
| Paket regresyonu | Yerel EXE ve NuGet aracı güncellendi. Üç Windows ana makine kurulum biçiminde C# SDK istemcisi iki yeni aracı da listeledi. Çevrimdışı kurulum ve kaldırma geçti. |

Kalıcı depo ve araçlar bağımsız C# MCP’ye aittir. Kabul sentetik yanıtlar ve yerel dosyalarla yürütüldü.

### 03 seçili klasörler ve şifreli özel kasa kabulü

| Akış | Sonuç |
|---|---|
| Seçim ve şifreleme | Ayrı iki sentetik klasörden açıkça listelenen TXT, Markdown ve PDF alındı. Seçim dışı dosya, üst dizin kaçışı ve Windows junction üzerinden başka dizine geçiş engellendi. Parola, dava adı, belge gövdesi ve kaynak klasör yolu kasa dosyasında düz metin olarak bulunmadı. |
| Özel araçlar | Ayrı stdio profilinde `case_list`, `document_search`, `document_read` ve `petition_compare` araçlarının giriş şemaları doğrulandı. Türkçe arama, fiziksel PDF sayfası, geçerli SHA-256 ile sonraki 20.000 karakterlik parça ve emoji sınırı geçti. |
| İzinler ve yalıtım | Başlatma onayı olmadan özel profil açılmadı. Yetkisiz dava araması, doğrudan okuma, kıyas ve yanlış kasa kimliği reddedildi. Açık süreçte izin kaldırılınca erişim kesildi. Kamu profili özel araçları sunmadı. |
| Yeniden açış ve değişiklik | Yeni süreç aynı kasayı açtı. Seçili kaynak dosya değiştiğinde eski özetle içe alma reddedildi ve önceki kasa korundu. Onaylı yeni kasa sürümü eski kapsamı geçersiz kıldı. Önceki metin özetiyle devam isteği reddedildi. |
| Bütünlük | Yanlış parola ve şifreli dosyada tek bayt değişikliğiyle yapılan okuma reddedildi. Mevcut kasa açık sürüm doğrulamasıyla atomik olarak değiştirildi. Geçici dosya kalmadı. |
| Yerel paket | Güncellenen Windows EXE’de sentetik kasa kabulü tekrar geçti. EXE ve NuGet aracının SDK, stdio ve kaldırma regresyonları Windows ana makinesinde geçti. |

Kasa özgün C# kodu ve .NET şifreleme API’leriyle yerelde çalışır. Seçili klasörler açık seçim dosyası üzerinden kopyalanır. Kaynak değişiklikleri yeni, onaylı içe alımla kasaya yansır.

### 04 seçili alıntı ve dış model onayı kabulü

| Akış | Sonuç |
|---|---|
| Araç kapsamı | Ayrı stdio profilinde iki araç sözleşmesi doğrulandı. Liste yalnız alıntı kimliği, kaynak, konum ve kullanılabilirlik verdi. Okuma seçili Unicode pasajı ve belge özetlerini döndürdü. Komşu satırlar ve bütün belge araçları paylaşım kapsamına girmedi. |
| Açık onay | Yerel önizleme ve ayrı onay komutu kullanıldı. Yanlış önizleme özeti, yerel ve dış mod uyuşmazlığı veya dış aktarım başlatma bayrağının eksikliği reddedildi. MCP argümanları onay oluşturamadı. |
| Bağlantı ve bütünlük | Alıcı, bağlantı kimliği, onay dosyası yolu, kasa sürümü ve pasaj özetleri HMAC-SHA256 imzasına bağlandı. Farklı alıcı, farklı bağlantı, kopyalanmış onay dosyası ve imzalı seçimde yapılan değişiklik reddedildi. İzin dosyasına pasaj metni yazılmadı. |
| İptal ve sürüm | Onay dosyası kaldırılınca açık oturumdaki iki araç ve yeni süreç erişimi reddetti. Yeni kasa sürümünde eski onay geçersiz kaldı. İmzalı onay son geçerlilik anında zaman sınırı testinden geçti. |
| Yerel paket | Alıntı kabulü hem .NET derlemesinde hem tek dosyalı Windows EXE’de geçti. Güncellenen EXE ve NuGet aracının stdio, kurulum ve kaldırma regresyonları Windows ana makinesinde geçti. |

Kabul yalnız yerel stdio ve sentetik belgelerle yapıldı. Dış model onayı, seçili pasajın yetkili yerel istemciye teslimini kapsar. İstemciye bağlı sağlayıcının kimliğini yerel başlatıcı seçer.

### 05 kalıcı yerel ağ günlüğü kabulü

| Akış | Sonuç |
|---|---|
| Kalıcılık ve gizlilik | İlk süreç kapatıldı. Aynı yerel dizini açan ikinci süreç iki yeni kayıt yazdı, ilk kaydın içeriği korundu. JSON alan listesi doğrulandı. Sentetik özel değerler URL yolundan, sorgudan, istek ve yanıt başlıklarından, gövdelerden ve taşıma hata metninden günlüğe geçmedi. |
| Sonuçlar | Sentetik HTTP 200, 429 ve bağlantı hatası için üç kayıt doğrulandı. 429 ortak bütçede işlendi. Bütçe tarafından reddedilen çağrıda gönderim ve günlük kaydı oluşmadı. |
| Günlük kullanılamadığında | Günlük klasörünün yerinde dosya olduğunda kayıt açılamadı, arama onayı tüketilmedi ve ağ işleyicisine çağrı gitmedi. |
| MCP regresyonu | C# test takımı ve stdio kontrolü geçti. Kamu kataloğundaki 64 kaynak ve 19 araç sözleşmesi doğrulandı. |
| Yerel paket | Windows ana makinesinde tek dosyalı EXE ve yerel NuGet aracının SDK bağlantısı, kurulum ve kaldırma kontrolleri geçti. EXE ile seçili alıntı regresyonu geçti. Ek özel kasa regresyonu, Windows sandbox'ı test bağlantısının oluşturulmasına `EPERM` döndürdüğü için bu turda tamamlanamadı. |

Bu kabul sentetik HTTP yanıtlarıyla yürütüldü. 08’in canlı KİK ve EKAP kabulü ayrıca açık.

### 08 KİK ve EKAP canlı yeniden denemesi · 29.11.2026

| Akış | Türkiye saati | Canlı sonuç |
|---|---|---|
| KİK Kurul kararı, `2026/UM.IV-2866` | 22.39.29 | Arama servisi HTTP 429 döndürdü. Karar numarası ve tarih eşleşmesi MCP üzerinden doğrulanamadı. Ortak bekleme 22.39.59,847’ye kadar uzadı. [Resmî karar](https://ekap.kik.gov.tr/EKAP/Vatandas/KurulKararGoster.aspx?KararId=2814c6ad735a7d8bc949edc8ed0e1efa1ec7da8bae1bb66f19de2787d1c5e9c6) |
| EKAP ihale ilanı, `2026/1621650` | 22.40.01 | KİK beklemesi dolduktan sonra gönderildi. İKN arama servisi HTTP 429 döndürdü. İlan listesi adımına ulaşılamadı. Yeni ortak bekleme 22.40.32,011’e kadar kaydedildi. [Resmî ihale araması](https://ekapv2.kik.gov.tr/ekap/search/2026_1621650) |

Her iki canlı deneme mevcut stdio `public_search` senaryoları ve paylaşılan `work/live-source-budget` diziniyle yapıldı. Yerel ağ günlüğü, aynı resmî hosttaki iki HTTP 429 kaydını ve EKAP isteğinin KİK beklemesinden sonra başladığını doğruladı. İlk sandbox denemesinde güvenli bağlantı kurulamadığı için HTTP durum kodu oluşmadı. Canlı kabul iki kaynak için de açık. **Genel kalan iş 2/14 (%14,3).** Yayın yapılmadı.

### 08 son yeniden deneme ve kaynak genişletme · 29.11.2026

| Akış | Türkiye saati | Sonuç |
|---|---|---|
| KİK Kurul kararı `2026/UM.IV-2866` | 22.48.17,362 | Mevcut MCP araması HTTP 429 döndürdü. Ortak bekleme 22.48.47,722’ye kadar kaydedildi. |
| EKAP ihale ilanı `2026/1621650` | 22.48.48,711 | KİK beklemesi dolduktan sonra gönderildi. İKN araması HTTP 429 döndürdü, ilan adımına ulaşılamadı. Ortak bekleme 22.49.19,087’ye kadar kaydedildi. |
| Alternatif resmî belge | Aynı gün | EKAP kamu nüshasında karar no, tarih, tam metin ve aynı İKN görüldü. İhaleyi yapan Belen Belediyesi’nin resmî ilanında bu İKN ve ilan metni eşleşti. [KİK kararı](https://ekap.kik.gov.tr/EKAP/Vatandas/KurulKararGoster.aspx?KararId=2814c6ad735a7d8bc949edc8ed0e1efa1ec7da8bae1bb66f19de2787d1c5e9c6) · [Belen Belediyesi ilanı](https://www.belen.bel.tr/2026/09/elektronik-denetleme-sistemi-eds-malzemesi-satin-alinacaktir) |
| Alternatif resmî arama | Aynı gün | e-Devlet’in iki kamu formu ve klasik EKAP ekranı görüldü. Sonuç verisi ve otomatik erişim koşulları doğrulanmadı. Bülten arşivi tarih ve ihale türü ile kullanım için mevcut adaptörde canlı kabul edilmişti. [Kurul karar sorgulama](https://turkiye.gov.tr/kik-kurul-karar-sorgula) · [İhale arama](https://turkiye.gov.tr/kik-ihale-sorgula) · [Bülten arşivi](https://ekap.kik.gov.tr/ekap/ilan/bultenindirme.aspx) |

Canlı çağrılar aynı `work/live-source-budget` diziniyle birer kez yapıldı. Yerel ağ günlüğü iki 429’u ve ortak beklemeye uyulduğunu doğruladı. 08 açık, genel kalan **1/14 (%7,1)**. Yayın yapılmadı.

GitHub taramasından çıkan ek işler uygulama sırasına yazıldı. Önce KİK resmî belge kimliğiyle okuma, yayımlanmış ihale kanıtının eşleştirilmesi ve e-Devlet kamu sonucu fizibilitesi. Ardından İlan.gov.tr, doğrudan temin, GİB, düzenleyici kurumlar ve mahkeme portalı tam metni. Uluslararası öncelikler belgeli TED ve CELLAR yolları. [GitHub karşılaştırması, kaynak adresleri ve kabul ölçütleri](github-ve-ek-resmi-kaynaklar.md)

## Kaynak genişletme iş listesi

### Proje genelinde mimari ve okunabilirlik kabulü

Bu kural bağımsız MCP’nin tamamı için geçerlidir. Değişen kodda sınıfın sorumluluğu adından ve giriş noktasından anlaşılmalı. MCP protokolü ve CLI, kullanım senaryolarını çağırmalı. Kurum adaptörü taşıma katmanını kullanmalı. Protokol, taşıma, ayrıştırma, izin kararı ve dosya/şifreleme işlemleri aynı sınıfta birikmemeli. Kurum yolları ve protokol değerleri ilgili sabitlerde, kullanıcı mesajları kaynak dosyalarında tutulmalı. Varlığı yalnız satır sayısına dayanan soyutlamalar eklenmemeli.

| Kimlik | Açık mimari inceleme ve kabul |
|---|---|
| MİM-01 | **Tamamlandı.** `Program` başlatma ve bileşenleri bağlama, `PublicCatalogServer` protokol yönlendirmesi, ayrı özel kasa ve alıntı girişleri kendi izinli araç akışını yürütüyor. Tekil ve toplu tarayıcı sorgularında ortak doğrulama uygulandı. Dört bozuk başlatma biçimi, 20 araç sözleşmesi, özel profiller, kaynak hatasından sonra sağlıklı çağrı ve aynı oturumda YSK tarayıcı yönlendirmesi geçti. |
| MİM-02 | **Tamamlandı.** Kamu aramasında kaynak seçimi, doğrulama ve önbellek davranışı aynı kaynak kaydından çözülüyor. Bedesten araması, yanıt ayrıştırması ve karar okuması aynı kaynak modülünde. Canlı Bedesten, Mevzuat, Resmî Gazete ve TBMM örnekleri geçti. Sabit hedef, ortak bütçe, kaynak başına hata ve bozuk yanıt regresyonları geçti. |
| MİM-03 | **Tamamlandı.** `VaultEncryption` ADVAULT1 şifrelemesini ve alıntı imza anahtarını, `PrivateVault` kasa dosyasını ve revizyonu, `PrivateVaultTools` izinli dava ve belge erişimini, `QuoteApproval` alıcı ve bağlantıya bağlı alıntı onayını yönetiyor. Önceki derlemenin yazdığı kasa yeni derlemede okundu. Yeni derlemenin yazdığı revizyon önceki derlemede açıldı. Dizin bağlantısı, belge değişikliği, yerel kapsam, alıntı iptali ve değişiklik testleri geçti. |
| MİM-04 | **Tamamlandı.** `PublicCacheStore` doğrulanmış künye saklama ve onarımını, `LocalSearchIndex` izinli yerel aramayı, `PetitionComparison` seçme ve kıyaslamayı yürütüyor. Çıktı akışı `PetitionExport` içinde, biçimleyiciler DOCX/PDF/UDF sınıflarında. Önceki derleme ile yazılan önbellek kayıtları ayrı MCP sürecinde tekrar okundu. Bozuk ve yarım kayıt, model kapalı arama, sıcak izin iptali, önizleme özeti, çıktı çakışması ve kullanıcı onaylı yerel dosya kabulü geçti. |
| MİM-05 | **Tamamlandı.** Uygulama projesi test kaynaklarını paket dışında tutuyor. Windows EXE, manifest ve `--tool-path` kurulumlarında SDK ile 13 kamu aracı, 70 kaynak ve üç yeni arama kaynağının gömülü şeması doğrulandı. Çevrimdışı kaldırma kontrolleri geçti. |

İlk tarama, kapsamı bu dosyalarda yoğunlaştırdı. Her inceleme davranış değiştirmeden ve mevcut sınırları test ederek ayrı kapatılır. Bu çapraz kabul kalemleri, kaynak genişletme yüzdesiyle birlikte raporlanır.

#### 7 Aralık 2026 · Proje genelinde mimari düzenleme

| İş | Kabul |
|---|---|
| 1. Başlangıç ölçümü | Önceki özel dağıtım derlemesiyle 73 C# senaryosu, stdio ve kamu önbelleği geçti. .NET analizörlerinde başlangıçta 29 uyarı görüldü. |
| 2. Bedesten pilotu | Kaynak kimliği, arama istemcisi, yanıt ayrıştırıcısı ve karar okuyucusu aynı modüle alındı. Bedesten’de 8. Hukuk Dairesinin 2026/6559 E., 2026/6499 K. kararının künyesi ve tam metni canlı doğrulandı. |
| 3. Tek arama kaydı | Kaynak doğrulaması, istemci seçimi ve önbellek kapsamı ortak kayda bağlandı. 10.062 sorgu, hata ve önbellek karşılaştırma kaydı eski derlemeyle birebir eşleşti. |
| 4. Kaynak aileleri ve uygulama girişi | Kurumlar, mahkemeler, mevzuat, ihale, akademik ve uluslararası kaynaklar kendi klasörlerine ayrıldı. CLI komutları, MCP başlatma, araç çağrıları ve ortak HTTP farklı bileşenlerde. |
| 5. Hata ve güvenlik davranışı | 97 hedefin HTTPS izin listesi, süreçler arası bütçe, 429 ve `Retry-After` izolasyonu, bozuk veri, özel izinler ve yerel ağ günlüğü testleri geçti. |
| 6. Okunabilirlik ve geliştirici rehberi | CA1502, CA1505 ve CA1506 uyarıları 29’dan 23’e indi. Merkezi kaynak dallarıyla ilgili `SearchRequest.Parse`, `OfficialSearchClient.Dispatch` ve `SearchCacheKey.From` uyarıları kalktı. [Kaynak ekleme rehberi](hukuk-mcp/README.md#kod-yapısı-ve-kaynak-ekleme) |
| 7. Son yerel kabul | Kilitli Release derlemesi 0 uyarı ve 0 hata, 74 C# senaryosu ve 20 stdio sözleşmesi geçti. Windows EXE ve .NET aracı çevrimdışı kurulum, MCP SDK ile kullanım ve kaldırma denemelerini geçti. |

#### Kalan sorumluluk ayrımları

Yüzde, kabul testi geçen satır sayısının sekize bölünmesiyle hesaplanır. Bu ölçüm kaynak sayısından ve analizör uyarı adedinden ayrıdır.

**Son doğrulanan ilerleme 8/8 (%100).**

| İş | Ayrılacak sorumluluklar | Kapanış kanıtı | Durum |
|---|---|---|---|
| AY-01 · Kurum bültenleri | Sorgu doğrulaması, HTML dizininden belge seçimi, PDF pasajı ve HTTP akışı | SPK 2026/86, Reklam Kurulu 373 ve Sigorta Tahkim dergisi 66 canlı geçti. Yabancı bağlantı, çifte kayıt ve filtre testleri geçti. | Tamamlandı |
| AY-02 · Tarihsel mevzuat | Kapsam kataloğu, resmî metin doğrulama, yürürlük sürümü ve sonuç künyesi | HMK 127 için iki yürürlük tarihi ve HMK 346 zinciri canlı geçti. Kapsam dışı tarih ve kısmi Resmî Gazete kanıtı testleri geçti. | Tamamlandı |
| AY-03 · Ortak HTTP | İstek yaşam döngüsü, HTTP yanıt politikası ve sınırlandırılmış gövde okuma | 97 hedefin bütçesi, 403, 429, `Retry-After`, yönlendirme, ağ günlüğü ve hata izolasyonu regresyonları geçti. | Tamamlandı |
| AY-04 · Mevzuat ve TBMM | Kanun PDF’inin kimlik ve madde çıkarımı, TBMM teklif/gerekçe/tutanak işlemlerinin sahipliği | 6098 PDF’inde madde konumu, teklif 2/2239, gerekçe 12. sayfa, tutanak ve komisyon 143 canlı geçti. | Tamamlandı |
| AY-05 · MCP giriş katmanı | Başlatma argümanları, araç seçimi, kamu araması ve resmî belge okuma işlemleri | 20 araç sözleşmesi, bozuk başlangıç girdileri, tekil ve karma toplu arama geçti. 10.062 doğrulama ve önbellek karşılaştırması önceki yayınla eşleşti. | Tamamlandı |
| AY-06 · Uluslararası ayrıştırıcılar | Birleşik Krallık XML’i, HCCH statü tabloları ve UNCITRAL kayıtlarının belge yapısı ve alan doğrulaması | Kimlik, tarih ve dış bağlantı testleri geçti. HCCH Türkiye kaydı ve CLOUT 281 canlı geçti. Birleşik Krallık ilk istekte zaman aşımına uğradı. Aynı tarihli XML tekrarda önceki ve yeni derlemeyle aynı SHA-256 değerini verdi. | Tamamlandı |
| AY-07 · Mimari regresyon | Kaynakların izinli taşıma üzerinden çıkması ve araç katmanının ortak arama akışını kullanması | Derlenmiş uygulamada tek HTTP taşıma yolu, ortak HTTP kurulumu ve MCP aramasının ortak arama akışına düşmesi doğrulandı. | Tamamlandı |
| AY-08 · Son yerel kabul | Önce/sonra analizör ölçümü, kilitli derleme, tüm MCP profilleri ve Windows paketi | Aynı eşiklerde uyarı sayısı 23’ten 11’e indi. Kilitli derleme, 76 C# senaryosu, 20 stdio sözleşmesi, sentetik kasa ve rapor testleri, Windows EXE ve .NET araç kurulumu/kaldırma geçti. | Tamamlandı |

Bu sekiz kabul tamamlandığında 11 kod kalitesi uyarısı kalmıştı. Sonraki uyarı düzeltmeleri aşağıdaki listede yer alır.

#### Kalan 11 analizör uyarısı

**Kapanan 11/11 (%100), kalan 0/11 (%0).** Aynı ayarlarla CA1502, CA1505 ve CA1506 taraması sıfır uyarı verdi. Kilitli Release derlemesi, 76 C# senaryosu, 20 MCP stdio sözleşmesi ve önceki derlemeyle 10.062 sorgu, hata ve önbellek karşılaştırması geçti.

| İş | Uyarı | Düzeltme ve kabul | Durum |
|---|---|---|---|
| KQ-01 | CA1506 · Sayıştay `Search` | Form gönderimi ve karar listesi okuması ayrıldı. Sentetik tam künye, boş sonuç ve resmî daire araması geçti. | Kapandı |
| KQ-02 | CA1502 · ÇSGB/SGK/İŞKUR/KGK `Record` | Yayım ve sürüm kanıtı ayrı kuruldu. SGK kimliği, İŞKUR ZIP kaydı ve KGK muhasebe dönemi kontrolleri geçti. | Kapandı |
| KQ-03 | CA1502 · Yasama sorgusu `Validate` | Gazete sayısı ve TBMM gerekçe kimliği ayrı doğrulanıyor. Mükerrer sayı ve gerekçe canlı geçti. | Kapandı |
| KQ-04 | CA1506 · TBMM `FindParliament` | Form gönderimi ile JSON okuması ayrıldı. Tutanak ve komisyon raporu 143 canlı geçti. | Kapandı |
| KQ-05 | CA1502 · UYAP Mevzuat `Validate` | Madde seçimi ayrı doğrulanıyor. 6098 sayılı Kanun için madde aralığı canlı geçti. | Kapandı |
| KQ-06 | CA1506 · MCP `CreateOptions` | Katalog içeriği ve araç listesi sunucu kurulumundan ayrıldı. Katalog ve stdio sözleşmeleri geçti. | Kapandı |
| KQ-07 | CA1506 · Dilekçe `RunPrivateServer` | Stdio başlatma, sunucu seçenekleri ve dilekçe çağrısı ayrıldı. Özel profil, izin iptali ve DOCX/PDF/UDF testleri geçti. | Kapandı |
| KQ-08 | CA1506 · İhale bülteni `Read` | Arşiv girdisinin PDF ve İKN doğrulaması sonuç kartından ayrıldı. Sentetik belge türü, İKN ve ilan/sonuç ayrımı geçti. | Kapandı |
| KQ-09 | CA1502 · Atıf `Valid` | Ortak kanıt alanları kaynak türüne ait doğrulamadan ayrıldı. Künye, pasaj ve hash testleri geçti. | Kapandı |
| KQ-10 | CA1502 · Arama `ValidateFilters` | Tarih biçimi ve aralık denetimi ayrıldı. Geçerli ve geçersiz filtre sonuçları önceki derlemeyle eşleşti. | Kapandı |
| KQ-11 | CA1506 · `SearchSources.Registrations` | Kayıtlar aynı sırayla kaynak ailelerine ayrıldı. 128 kaynak kartı, arama yönlendirmesi ve önbellek eşdeğerliği geçti. | Kapandı |

#### Modül bazında mimari inceleme

Bu turda 16 kaynak modülü incelendi. İlerleme, aşağıdaki yedi işin kabulünden hesaplanır. Kurumların canlı erişimi, istemci markaları ve yayın ayrı kabul başlıklarında izlenir.

**Kapanan 7/7 (%100), kalan 0/7 (%0). 16/16 modül incelendi.**

| İş | Bulgu ve düzeltme | Kapanış kanıtı | Durum |
|---|---|---|---|
| MD-01 | Özel kasa, alıntı ve dilekçe araçları araç şeması ve yanıt oluşturmak için kamu kataloğuna gidiyordu. Ortak MCP protokol kodu ayrıldı. Üç özel profilin stdio kurulumu aynı koddan çalışıyor. | Yerel profiller, kamu stdio sözleşmeleri ve mimari sınır testi | Kapandı |
| MD-02 | Alıntı onayı belge metni çıkarmak için özel kasanın MCP araç sınıfını çağırıyordu. Metin, özet ve pasaj çıkarımı kasa belge okuyucusuna taşındı. | Kasa, alıntı, iptal ve mimari sınır testi | Kapandı |
| MD-03 | Fransa ve İtalya arşivleriyle tarihsel mevzuat derlemesi yerel arama klasöründeydi. Okuyucular kendi kaynaklarına taşındı. Ortak PDF ve Word metin okuma belge altyapısına alındı. | DILA CASS/LEGI, Judilibre, İtalya ECLI, mevzuat derlemesi ve yerel indeks | Kapandı |
| MD-04 | Doğrudan karar istemcisinde gönderim ve ortak JSON biçim kontrolü iç içeydi. JSON alanları, sayfalama ve yanıt denetimi ayrı bileşene alındı. | Yargıtay künye ve yanlış sayfa, Danıştay belge kimliği ve sayfalama sınırı, KYB doğrulaması ve karar okuma geçti. | Kapandı |
| MD-05 | İhale portal dosyası arama yönlendiricisinin parçalı sınıfıydı. KİK ve EKAP ağ işlemleri kendi portal istemcisine taşındı. | KİK karar zarfı, EKAP tam İKN ve ilan ayrımı, e-Devlet alternatifleri | Kapandı |
| MD-06 | Kasadan kurum önizlemelerine kadar ortak dosya kontrolleri yerel arama manifestine bağlıydı. Yerel disk, bağlantı, boyut ve özet kuralları aynı uygulamayla belge altyapısına alındı. | Dosya bağlantısı, boyut ve özet kontrolleri, yerel izinler ve eski kasa biçimi | Kapandı |
| MD-07 | Tüm modüller için son yerel uyumluluk ve kod kalitesi kabulü. | Kilitli Release ve üç analizör kuralında sıfır uyarı. 76 C# senaryosu ve 20 stdio sözleşmesi geçti. 10.062 karşılaştırma kaydı önceki derlemeyle birebir aynı. | Kapandı |

Uygulama C# kodu 28.027 satırdan 28.026 satıra indi. Yerel kabulde 128 kaynak kartı, kamu önbelleği, model kapalı arama, şifreli kasa uyumluluğu, alıntı iptali ve dilekçe çıktıları da geçti. Kurum portalları bu turda sentetik yanıtlarla sınandı.

| Modül | İncelenen sorumluluk ve sonuç |
|---|---|
| Academic | YÖK arama formu, künye ve PDF kanıtı ayrı. PDF yerel dosya kontrolünü ortak altyapıdan alıyor. |
| Cli | Başlatma ve bakım komutları ayrı. Bakım komutu ortak yerel disk kontrolünü kullanıyor. |
| Courts | Bedesten düzeni korundu. Doğrudan portallarda yanıt biçimi istemciden ayrıldı. |
| Infrastructure | HTTP taşıma, bütçe, yanıt politikası ve gövde sınırı ayrı. Yerel dosya ve metin işlemleri belge altyapısına alındı. |
| Institutions | Kurum okuyucusu onay ve önbelleği yönetiyor. Biçim ayrıştırmayı ilgili kurum okuyucusuna devrediyor. Yerel önizlemeler ortak dosya kontrolünü kullanıyor. |
| International | AB CELLAR belge kimliği ve sürüm kontrolü kendi modülünde. Fransa ve İtalya yerel arşiv okuyucuları ilgili kaynak ailelerine taşındı. |
| Legislation | UYAP madde ayrıştırması, TBMM ve tarihsel mevzuat ayrı. Yerel tarihçe derlemesi tarihçe modülüne taşındı. |
| LocalSearch | Klasörde indeks, izin manifesti, sorgu ve özel CLI kaldı. Ortak dosya ve metin okuma altyapıdan geliyor. |
| Mcp | Araç şeması, ortak sonuç biçimi ve yerel profil başlatma kamu kataloğundan ayrıldı. |
| Petitions | Belge kıyaslama, çıktı onayı ve DOCX/PDF/UDF yazımı ayrı. Ortak profil başlatma ve dosya kontrolü kullanılıyor. |
| Procurement | Sorgu ve kaynak seçimi arama yönlendiricisinde. KİK/EKAP işlemleri portal istemcisinde. Bülten ve e-Devlet yolları ayrı. |
| Quotes | Alıntı onayı, belge metnini doğrudan kasa belge okuyucusundan alıyor. İmza ve alıcı denetimi alıntı modülünde. |
| Research | Önbellek saklama, destek taslağı ve atıf doğrulaması ayrı. Araç sonucu ortak protokolden geliyor. |
| Search | Oturum onayı, aynı sorgunun bekleyen isteği ve önbellek birlikte yönetiliyor. Kurum seçimi kaynak kaydından geliyor. |
| TradeRegistry | Yerel PDF, sorgu ve kullanıcı onayı ayrı. Ortak dosya ve MCP yanıt biçimi kullanılıyor. |
| Vault | Şifreleme, kasa saklama, belge metni ve MCP araçları ayrı. Kasa ve alıntı aynı pasaj çıkarımını kullanıyor. |

#### 7 Aralık 2026 · Mimari düzenleme sonrası canlı kabul

Güncel Release derlemesi yerel MCP stdio üzerinden denendi. Mevcut kalıcı hız sınırı ve ağ günlüğü kullanıldı.

| Rota | Sonuç | Resmî kanıt |
|---|---|---|
| Doğrudan Yargıtay | Önceki HTTP 403 sonrası kayıtlı bekleme nedeniyle bu tur istek gönderilmedi. Önceki yayın ve güncel derleme aynı `rate-limited` yanıtını ve 8 Aralık 2026 12.29 TSİ bitişini verdi. Doğrudan canlı sonuç açık. | [Yargıtay karar arama](https://karararama.yargitay.gov.tr/) |
| Yargıtay · Bedesten | 8. Hukuk Dairesi 2026/6559 E., 2026/6499 K., 17.11.2026. Arama, onaylı tam metin (6.327 karakter) ve özet eşleşmesi geçti. | [Karar](https://mevzuat.adalet.gov.tr/ictihat/1239772300) |
| Danıştay | 13. Daire 2024/1621 E., 2025/499 K., 31.01.2025. Esas, karar numarası ve tarih filtreleriyle arama, onaylı tam metin (38.702 karakter, iki parça) ve özet eşleşmesi geçti. | [Karar](https://mevzuat.adalet.gov.tr/ictihat/1138948600) |
| KİK karar nüshası | 2026/UM.IV-2866, 18.11.2026 ve İKN 2026/1621650 belge kimliğiyle doğrulandı. SHA-256 ve önbellek tekrarı geçti. | [Resmî nüsha](https://ekap.kik.gov.tr/EKAP/Vatandas/KurulKararGoster.aspx?KararId=2814c6ad735a7d8bc949edc8ed0e1efa1ec7da8bae1bb66f19de2787d1c5e9c6) |
| KİK e-Devlet kurul araması | Aynı karar numarası, tarih ve Belen Belediyesi idaresi arama formundan döndü. | [KİK kurul kararı formu](https://www.turkiye.gov.tr/kik-kurul-karar-sorgula) |
| EKAP e-Devlet İKN kronolojisi | 2023/22977 için 11.01.2023 ön ilan, 31.01.2023 ihale ilanı ve 03.03.2023 iptal ilanı ayrı satırlar olarak doğrulandı. İlk satırda bülten sayfası 4 ve önbellek tekrarı geçti. | [İhale kronolojisi](https://www.turkiye.gov.tr/kik-ihale-sorgula?asama=detay&kayitNo=2023%2F22977) |
| Klasik EKAP tekil ihale | 2026/2217854 için Samsun, OKAS 60170000, 12.11.2026 ihale onayı ve 18.11.2026 ilk ilan eşleşti. | [Bir Bakışta İhale](https://ekap.kik.gov.tr/EKAP/Ortak/BirBakistaIhale.aspx) |
| Diyarbakır İl MEM doğrudan temin | 26DT1643852 duyurusu ve 22DT1219825 sonuç duyurusu ayrı türlerle eşleşti. | [İlk duyuru](https://diyarbakir.meb.gov.tr/www/dogrudan-temin-duyurusu-il-milli-egitim-mudurlugu-donatim-mal-alimi/icerik/7288/tr) · [Sonuç](https://diyarbakir.meb.gov.tr/www/dogrudan-temin-sonuc-duyurusu-il-milli-egitim-mudurlugumuz-bunyesindeki-subelerin-ihtiyacinda-kullanilmak-uzere-16-kalem-toner-mal-alimi/icerik/4309) |
| Kamu İhale Bülteni | Önceki yayınla aynı `manual-source` yönlendirmesi geçti. 11.01.2023 tarihli resmî PDF onaylı yerel aramada “ön ilan” ile eşleşti. PDF özeti birebir aynı ve ağ isteği sıfır. | [Bülten arşivi](https://ekap.kik.gov.tr/ekap/ilan/bultenindirme.aspx) |

Çalışan canlı rotalarda ve yerel kabulde regresyon görülmedi. EKAP v2 genel araması mevcut açık erişim işi olarak izleniyor. Doğrudan Yargıtay’ın canlı kabulü kayıtlı bekleme sonrasında tekrar edilebilir.

#### 7 Aralık 2026 · Güncel paket ve gizlilik kabulü

| Kontrol | Sonuç |
|---|---|
| Yerel dağıtım | Güncel C# kaynakla Windows x64 tek dosya ve `AcikDava.HukukMcp.0.1.0.nupkg` üretildi. Her iki SHA-256 dağıtım klasöründe doğrulandı. |
| Windows ve .NET aracı | EXE çalıştırma ve kaldırma, yerel manifest ve `--tool-path` kurulumları, resmî MCP SDK istemcisi ve kaldırma geçti. Üç çalıştırma da 128 kaynak kartı ve 14 kamu aracı gösterdi. Onaysız oturum ağ günlüğü veya istek bütçesi kaydı üretmedi. |
| Paket içeriği | Sekiz dağıtım dosyası ve NuGet içindeki 29 kayıt tarandı. Geliştirici çalışma yolu, proje hata ayıklama sembolleri, özel kasa ve günlük dosyaları bulunmadı. Bilinen kimlik bilgisi kalıpları eşleşmedi. |
| Antivirüs ve bağımlılık | Microsoft Defender dağıtım klasöründe ve açılmış NuGet dosyalarında tehdit bulmadı. NuGet’in canlı paket açığı sorgusu sıfır bilinen paket açığı bildirdi. CIRCL’de iki SHA-256 için de kayıt yok. Bu sorgu dosya taraması sayılmaz. |
| Çevrimiçi VirusTotal · Windows EXE | **0/49**. Son analiz 7 Aralık 2026 14.40.46 TSİ. `HukukMcp.exe` yüklendi ve SHA-256 yerel dosyayla eşleşti. Rapor başlığı gömülü uygulama adı olarak `HukukMcp.dll` gösteriyor. Raporun adlar listesinde `HukukMcp.exe` de yer alıyor. [VirusTotal raporu](https://www.virustotal.com/gui/file/7aebca82a68bbb5264c0a645726725d091a9ed17d87a40329ef376c9f7559ec8) |
| Çevrimiçi VirusTotal · NuGet | **0/66**. Son analiz 7 Aralık 2026 14.41.10 TSİ. `AcikDava.HukukMcp.0.1.0.nupkg` SHA-256 değeri yerel paketle eşleşti. [VirusTotal raporu](https://www.virustotal.com/gui/file/79a688636061c6d852efd119846d59b2f1264cab73e5480dbc096578af1644ab) |
| Kaynak yayını gizlilik kontrolü | Kaynak ağacı tek kök commit ile yayımlanır. Sürüm paketlerinin SHA-256 değerleri taranan dosyalarla eşleştirildi. Özel kasa, hesap bilgisi, ağ günlüğü ve yerel yapılandırma dağıtım dışı. |

Doğrudan Yargıtay için mevcut bekleme bitişi 8 Aralık 2026, 12.29 TSİ. Tek seferlik MCP yeniden denemesi 12.32 TSİ’ye ayarlandı. Kaynak bütçesi dizini korunacak.

#### MCP Registry ve ücretsiz dizin başvuruları

| Kanal | Durum |
|---|---|
| Resmî MCP Registry | Canlı. `io.github.Umutoku/acik-dava-hukuk-mcp` v0.1.0, Windows x64 MCPB ve `stdio` taşımasıyla yayımlandı. Arşivden çalıştırılan EXE, resmî MCP SDK ile 14 kamu aracı ve 128 kaynak kartı döndürdü. Onaysız oturum ağ kaydı üretmedi. [Kayıt](https://registry.modelcontextprotocol.io/v0.1/servers/io.github.Umutoku%2Facik-dava-hukuk-mcp/versions/0.1.0) |
| MCP.Directory | Ücretsiz başvuru alındı. İnceleme bekleniyor. [Başvuru kanalı](https://mcp.directory/submit) |
| AgentSkillsDir | MCP Server kategorisindeki ücretsiz başvuru inceleme kuyruğunda. [Başvuru kanalı](https://agentskillsdir.com/submit) |
| AllMCPs | Legal kategorisindeki ücretsiz başvuru inceleme kuyruğunda. [İlan önizlemesi](https://allmcps.com/mcp/a-k-dava-hukuk-mcp) |
| MCPServers.org | Yerel sunucu olarak ücretsiz başvuru alındı. Resmî Registry kimliği eklendi. [Başvuru kanalı](https://mcpservers.org/submit) |
| FreeMCP | Yerel stdio kurulum örneği ve açık kaynak bilgileriyle ücretsiz başvuru açıldı. [İnceleme kaydı](https://github.com/strbbrn/freemcp-registry/issues/76) |
| Glama | Yerel kaynak deposu için doğrudan başvuru oturum açılmasını istiyor. [Başvuru koşulları](https://glama.ai/mcp/faq) |
| PulseMCP | Yeni başvurular durmuş durumda. Kayıtları yeniden açıldığında resmî Registry’den alacağını duyurdu. [Duyuru](https://www.pulsemcp.com/submit) |
| MCP.so | Kontrol edilen başvuru ekranı yalnız ücretli gönderim sundu. [Başvuru ekranı](https://mcp.so/submit?type=server) |
| Smithery | Güncel dizin duyurusu doğrudan uzak URL’li seçili sunuculara odaklanıyor. [Platform değişikliği](https://www.smithery.ai/future) |
| Docker MCP Catalog | Yerel kayıt için Dockerfile ve konteyner kabulü istiyor. Bu sürümün yayımlanmış yerel paketi Windows MCPB. [Katkı koşulları](https://github.com/docker/mcp-registry/blob/main/CONTRIBUTING.md) |

Public GitHub deposuna ve MCPB manifestine 20 konu etiketi eklendi. Dizin incelemeleri ile Registry yayını bağımsız ilerler.

### Dayanıklılık, istemci uyumluluğu ve kullanıcıya yönlendirme

| Kimlik | Açık iş ve kabul |
|---|---|
| DAY-01 | **Tamamlandı.** Stdio oturumlarında 429 ve `Retry-After`, sentetik TLS kesintisi, zaman aşımı, 404/503, 401/403 ve bozuk HTML/JSON/PDF yanıtı kontrollü hata verdi. Kaynak hatasından sonra sağlıklı kaynak çağrısı geçti. Bozuk önbellek ve yeniden başlatma kabulü de geçti. Masaüstü istemci marka kabulü DAY-04 altında izlenir. |
| DAY-02 | **Tamamlandı.** Kaynak hatası tekil ve toplu arama, kamu metni ve resmî belge araçlarında yapılandırılmış yönlendirme döndürüyor. Destek taslağı sınırlı künye alanlarından oluşuyor. UYAP e-Satış, EKAP doğrudan temin, TİHEK, TÜRKPATENT ve İtalya COST için izinli yerel kanıt seçeneği eklendi. Resmî MCP Inspector 2.17.0 ekranında e-Satış `manual-source`, BİK bağlantısı ve `uyap-sale-notice-preview` görüldü. Kaynak hatası sonrası başka çağrının devamı stdio regresyonunda geçti. |
| DAY-03 | **Yerel destek taslağı tamamlandı.** `issueDraft.text` sürüm, kamu kaynak kimliği, araç, hata kodu, UTC gözlem zamanı ve varsa yeniden deneme bilgisini kopyalanabilir biçimde verir. Sorgu, özel belge, kimlik, yerel yol ve ham yanıt için sızıntı kontrolleri geçti. Paylaşım kararı kullanıcıya aittir. Issue bağlantısı yayımlama adımında resmî depo adresiyle eklenir. |
| DAY-04 | **İstemci kabul matrisi.** Resmî C# SDK ve standart stdio testine ek olarak Claude Desktop/Code, ChatGPT/Codex, Antigravity ve VS Code gibi istemcilerde desteklenen taşıma ve bağlantı biçimini resmî dokümanla doğrula. Her desteklenen bağlantıda başlatma, listeleme, başarılı çağrı, kaynak hatası, sonraki başarılı çağrı ve hata metninin istemcide görünmesi denenir. Her ürünün yerel erişim modeli kendi satırında kaydedilir. |
| DAY-05 | **Toplu geliştirme ve kapsam karşılaştırması.** Yargı MCP’nin yayımlanmış özellikleri temel kıyas; ek resmî yollar, alternatif erişim, atıf denetimi, tarihsel mevzuat, yerel kasa/arama ve çıktı özellikleri için kaynak bazlı pozitif, negatif, hata ve istemci kabulü tutulur. Birbirine bağımlı olmayan işler aynı turda ilerler. Her kurumun istek bütçesi ortak durum dizininde uygulanır. |

Önceki karşılaştırmadaki bulgular ve ikinci taramada bulunan eksikler, kaynak ve kabul ölçütüyle birlikte aşağıda izlenir. **Aktif kapsamda 33 işten 29’u tamamlandı (%87,9), 4’ü açık (%12,1).** İki erişim işi aktif kapsamdan çıkarıldı. Resmî portal, belge ve dokümantasyon adresleri, durumları ve ilgili iş kimlikleriyle [resmî adres envanterinde](resmi-adres-envanteri.md). Öncelikler P1, P2 ve P3 sırasıyla uygulanır. Yeni canlı rotalarda kurumun erişim ve yeniden kullanım koşulları doğrulanır. MCP kabulünde açık onay, sabit resmî hedef, hedef bazlı rate limit, ağ günlüğü ve kaynak türüne özgü pozitif/negatif test aranır. [Önceki GitHub karşılaştırması](github-ve-ek-resmi-kaynaklar.md)

### İhale ve yargı

| Kimlik | Öncelik | Açık iş ve kabul |
|---|---|---|
| EK-01 | P1 | **Tamamlandı.** `public_official_preview` ve `kik-decision-copy` ile onaylı belge kimliğinden kamu nüshası HTTP 200 döndürdü. Karar no, tarih, İKN ve metin önizlemesi doğrulandı. [Resmî nüsha](https://ekap.kik.gov.tr/EKAP/Vatandas/KurulKararGoster.aspx?KararId=2814c6ad735a7d8bc949edc8ed0e1efa1ec7da8bae1bb66f19de2787d1c5e9c6) |
| EK-02 | P1 | **Tamamlandı.** İlk ilan, ön ilan, düzeltme, iptal ve sonuç resmî Kamu İhale Bülteni nüshalarından doğrulandı. Ön ilan örneği `2023/22977`, 11.01.2023 danışmanlık bülteninde fiziksel sayfa 4. Aynı İKN’nin 31.01.2023 ilk ilanı ayrı sınıflandırıldı. [Resmî ilan kronolojisi](https://www.turkiye.gov.tr/kik-ihale-sorgula?asama=detay&kayitNo=2023%2F22977) · [Bülten arşivi](https://ekap.kik.gov.tr/ekap/ilan/bultenindirme.aspx) |
| EK-06 | P1 · tamamlandı | `uyap-mevzuat` resmî belge ve madde ağacı, madde aralığı, fıkra, bent ve belge içi arama canlı geçti. TBK 49 metni MBS PDF’iyle eşleşti. İlk yayım künyesi ve HMK 127’nin 2020 sürüm tarihi TBMM kayıtlarıyla karşılaştırıldı. Doğrudan Resmî Gazete arşiv kesintileri aşağıda kayıtlı. [UYAP Mevzuat](https://mevzuat.adalet.gov.tr/) · [MBS](https://www.mevzuat.gov.tr/) |
| EK-07 | P1 · Tamamlandı | Beş kamu araması ve Yargıtay, Danıştay, AYM norm, AYM bireysel başvuru ve UYAP Emsal için seçili karar okuması geçti. Emsal BAM üstbilgisinde `DOSYA NO` tanınır. Maskeli veya çelişkili kimlikler yayımlanan künyeyle eşleşmiş sayılmaz. [Emsal canlı örnek](https://mevzuat.adalet.gov.tr/ictihat/1236838600) |
| EK-08 | P2 · Tamamlandı | Danıştay 2025 Ekim 11 sayılı bülten ve 1965–2024 içtihadı birleştirme derlemesi, PDF kapağı ve SHA-256 ile doğrulandı. AYM ND 21/26 duyurusu yayım tarihini ayrı tutar, E.2025/156 K.2026/131 künye eşleşmesinden asıl karar bağlantısını verir. [Danıştay bülteni](https://www.danistay.gov.tr/assets/images/yayinlar/dergi/2025-10-10-10-48-6102417.pdf) · [AYM duyuruları](https://www.anayasa.gov.tr/tr/bildirimler/norm-denetimi-basin-duyurulari/) |
| EK-09 | P1 · Tamamlandı | Adalet Bakanlığı ve Ankara Etimesgut Belediyesi 2024 raporlarında canlı kapak, kurum, yıl, SHA-256 ve fiziksel görüş/bulgu sayfaları doğrulandı. PDF metni kapsamı kısmi olarak işaretlenir. [Adalet PDF’i](https://www.sayistay.gov.tr/reports/download/A6gVR1lgjz-adalet-bakanligi) · [Etimesgut PDF’i](https://www.sayistay.gov.tr/reports/download/2joj0NkQby-ankara-etimesgut-belediyesi) |

### Kurum kararları ve sektör belgeleri

| Kimlik | Öncelik | Açık iş ve kabul |
|---|---|---|
| EK-10 | P1 · tamamlandı | `gib` seçkisindeki Gelir Vergisi Kanunu, konaklama vergisi özelgesi ve iki sirküler canlı geçti. Belge türü, vergi türü, tarih, sayı ve yayımlanmış metin doğrulandı. [GİB mevzuat](https://gib.gov.tr/mevzuat/arama?tur=vergi-mevzuati) |
| EK-11 | P1 · tamamlandı | `competition-decisions` ve `kvkk-decisions` resmî kurum araması, konu, karar sayısı ve dönen sayfada tarih filtresiyle canlı geçti. Rekabet PDF’i ve KVKK karar özeti resmî nüshayla doğrulandı. [Rekabet](https://www.rekabet.gov.tr/tr/Kararlar) · [KVKK](https://www.kvkk.gov.tr/Icerik/5406/kurul-karar-ozetleri) |
| EK-12 | P1 · tamamlandı | `btk`, `bddk` ve `epdk` canlı karar sayısı, tarih ve belge kabulünü geçti. BDDK iki yayın serisini ayrı taşır. EPDK elektrik düzenleyici tarife serisinde DOCX otomatik doğrulandı. Tarama ekleri kısmi belge kanıtıyla döner. [BTK](https://www.btk.gov.tr/kurul-kararlari) · [BDDK](https://www.bddk.org.tr/Mevzuat/Liste/55) · [EPDK](https://www.epdk.gov.tr/detay/icerik/3-1517/elektrik-piyasasi-duzenleyici-tarife-kurul-kararlari) |
| EK-13 | P1 · Tamamlandı | KDK ve TBB kabulü tamam. TİHEK dizin araması ve doğrudan PDF yolu 7 Aralık 2026’da canlı MCP kabulünden geçti. İkisi de 2025/124, 12.03.2025 ve aynı SHA-256 özetini döndürdü. [TİHEK dizini](https://www.tihek.gov.tr/kategori/pages/kararlar) · [Yayımlanan 2025/124 PDF’i](https://www.tihek.gov.tr/public/images/kararlar/e8sgoe.pdf) |
| EK-14 | P2 · tamamlandı | HSK etik ve anonim disiplin, Kamu Görevlileri Etik Kurulu ihlal ve ilke, RTÜK Üst Kurul ve ilke kararları ayrı ayrı canlı MCP kabulünden geçti. Maskeli alanlar boş kalır. Taranmış ilke kararı kısmi kanıtla döner. [HSK](https://www.hsk.gov.tr/yargi-etigi-kararlari) · [Etik Kurulu](https://www.etik.gov.tr/kararlar/) · [RTÜK](https://www.rtuk.gov.tr/ust-kurul-kararlari) |
| EK-15 | P2 · Tamamlandı | SEDDK ve TÜRKPATENT coğrafi işaret sicili mevcut. Beş TÜRKPATENT serisi, gerçek Tasarım 496 ve Marka 502 PDF’lerinde sayı, yayım tarihi ve SHA-256 doğrulandı. Sicilin doğrulama isteyen genel araması tarayıcıdan. [Bülten arşivi](https://www.turkpatent.gov.tr/tr/bultenler) · [Resmî Marka 502 PDF’si](https://webim.turkpatent.gov.tr/file/99232d75-d524-46dd-8bd3-ab337b5fd318) |
| EK-16 | P2 · tamamlandı | TOBB’un ücretsiz görüntüleme için oturum gerektirdiği canlı doğrulandı. `public_trade_registry_read` ile yerelde onaylı PDF’de sayı, tarih, basılı ve fiziksel sayfa ile ilan numarası eşleştirildi. TCDD’nin gerçek PDF’i geçti. Taranmış TÜRASAŞ örneği metin yetersizliği döndürdü. [TOBB](https://www.ticaretsicil.gov.tr/?id=3&pageID=39) · [TCDD PDF](https://adminapi.tcddtasimacilik.gov.tr/files/pdfs/iyyticaretsicilgazetesi.pdf) |
| EK-17 | P2 · Tamamlandı | SGK genelge seçkisi, HİTAP, SGK KAYSİS genelge dizini ve İŞKUR/KGK yayımları canlı geçti. İŞKUR 2024/1’in 140 sayfalık PDF’i, kurumun kamu arşiv ZIP’inden kapak kimliği ve SHA-256 ile doğrulandı. Arşiv kabulü seçili 2024/1 nüshasını kapsar. [SGK KAYSİS](https://kms.kaysis.gov.tr/Home/Kurum/22620739) · [İŞKUR arşivi](https://www.iskur.gov.tr/medya/zeobqn2x/yururlukten-kaldirilan-mevzuat-2.zip) · [KGK](https://kgk.gov.tr/DynamicContentDetail/8147/TDS-Setleri) |
| EK-18 | P2 · tamamlandı | Beş resmî erişim değerlendirildi. TSPB genelge/genel mektup ile SPK ilke kararı aktif. KAP bildirimi, MKK genel mektubu ve Borsa İstanbul duyurusu, yayımcıların yazılı izin koşulları nedeniyle resmî tarayıcı bağlantısıyla sunuluyor. [TSPB](https://tspb.org.tr/genelgeler/) · [SPK](https://mevzuat.spk.gov.tr/) · [KAP](https://www.kap.org.tr/tr/bildirim-sorgu) |
| EK-19 | P3 · Tamamlandı | YSK tekil PDF, ana ve mükerrer Resmî Gazete fihristleri ve kararın ekiyle birlikte yayımlandığı başlık canlı geçti. SBB, AİHM çeviri künyesi, AYM siyasi parti, Ankara ve Hacettepe tez künyeleri geçti. YÖK tam numara, başlık/yıl/tür/dil ve yayıncının açık erişim izinli PDF’sini yerel hedefe kaydetme canlı doğrulandı. [YÖK ayrıntılı form](https://tez.yok.gov.tr/UlusalTezMerkezi/tarama.jsp) · [YSK ikinci mükerrer örneği](https://resmigazete.gov.tr/fihrist?mukerrer=2&tarih=2023-03-10) |
| EK-20 | P2 · tamamlandı | `masak` altı kamu sektör rehberinde PDF, belge kodu, sektör, yayımlanmış sürüm ve tarihi canlı doğruladı. Kapsam doğrulanan resmî PDF seçkisidir. [MASAK sektörel rehberleri](https://masak.hmb.gov.tr/sektorel-sib-rehberleri) |
| EK-21 | P2 · tamamlandı | Damping, sübvansiyon ve korunma aileleri için ürün, ülke, aşama ve resmî yayın eşlemesi eklendi. Bakanlık dosyasındaki açılış tebliği, önlem tebliği ve Cumhurbaşkanı kararı ayrı alanlar. [Damping ve sübvansiyon](https://www.ticaret.gov.tr/ithalat/ticaret-politikasi-savunma-araclari/damping-ve-subvansiyon/sorusturmalar) · [Korunma önlemleri](https://www.ticaret.gov.tr/ithalat/ticaret-politikasi-savunma-araclari/korunma-onlemleri/yururlukteki-onlemler) |
| EK-22 | P2 · tamamlandı | `tcmb-payments` seçkisinde 6493 sayılı Kanun, 2021 yönetmeliği ve 2025 değişikliği MBS/Resmî Gazete üzerinden canlı doğrulandı. TCMB konu dizininin doğrudan denemesi zaman aşımına uğradı. [TCMB mevzuat dizini](https://www.tcmb.gov.tr/wps/wcm/connect/TR/TCMB%2BTR/Main%2BMenu/Banka%2BHakkinda/Mevzuat/Odeme%2BSistemleri/) |
| EK-23 | P2 · tamamlandı | Doğrulanan TİTCK kozmetik yönetmeliği ve iki kılavuz eklendi. Yayım, yürürlük, kurum duyurusu ve PDF revizyonları ayrı alanlarda. Kapak ve çizelge çelişkisi kısmi olarak döner. [TİTCK mevzuatı](https://www.titck.gov.tr/mevzuat) · [Kılavuz duyurusu](https://www.titck.gov.tr/duyuru/kozmetik-firmalarinin-dikkatine-14102024155156) |
| EK-24 | P3 · tamamlandı | `consumer-council` ile 2023 tutanağı, 2024 ve 2026 tavsiye kararları canlı doğrulandı. Yıl, toplantı, belge türü, tavsiye niteliği ve dosya özeti gösteriliyor. [Tüketici Konseyi resmî dizini](https://tuketici.ticaret.gov.tr/yayinlar/tuketici-konsey-kararlari/tuketici-konseyi) |

### Uluslararası kaynaklar ve yerel işlevler

| Kimlik | Öncelik | Açık iş ve kabul |
|---|---|---|
| EK-25 | P2 · Tamamlandı | CELLAR özgün ve tarihli konsolide tüzük/direktif/karar için CELEX veya ELI, dil, sınırlı metin, resmî XHTML ve SHA-256. TED’de yayım no, CPV, ifa ülkesi, tarih aralığı ve ilan türü. [CELLAR](https://op.europa.eu/en/web/cellar/cellar-data/publications) · [TED API](https://docs.ted.europa.eu/api/latest/index.html) |
| EK-26 | P2 · Tamamlandı | Kartel arşivi ve ulusal EDPB siciline ek olarak kullanıcı komutuyla yenilenen Komisyon açık antitröst verisi ve kartel dışı AT.40099 karar türü, tarihi ve yayımlanan nüsha bağlantısı doğrulandı. [Komisyon açık verisi](https://data.europa.eu/data/datasets/18489cb7-bce7-4d44-a138-795b390d2109~~1?locale=en) · [EDPB sicili](https://www.edpb.europa.eu/registers/register-of-consistency-and-of-accountability-tools/national-decisions-or-measures-taken_en) |
| EK-27 | P2 · Tamamlandı | HUDOC-EXEC tam başvuru numarasıyla icra kaydı, yayımlanmış denetim usulü ve aynı resmî kaynaktan bağımsız Komite karar künyesi doğrulaması. [Resmî veri tabanı](https://hudoc.exec.coe.int/) · [Kapsam ve kullanım](https://www.coe.int/en/web/execution/hudoc-exec-help) |
| EK-28 | P2 · Tamamlandı | OHCHR tekil resmî kayıtları komite, bildirim no, ülke, karar türü ve tarihiyle doğrulandı. Etkileşimli gelişmiş arama kayıt keşfi için tarayıcıda. [OHCHR Jurisprudence](https://juris.ohchr.org/) |
| EK-29 | P3 · Tamamlandı | Hollanda, Almanya, Avusturya, Belçika, Finlandiya, İtalya ve AB Adalet Divanı desteklenen resmî yollarla doğrulandı. İsveç kurul/mahkeme yayımı resmî UUID ile canlı geçti. Sağlayıcının isteğe bağlı ECLI alanı incelenen 60 yayımda boştu ve resmî API bu alanla arama sunmuyor. MCP yayımlanmış alanı geçirir ve kimlik türetmez. AB genel SOAP araması ve doğrulamalı İtalya PDF yolu kapsam dışı. [İsveç OpenAPI](https://rattspraxis.etjanst.domstol.se/openapi/puh-openapi.yaml) · [SFS 2026:851](https://svenskforfattningssamling.se/doc/2026851.html) · [CELLAR](https://op.europa.eu/en/web/cellar/cellar-data/metadata/knowledge-graph) |
| EK-30 | P3 · Tamamlandı | Birleşik Krallık tarihli madde nüshası, yerel Judilibre JSON’u ve DILA CASS/LEGI günlük arşivleri geçti. Gerçek CASS ve LEGI tam stokları yerel okuyucuda doğrulandı. LEGI tam stokundan Code civil m. 1 ve L121-8’in 14.07.2010 sürümü okundu. Hesap gerektiren PISTE kapsam dışında. [DILA CASS](https://www.data.gouv.fr/datasets/cass) · [DILA LEGI](https://www.data.gouv.fr/datasets/legi-codes-lois-et-reglements-consolides) |
| EK-32 | P3 · Tamamlandı | DTÖ vakası ve seçili Madde 25 PDF’i, ICSID kamu sicili ve yayımlanmış İngilizce hakem kararı bağlantısı, modern WIPO UDRP PDF künyesi ayrı doğrulandı. Geniş keşif tarayıcıda. [DTÖ](https://www.wto.org/english/tratop_e/dispu_e/find_dispu_documents_e.htm) · [ICSID](https://icsid.worldbank.org/cases/case-database) · [WIPO UDRP](https://www.wipo.int/en/web/amc/domain-name-disputes/search/index) |
| EK-34 | P2 · Tamamlandı | HMK 43/2, 44/2 ve 317/2 ile tarihsel katalog genişledi. Onaylı yerel derleme komutu doğrulanan sürümü, kaynak tarihini ve kanıt özetlerini kaydediyor. HMK 43/2, ağ ayarı olmadan yerel MCP aramasından döndü. Katalog dışındaki madde ve tarihler ayrı kapsam. [Tarihsel katalog](mevzuat-tarihce-katalogu.json) |
| EK-35 | P3 · Tamamlandı | İmzasız UDF dilekçe taslağı özgün C# ile üretiliyor. Kaydetme önizleme özeti ve yerel hedef onayına bağlı. Sentetik taslak resmî UYAP Editör 5.4.20’de açıldı. Türkçe metin, ortalı başlık, belge gövdesi ve kaynakça ekranda görüldü. [Resmî Editör yardımı](https://uyap.gov.tr/Uyap-Editor-Yardim) |
| EK-36 | P1 · Tamamlandı | `judicial-assistance` ile 69/2 EK-6 künyesi canlı döndü, EK-99 boş sonuç verdi. Resmî dizin ana metin ve ek bağlantılarını verir. Ek dosyalarının içeriği ayrı kapsamdadır. [Adalet Bakanlığı](https://diabgm.adalet.gov.tr/Home/SayfaDetay/ceza-istinabe-adli-yardimlasma-69-2-genelge) |
| EK-37 | P1 · Tamamlandı | `work-permit-criteria` ile yayımlanan bilişim kriterinin tam sıra numarası ve sınırlı pasajı döndü. Eşleşmeyen sıra boş sonuç verdi. [ÇSGB](https://www.csgb.gov.tr/uigm/tr/calisma-izni/calisma-izni-degerlendirme-kriterleri/) |
| EK-38 | P1 · Tamamlandı | `migration-publications` 2014/6883 yönetmeliğinin 22.10.2014 ilk yayımını ve 29153 sayısını doğruladı. Bir gün önceki tarih sınırı boş döndü. Göç İdaresinin doğrudan HTML ve PDF denemeleri HTTP 500 verdi. İlk yayım Resmî Gazete’den okunur. [Resmî Gazete](https://www.resmigazete.gov.tr/eskiler/2014/10/20141022-15.htm) |
| EK-39 | P2 · Tamamlandı | `customs-circulars` 2026/7 ve 27.02.2026 için resmî bağlantıyı döndürdü. Bir gün önceki sınır kaydı eledi. 2026/11’in bozuk tarihi boş bırakıldı ve kayıt kullanılabildi. [2026 genelgeleri](https://koop.ticaret.gov.tr/gumruk-islemleri/mevzuat/genelge/2026) |

### Aktif iş listesinden çıkarılan erişim yolları

İnsan doğrulaması, kimlik/kurum hesabı veya yayımlanmış otomasyon kısıtı olan yollar, bağımsız anonim MCP’nin kabul kapsamı dışındadır. Kurum açık ve kullanım izni belgelenmiş bir kanal sunarsa kapsam yeniden değerlendirilebilir. Önceki tur kayıtları kendi dönemlerindeki durum ve sayıları gösterir.

| İş | Aktif kapsamdan çıkarılan yol | MCP’de kullanılabilen yol |
|---|---|---|
| EK-04 · İşin tamamı | Ulusal UYAP e-Satış arama ve tekil ilan için portal giriş/kimlik doğrulaması var. BİK ilanları anonim tarayıcıda okunabiliyor. Denenen doğrudan istek uygulama kabuğu verdi, yayımlanmış ve izinli bir makine erişim yolu bulunmadı. [UYAP giriş seçenekleri](https://esatis.uyap.gov.tr/up/giris.jsp) · [e-Devlet](https://www.turkiye.gov.tr/uyap-portali-satis-bilgi-sistemi) · [BİK yönetmeliği](https://bik.gov.tr/wp-content/uploads/2021/10/bik-ilan-portal-yonetmeligi.pdf) | BİK kategori/tekil ilan tarayıcı bağlantısı, İnebolu ve Kocaeli arşivleri, onaylı yerel Örnek 53 PDF’si. |
| EK-03 · EKAP v2 genel ihale araması | 7 Aralık 2026 canlı isteği HTTP 429 verdi. Yayıncının desteklediği genel makine erişimi [issue taslağında](#github-için-yerel-issue-taslakları). | Klasik tekil İKN, e-Devlet kamu kronolojisi ve Kurul kararı, tarih ve tür ile bülten ve seçili bültenlerde yerel metin araması. |
| EK-05 · Ulusal DTN, pilot, KSP, tam OKAS ve toplu aktarım | Klasik ekran makineye uygulama kabuğu döndürüyor. Pilot ekran ve KSP’de insan doğrulaması gözlendi. Tam güncel OKAS ve belgelenen toplu aktarım yetkili kurum akışında. [KİK aktarım kılavuzu](https://ekap.kik.gov.tr/EKAP/YardimEkran/pdf/Kilavuz_IhaleBilgiGoruntuleme.pdf) · [Issue taslağı](#github-için-yerel-issue-taslakları) | Seçili kurum duyuruları ve PDF’lerde tam DTN ve künye, tarihsel OKAS sözlüğü, tarayıcı yönlendirmesi. |
| EK-33 · İşin tamamı | Congress.gov API anahtar almak için hesap kaydı istiyor. [Kongre Kütüphanesi API açıklaması](https://www.loc.gov/apis/additional-apis/congress-dot-gov-api/) | GovInfo yasa, teklif sürümü, komisyon raporu, oturum tutanağı, Constitution Annotated, Senatoya sunulan antlaşma ve yasama durumu akışları. [GovInfo](https://www.govinfo.gov/bulkdata) |
| EK-15 · Sicil araması | TÜRKPATENT genel sicil formu reCAPTCHA kullanıyor. Resmî bülten PDF’si kabulü aktif. [Sicil formu](https://www.turkpatent.gov.tr/research) · [Bülten arşivi](https://www.turkpatent.gov.tr/tr/bultenler) | Tarayıcı yönlendirmesi, açık bülten künyeleri ve kullanıcı onaylı yerel PDF doğrulaması. |
| EK-19 · YSK genel formu | Genel karar araması insan doğrulaması istiyor. [YSK karar formu](https://www.ysk.gov.tr/tr/karar/liste) | Kamu karar PDF’si, Resmî Gazete yayım günü ve tarayıcı yönlendirmesi. |
| EK-29 · Merkezî e-Justice ve doğrulamalı PDF | Avrupa e-Justice, otomatik SOAP hizmetinin şu anda kullanılamadığını belgeliyor. Tarayıcı çözümleyicisinin son isteği 403 verdi. İtalya Resmî Gazete’nin tarayıcı doğrulaması isteyen PDF yolu otomasyon kapsamı dışında. [e-Justice açıklaması](https://e-justice.europa.eu/topics/legislation-and-case-law/european-case-law-identifier-ecli-search-engine/general-information-and-terms-and-conditions_en) | Ulusal ECLI kaynakları, AB Adalet Divanı ECLI künyeleri için CELLAR ve İtalya için açık arşiv doğrulaması. |
| EK-30 · PISTE ve doğrulamalı Légifrance | Légifrance canlı API için PISTE hesabı, Judilibre API için yetkili belirteç gerekiyor. Légifrance tekil HTML makine yolunda HTTP 403 görüldü. [Légifrance API koşulları](https://www.data.gouv.fr/dataservices/legifrance) · [Judilibre API koşulları](https://www.data.gouv.fr/dataservices/api-judilibre) | DILA’nın kamuya açık arşivlerinde kullanıcı onaylı yerel karar ve tarihsel madde okuması. |
| EK-31 · WIPO Lex | Yayımlanan kullanım koşullarının 2.2(b) ve 2.2(e) hükümleri otomatik sorgulamayı ve kazımayı yasaklıyor. [WIPO Lex koşulları](https://www.wipo.int/en/web/wipolex/terms-of-use) | Resmî manuel bağlantı korunur. BM, ÇSGB ve UNCITRAL akışları kendi belge kapsamlarında çalışır. |
| EK-31 · Canlı NORMLEX | 7 Aralık 2026 Türkiye onay dizini HTTP 403 verdi. Güncel statü ve doğrudan talepler [issue taslağında](#github-için-yerel-issue-taslakları). | Resmî tarayıcı bağlantıları, BM tarihsel onay ve fesih kayıtları, ÇSGB listesi ve yerel 2026 CEACR gözlem okuyucusu. |

### İkinci taramanın doğrulama notu

Sayıştay raporları, AYM/Danıştay seçkileri, MASAK, ticaret savunma araçları, TCMB ödeme mevzuatı, TİTCK ve Tüketici Konseyi için resmî kamu sayfaları bulundu. HUDOC-EXEC, OHCHR, ECLI, Judilibre, WTO, ICSID ve WIPO alan adı koleksiyonu ayrı resmî belge türleri ekliyor. Judilibre açık veri koşullarını ayrıca yayımlıyor. [Judilibre yeniden kullanım koşulları](https://www.courdecassation.fr/conditions-generales-dutilisation-pour-la-reutilisation-des-donnees-judiciaires-ouvertes-open-data)

GitHub’da [HUDOC MCP](https://github.com/pipeworx-io/mcp-hudoc), [Fransız hukuk MCP](https://github.com/jmtanguy/droit-francais-mcp) ve [Fransa ELI MCP](https://github.com/matematicsolutions/fr-eli-mcp) dokümanları incelendi. Bu projeler arama/metin ve resmî API ile yerel korpus farklarını belgeleyen örneklerdir. Bu turda yeni adaptör veya canlı MCP çağrısı eklenmedi.

### EK-01 karar nüshası kabulü · 29.11.2026

| Akış | Sonuç |
|---|---|
| Canlı stdio | 23.01.26’da `ekap.kik.gov.tr` üzerindeki sabit kamu nüshası yolundan HTTP 200 alındı. `2026/UM.IV-2866`, 18.11.2026, İKN `2026/1621650`, resmî URL, SHA-256 ve metin önizlemesi doğrulandı. Metin önizlemesi 12.000 karakterle sınırlı. Aynı oturumdaki tekrar önbellekten geldi. |
| İzin ve bütçe | 64 haneli onaltılık kimlik dışında kalan giriş ve ek URL parametreleri reddedildi. Başka kimliğin onayı geçerli olmadı. Sentetik EKAP v2 rezervasyonu nüsha isteğini ortak bütçeden durdurdu. Ağ günlüğünde yalnız bir canlı nüsha GET’i görüldü. |
| Kaynak hatası | Bozulmuş HTML `source-changed`, bağlantı hatası `unavailable` döndürdü. Aynı oturum başarılı KİK kaydını belleğinden verdi ve sonraki TCMB sentetik çağrısını tamamladı. C# ve MCP stdio regresyonları geçti. |
| EK-02 ek kontrolü | 23.02’de bülten formu GET ve arşiv POST HTTP 200 döndürdü. Ortak bütçeli çağrılar 4,66 saniye arayla gönderildi. 18.09.2026 Mal bülteni taramasında İKN doğrulanamadığı için MCP `needs-review` döndürdü. |
| Yerel paket | Windows ana makinesinde güncel EXE ve .NET aracı için resmî SDK stdio bağlantısı, kurulum ve kaldırma kontrolleri geçti. .NET iş yükü doğrulama uyarısına karşın betik 0 koduyla tamamlandı. |

08’in karar numarası ve İKN ile canlı arama kabulü açık. Yerel EXE ve NuGet paketi güncellendi. Yayın yapılmadı.

### EK-02 ve EK-03 bülten ve kamu erişimi

| Akış | Sonuç |
|---|---|
| Resmî tarih ve belge | Ortak EKAP bütçesiyle `public_search` çağrısı `2026/1621650` İKN’sini 17.09.2026 tarihli `BULTEN_17092026_MAL.pdf` dosyasında, 174 sayfalık ilan PDF’inin 2. fiziksel sayfasında doğruladı. Belen Belediyesi kendi ilan sayfasını 18.09.2026’da yayımladı. [Bülten arşivi](https://ekap.kik.gov.tr/ekap/ilan/bultenindirme.aspx) · [Belediye sayfası](https://www.belen.bel.tr/2026/09/elektronik-denetleme-sistemi-eds-malzemesi-satin-alinacaktir) |
| Kısmi sonuç ve hata yalıtımı | Aynı arşivdeki sonuç PDF’i 779 sayfa. Üretim taraması PDF başına 450 sayfayla sınırlı. Eski davranış doğrulanmış ilanı da düşürüyordu. Güncel MCP ilanı `partial` ve bilinmeyen toplamla korudu, oturum tekrarı önbellekten döndü. Sentetik bozuk arşiv `source-changed` üretti. Geçerli arşiv sonraki işlemde çalıştı. Sınıra ulaşılıp hiç eşleşme doğrulanamazsa `needs-review` korunuyor. |
| Klasik EKAP | Aynı bütçeden tek GET ile HTTP 200 aldı. İKN formu bulunmadı. Resmî duyuru yeni EKAP aramasına bir kullanıcı bağlantısı veriyor. [Klasik ekran](https://ekap.kik.gov.tr/EKAP/Ortak/ihaleArama/index.html) |
| e-Devlet | Her iki sabit kamu formu için test işlemi aynı süreçler arası EKAP anahtarından rezervasyon aldı. İki doğrudan bağlantı da TLS aşamasında sıfırlandı. HTTP yanıtı ve sonuç kaydı alınamadı. Kamu formu alanları portal sayfalarında görülebiliyor. Form gönderimi yapılmadı. [İhale formu](https://www.turkiye.gov.tr/kik-ihale-sorgula) · [Karar formu](https://www.turkiye.gov.tr/kik-kurul-karar-sorgula) |

EK-02 ve EK-03’ün kalan kabul maddeleri açık. İlk 14 işte **1/14 (%7,1)**, genişletmede **34/35 (%97,1)** açık. Yayın yapılmadı.

### EK-02 tür ayrımı ve EK-04 ilk kamu denemesi

| Akış | Sonuç |
|---|---|
| İlan türleri | Sentetik arşivde aynı İKN’nin ön ilan, ilk ilan, düzeltme, iptal ve sonuç kayıtları beş ayrı kimlik ve görünür etiketle döndü. İçindekiler göndermesi veya tanınmayan bölüm yanlış ilan türü almadı. Bölüm taraması aşıldığında doğrulanmış kayıtlar `partial` olarak korundu. |
| Resmî arşiv | 17.09.2026 Mal arşivinde düzeltme `2026/1710450` sayfa 145, iptal `2026/1584989` sayfa 147 ve sonuç `2026/1614612` sonuç PDF’i sayfa 34’te doğrulandı. Belen’in `2026/1621650` ilk ilanı stdio canlı çağrısında `matchPage=47`, `referencePage=2`, SHA-256 ve önbellek tekrarıyla doğrulandı. Bu bültende ön ilan bölümü boştu. Ön ilan canlı örneği açık. [Bülten arşivi](https://ekap.kik.gov.tr/ekap/ilan/bultenindirme.aspx) |
| EK-04 İlan.gov.tr | Anonim GET HTTP 200. Kategori başlangıç HTML’sinde bir ilan kaydı veya ilan bağlantısı doğrulanmadı. Yayımlanan kategori sayfası ve tarayıcı bağlantısı mevcut. [İhale Duyuruları](https://www.ilan.gov.tr/ilan/kategori/9/ihale-duyurulari) |
| EK-04 UYAP e-Satış | Anonim GET HTTP 200. Başlangıç ekranında dosya sayısı alanı görüldü. Doğrulanmış satış ilanı dönmedi. Anonim veri yolu veya tekil ilan kabulü açık. [Kamu ekranı](https://esatis.uyap.gov.tr/) · [UYAP açıklaması](https://www.uyap.gov.tr/e-satis) |
| Mimari uygulaması | Bülten HTTP formu, arşiv/PDF okuma ve tür belirleme ayrı sınıflara ayrıldı. Kısmi sonuç nedeni genel arama modelinde taşınıyor. Ortak Türkçe metin normalizasyonu arama orkestrasyonundan ayrıldı. |
| Regresyon ve paket | C# test takımı ve stdio kontrolü geçti. Güncel Windows EXE ve yerel .NET paketi resmî SDK ile başlatıldı. Kurulum ve kaldırma kontrolleri, iş yükü doğrulama uyarısına karşın 0 çıkış koduyla tamamlandı. |

EK-04 denemeleri üretim ağına yeni adres eklemeyen anonim test yollarıyla çalıştı. Aynı yerel bütçe defteri ve kaynak başına ayrı anahtar kullanıldı. EK-03 açık kaldı. İlk 14 işte **1/14 (%7,1)**, genişletmede **34/35 (%97,1)** ve proje genelinde beş MİM ile beş DAY kalemi açık. Yayın yapılmadı.

### EK-02 ön ilan, EK-04 kamu ilanı ve arıza yönlendirmesi · 29.11.2026

| Akış | Sonuç |
|---|---|
| EK-02 tarihsel örnek | 04.02.2010 danışmanlık adayı için ortak bütçeli bülten GET ve POST HTTP 200 verdi. Beklenen arşiv doğrulanamadı ve `source-changed` oluştu. Resmî 2015 istatistiğindeki altı ön ilan için rapor tekil tarih veya İKN vermiyor. Canlı ön ilan kabulü açık. |
| EK-04 İlan.gov.tr | Anonim emlak arama bağlantısı ve Hatay Büyükşehir Belediyesinin yayımladığı `2224864` tekil ilan bağlantısı HTTP 200 verdi. İkisi de istemci uygulaması kabuğunda kaldı. Doğrulanmış sonuç sayısı, ilan künyesi veya boş arama mesajı gelmedi. [Yayımlanmış arama bağlantısı](https://www.ilan.gov.tr/ilan/kategori/1/emlak?adv=+M008772&currentPage=0) · [Belediye duyurusu ve ilan bağlantısı](https://www.hatay.bel.tr/haberler/HBB%E2%80%99DEN%20%C4%B0SKENDERUN%E2%80%99DA%208%20TAKS%C4%B0%20%C4%B0HALES%C4%B0) |
| EK-04 e-Satış | Güncel giriş kabuğunda ilan verisi doğrulanamadı. Adalet Dergisi’nde belgelenmiş eski kamu yolu, ortak yuva boşaldıktan sonra yapılan anonim istekte HTTP 404 verdi. [Güncel portal](https://esatis.uyap.gov.tr/) · [Eski yola atıf](https://adaletdergisi.adalet.gov.tr/arsiv/adaletdergisi/2023/70.sayi/sayi70.pdf) |
| DAY-01 ve DAY-02 | Gerçek stdio oturumunda sentetik AYM HTTP 503, `unavailable` ve resmî bağlantı döndürdü. Toplu arama AYM hatasını ayrı bildirdi ve Yargıtay’ın iki doğrulanmış kaydını korudu. Ham yanıt ve sorgu hata çıktısına alınmadı. `manual-source` yanıtından sonra aynı oturum katalog çağrısını tamamladı. |
| Yerel regresyon | C# testleri, stdio sözleşmeleri, kalıcı önbellek ve aynı oturumda hata sonrası devam testleri geçti. Yerel Windows EXE ve NuGet araç paketi tekrar üretildi. SDK bağlantısı, kurulum ve kaldırma kontrolleri .NET iş yükü uyarısına karşın 0 çıkış koduyla tamamlandı. |

Paralel denemede ortak iki eşzamanlı yuva sınırı uygulandı ve dolu yuvada dış istek gönderilmedi. Boşalan yuvadan sonra yalnız gerekli UYAP çağrısı tekrar denendi. İlk 14 işte **1/14 (%7,1)**, genişletmede **34/35 (%97,1)** açık. EK-03 açık kaldı. Yayın yapılmadı.

### EK-05 doğrudan temin ve EK-09 Sayıştay denetim raporları · 29.11.2026

| Akış | Sonuç |
|---|---|
| EK-05 klasik ve pilot giriş | KİK’in klasik bağlantısı HTTP 200 döndürdü. Yanıtta görünür arama alanı veya ilan satırı doğrulanmadı. KİK kılavuzundaki EKAP v2 ana sayfası HTTP 200 ve istemci uygulaması kabuğu döndürdü. Kılavuzdaki DTN, il, idare, kayıt tarihi ve durum filtreleri ile duyuru/sonuç ayrımı araştırma kanıtına kaydedildi. MCP tekli aramada `manual-source` ve resmî bağlantı döndürüyor. [Klasik ekran](https://ekap.kik.gov.tr/EKAP/YeniIhaleArama.aspx?dt=true&qs=1) · [Pilot ekran kılavuzu](https://dosyalar.kik.gov.tr/genel/IhaleGovTr/Link/dogrudan-temin-duyuru-ekranina-iliskin-kilavuz.pdf) |
| EK-09 canlı künye | `public_search` ile `genel-butce` kategorisinde Adalet Bakanlığı, `belediye` kategorisinde Ankara Etimesgut Belediyesi için hem 2024 hem 2025 rapor listesi ve tekil rapor sayfası HTTP 200 döndürdü. Rapor sayfaları PDF indirme bağlantısı içerdi. Dört indirme denemesi 25 saniyelik süre sınırında zaman aşımına uğradı. 2024 aramaları `partial`, `pdfStatus=timeout` ve resmî rapor künyesi döndürdü. [Adalet Bakanlığı 2024 raporu](https://www.sayistay.gov.tr/reports/A6gVR1lgjz-adalet-bakanligi) · [Etimesgut Belediyesi 2024 raporu](https://www.sayistay.gov.tr/reports/2joj0NkQby-ankara-etimesgut-belediyesi) |
| Ortak bütçe ve kaynak arızası | EKAP ve Sayıştay denemeleri aynı kalıcı bütçe ve ağ günlüğüyle yürütüldü. Sayıştay aramasında yalnız tekil kurum eşleşmesinin rapor sayfası ve sayfanın yayımladığı PDF izleniyor. Gerçek stdio testinde sentetik bozuk Sayıştay formu `source-changed` ve resmî bağlantı verdi. Aynı grup aramasındaki Yargıtay iki sonuç döndürdü. PDF indirilemediğinde rapor sayfası korunuyor. |
| PDF doğrulama ve regresyon | Sentetik dört sayfalı PDF’de kurum ve rapor yılı, SHA-256, görüşün 3. ve ilk bulgunun 4. fiziksel sayfası doğrulandı. İçindekiler, farklı yıl, bozuk PDF ve alan adı dışındaki bağlantı test edildi. C# regresyonu, stdio şemaları ve kalıcı önbellek testi geçti. Katalog 66 kaynak, çalışma zamanı 50 yöntem/adres rotası içeriyor. |
| Yerel paket | Windows tek dosyalı EXE ve yerel .NET aracı yeniden üretildi. Resmî MCP SDK bağlantısı ve 66 kaynak EXE, manifest ve `--tool-path` üzerinden doğrulandı. Çevrimdışı kurulum ve kaldırma kontrolleri .NET iş yükü uyarısına rağmen 0 çıkış koduyla tamamlandı. |

EK-05 anonim ilan erişimi ve EK-09 canlı PDF/sayfa kabulü açık. EK-02 ve EK-04 ertelendi. İlk 14 işte **1/14 (%7,1)**, kaynak genişletmede **34/35 (%97,1)** açık. Yayın yapılmadı.

### EK-06 UYAP Mevzuat ve EK-07 tam karar metni · 30.11.2026

| Akış | Sonuç |
|---|---|
| EK-06 madde ağacı ve TBK | 6098 sayılı Kanun için ağaç 649 madde kaydı gösterdi. İlk 100 künye, 49–50 aralığı, 49/2 fıkrası ve belge içi `ahlaka aykırı bir fiille` araması canlı döndü. 49. maddenin metni, başlık ve boşluk biçimi normalleştirildiğinde MBS PDF’inin fiziksel 9. sayfasıyla eşleşti. [UYAP belgesi](https://mevzuat.adalet.gov.tr/mevzuat/103273?query=6098) · [MBS PDF](https://www.mevzuat.gov.tr/MevzuatMetin/1.5.6098.pdf) |
| EK-06 HMK ve tarih | 6100 sayılı HMK 119/1-a ve 127 canlı döndü. 127’deki değişiklik ifadesi TBMM kaynaklarıyla doğrulanan 28.07.2020 tarihli sürümde de yer aldı. 6098 ilk yayım tarihi ve sayısı 04.02.2011 / 27836 olarak TBMM kaydında doğrulandı. UYAP kaynak güncelleme zamanı, belge sürümü ve varsa yayım künyesi ayrı alanlardır. Değişiklik zincirinde ilk HMK nüshası HTTP 200 verdi, değişiklik sayısının PDF aktarımı zaman aşımına uğradı. Tekil Resmî Gazete HTML yeniden denemeleri de zaman aşımına uğradı. TBK sayı ve tarih PDF yolları HTTP 404 döndürdü. [UYAP HMK](https://mevzuat.adalet.gov.tr/mevzuat/103103?query=6100) · [TBMM TBK künyesi](https://www.tbmm.gov.tr/Yasama/Kanun/F72877BD-E416-037B-E050-007F01005610) |
| EK-07 Yargıtay | 6. Hukuk Dairesi, E. 2014/10412, K. 2015/7871, 05.10.2015. Kurum servisine giden esas, karar ve gün filtreleri ile yerel daire filtresi canlı geçti. Ayrı kimlik onayıyla açılan resmî metin 4.971 karakter. [Karar](https://karararama.yargitay.gov.tr/kararlar/2668869c-f68e-4c42-8968-2acf11e9d1fd) |
| EK-07 AYM | Norm denetimi E. 2025/237, K. 2026/130, 04.06.2026, 32.199 karakter ve iki parça. Bireysel başvuru 2021/833, Birinci Bölüm, 06.05.2026, 59.879 karakter ve üç parça. Künye, kimlik, karar tarihi, tekrar okuma ve gizlilik kuralları test edildi. [Norm kararı](https://kararlarbilgibankasi.anayasa.gov.tr/kbb/pages/search/NormDenetimi?id=a2JiOjIwZmY0M2Q2LTI4MDUtNDA0NC05YmZkLTQwMTJiNTgyM2I0OQ&type=NormDenetimi) · [Bireysel başvuru kararı](https://kararlarbilgibankasi.anayasa.gov.tr/kbb/pages/search/BireyselBasvuru?id=a2JiOjRjZWMzYmQ3LWNlN2QtNGU3My04MWUzLWRkMjZlMjg2NzQyYw&type=BireyselBasvuru) |
| EK-07 Danıştay | İlk örnekte metindeki `01/10/976` tarihi arama künyesindeki 01.10.1976 olarak kabul edilmedi. 13. Daire E. 2024/1621, K. 2025/499, 31.01.2025 örneği esas/karar ve tarih filtreleriyle bulundu. Resmî metin 38.702 karakter ve iki parça olarak doğrulandı. [Danıştay kararı](https://karararama.danistay.gov.tr/getDokuman?arananKelime=su+tahsisi&id=1138948600) · [Bedesten nüshası](https://mevzuat.adalet.gov.tr/ictihat/1138948600) |
| EK-07 UYAP Emsal | Esas, karar ve tarih filtreleri canlı aramada işlendi. E. 2026/4954, K. 2026/1757 ile Diyarbakır BAM 10. Hukuk Dairesi E. 2026/5006, K. 2026/2092 sayılı ikinci örnekte yayımlanan metin seçili künyeye güvenle bağlanamadı. İlk örnekte metnin esas ve karar alanları maskeliydi. Araç `identity-unverified` ve resmî kaynak bağlantısı döndürdü. Kamu arayüzünün alternatif Bedesten belge isteği de bağımsız belge kimliği veya karar künyesi taşımadı. [UYAP Emsal](https://emsal.uyap.gov.tr/) |
| Dayanıklılık | Canlı istekler ortak kalıcı hız sınırı ve ağ günlüğüyle gönderildi. Bozuk UYAP madde ağacında aynı toplu aramanın Yargıtay sonuçları döndü. Bozuk Bedesten metni resmî bağlantıyla `source-changed` döndürdü ve aynı oturumda sonraki onaylı karar okundu. Canlı TBK belge içi araması doğrulanmış 49. maddeyi korudu, tam metin kapsamı doğrulanamadığı için toplamı boş bıraktı. Ham kaynak cevabı hata veya önbelleğe yazılmadı. |
| Yerel regresyon ve paket | C# kontrolleri, stdio, kalıcı önbellek ve yerel paket denemeleri geçti. Windows EXE, manifestli .NET aracı ve `--tool-path` kurulumu resmî C# SDK ile 67 kaynak üzerinden doğrulandı. `.NET` iş yükü uyarısı kurulum veya kaldırmayı durdurmadı. |

EK-05, EK-07 ve EK-09 açık. EK-02 ve EK-04 beklemede. İlk 14 işte **1/14 (%7,1)**, kaynak genişletmede **33/35 (%94,3)** açık. Yayın yapılmadı.

### Paralel kabul · EK-20, EK-22, EK-24, DAY-01, DAY-03 ve MİM-05 · 30.11.2026

| Akış | Sonuç |
|---|---|
| EK-20 MASAK | Banka dışı kart kuruluşları, varlık yönetimi, yetkili müesseseler, kripto varlık, ödeme ve elektronik para ile bankalar ve PTT için altı resmî sektör PDF’i aynı kalıcı bütçeyle stdio üzerinden doğrulandı. Örneğin yetkili müesseseler `MSK-RHB-ŞİB-022-2`, sürüm 2.0, 12.09.2025 ve 21 sayfa. Yanlış sektör, sürüm ve bozuk PDF sentetik testleri geçti. [Örnek PDF](https://ms.hmb.gov.tr/uploads/sites/12/2025/09/SIB-REHBER-YETKILI-MUESSESELER-2.0-2f5cb66b78c87b88.pdf) |
| EK-22 Ödeme hizmetleri | `6493` ilk yayım 27.06.2013 / 28690, yönetmelik 01.12.2021 / 31676 ve değişiklik 31.12.2025 / 33124, MCP’nin seçili resmî belge akışında canlı geçti. Künye, yayın türü ve SHA-256 doğrulandı. TCMB dizini zaman aşımına uğradı, doğrulama MBS ve Resmî Gazete nüshalarıyla tamamlandı. [6493 PDF](https://www.mevzuat.gov.tr/MevzuatMetin/1.5.6493.pdf) · [İlk yönetmelik](https://resmigazete.gov.tr/eskiler/2021/12/20211201-1.htm) · [2025 değişikliği](https://www.resmigazete.gov.tr/eskiler/2025/12/20251231-4.htm) |
| EK-24 Tüketici Konseyi | 27. toplantı tutanağı 07.09.2023, 28. toplantı DOCX tavsiyeleri 04.09.2024 ve 30. toplantı PDF tavsiyeleri 29.09.2026 olarak aynı Ticaret Bakanlığı bütçesiyle canlı doğrulandı. Toplantı tarihi belge içinden alındı. Eski Word için kısmi künye ve resmî bağlantı korunuyor. [Bakanlık dizini](https://tuketici.ticaret.gov.tr/yayinlar/tuketici-konsey-kararlari/tuketici-konseyi) |
| DAY-01 ve DAY-03 | Yerel stdio arıza matrisi 404, 503, 401/403, 429, TLS, zaman aşımı ile bozuk HTML/JSON/PDF ve yeniden başlatmada bozuk önbelleği kapsadı. Aynı oturumun sonraki çağrısı sağlıklı kaynakla tamamlandı. `Retry-After` değeri sonraki çağrıda korundu. Destek taslağı arama, toplu arama, belge okuma ve resmî önizlemede test edildi. Haricî paylaşım yapılmadı. |
| MİM-05 | C# testleri ve stdio kabulü geçti. Yerel Windows EXE, manifest ve `--tool-path` aracında kurulum, SDK bağlantısı, yeni arama şeması ve kaldırma doğrulandı. Paket sağlama toplamları doğrulandı. .NET iş yükü uyarısı testleri durdurmadı. |

Kaynak genişletmede **30/35 (%85,7)**, ilk 14 işte **1/14 (%7,1)** açık. Çapraz kabulde mimari işlerin **4/5’i**, dayanıklılık işlerinin **3/5’i** açık. EK-02, EK-04, EK-05, EK-07 ve EK-09 açık durumda. Yayın yapılmadı.

### Paralel kabul · EK-10, EK-11 ve EK-12 · 30.11.2026

| Akış | Sonuç |
|---|---|
| EK-10 GİB | MBS’de 193 sayılı Gelir Vergisi Kanunu 06.01.1961 / 10700. GİB’de 6802 kapsamındaki konaklama vergisi özelgesi 04.11.2026, E-98622691-105[Konaklama Vergisi/2026]-86971. 3568 kapsamındaki YMM/2026-1 sirküleri 21.05.2026, 213 kapsamındaki VUK-194/2025-15 sirküleri 25.12.2025. Dört belgenin künyesi, kamu metni ve SHA-256 özeti stdio üzerinden doğrulandı. Merkez HTML denemeleri zaman aşımına uğradı. Özelge ve sirküler, kurumun kamu arayüzünde kullandığı resmî belge uçlarından geçti. [Kanun](https://www.mevzuat.gov.tr/MevzuatMetin/1.4.193.pdf) · [Özelge](https://gib.gov.tr/mevzuat/kanun/445/ozelge/39148) · [YMM sirküleri](https://gib.gov.tr/mevzuat/kanun/444/sirkuler/1142) · [VUK sirküleri](https://gib.gov.tr/mevzuat/kanun/434/sirkuler/1132) |
| EK-11 Rekabet ve KVKK | Rekabet Kurulu 24-27/653-272, 27.06.2024 tarihli PDF. KVKK 2022/1358, 23.12.2022 tarihli karar özeti. Karar sayısı ve tarihi yayımlanan nüshayla eşleşti. Konu aramalarında Rekabet 10, KVKK 3 doğrulanabilir künye döndürdü. Tarih aralığı dönen resmî sayfaya uygulanır. [Rekabet PDF](https://www.rekabet.gov.tr/Karar?kararId=86b560e4-d81c-405e-aedb-e61ce96b40f1) · [KVKK özeti](https://www.kvkk.gov.tr/Icerik/7595/2022-1358) |
| EK-12 BTK ve BDDK | BTK 2026/DK-ETD/217, 15.09.2026. BDDK Resmî Gazete serisinde 11257, 21.08.2025 ve kurum yayımı serisinde 10849, 15.02.2024. Resmî dizin künyesi ve PDF’deki kurum, sayı ve tarih her örnekte otomatik doğrulandı. [BTK PDF](https://www.btk.gov.tr/s3/web-btk-site/7708c26c-5161-4919-8b3d-daa31d4ac8fb/2026/10/e6c2f313-edcc-4a53-8bf1-2ae5cc696147.pdf) · [BDDK 11257](https://www.bddk.org.tr/Mevzuat/DokumanGetir/1307) · [BDDK 10849](https://www.bddk.org.tr/Mevzuat/DokumanGetir/1216) |
| EK-12 EPDK | Elektrik düzenleyici tarife serisinde 14013 sayılı karar, 11.12.2025 ve Resmî Gazete 17.12.2025 / 33110. Resmî DOCX’in karar sayısı ve tarihi metinden doğrulandı. 7602 sayılı tarama, 28.12.2017 ve YEKDEM tarife tablosu yerelde görsel olarak karşılaştırıldı. MCP tarama için dizin künyesini, resmî eki ve SHA-256 özetini `partial` durumuyla koruyor. [14013 DOCX](https://www.epdk.gov.tr/Detay/DownloadDocument?id=PSv57PcCIfc%3D) · [7602 tarama PDF](https://www.epdk.gov.tr/Detay/DownloadDocument?id=1qCdL22HPFo%3D) |
| Dayanıklılık | Canlı denemelerde aynı kalıcı hız bütçesi, kaynak kilitleri ve ağ günlüğü kullanıldı. Sentetik HTTP 503 alan Rekabet kaynağı resmî tarayıcı bağlantısı ve destek taslağı verdi. Aynı stdio oturumunun toplu araması Yargıtay’ın iki sonucunu korudu. |
| Yerel regresyon ve paket | C# kabul paketi, 72 kaynak ve 19 sözleşmeyi doğrulayan stdio testi ile yeniden başlatma ve kaynak hatasını kapsayan kamu önbelleği testi geçti. Bu bilgisayarda tek dosyalı Windows paketi ile çevrimdışı manifest ve araç yolu kurulumları resmî .NET MCP istemcisiyle açıldı ve kaldırıldı. SDK iş yükü uyarısına rağmen tüm komutlar başarıyla çıktı. |

Kaynak genişletmede **27/35 (%77,1)**, ilk 14 işte **1/14 (%7,1)** açık. Yayın yapılmadı.

### Paralel kabul · EK-13, EK-14 ve EK-15 · 30.11.2026

| Kapsam | Resmî kaynak ve kabul sonucu |
|---|---|
| EK-13 · KDK ve TBB | KDK 2017/2171 başvurusunun 4153 sayılı tavsiye kararı, 28.04.2017. TBB E.2026/769, K.2026/832, 12.09.2026. MCP her ikisinde de resmî nüsha, yayımlanan metinden alıntı ve SHA-256 döndürdü. [KDK PDF](https://kararlar.ombudsman.gov.tr/Arama/Download?url=20170317%5C41121%5CYayin%5CKarar-2017-2171.pdf&tarih=2017-04-28T00%3A00%3A00) · [TBB kararı](https://www.barobirlik.org.tr/disiplin-kararlari/2123) |
| EK-13 · TİHEK | Kurumun karar formu açıldı. Arama isteği JSON beklenirken HTTP 200 `text/html` döndürdü. Yanıt gövdesi alınmadığı için bunun doğrulama sayfası veya medya türü farkı olduğu kesinleşmedi. Ortak bütçenin 24 saatlik inceleme beklemesi 01.12.2026 00.55 TSİ’ye kadar korunuyor. MCP aynı oturumda `rate-limited` döndürdü ve KDK/TBB aramalarını tamamladı. 2025/124 resmî PDF’i mevcut. Uçtan uca aramayı bekleme sonunda doğrula. [Kamu arama formu](https://www.tihek.gov.tr/kategori/pages/kararlar) · [Yayımlanan 2025/124 PDF’i](https://www.tihek.gov.tr/public/images/kararlar/e8sgoe.pdf) |
| EK-14 · HSK ve Etik Kurulu | HSK’nın 63 A-1 anonim disiplin ve Karar-2 etik istişare ekleri MCP’de doğrulandı. Maskeli sayı ve gün alanları boş döndü. Etik Kurulu 2022/18 ihlal kararının numarası ve yılı PDF’den doğrulandı. 2024/108 ilke kararının 10.09.2024 tarihli dizin künyesi tarama kapağıyla görsel olarak eşleşti. MCP taramayı resmî dosya ve SHA-256 ile `partial` döndürdü. [HSK A-1](https://www.hsk.gov.tr/Eklentiler/Dosyalar/db80a3a5-fcba-4596-ac76-e34fea7c03e8.pdf) · [HSK Karar-2](https://www.hsk.gov.tr/Eklentiler/120120221431etik-istisare-kararipdf.pdf) · [İhlal kararı](https://www.etik.gov.tr/media/mlyhcx01/2022-18.pdf) · [İlke kararı](https://www.etik.gov.tr/media/oekdkifu/yapay-zeka.pdf) |
| EK-14 · RTÜK | Üst Kurul 2026/42 toplantı ve 4 karar sayısı, 05.11.2026. Spor programları ilke kararı 2023/50 toplantı ve 9 karar sayısı, 19.12.2023. İkisi ayrı belge türü ve SHA-256 ile doğrulandı. Kapsayıcı eşit başlangıç ve bitiş günü filtresi Üst Kurul örneğinde çalıştı. [Üst Kurul kararı](https://www.rtuk.gov.tr/UstKurulKarar/Detay/20818) · [İlke kararı](https://www.rtuk.gov.tr/spor-programlari-hakkinda-ust-kurul-ilke-karari/4663) |
| EK-15 · SEDDK | 1399 sayılı Kurul kararı ve 26.11.2025 tarihi resmî PDF’den otomatik doğrulandı. Kısmen ödeme yönetmeliğinin 26.09.2023 tarihli künyesi ve Resmî Gazete bağlantısı SEDDK dizininden döndü. 2024/13 genelgesinin sayısı ve 04.04.2024 tarihi resmî tarama kapağından görsel teyit edildi. MCP metin katmanı olmayan genelgeyi dosya ve SHA-256 ile kısmi döndürüyor. [1399 sayılı karar](https://seddk.gov.tr/UploadContent/Documents/1399%20Say%C4%B1l%C4%B1%20Kurul%20Karar%C4%B1.pdf) · [Yönetmelik](https://www.resmigazete.gov.tr/eskiler/2023/09/20230926-2.htm) · [2024/13 genelgesi](https://www.seddk.gov.tr/upload/202413-K%C4%B1smen-%C3%96deme-Genelgesi.pdf) |
| EK-15 · TÜRKPATENT | Beş bülten serisi ilk kamu sayfasındaki dizin kayıtlarından aranıyor. 233 sayılı coğrafi işaret bülteni 16.11.2026, resmî PDF kapağı ile doğrulandı. Tekil kamu sicil kaydı 3069, tescil 902, dosya C2020/440, 23.09.2021. Ana sicil formunun reCAPTCHA gerektiren çağrısı tarayıcıya bırakılıyor. Tarihsel bülten arşivi ve marka, patent, tasarım sicillerinin doğrudan kabulü açık. [233 sayılı bülten](https://webim.turkpatent.gov.tr/file/236acaf9-c447-4720-9d9e-0cd5677cb56d) · [902 sayılı tescil](https://ci.turkpatent.gov.tr/cografi-isaretler/3069) · [Ana sicil araştırma ekranı](https://www.turkpatent.gov.tr/research) · [Coğrafi İşaret Portalı kullanım koşulları](https://ci.turkpatent.gov.tr/sayfa/kullan%C4%B1m-ko%C5%9Fullar%C4%B1) |
| Dayanıklılık | Ortak kalıcı hız sınırı ve ağ günlüğüyle yürütülen 15 stdio çağrısında 13 resmî kayıt, TİHEK için kontrollü bekleme ve TÜRKPATENT ana sicili için tarayıcı yönlendirmesi doğrulandı. Aynı sentetik toplu aramada TBB HTTP 503, RTÜK HTTP 429 ve SEDDK bozuk yanıt verdi. MCP sorunlu kaynakların resmî bağlantılarını ve destek taslaklarını döndürdü, iki Yargıtay sonucunu korudu ve oturum açık kaldı. SEDDK ile TÜRKPATENT alan adı varyantlarında süreçler arası `Retry-After` paylaşımı doğrulandı. |
| Yerel regresyon ve paket | C# kabul paketi, stdio, kamu önbelleği ve kaynak arızasının yalıtımı geçti. Windows tek dosyalı paket ve iki çevrimdışı .NET araç kurulumu 75 katalog kaydıyla resmî MCP istemcisinden doğrulandı ve kaldırıldı. SDK iş yükü uyarısı komutların sonucunu etkilemedi. |

Kaynak genişletmede **26/35 (%74,3)**, ilk 14 işte **1/14 (%7,1)** açık. Yayın yapılmadı.

### Paralel kabul · EK-16, EK-17 ve EK-18 · 30.11.2026

| Kapsam | Resmî kaynak ve kabul sonucu |
|---|---|
| EK-16 · erişim | Ortak hız sınırıyla portal girişi ve ücretsiz sorgu sayfası HTTP 200. Ücretsiz görüntüleme için e-Devlet oturumu gerektiği yayımlanan açıklamadan doğrulandı. Uygulamadaki kaynak tarayıcı bağlantısı döndürüyor. [TOBB sorgu ekranı](https://www.ticaretsicil.gov.tr/?id=3&pageID=39) |
| EK-16 · yerel PDF | Canlı alınan TCDD nüshası, 9265 sayısı, 16.02.2017 tarihi, basılı 54. sayfa, fiziksel 1. sayfa ve 50524 ilan numarasıyla resmî .NET MCP istemcisinden eşleşti. Sentetik testte yanlış sayı/tarih/sayfa/ilan, onaysız erişim, keyfî dosya yolu, süre aşımı, onay iptali, değişen dosya ve tekrar kullanım reddedildi. TÜRASAŞ taraması `text-unavailable` döndürdü. [TCDD PDF](https://adminapi.tcddtasimacilik.gov.tr/files/pdfs/iyyticaretsicilgazetesi.pdf) · [TÜRASAŞ PDF](https://www.turasas.gov.tr/images/kurumsal/pdf/7d34c7d2-633b-453f-83f9-8495ca6ed9f3.pdf) |
| EK-17 · SGK | 2022/14 ve 2013/9 resmî PDF’leri açıldı. Sayı ve tarihler görsel teyit edildi, MCP taramada künye ve SHA-256 ile kısmi kanıt veriyor. HİTAP PDF’inde 05.12.2017 tarih ve 30261 sayılı Resmî Gazete’den 28. maddeye ilişkin yönetmelik değişikliği kesiti doğrulandı. KAYSİS çerez denetimi için HTTP 302 döndürdü. [2022/14 PDF](https://www.sgk.gov.tr/Download/DownloadFile?d=d7f849ca-0ef3-40fe-9f79-d27685e267b1&f=071170d7-d32f-4c95-b7c0-5d208856e5d4.pdf) · [HİTAP PDF](https://hitap.sgk.gov.tr/HitapWeb/dosyalar/SOSYAL_SIGORTA_ISLEMLERI_YONETMELIGI.pdf) · [KAYSİS](https://kms.kaysis.gov.tr/Home/Kurum/22620739) |
| EK-17 · İŞKUR | Aktif işgücü yönetmeliği PDF’inden başlık, güncel 2025/1 genelgesinin DOCX’inden numara doğrulandı. 2024/1 arşiv dosyası iki kez zaman aşımına uğradı. MCP 22.01.2024 tarihli sürüm onayı ile resmî bağlantıyı kısmi künye olarak döndürüyor. [Güncel kamu dizini](https://www.iskur.gov.tr/kurumsal/bilgi-sayfalari/aktif-isgucu-dokumanlari/) |
| EK-17 · KGK | 2025 ve 2026 setlerinde BDS 700 aynı bağlantı ve dosya özetine sahip. Kurumun iki ayrı hesap dönemi sınırı ile standart değişikliğinin karar tarihi, Resmî Gazete yayım tarihi ve uygulanacağı dönem ayrı alanlarda doğrulandı. [2025 seti](https://kgk.gov.tr/DynamicContentDetail/11821/TDS-2025-Seti) · [2026 seti](https://kgk.gov.tr/DynamicContentDetail/12046/TDS-2026-Seti) |
| EK-18 · aktif kaynaklar | TSPB’nin 58 sayılı genelgesinin 19.08.2026 tarihli PDF’i doğrulandı. 959 sayılı genel mektubun 09.11.2026 tarihi ve numarası tarama kapağında görsel teyit edildi. MCP taramayı dosya ve SHA-256 ile kısmi kanıt olarak veriyor. SPK i-SPK.128.31.a, 31.08.2026, Kurul 53/1590 ve bülten 2026/55 kod araması ve PDF ile çapraz doğrulandı. Dosya 377, i-SPK.128.30 karar metnini ayrı türde döndürdü. [TSPB genelgeleri](https://tspb.org.tr/genelgeler/) · [TSPB genel mektupları](https://tspb.org.tr/genel_mektuplar/) · [SPK 378](https://mevzuat.spk.gov.tr/api/IlkeKarari/File/378) · [SPK 377](https://mevzuat.spk.gov.tr/api/IlkeKarari/File/377) |
| EK-18 · tarayıcı erişimi | KAP 1659787 bildirimi, MKK 1072 genel mektubu ve Borsa İstanbul 15636 duyurusu canlı HTTP 200 verdi. Yayımlanmış yazılı izin koşulları nedeniyle MCP yalnız resmî tarayıcı bağlantısını veriyor. [KAP koşulları](https://kap.org.tr/tr/icerik/Diger/telif-hakki-ve-cekince-ihbari) · [MKK koşulları](https://www.mkk.com.tr/sites/default/files/2026-09/telif-hakki-ve-cekince-ihbari.pdf) · [Borsa İstanbul koşulları](https://www.borsaistanbul.com/telif-hakki-ve-cekince-ihbari) |
| Dayanıklılık | İki stdio oturumunda ortak kalıcı bütçeyle 10 canlı belge sorgusu ve dört tarayıcı yönlendirmesi geçti. Sentetik SGK ayrıştırma hatası `source-changed`, TSPB HTTP 429’u `rate-limited` ve `Retry-After` döndürdü. Aynı toplu arama iki Yargıtay sonucunu korudu ve sonraki çağrı çalıştı. SPK bülten ve mevzuat alan adlarının aynı beklemeyi süreçler arasında paylaştığı doğrulandı. |
| Yerel regresyon ve Windows paketi | Sıfır hata ve uyarıyla C# derlemesi, kabul paketi, stdio ve kamu önbelleği testleri geçti. Tek dosya ile iki çevrimdışı .NET kurulum ve kaldırma akışında resmî MCP istemcisi 14 araç ve 76 katalog kaydını gördü. SDK iş yükü uyarısına rağmen kurulum ve kaldırma tamamlandı. |

Kaynak genişletmede **24/35 (%68,6)**, ilk 14 işte **1/14 (%7,1)** açık. EK-13 ve EK-15 açık kalıyor. Yayın yapılmadı.

### Paralel kabul · EK-19, EK-21 ve EK-23 · 30.11.2026

| Kapsam | Resmî kaynak ve kabul sonucu |
|---|---|
| EK-19 · YSK ve YÖK | YSK 2024/5 kararı ve 03.01.2024 tarihi yayımlanan PDF’den doğrulandı. İlk birleşik denemedeki bağlantı hatası tek kontrollü tekrarda giderildi. YSK’nın doğrulamalı genel araması tarayıcı kapsamı. YÖK ana sayfa ve yöntem kılavuzu HTTP 200, anonim tez formu sonuç sayfasına HTTP 302 verdi. MCP, yazar iznine bağlı tam metin ve oturum akışı için resmî tarayıcı yönlendirmesi veriyor. [YSK PDF](https://www.ysk.gov.tr/doc/karar/dosya/46637392/2024-5.pdf) · [YÖK tarama rehberi](https://tez.yok.gov.tr/UlusalTezMerkezi/dosyalar/detayliTarama.pdf) |
| EK-19 · SBB | 2026 ve 2027 program PDF’lerinin yılları ile ayrı onay künyeleri eşleşti. 2026 programı 30.10.2025 tarihli 33062 mükerrer fihristinde 10525, 2027 programı 27.10.2026 tarihli 33413 mükerrer fihristinde 11934 sayılı onaya bağlı. [SBB dizini](https://www.sbb.gov.tr/yillik_programlar/) · [2026 Resmî Gazete fihristi](https://resmigazete.gov.tr/fihrist?mukerrer=1&tarih=2025-10-30) · [2027 Resmî Gazete fihristi](https://resmigazete.gov.tr/fihrist?mukerrer=1&tarih=2026-10-27) |
| EK-19 · Adalet Bakanlığı ve AYM | Uzun ve diğerleri/Türkiye uygulamasında Türkçe Bakanlık çevirisi ile HUDOC’un özgün kaydı 6783/18 ve 21.01.2025 tarihiyle eşleşti. AYM siyasi parti mali denetimi kaydı E.2023/87, K.2026/63, 26.03.2026, RG 33402 ve 16.10.2026 künyesiyle döndü. [Bakanlık](https://inhak.adalet.gov.tr/Home/SayfaDetay/uzun-ve-digerleri-turkiye03032026083500) · [HUDOC özgün kayıt](https://hudoc.echr.coe.int/eng?i=001-242033) · [AYM karar bankası](https://siyasipartikararlar.anayasa.gov.tr/kbb/pages/search/SiyasiParti) |
| EK-21 · Damping ve sübvansiyon | Etil asetat ve Çin için 2026/22 açılış tebliği, 19.06.2026 ve 33285. Pet filmleri ve Hindistan için 2022/8 telafi edici vergi, 06.03.2022 ve 31770. Bakanlığın yayımladığı tablolarda ürün ve ülke yerelde eşleştirildi, seçili Resmî Gazete nüshaları ayrıca doğrulandı. [2026/22](https://www.resmigazete.gov.tr/eskiler/2026/06/20260619-4.htm) · [2022/8](https://www.resmigazete.gov.tr/eskiler/2022/03/20220306-3.htm) |
| EK-21 · Korunma | Filmaşin ve tüm ülkeler kapsamı Bakanlık kaydından eşleşti. 2023/6 soruşturma dosyasının 8693 sayılı nihai kararı, 30.06.2024 ve 32588, Resmî Gazete nüshasından doğrulandı. Taranan ek nedeniyle ürün ilişkisi ayrıca Bakanlık kaynağına bağlandı. [Bakanlık önlem dizini](https://www.ticaret.gov.tr/ithalat/ticaret-politikasi-savunma-araclari/korunma-onlemleri/yururlukteki-onlemler) · [8693 sayılı karar](https://www.resmigazete.gov.tr/eskiler/2024/06/20240630-7.pdf) |
| EK-23 · TİTCK | 40405 sayılı mevzuat kaydında Resmî Gazete 08.05.2023 / 32184 mükerrer ve yayımı izleyen altı ay kuralından 08.11.2023 yürürlük tarihi ayrı doğrulandı. KÜD-KLVZ-11 revizyon 6, 08.10.2024 ve onay 20490. KÜD-KLVZ-06 için kapak 2, çizelge ve iç sayfa 3, 11.10.2024 ve onay 20578. Sonuncu yayımlanan dosya özetiyle `partial` döner. [Yönetmeliğin özgün yayımı](https://www.resmigazete.gov.tr/eskiler/2023/05/20230508M1-1.htm) · [Kılavuz duyurusu](https://www.titck.gov.tr/duyuru/kozmetik-firmalarinin-dikkatine-14102024155156) |
| Dayanıklılık | Ortak kalıcı hız sınırıyla 11 resmî belge veya künye örneği ve YÖK tarayıcı yönlendirmesi stdio üzerinden doğrulandı. Birleşik oturumda YSK bağlantı hatasının ardından AİHM ve AYM çağrıları tamamlandı. Sentetik toplu aramada SBB bozuk HTML’i ve Ticaret Bakanlığı HTTP 429’u ayrı durum kodları ve destek taslakları verdi. Aynı oturum iki Yargıtay sonucunu korudu ve sonraki çağrı çalıştı. AYM alan adlarının süreçler arası ortak beklemesi doğrulandı. |
| Yerel regresyon ve Windows paketi | Sıfır hata ve uyarıyla C# derlemesi, kabul paketi, stdio ve kamu önbelleği testleri geçti. Tek dosya ile iki çevrimdışı .NET kurulum ve kaldırma akışında resmî MCP istemcisi 14 araç ve 79 katalog kaydını gördü. SDK iş yükü uyarısı kurulum ve kaldırmayı durdurmadı. |

Kaynak genişletmede **22/35 (%62,9)**, ilk 14 işte **1/14 (%7,1)** açık. EK-13, EK-15 ve EK-17’nin önceki açık durumları korunuyor. Yayın yapılmadı.

### 30 Kasım 2026 · EK-25, EK-26 ve EK-27

| İş | Canlı sonuç ve kalan kapsam |
|---|---|
| EK-25 · AB mevzuatı ve ihale ilanı | CELLAR `32016R0679 + ENG` özgün, `02016R0679-20160504 + FRA` tarihli konsolide nüshayı döndürdü. İkinci örneğe ELI ile ulaşıldı. Her iki örnekte künye ve XHTML 200, metin çıkarımı ve SHA-256 geçti. MCP metinden en çok 24.000 karakter ve tam nüshanın resmî bağlantısını verir. TED 70919-2026, CPV 72000000, ifa ülkesi BEL, cn-standard ve 30.01.2026 birlikte tek eşleşme verdi. 29–31.01 tarih aralığı da geçti. [İngilizce özgün metin](https://eur-lex.europa.eu/eli/reg/2016/679/oj) · [Tarihli konsolidasyon](https://eur-lex.europa.eu/eli/reg/2016/679/2016-05-04) · [TED ilanı](https://ted.europa.eu/en/notice/-/detail/70919-2026) |
| EK-26 · Komisyon kartel arşivi | AT.40547, 29.11.2022, uzlaşma ve gizli olmayan kamu sürümü döndü. Arşiv ve yayımlanan PDF ayrı ayrı 200. MCP arşiv künyesi, PDF ve AB Resmî Gazetesi özeti bağlantılarını verir. Geniş tarama kamu açık veri kataloğunda yayımlanan 2.811.435 baytlık antitröst/kartel JSON’unda kısmi aralık isteğiyle 206 verdi. Yerel veri alımı, belge türleri ve kartel dışı karar örneği ayrı kabul olarak açık. [Kartel arşivi](https://competition-policy.ec.europa.eu/antitrust-and-cartels/cartels-cases-and-statistics_en) · [Karar PDF’i](https://ec.europa.eu/competition/antitrust/cases1/202330/AT_40547_9160373_2598_8.pdf) · [Açık veri duyurusu](https://competition-policy.ec.europa.eu/about/news/dg-competitions-case-data-available-open-data-2025-03-18_en) |
| EK-26 · EDPB ulusal sicili | 18-5-5, İrlanda, sicil tarihi 12.01.2023 ve yayımlanmış redaksiyonlu nüsha bağlantısı doğrulandı. Nüsha ayrı HTTP 200 döndü. Sicilin ikinci kamu sayfası canlı açıldı. Kurulun 3/2022 bağlayıcı kararı ayrı bağlantı, sicil tarihi ayrı alandır. Ulusal karar PDF’i otomatik aktarılmaz. [Ulusal sicil](https://www.edpb.europa.eu/registers/register-of-consistency-and-of-accountability-tools/national-decisions-or-measures-taken_en) · [Kamu nüshası](https://www.edpb.europa.eu/system/files/2023-01/facebook-18-5-5_final_decision_redacted_en.pdf) |
| EK-27 · HUDOC-EXEC | 28749/18 Kavala, Türkiye, açık ve güçlendirilmiş denetim. Bakanlar Komitesi 30.10.2026 tarihli CM/Del/Dec(2026)1574/H46-1 kaydı belge kimliği, başvuru ve tarihle doğrulandı. 35767/23 standart denetim, 39378/15 kapalı dosya olarak resmî kayıttan ayrıca kontrol edildi. [İcra kaydı](https://hudoc.exec.coe.int/eng?i=004-55161) · [Komite kararı](https://search.coe.int/cm?i=09125948802e8632) |
| Hız sınırı ve dayanıklılık | Bütün çalışma zamanı istekleri 57 adres ve 43 ortak bütçe üzerinden geçiyor. HUDOC-EXEC ilk MCP denemesinde yerel bekleme nedeniyle ağ isteği göndermedi. Bekleme dolunca resmî icra ve Komite çağrıları geçti. Sentetik toplu sorguda EDPB bozuk yanıtı ve HUDOC-EXEC HTTP 429 ayrı hata ve destek taslakları oluşturdu. Yargıtay sonuçları korundu ve sonraki MCP çağrısı çalıştı. Komite alt sorgusu 429 aldığında doğrulanan icra kaydı kısmi sonuç olarak kaldı. |
| Yerel regresyon ve Windows paketi | C# kabul paketi, stdio ve kamu önbelleği testleri geçti. Bu Windows bilgisayarında tek dosya kopyalama ve kaldırma, yerel araç bildirimi ve ayrı araç klasörüne çevrimdışı kurulum ve kaldırma geçti. Resmî .NET MCP istemcisi her akışta 14 araç ve 84 kaynak gördü. SDK iş yükü uyarısıyla kurulum ve kaldırma tamamlandı. |

Kaynak genişletmede **20/35 (%57,1)**, ilk 14 işte **1/14 (%7,1)** açık. Yayın yapılmadı.

### 30 Kasım 2026 · EK-26 ve EK-28–30

| İş | Sonuç ve kalan kapsam |
|---|---|
| EK-26 · Komisyon açık veri | Resmî açık dağıtımdan ortak bütçeyle HTTP 200 ve 761 dosya numarası alındı. Kullanıcı komutu doğrulanmış yerel nüshayı atomik değiştiriyor. Sonraki MCP aramasında ağ isteği olmadan AT.40099, 18.07.2018, Antitrust ve Prohibition Decision ile yayımlanmış aynı dosyaya ait PDF bağlantısı döndü. Bozuk yeni nüsha önceki kullanılabilir dosyayı değiştirmiyor. Komisyon, kaynak belirtilerek yeniden kullanım yayımlıyor. [Açık veri duyurusu](https://competition-policy.ec.europa.eu/about/news/dg-competitions-case-data-available-open-data-2025-03-18_en) · [AT.40099](https://competition-cases.ec.europa.eu/cases/AT.40099) |
| EK-28 · OHCHR | CCPR/C/136/D/3730/2020, Türkiye, 25.10.2022, esas kararı. CRC/C/88/D/108/2019, Türkiye, 22.09.2021, kabul edilemezlik. İki MCP araması ortak bütçeyle HTTP 200 ve doğru bildirim, tür, ülke ve tarihi verdi. Kurumun tarayıcı formu kayıt keşfi için kullanılabilir. MCP temel atıf alanlarını ve resmî bağlantıyı döndürür. [CCPR 3730/2020](https://juris.ohchr.org/casedetails/3761/en-US) · [CRC 108/2019](https://juris.ohchr.org/casedetails/2956/en-US) · [BM koşulları](https://www.un.org/en/about-us/terms-of-use) |
| EK-29 · ECLI | ECLI:NL:HR:2016:764, Hoge Raad, 15/05941, 29.04.2016, HTTP 200 ve ulusal karar bağlantısı. Komisyon genel çözümleyicisi doğrudan HTTP 403 döndürdü, otomatik SOAP resmî belgede kullanım dışı. Ulusal Hollanda künyesi aktif, diğer ülkeler açık. [Doğrudan ulusal karar](https://uitspraken.rechtspraak.nl/details?id=ECLI%3ANL%3AHR%3A2016%3A764) · [Rechtspraak](https://www.rechtspraak.nl/uitspraken/open-data) · [Avrupa e-Justice koşulları](https://e-justice.europa.eu/topics/legislation-and-case-law/european-case-law-identifier-ecli-search-engine/general-information-and-terms-and-conditions_en) |
| EK-30 · Birleşik Krallık | Data Protection Act 2018, m. 3, özgün ve 01.01.2024 sürümleri MCP’den HTTP 200 ile geçti. Tarihli nüshada UK GDPR ifadesi var. Özgün ve tarihli XML kimlikleri ve SHA-256 özetleri farklı. Yayımcının henüz işlenmemiş etkiler uyarısı korunuyor. [Özgün](https://www.legislation.gov.uk/ukpga/2018/12/section/3/enacted) · [Tarihli](https://www.legislation.gov.uk/ukpga/2018/12/section/3/2024-01-01) · [Kullanım](https://www.legislation.gov.uk/re-use) |
| EK-30 · Fransa | Légifrance ve Judilibre erişimi PISTE hesabı, erişim belirteci ve kotaya bağlı. DILA’nın anonim LEGI dizini tam paket ve tarihlenmiş fark arşivleri listeliyor. Sürümlü yerel alım açık. Judilibre sağlayıcı koşulları atıf, bütünlük ve takma adlandırmayı içeriyor. [Légifrance API](https://www.data.gouv.fr/dataservices/legifrance) · [LEGI arşivi](https://echanges.dila.gouv.fr/OPENDATA/LEGI/) · [Judilibre koşulları](https://www.courdecassation.fr/print/pdf/node/3209) |
| Dayanıklılık | 61 HTTPS alan adı ve 46 ortak bütçe. Komisyon arşivi ve açık dağıtım adresinin süreçler arası beklemesi test edildi. Sentetik toplu çağrıda OHCHR bozuk yanıtı ve Rechtspraak 429 ayrı destek taslakları döndürdü. İki Yargıtay sonucu korundu ve sonraki MCP çağrısı geçti. |
| Derleme ve yerel Windows paketi | C# derlemesi sıfır uyarı ve hata ile tamamlandı. Kabul, stdio ve kamu önbelleği testleri geçti. Bu bilgisayarda tek dosya ve yerel .NET aracı resmî MCP istemcisiyle açıldı ve kaldırıldı. İstemci 14 araç ve 87 kaynak gördü. .NET iş yükü uyarısıyla kurulum ve kaldırma tamamlandı. |

Kaynak genişletmede **18/35 (%51,4)**, ilk 14 işte **1/14 (%7,1)** açık. Yayın yapılmadı.

### 30 Kasım 2026 · EK-31–34 ve hedef bazlı hız sınırı

| İş | Sonuç ve kalan kapsam |
|---|---|
| Hız sınırı | `RequestBudget` ve `OfficialTransport` ortak altyapıdır. Her resmî alan adı kendi kilit ve son tarih kaydını kullanır. Aynı hedefte süreçler arasında tek etkin istek, başlangıçlar arasında dört saniye ve yayımlanan `Retry-After` sürer. Eski alan adı grupları ve küresel pencere kaldırıldı. Eski hedefe ait kendi durum kaydı yeniden başlatmada durur. Toplu arama ve atıf, yalnız hedefin kısa beklemesi varsa bekler. Geliştirme canlı koşuları ayrı durum dizini ve hedef bazlı bekleme kullanır. |
| EK-31 · Antlaşmalar ve CLOUT | HCCH 24’te Türkiye onayı 31.05.2000, ülkeye ilişkin yürürlük 01.08.2000 ve m. 26 çekince bağlantısı. BM Çocuk Hakları Sözleşmesi IV-11 ve CISG X-10’da onay/katılım ile genel yürürlük ayrı. CLOUT 281, Almanya ve 26 numaralı özete doğrulandı. ILO 403 döndürdü, WIPO Lex m. 2.2 otomatik sorgulamayı yasaklıyor. [HCCH](https://www.hcch.net/en/instruments/conventions/status-table?cid=24) · [BM IV-11](https://treaties.un.org/pages/viewdetails.aspx?chapter=4&mtdsg_no=iv-11&src=treaty) · [CLOUT](https://docs.un.org/A/CN.9/SER.C/ABSTRACTS/26) |
| EK-32 · Etkin uyuşmazlık kaynakları | DTÖ DS583 vakası ve WT/DS583/ARB25, 25.07.2022. ICSID ARB/15/31 ilk yargılama kaydı ve 08.03.2024 yayımlanan karar bağlantısı. WIPO D2024-0001, 19.02.2024. Beş canlı MCP araması geçti. Metin kanıtı DTÖ ve WIPO için PDF kimliği ve SHA-256, ICSID için yayımlanan sicil bağlantısı. [DTÖ kararı](https://www.wto.org/english/tratop_e/dispu_e/583-13_e.pdf) · [ICSID kaydı](https://icsid.worldbank.org/cases/case-database/case-detail?CaseNo=ARB%2F15%2F31) · [WIPO kararı](https://www.wipo.int/amc/en/domains/decisions/pdf/2024/d2024-0001.pdf) |
| EK-33 · ABD teklif ve federal yasa | H.R. 815 sunulan ve Senato değişiklikli iki ayrı teklif sürümü olarak, Public Law 118-50 yayımlanmış yasa olarak doğrulandı. BILLSTATUS, 02.02.2023 sunum ve 24.04.2024 son işlem tarihiyle yasa ilişkisini döndürdü. Dört GovInfo MCP araması geçti. Congress.gov anahtarsız 403 ve doğrudan yetkili API kabulü açık. [Yayımlanmış yasa](https://www.govinfo.gov/app/details/PLAW-118publ50) · [BILLSTATUS](https://www.govinfo.gov/bulkdata/BILLSTATUS/118/hr/BILLSTATUS-118hr815.xml) · [Congress.gov](https://api.congress.gov/) |
| EK-34 · Tarihçe | HMK 43/2 için 31.05 ve 01.06.2024 sınırı, 44/2 ve 317/2 için değişiklik günü metni canlı geçti. Yeni hükümlerde doğrulanan son tarih, gözlem tarihi, kaynak yılları, yerel türetim ve FSEK 31 dayanağı alanları var. RG 31199 PDF yanıt gövdesi iki kez zaman aşımına uğradı. İlk yayım ve TBMM değişiklik pasajı erişilebilir olduğunda zincir bunları koruyup RG PDF doğrulamasını kısmi gösterir. Daha geniş çevrimdışı korpus açık. [İlk metin](https://www.resmigazete.gov.tr/eskiler/2011/02/20110204-2.htm) · [7251](https://resmigazete.gov.tr/eskiler/2020/07/20200728-14.htm) · [7499](https://www.resmigazete.gov.tr/eskiler/2024/03/20240312-1.htm) |
| Hata yalıtımı ve yerel paket | Süreçler arası testte farklı hedef aktif bir kilit ve 429 devam ederken çalıştı. Sentetik HCCH bozuk yanıt ve DTÖ 429 durumunda Yargıtay sonuçları, destek taslakları ve sonraki MCP çağrısı korundu. Tarihsel zincir sentetik RG engelinde doğrulanmış iki kaydı kısmi sonuç olarak korudu. C# kabul, stdio ve önbellek testleri geçti. Windows tek dosya ve yerel .NET kurulum/kaldırma çalıştı. Resmî istemci 14 araç ve 96 katalog kaydı gördü. |

Kaynak genişletmede **17/35 (%48,6)**, ilk 14 işte **1/14 (%7,1)** açık. Yayın yapılmadı.

### 30 Kasım 2026 · EK-07, EK-09, EK-13 ve EK-35

| İş | Sonuç ve kalan kapsam |
|---|---|
| EK-07 · UYAP Emsal | Diyarbakır BAM 10. Hukuk Dairesi E.2026/5006, K.2026/2092, 11.11.2026. Yayımlanan üstbilgideki `DOSYA NO` alanı mahkeme, karar numarası ve tarihle birlikte doğrulandı. `public_read` 7.686 karakter, bir parça ve SHA-256 verdi. Önbellek tekrarı geçti. Maskeli E./K., yanlış mahkeme ve metin içi atıf doğrulama kanıtı sayılmıyor. [Resmî metin](https://mevzuat.adalet.gov.tr/ictihat/1236838600) |
| EK-09 · Sayıştay | Adalet Bakanlığı ve Ankara Etimesgut Belediyesi 2024 raporları liste, detay ve PDF’de HTTP 200. Fiziksel bulgu/görüş sayfaları sırasıyla 19 ve 22. Kapak, kurum, rapor yılı ve alınan PDF’nin SHA-256 değeri doğrulandı. PDF’nin genel metin çıkarımı kısmi. Rapor detayı ve PDF’ye kaynak bazında 55 saniye süre verildi. [Adalet PDF’i](https://www.sayistay.gov.tr/reports/download/A6gVR1lgjz-adalet-bakanligi) · [Etimesgut PDF’i](https://www.sayistay.gov.tr/reports/download/2joj0NkQby-ankara-etimesgut-belediyesi) |
| EK-13 · TİHEK | `pdf:2025/124 \| e8sgoe.pdf` sorgusu yalnız yayımlanmış PDF dosya adını kabul eder. Kapak yayıncısı, karar sayısı ve toplantı tarihi sentetik doğrulamadan geçti. Canlı MCP denemesi 1 Aralık 00.55.46 TSİ’ye dek olan beklemeyi bildirdi. Bu çağrı TİHEK’e yeni HTTP isteği göndermedi. Dizin ve PDF canlı kabulü açık. [Kurum PDF’i](https://www.tihek.gov.tr/public/images/kararlar/e8sgoe.pdf) |
| EK-35 · UDF | `kind=draft` ve `.udf` hedefi imzasız yerel taslak üretir. Önizleme, hedefe bağlı açık onay, üzerine yazma reddi ve Unicode/XML kaçışları sınandı. Sentetik çıktı bu bilgisayarda UYAP Doküman Editörü 5.4.20’de açıldı. Ortalı başlık, Türkçe karakterler, gövde ve kaynakça sayfada görünür. Editör yalnız uyumluluk testi için kullanıldı. [Resmî Editör yardımı](https://uyap.gov.tr/Uyap-Editor-Yardim) |
| Yerel regresyon | Sıfır hata ve uyarıyla C# derleme, kabul, stdio ve kamu önbelleği testleri geçti. DOCX/PDF rapor ve DOCX/PDF/UDF taslak çıktı testleri ile önizleme, izin ve dosya çakışması senaryoları geçti. Bu Windows bilgisayarında tek dosya, resmî MCP istemcisi ve iki çevrimdışı .NET araç kurulum/kaldırma biçimi doğrulandı. İstemci 14 araç ve 96 kaynak gördü. |

Kaynak genişletmede **14/35 (%40,0)**, ilk 14 işte **1/14 (%7,1)** açık. Yayın yapılmadı.

### 30 Kasım 2026 · EK-08, EK-15, EK-17 ve çevrimdışı tarihçe

| İş | Sonuç ve kalan kapsam |
|---|---|
| EK-08 · Danıştay ve AYM | Danıştay 11 sayılı Ekim 2025 bülteni 23 sayfa, 1965–2024 İçtihatları Birleştirme Kurulu seçkisi 30 sayfa. İkinci nüshanın kapaktaki Şubat 2021 tarihi ile 09.10.2025 güncellemesi ayrı döner. PDF kapakları ve SHA-256 doğrulandı. Bültenlerdeki resmî karar bağlantıları yayıncı referansı olarak döner. AYM ND 21/26 duyurusunun 30.09.2026 yayımı, E.2025/156 K.2026/131 ve 04.06.2026 asıl karar künyesi çapraz doğrulandı. [Danıştay bülteni](https://www.danistay.gov.tr/assets/images/yayinlar/dergi/2025-10-10-10-48-6102417.pdf) · [İçtihadı birleştirme](https://www.danistay.gov.tr/assets/images/yayinlar/dergi/2025-10-09-02-08-8628769.pdf) · [Asıl AYM kararı](https://kararlarbilgibankasi.anayasa.gov.tr/kbb/pages/search/NormDenetimi?id=a2JiOjY1YTBkZDRlLTgzMzYtMDMyZi03MmVkLTA1MGVlY2FlNjc4Mg&type=NormDenetimi) |
| EK-15 · TÜRKPATENT | Coğrafi İşaret 112, 01.11.2021, kapak ve SHA-256 ile geçti. Aynı gün filtresi tek 112 kaydını verdi. İkinci arşiv sayfası 223–214 arasında 10 sonuç döndürdü. 2026/11 patent bülteni ve 233 coğrafi işaret bülteni geçti. Bülten arşivinin MCP sayfa sınırı 1–10. Marka dosyası e-Devlet alternatifi girişli. Marka, patent ve tasarım sicili otomasyonu açık. [Arşiv](https://www.turkpatent.gov.tr/tr/bultenler) · [112 sayılı PDF](https://webim.turkpatent.gov.tr/file/44cbc420-0250-4665-87a1-204b8bf5afab) · [Kullanım koşulları](https://www.turkpatent.gov.tr/kullanim-kosullari) |
| EK-17 · SGK ve İŞKUR | SGK KAYSİS HTML’si HTTP 200, yayımlanmış genelge tablosunda 403 kayıt. MCP `dizin:2022/14` ile 190673 kimlikli Stratejik Plan Genelgesi künyesini verdi. Tabloda bulunmayan tarih ve PDF özeti üretilmedi. İŞKUR 2024/1 arşivinin resmî dosyası PDF ve bu denemede HTTP başlığı alınamadı. Doğrudan arşiv belge kabulü açık. [SGK dizini](https://kms.kaysis.gov.tr/Home/Kurum/22620739) · [SGK 2022/14](https://kms.kaysis.gov.tr/Home/Goster/190673) · [İŞKUR PDF’i](https://media.iskur.gov.tr/80174/mevzuat-degisikligi-hakkinda_ek_aktif-isgucu-hizmetlerinin-yurutulmesine-iliskin-usul-ve-esaslar-hakkinda-genelge.pdf) |
| EK-34 · Çevrimdışı tarihçe | `history-corpus-save` yalnız onaylanan yeni yerel hedefe doğrulanmış bir hüküm sürümünü ve kaynak kanıtını kaydeder. HMK 43/2, 01.06.2024 ile iki TBMM nüshasından canlı türetildi. Yerel manifestle ve ağ durum dizini olmadan açılan MCP, hükmü `Tarihsel mevzuat` kaynak etiketi ve Resmî Gazete bağlantısıyla buldu. Kanıt dosyası kaynak yılları 2011 ve 2024, gözlem 30.11.2026 ve doğrulanan tarih sınırını saklar. [Resmî yayım](https://www.resmigazete.gov.tr/eskiler/2024/03/20240312-1.htm) |
| Çekirdek 08 ve EK-02 | KİK karar araması ile bekleme dolduktan sonra tek gönderilen EKAP ihale araması ayrı HTTP 429 döndürdü. İlk toplu koşuda EKAP isteği bekleme nedeniyle yerelde kaldı. KİK’in eğitim belgesindeki 2012/3469 ve 2012/3467 satırları canlı ön ilan nüshası veya bülten günü kanıtı vermiyor. Tarih taraması yapılmadı. [Klasik EKAP](https://ekap.kik.gov.tr/EKAP/Ortak/ihaleArama/index.html) · [KİK eğitim belgesi](https://ekap.kik.gov.tr/EKAP/YardimEkran/pdf/KIK_SozFesihBirBakSozIsArtEksFiyFar_KK.pdf) |

Birleşik C# testleri, MCP stdio ve kalıcı kamu önbelleği kontrolleri geçti. 71 hedefin hız bütçeleri, süreçler arası aynı hedef kilidi ve 429/`Retry-After` izolasyonu doğrulandı. Aynı hedefe giden devam çağrısı için zamanlayıcının erken uyanması düzeltildi. 14 araç ve 98 kaynak sunan Windows tek dosyası ile yerel .NET aracı bu bilgisayarda çevrimdışı çalıştırıldı ve kaldırıldı. NuGet danışmanlık verisine erişilemedi (`NU1900`).

Kaynak genişletmede **12/35 (%34,3)**, ilk 14 işte **1/14 (%7,1)** açık. Yayın yapılmadı.

### 30 Kasım 2026 · Ulusal ECLI, CLOUT ve yerel hız bütçesi

| İş | Sonuç ve kalan kapsam |
|---|---|
| EK-17 · İŞKUR arşiv kabulü | `iskur` ve `arsiv:2024/1` ortak bütçeli MCP çağrısında resmî arşiv ZIP’i HTTP 200 verdi. Bellekte seçilen PDF 140 sayfa. Kapakta 22.01.2024 ve 15354006 eşleşti. PDF SHA-256 `5542b7cbbfba4220d70528e9fe8756253d13fdcc88acee09215f8679b15c574c`. İkinci sorgu önbellekten döndü ve MCP oturumu açık kaldı. Eski `media.iskur.gov.tr` hedefi yerelde çözümlenemedi. [Kurum dizini](https://www.iskur.gov.tr/kurumsal/bilgi-sayfalari/aktif-isgucu-dokumanlari/) · [Resmî ZIP](https://www.iskur.gov.tr/medya/zeobqn2x/yururlukten-kaldirilan-mevzuat-2.zip) |
| EK-29 · Almanya ECLI | NeuRIS üzerinden `ECLI:DE:BVerfG:2021:rs20210324.1bvr265618` MCP stdio ile canlı döndü. Karar tarihi 24.03.2021, kurum belge numarası `KVRE443042101`. Dönen HTML bağlantısı kurumun belgelenmiş rotasına dayanır. Bu çağrı JSON künyesini doğrular; HTML gövdesini almaz. [Alman Anayasa Mahkemesi](https://www.bundesverfassungsgericht.de/e/rs20210324_1bvr265618.html) · [NeuRIS OpenAPI](https://docs.rechtsinformationen.bund.de/v3/api-docs) |
| EK-31 · UNCITRAL CLOUT | 11 yeni dizin canlı geçti. `NYC:2341` ve `MAL:2341` aynı BM özetine ve aynı yerel belge kimliğine bağlandı. `MLCBI:2241`, `MLEC:1241`, `MLES:1308`, `LC:1050`, `HR:159`, `MLICT:1238`, `ECC:1196`, `MLETR:2190` ve `MML:1847` kendi dizinlerinden döndü. CIGSLC dizini HTTP 200 verdi, kimlik ve özet yapısı doğrulanamadı. LGIL sayısal kimliği doğrulanmadı. İki aile envanterde tarayıcı yolu olarak duruyor. [UNCITRAL belge aileleri](https://uncitral.un.org/en/search-CLOUT-abstracts) · [NYC/MAL ortak özeti](https://docs.un.org/A/CN.9/SER.C/ABSTRACTS/HYB/2341) |
| EK-13 · TİHEK | 01.12.2026 00.55.46 TSİ’ye kadar kayıtlı bekleme nedeniyle yeni istek gönderilmedi. e-Devlet listesinde anonim karar araması bulunamadı. Uygulama yönetmeliğinin 23. maddesindeki gizlilik ve yayımlama kapsamı kaydedildi. [e-Devlet](https://www.turkiye.gov.tr/turkiye-insan-haklari-ve-esitlik-kurumu-baskanligi) · [Yönetmelik](https://www.tihek.gov.tr/public/editor/uploads/wH66hhz8.pdf) |
| EK-19 · YÖK | Ek 9 usul ve esasları için iki resmî PDF adayı MCP’den HTTP 404 döndürdü. Aktif arama kaydı eklenmedi. Ulusal Tez Merkezi tarayıcı akışı sürüyor. [İlk aday](https://www.yok.gov.tr/documents/documents/68ecae616bb89.pdf) · [Önceki bağlantı](https://www.yok.gov.tr/Documents/Kurumsal/mevzuat/vakif-yuksekogretim-kurumlari-ucretsiz-ogrenci-okutulmasi-usul-esas.pdf) |
| 14 · `Retry-After` | Ortak hız sınırı diskte yerel aralık ile kurum beklemesini ayırır. 429 beklemesinin son saniyesi otomatik çağrı başlatmaz. Eski zaman damgası kayıtları mevcut son tarihe kadar korunur. |

C# derlemesi sıfır uyarı ve hatayla, birleşik C# testleri, MCP stdio ve kalıcı kamu önbelleği kontrolleri başarıyla tamamlandı. 72 bağımsız HTTPS hedefi ve 162 rota envanterle eşleşti. Windows tek dosyası ve .NET aracı bu bilgisayarda çevrimdışı kurulum, MCP istemcisi ve kaldırma testlerini geçti. Paket derlemesinde NuGet güvenlik danışmanlığı verisi alınamadı (`NU1900`).

Kaynak genişletmede **11/35 (%31,4)**, ilk 14 işte **1/14 (%7,1)** açık. KİK ve EKAP için aynı gün yeni çağrı gönderilmedi. Yayın yapılmadı.

### 30 Kasım 2026 · EKAP tekil künye, Avusturya RIS, LEGI ve CLOUT

| İş | Sonuç ve kalan kapsam |
|---|---|
| EK-02 · Canlı ön ilan | KİK 2010 faaliyet raporu 32, EKAP 2011 faaliyet raporu altı ön ilan bildiriyor. İlan bazında İKN veya yayım günü verilmediği için bu sayılarla arşiv günü seçilmedi. `2026/2217854` Bir Bakışta İhale kaydındaki 18.11.2026 satırı ilk ilan. [KİK 2010](https://dosyalar.kik.gov.tr/genel/IhaleGovTr/faaliyet-raporlari/2010_Faaliyet_Raporu.pdf) · [EKAP 2011](https://www2.ihale.gov.tr/Duyurular2012/E-Ihale_2011_Yili_Faaliyet_Raporu_S21.pdf) |
| EK-03 · EKAP tekil ihale | `ekap-tender-detail` MCP stdio çağrısı ortak bütçe ve açık onayla HTTP 200 verdi. `2026/2217854` için Samsun, hizmet/açık, OKAS 60170000, 12.11.2026 ihale onayı ve 18.11.2026 ilk ilan tarihi doğrulandı. Aynı sorgu önbellekten döndü. İKN ve yayımlanmış iki 64 haneli kimlik birlikte gerekir. EKAP v2 genel araması ayrı kaldı. [KİK tekil ihale kaydı](https://ekap.kik.gov.tr/EKAP/Ortak/BirBakistaIhale.aspx?IdareId=008d91f494e0bfcc1fb51d3b5d10fa966bdf5377caab513510673017ccbbf2a4&IhaleId=5bcc6584048a6fe0d5e7e8f539884f001022df145ed0b0d455ec399eea5f7999) |
| EK-04 · İlan.gov.tr ve e-Satış | İlan.gov.tr’nin normal tekil adresi uygulama kabuğu döndürdü. BİK Portal Yönetmeliği m. 7’de ilan süresi, m. 9–10’da kullanım ve portal telifindeki içeriklerin işlenmesi/yayımı düzenleniyor. Erişim ve kullanım koşulları kesinleşene dek tarayıcı yönlendirmesi sürüyor. [BİK Portal Yönetmeliği](https://bik.gov.tr/wp-content/uploads/2021/10/bik-ilan-portal-yonetmeligi.pdf) · [UYAP e-Satış](https://esatis.uyap.gov.tr/) |
| EK-29 · Avusturya VwGH | `ECLI:AT:VWGH:2025:RA2025200093.L00` ve `ECLI:AT:VWGH:2025:RA2025010207.L01` ortak bütçeli MCP’den canlı döndü. İlki karar, ikincisi içtihat ilkesi künyesi. Dosya no ve karar yılıyla en çok on aday alınır, ECLI ve RIS belge numarası doğrulanır. RIS kaynağı ve CC BY 4.0 atfı döner. [Resmî karar](https://ogd.ris.bka.gv.at/Dokument.wxe?Abfrage=Vwgh&Dokumentnummer=JWT_2025200093_20250630L00) · [Resmî ilke](https://ogd.ris.bka.gv.at/Dokument.wxe?Abfrage=Vwgh&Dokumentnummer=JWR_2025010207_20251007L01) · [Kullanım koşulları](https://data.bka.gv.at/ris/api/v2.6/) |
| EK-30 · Fransa yerel tarihçe | `legi-article-preview` seçili yerel XML’leri açar. L682-1 için 15.01.2015 sürümü iki tarih sınırı ve SHA-256 ile döndü. 16.01.2015 isteği eksik sonraki XML kimliğini, 01.01.2021 isteği arşivdeki boşluğu bildirdi. Madde 61 için 01.01.2023 açık uçlu sürümü geçti. Komut ağ isteği yapmaz ve çıktı dosyası oluşturmaz. [DILA örnekleri](https://echanges.dila.gouv.fr/OPENDATA/DTD_LEGIFRANCE/exemples_donnees_avant_migration_donnees_migrees_Dila_20231012/exemples_donnees_migrees/) · [Madde 61](https://www.legifrance.gouv.fr/loda/article_lc/LEGIARTI000046852194/2023-01-01) |
| EK-31 · CIGSLC | İlk UNCITRAL tablosu 1139 satırını HYB/2190’a bağlıyordu. Ayrı yayımlanan resmî özet dizini ve BM Dijital Kütüphanesi, 1139’un 116 sayılı derlemede olduğunu gösterdi. MCP bu ayrı dizinden canlı 116, Tunus ve m. 14(2) künyesini döndürdü. LGIL’de görünen `0` satırı teyitli CLOUT numarası olarak alınmadı. ILO’nun yayımladığı karşılaştırmalar NORMLEX’e işaret ediyor. Yeni anonim programatik kanal doğrulanmadı. [Resmî özet dizini](https://uncitral.un.org/en/LOCCLOUTABSTRACTS) · [BM Dijital Kütüphanesi](https://digitallibrary.un.org/record/727533/files/A_CN.9_SER.C_ABSTRACTS_116-EN.pdf) · [ILO](https://www.ilo.org/normes) |

Birleşik C# testleri, MCP stdio ve kalıcı kamu önbelleği geçti. Windows tek dosyasında gerçek DILA XML’inin tarih ve SHA-256 testi geçti. Tek dosya ve yerel .NET aracı bu bilgisayarda çevrimdışı kurulum, MCP istemcisi ve kaldırma testlerinden geçti. Paket derlemesinde NuGet güvenlik danışmanlığı verisi alınamadı (`NU1900`).

Kaynak genişletmede **24/35 tamamlandı, 11/35 (%31,4) açık**. İlk 14 işte **1/14 (%7,1)** açık. Yerel paket 14 araç, 101 katalog kaydı, 73 ayrı HTTPS hedefi ve 165 ağ rotası içeriyor. Yayın yapılmadı.

### 30 Kasım 2026 · DTN yayımları, YSK fihristi ve LEGI arşivi

| İş | Sonuç ve kalan kapsam |
|---|---|
| EK-05 · Doğrudan temin | Diyarbakır İl MEM `26DT1643852` duyurusu 28.08.2026, `22DT1219825` sonuç duyurusu 23.11.2022 yayım ve 18.11.2022 karar tarihiyle MCP’den ayrı ayrı canlı döndü. Yayımlanmış iki kayıt seçili. Klasik KİK `?il=17` sayfası HTTP 200 verdi ancak hedef DTN sonucu içermedi. Kurumun yardım kaydına göre tam OKAS listesi yetkili ihtiyaç raporu ekranında dışa aktarılıyor. Açık tam sınıflandırma dosyası doğrulanmadı. [Duyuru](https://diyarbakir.meb.gov.tr/www/dogrudan-temin-duyurusu-il-milli-egitim-mudurlugu-donatim-mal-alimi/icerik/7288/tr) · [Sonuç](https://diyarbakir.meb.gov.tr/www/dogrudan-temin-sonuc-duyurusu-il-milli-egitim-mudurlugu-mudurlugumuz-bunyesindeki-subelerin-ihtiyacinda-kullanilmak-uzere-16-kalem-toner-mal-alimi/icerik/4309) · [EKAP yenilikleri](https://ekap.kik.gov.tr/EKAP/ButunYenilikler.aspx) |
| EK-05 · KSP | Klasik KSP formu HTTP 200 verdi. İKN/yıl ve hiyerarşi filtreleri ekranda, gönderimde CAPTCHA var. Form gönderilmedi. [Resmî KSP formu](https://ekap.kik.gov.tr/EKAP/Ortak/KSP/KSPIhaleArama.aspx) |
| EK-15 · TÜRKPATENT | Marka Bülteni 505, Tasarım Bülteni 497 ve İlanen Tebligat Bülteni 21 için tam sayı, seri, yayım tarihi ve resmî bağlantı canlı eşleşti. Bu üç sorgu bülten arşivi künyesiyle sınırlı, PDF gövdeleri indirilmedi. Arşivin beş serisinden en az bir canlı künye doğrulandı. Ana sicil tarayıcıda. [Resmî arşiv](https://www.turkpatent.gov.tr/tr/bultenler) |
| EK-19 · YSK / Resmî Gazete | `ysk` ve `2026/109 \| 2026-03-03` canlı çağrısı 27.02.2026 karar tarihini, 03.03.2026 yayım gününü, 33185 sayısını ve aynı sayıya ait resmî PDF bağlantısını verdi. Künye ve fihrist özeti doğrulandı. PDF gövdesi ve doğrulamalı genel YSK araması ayrı kapsam. [Fihrist](https://www.resmigazete.gov.tr/eskiler/2026/03/20260303.htm) · [Belge](https://www.resmigazete.gov.tr/eskiler/2026/03/20260303-4.pdf) |
| EK-29 · İsveç ve Finlandiya | İsveç `sweden-case` resmî yayım kimliği `55d7d92c-32df-4968-9df3-a346afe239e5` ile HTTP 200 verdi. Högsta domstolen, B 9212-26, 19.11.2026 ve ayrı resmî tarayıcı bağlantısı doğrulandı. ECLI boş kaldı. Finlex ECLI çözümleyicisi 307 döndürüyor. İncelenen açık API şemasında üst mahkeme türleri doğrulanmadığı için Finlandiya aktif ağ rotası eklenmedi. [İsveç kararı](https://rattspraxis.etjanst.domstol.se/sok/publicering/a36ef543-9e16-442f-970d-1d473d405a27?domstolskod=HDO) · [Finlex örneği](https://www.finlex.fi/ecli?uri=ECLI:FI:KHO:2026:30&locale=fi) |
| EK-30 · DILA günlük arşivi | `legi-article-preview --approve-legi-archive` ile 08.11.2026 tarihli 554.146 baytlık resmî DILA `.tar.gz` arşivi çevrimdışı açıldı. L121-8’in 14.07.2010 geçişinde `LEGIARTI000022494186` eşleşti, bitiş sınırı 22.03.2015, XML SHA-256 `ab4c887062791929a062cc117809e6a29f7e169c55021e143b9d2d2e55cef092`. Bozuk gzip, mükerrer kayıt, bağlantı girdisi ve eksik sürüm test edildi. Tam stok indirilmedi. [Resmî arşiv](https://echanges.dila.gouv.fr/OPENDATA/LEGI/LEGI_20261108-210452.tar.gz) · [Madde sürümü](https://www.legifrance.gouv.fr/codes/article_lc/LEGIARTI000022494186/2010-07-14) |

C# derlemesi, birleşik C# testleri, MCP stdio ve kalıcı kamu önbelleği geçti. Windows tek dosyasında resmî LEGI arşiviyle sürüm ve SHA-256 doğrulandı. Tek dosya ve yerel .NET aracı çevrimdışı kurulum, MCP istemcisi ve kaldırma testlerini geçti. Paket derlemesi `NU1900` uyarısı verdi. Ayrı dizinde kilitli NuGet denetimi uyarısız tamamlandı.

**24/35 tamamlandı, 11/35 (%31,4) açık.** İlk 14 işte **1/14 (%7,1)** açık. Ürün 14 araç, 103 katalog kaydı, 75 ayrı HTTPS hedefi ve 168 ağ rotası içeriyor. Yayın yapılmadı.

### 30 Kasım 2026 · YSK nüshası, Belçika ECLI ve ILO tescilleri

| İş | Sonuç ve kalan kapsam |
|---|---|
| EK-19 · YSK kurum PDF’si | `2026/109 \| belge:58015403` ilk MCP denemesinde HTTP durumuna ulaşamadı. DNS doğrulandıktan sonra tek tekrar HTTP 200 ile geçti. Kapak ve eklerden önceki karar tarihi 27.02.2026 doğrulandı. SHA-256 `47d1f49605d82d03ca49ba9415a4f66a7994060a070da0fadf88582123f42f01`. Karar gövdesi arama çıktısına alınmadı. [Kurum nüshası](https://www.ysk.gov.tr/doc/karar/dosya/58015403/2026-109.pdf) |
| EK-29 · Belçika Anayasa Mahkemesi | `ARR.014` için 7502 dosyası ve 03.02.2022 tarihi, `ARR.001` için 7421, 7422, 7423 dosyaları ve 13.01.2022 tarihi PDF’nin ilk sayfasından canlı geçti. Her sonuca indirilen Fransızca PDF’nin SHA-256 özeti eklendi. Mahkeme 2022 ve sonrası GHCC ECLI kapsamı seçildi. [ARR.014](https://fr.const-court.be/public/f/2022/2022-014f.pdf) · [ARR.001](https://fr.const-court.be/public/f/2022/2022-001f.pdf) |
| EK-31 · ILO BM tescili | C087 için BM 881, 12.07.1993 bildirim/tevdi ve 12.07.1994 hüküm doğurma günü. C182 için BM 37245, 02.08.2001 bildirim/tevdi ve 02.08.2002 hüküm doğurma günü. İkisi aynı hedef bütçesiyle MCP canlı testinde geçti. Güncel statü açık. [C087](https://treaties.un.org/Pages/showDetails.aspx?clang=_en&objid=080000028015a947) · [C182](https://treaties.un.org/Pages/showDetails.aspx?clang=_en&objid=080000028008ccbd) |
| EK-15 · Yerel bülten kapağı | `turkpatent-bulletin-preview` açıkça onaylanan marka veya tasarım PDF’sinde seri, sayı, yayım tarihi ve SHA-256 döndürüyor. İki seri sentetik olarak geçti. 496 sayılı resmî nüsha HTTP 200 ve 177.315.863 bayt bildirdi. Geliştirme probu boyut sınırında durdu, gerçek PDF yerel ayrıştırma kabulü açık. [Resmî PDF](https://webim.turkpatent.gov.tr/file/7e5b94b0-7e8c-4234-9abf-6ee2b1569326) |

C# derlemesi ve birleşik testler, MCP stdio, kalıcı önbellek ve Windows kurulum/kaldırma geçti. Windows tek dosyasında sentetik TÜRKPATENT PDF’sinin tarih, sayı ve SHA-256 özeti eşleşti. Temiz paket derleme dizininde kilitli bağımlılık geri yüklemesi ve paket üretimi NuGet uyarısı vermedi.

**24/35 tamamlandı, 11/35 (%31,4) açık.** İlk 14 işte **1/14 (%7,1)** açık. Yerel MCP 14 araç, 105 katalog kaydı, 76 ayrı HTTPS hedefi ve 170 ağ rotası içeriyor. Yayın yapılmadı.

### 30 Kasım 2026 · Satış arşivi, yerel CPV ve Judilibre, Kongre raporları

| İş | Sonuç ve kalan kapsam |
|---|---|
| EK-02 · Canlı ön ilan | KİK’in resmî raporları 2009’da 20, 2013’te 8, 2014’te 6 ve 2017’de 2 ön ilan bildiriyor. 2017 aylık ilk ihale ilanı toplamına ön ilanlar dahil değil. Tekil İKN ve yayım günü doğrulanamadı. Arşive tahminî istek gönderilmedi. [2009](https://dosyalar.kik.gov.tr/genel/IhaleGovTr/faaliyet-raporlari/2009_Faaliyet_Raporu.pdf) · [2017](https://dosyalar.kik.gov.tr/genel/Raporlar/2017_kamu_al%C4%B1mlar%C4%B1_izleme_raporu_rev3.pdf) |
| EK-04 · İnebolu Adliyesi | `2022 \| 2022/29` MCP çağrısı ortak bütçeyle arşiv HTML’sini HTTP 200 aldı. 08.08.2022 tarihli taşınmaz açık artırma ilanı ve resmî bağlantısı eşleşti. Arşiv yılları 2020–2022, yıllık ilk sayfayla sınırlı. PDF indirilmedi, güncel satış durumu doğrulanmadı. Ulusal İlan.gov.tr ve e-Satış açık. [Kurum arşivi](https://inebolu.adalet.gov.tr/Arsiv/duyuru-2022) |
| EK-05 · AB CPV | `ted-cpv-preview` onaylı yerel resmî TED HTML’sinde `60170000` kodunu 2008 sürümünün İngilizce tanımıyla eşledi. Dosyanın SHA-256 özeti ve AB mevzuat bağlantısı döndü. Komut ağ isteği yapmıyor. Türkiye’nin tam OKAS sözlüğü açık. [TED kod listesi](https://docs.ted.europa.eu/eforms/latest/reference/code-lists/cpv.html) · [AB mevzuatı](https://eur-lex.europa.eu/eli/reg/2008/213/oj) |
| EK-30 · Judilibre yerel JSON | `judilibre-decision-preview` resmî OpenAPI örneğinden 20.12.2018, `17-18.194` ve `ECLI:FR:CCASS:2018:C301117` künyesini çıkardı ve Légifrance’la karşılaştırıldı. Onaylı tek JSON dosyası okunur, tam karar gövdesi döndürülmez ve bir sonraki dışa aktarım partisi çağrılmaz. PISTE ile gerçek API çağrısı yapılmadı. [API tanımı](https://www.data.gouv.fr/dataservices/api-judilibre) · [Resmî karar](https://www.legifrance.gouv.fr/juri/id/JURITEXT000037900264) |
| EK-33 · CRPT | `CRPT-118hrpt888` ve `CRPT-109srpt322` canlı MCP’den geçti. İlk rapor açık birincil teklif atfı `H.R. 5840` ve `BILLSTATUS-118hr5840` verdi. Ayrı doğrulanan Public Law 118-202’nin yasalaşan teklifi `S. 3959`. İkinci raporda birincil teklif alanı boş. Congress.gov yetkili erişimi açık. [Meclis raporu](https://www.govinfo.gov/app/details/CRPT-118hrpt888) · [Senato raporu](https://www.govinfo.gov/app/details/CRPT-109srpt322) · [Yasa geçmişi](https://www.govinfo.gov/content/pkg/PLAW-118publ202/html/PLAW-118publ202.htm) |

Birleşik C# testleri, MCP stdio, kalıcı kamu önbelleği ve Windows kurulum/kaldırma geçti. Windows tek dosyasında TED CPV resmî listesi ve Judilibre’nin resmî şema örneği yerelde doğrulandı. Temiz paket derleme dizini NuGet uyarısı vermedi.

**24/35 tamamlandı, 11/35 (%31,4) açık.** İlk 14 işte **1/14 (%7,1)** açık. Yerel MCP 14 araç, 106 katalog kaydı, 77 ayrı HTTPS hedefi ve 171 ağ rotası içeriyor. Yayın yapılmadı.

### 30 Kasım 2026 · KİK OKAS kanıtı, DILA CASS ve Kongre tutanağı

| İş | Sonuç ve kalan kapsam |
|---|---|
| EK-05 · Karardaki OKAS | KİK 04.10.2017 tarihli `2017/UM.II-2703` kararının resmî nüshasında `2017/413645` ihalesi için kullanılan `31000000` kodu ve karar metnindeki açıklaması doğrulandı. Birden fazla çelişkili eşleşmede alanlar boş kalır. Önbellekten tekrar geçti. KİK kılavuzundaki `454541001` örneği Türkiye’ye özgü dokuz haneli kodlar bulunduğunu gösteriyor. Tam sözlük hâlâ açık. [Resmî karar](https://ekap.kik.gov.tr/EKAP/Vatandas/KurulKararGoster.aspx?KararId=ada813e5f0e86171898d340b59dc847e4ee3799a9f2b046f47d5a6847d6307a3) · [KİK kılavuzu](https://ekapakademi.kik.gov.tr/wp-content/uploads/2020/01/Adim_Adim_Ekap_Elektronik_ihale_idare.pdf) |
| EK-15 · Tarihsel bülten sınırı | Marka 270 ve Tasarım 259 HTTP 200 ile sırasıyla 439.941.552 ve 181.748.211 bayt bildirdi. Tasarım 99 HTTP 200 ile 541.668.064 baytlık RAR olarak sunuldu. Ortak bütçeli denemeler gövde indirmeden boyut veya biçim sınırında durdu. Yerel gerçek PDF kabulü açık. [Marka 270](https://webim.turkpatent.gov.tr/file/5544cede-85aa-4a93-a187-2c6b5686e53e) · [Tasarım 259](https://webim.turkpatent.gov.tr/file/94ed9d7d-8f71-45e7-b394-a8dba410b146) |
| EK-30 · DILA CASS | 24.11.2026 tarihli resmî günlük arşivden önceden çıkarılan `JURITEXT000055128152.xml`, onaylı yerel CLI’den 19.11.2026, `23-21437`, `CHAMBRE_CIVILE_2` ve SHA-256 ile döndü. Légifrance tekil HTML denemesi 403 verdi. Hedefe kayıtlı bekleme 01.12.2026 12.36.21 TSİ’ye kadar sürüyor. [DILA arşivi](https://echanges.dila.gouv.fr/OPENDATA/CASS/CASS_20261124-221545.tar.gz) |
| EK-33 · GovInfo CREC | `CREC-2024-04-23-pt1-PgS2943-8` ortak bütçeli canlı MCP çağrısında 23.04.2024 Senato kaydı ve `170 Cong. Rec. S2943` künyesini verdi. `BILLSTATUS-118hr815` ile seçilen H.R. 815 atfı yapılandırılmış meta veriden eşleşti. SHA-256 günlük MODS paketi üzerinden hesaplandı. Congress.gov yetkili kabulü açık. [Tutanak](https://www.govinfo.gov/app/details/CREC-2024-04-23/CREC-2024-04-23-pt1-PgS2943-8) |

Birleşik C# testleri, MCP stdio, kalıcı önbellek ve Windows kurulum/kaldırma geçti. Güncel GovInfo ayrıştırıcısı alınan resmî MODS’ta yeniden doğrulandı. Windows tek dosyasında gerçek DILA CASS karar kimliği, tarih, dosya numarası ve SHA-256 eşleşti. Temiz paket derlemesi NuGet uyarısı vermedi.

**24/35 tamamlandı, 11/35 (%31,4) açık.** İlk 14 işte **1/14 (%7,1)** açık. Yerel MCP 14 araç, 106 katalog kaydı, 77 HTTPS hedefi ve 171 ağ rotası içeriyor. Yayın yapılmadı.


### 30 Kasım 2026 · Ankara tez künyesi, ulusal ECLI ve yerel arşivler

| İş | Sonuç ve kalan kapsam |
|---|---|
| EK-13 · TİHEK | `tihek-decision-preview` onaylı yerel PDF’nin ilk sayfasından karar no ve toplantı tarihini doğrular, yerel SHA-256 üretir. Yeniden adlandırılmış sentetik PDF ve ret senaryoları geçti. Gerçek PDF ile bayt karşılaştırması ve canlı arama kabulü açık. Kayıtlı bekleme 1 Aralık 2026 00.55.46 TSİ’ye kadar korundu. [Resmî örnek](https://www.tihek.gov.tr/public/images/kararlar/e8sgoe.pdf) |
| EK-19 · Ankara Üniversitesi | Tam Handle `20.500.12575/72813` resmî OAI-PMH GetRecord servisine tek istekle canlı MCP’den geçti. 2020 yüksek lisans künyesi, yayımcının erişim etiketi ve doğrulanmış kayıt özeti döndü. Dış künye yolu, kısıtlı kayıt, bozuk XML ve kimlik uyuşmazlığı reddedildi. YÖK Ulusal Tez Merkezi’nin anonim makine erişimi doğrulanmayı bekliyor. [Üniversite kaydı](https://dspace.ankara.edu.tr/items/53b58e7b-4196-4759-809c-fed1e8d05b48/full) · [YÖK kılavuzu](https://tez.yok.gov.tr/UlusalTezMerkezi/dosyalar/detayliTarama.pdf) |
| EK-29 · İtalya | `ECLI:IT:COST:2024:192` için ilk istek 546.142 baytlık resmî PDF’yi verdi. 14.11.2024 karar, 03.12.2024 kaleme bırakılma tarihi eşleşti. Sonraki MCP isteği HTTP 302 ile tarayıcı doğrulamasına yönlendirildi. Yönlendirme izlenmedi. Katalog bağlantısı eklendi. 1956’dan başlayan CC BY-SA 3.0 açık veri arşivinden kullanıcı onaylı yerel ECLI okuması sıraya alındı. [Resmî PDF](https://www.cortecostituzionale.it/stampa-pdf-pronuncia/2024/192) · [Arşiv](https://dati.cortecostituzionale.it/Scarica_i_dati/Scarica_i_dati) |
| EK-30 · DILA CASS | 24.11.2026 tarihli resmî günlük tar.gz doğrudan seçildi. `JURITEXT000055128152` için 19.11.2026, `23-21437`, `CHAMBRE_CIVILE_2` ve XML SHA-256 eşleşti. Arşiv diske açılmaz. Mükerrer üye, hatalı arşiv yolu ve eksik kimlik sentetik olarak denendi. Tam stok ve yetkili PISTE kabulü açık. [Günlük arşiv](https://echanges.dila.gouv.fr/OPENDATA/CASS/CASS_20261124-221545.tar.gz) · [Veri kümesi](https://www.data.gouv.fr/datasets/cass) |

C# derlemesi ve kabul testleri, MCP stdio ve kalıcı kamu önbelleği geçti. 78 hedef için bağımsız süreçler arası bütçe ve 429 yalıtımı doğrulandı. Windows tek dosyası hem CASS hem eski LEGI arşivini doğruladı. Resmî MCP istemcisi tek dosya ve iki çevrimdışı .NET aracı kurulum/kaldırma yönteminde 14 araştırma aracı ve 108 kaynak gördü. SDK iş yükü uyarısı işlemleri durdurmadı.

**24/35 tamamlandı, 11/35 (%31,4) açık.** İlk 14 işte **1/14 (%7,1)** açık. Paket 108 katalog kaydı, 78 bağımsız HTTPS hedefi ve 172 ağ rotası içeriyor. Yayın yapılmadı.

### 30 Kasım 2026 · Paralel resmî kaynak ve arşiv kabulü

| İş | Sonuç ve kalan kapsam |
|---|---|
| 08, EK-02 · KİK ve EKAP | KİK kurul kararı 13.21.41, EKAP İKN 13.22.32 TSİ’de HTTP 429 verdi. İlk EKAP denemesi beklemede yerelde durdu; ağ denemesi KİK’in bekleme süresi dolduktan sonra yapıldı. KİK 2018 raporunda beş ön ilan var, tarih/İKN satırı bulunmuyor. e-Devlet hizmet dizini aynı EKAP v2 portalına yönlendiriyor. [KİK 2018 raporu](https://dosyalar.kik.gov.tr/genel/IhaleGovTr/faaliyet-raporlari/2018_Faaliyet_Raporu.pdf) · [e-Devlet](https://www.turkiye.gov.tr/kamu-ihale-kurumu?theme=default) |
| EK-04 · İnebolu ve Kocaeli | Eski tarihli iki resmî dosya adı kalıbı eklendi. Dosya no ve yayım tarihi birlikte eşleşmediğinde kayıt alınmaz. MCP `2021/16`, `2021/13` ve taşınır `2020/18` kayıtlarını canlı doğruladı. Kocaeli İl Müdürlüğü dizini HTTP 200 verdi, sayfa numaraları kayan arşiv ve mahkeme dosyası kimliği entegrasyon öncesi ayrıca doğrulanmalı. Ulusal portallar açık. [İnebolu 2021](https://inebolu.adalet.gov.tr/Arsiv/duyuru-2021) · [İnebolu 2020](https://inebolu.adalet.gov.tr/Arsiv/duyuru-2020) · [Kocaeli arşivi](https://kocaeli.csb.gov.tr/duyurular/10) |
| EK-05 · Yerel OKAS | SBÜ’nün 205 sayfalık, 9.590 satırlık arşiv PDF’inde beş kod ve bulunamayan kod geçti. `454541001` fiziksel sayfa 186, `31000000` sayfa 45. Komut arşiv SHA-256’sını doğrular. Güncel EKAP sözlüğü ve görsel doğrulamalı KSP açık. [SBÜ yayımı](https://sgdb.sbu.edu.tr/yardimci-bilgiler/dogrudan-temin-4734-22-d-ve-pazarlik-usulu-4734-21-f-percent10-limit-takibi/) · [KSP](https://ekap.kik.gov.tr/EKAP/Ortak/KSP/KSPIhaleArama.aspx) |
| EK-15 · TÜRKPATENT | `tasarim:259` MCP’de 22.12.2016 yayım künyesini doğruladı. Eski kurum adlı kapak sentetik testte geçti. Gerçek PDF 181.748.211 bayt bildirdi; tek indirme 90 saniyede tamamlanmadı. Arşiv künye kabulü geçti, gerçek kapak açık. [Kurum arşivi](https://www.turkpatent.gov.tr/tr/bultenler) · [259 sayılı PDF](https://webim.turkpatent.gov.tr/file/94ed9d7d-8f71-45e7-b394-a8dba410b146) |
| EK-19 · Açık tez kaynakları | TÜBİTAK ULAKBİM Harman, Marmara tez koleksiyonu ve Hacettepe kurumsal arşivi kaynak adayı olarak envantere alındı. Harman’ın belgelenen DNET koşulları kurum katılımına yönelik. Anonim tüketici API’si ve üniversite tekil kayıtlarının kimlik/lisans kabulü açık. [Harman koşulları](https://veri.ulakbim.gov.tr/hizmet/12) · [Marmara tez dizini](https://dspace.marmara.edu.tr/collections/9a532632-a8cd-4d89-b0ca-48681821a5a0) · [Hacettepe](https://avesis.hacettepe.edu.tr/institutionalopenarchive) |
| EK-29 · Finlandiya | `ecli-fi` iki ayrı resmî Finlex sayfasında KKO ve KHO 2024:65 ECLI’lerini canlı doğruladı. `finlex-privacy-decision` ayrı açık API’de 2025/2443, TSV/61/2021 ve 15.01.2025 tarihini verdi. İlk gzip yanıtı doğrulanamadığında aynı MCP oturumundaki Dışişleri çağrıları tamamlandı. Yeni okuyucu sıkıştırılmış ve açılmış akışı ayrı ayrı 1 MiB ile sınırlar. SHA-256 açılmış XML’den hesaplanır. [KKO](https://www.finlex.fi/fi/oikeuskaytanto/korkein-oikeus/ennakkopaatokset/2024/65) · [KHO](https://www.finlex.fi/fi/oikeuskaytanto/korkein-hallinto-oikeus/ennakkopaatokset/2024/65) · [Açık API kılavuzu](https://www.finlex.fi/en/open-data/integration-quick-guide) |
| EK-29 · İtalya | Üç resmî XML ZIP dönemi yerel komutla doğrulandı. 1956:1, 1980:1, 1981:1, 2000:1, 2024:1 ve 2024:192 örnekleri geçti. 2026:13 kaydında yayımcının çelişkili iki tarihi korundu ve işaretlendi. 1982:69 kaydı 1982 dosyasında bulunmadığı için künye uydurulmadı. Arşivler diske açılmaz. AB genel çözücü ve İtalya canlı PDF kapsamı açık. [Mahkemenin açık arşivleri](https://dati.cortecostituzionale.it/Scarica_i_dati/Scarica_i_dati) |
| EK-31 · Dışişleri | `mfa-treaties` anonim Lozan aramasında ilk 10 künyeyi, `88` sorgusunda Lozan Sulh Muahedenamesi, 340 sayılı uygun bulma kanunu, 23.08.1923 Resmî Gazete künyesi ve dört yayımcı ekinin varlığını MCP’de doğruladı. Tevdi açıklamasından yürürlüğe giriş tarihi çıkarılmaz. [Arama ekranı](https://ua.mfa.gov.tr/) · [Lozan kaydı](https://ua.mfa.gov.tr/detay.aspx?88) |
| EK-31 · ILO | ÇSGB’nin 52 yürürlükte / 59 onaylı liste açıklaması ve C087/C182 satırları canlı geçti. BM sicilinde daha önce doğrulanan iki kayda ek olarak C029, C098, C100, C105, C111, C138, C155 ve C187 Türkiye tescilleri canlı doğrulandı. Tescil ve hüküm doğurma tarihleri ayrı. Doğrudan NORMLEX beklemesi korundu. [ÇSGB listesi](https://www.csgb.gov.tr/diabgm/en/foreign-relations/uluslararasi-kuruluslar/) · [BM C155](https://treaties.un.org/Pages/showDetails.aspx?clang=_en&objid=08000002800dbe0a) |
| EK-33 · GovInfo | `GPO-CONAN-2022` ana cildi ve `GPO-CONAN-2026-SUPP` eki aynı resmî MODS rotasından canlı geçti. Yayımlanma tarihleri, `S. Doc. 117-12` ve `S. Doc. 119-7` atıfları ve XML SHA-256 doğrulandı. PDF gövdesi çekilmedi. Congress.gov anahtarlı kabulü açık. [2022 cildi](https://www.govinfo.gov/app/details/GPO-CONAN-2022) · [2026 eki](https://www.govinfo.gov/app/details/GPO-CONAN-2026-SUPP) |

Birleşik C# derlemesi sıfır uyarı ve hatayla, kabul paketi, MCP stdio, kalıcı kamu önbelleği, sentetik özel kasa ve alıntı onayı, model kapalı yerel arama ile DOCX/PDF rapor ve DOCX/PDF/UDF taslak testleri geçti. Windows tek dosya ve iki ayrı çevrimdışı .NET aracı kurulum/kaldırma akışında MCP istemcisi 14 araştırma aracı ve 112 katalog kaydı gördü. Bağımlılık denetimli paket ve SHA-256 karşılaştırması geçti. SDK iş yükü uyarısı kurulum ve kaldırmayı durdurmadı. Windows sandbox’ı sentetik dizin bağlantısı oluşturmayı engellediği için kasa testi ayrı yerel çalıştırmada doğrulandı.

**24/35 tamamlandı, 11/35 (%31,4) açık.** İlk 14 işte **1/14 (%7,1)** açık. Paket **112 katalog kaydı, 82 bağımsız HTTPS hedefi ve 179 istek şablonu** içeriyor. Resmî adres envanterinde aktif ve araştırma adayları dahil **419 adres** var. Yayın yapılmadı.

### 30 Kasım 2026 · Kocaeli satış, Hacettepe tez ve antlaşma künyeleri

| İş | Sonuç ve kalan kapsam |
|---|---|
| EK-04 · Kocaeli | `kocaeli-sale-archive` ile Kocaeli 1. Sulh Hukuk Mahkemesi `2025/26` ve Körfez Sulh Hukuk Mahkemesi `2026/31` canlı MCP’de doğrulandı. Tam mahkeme, dosya no ve ISO yayım günü aynı kartta arandı. Güncel dizin ve 10. sayfa iki ayrı bütçeli HTTP 200 döndürdü. Sonuç, kurumun yayımladığı PDF bağlantısını içerir. PDF gövdesi ve ulusal e-Satış kabulü açık. [Kocaeli dizini](https://kocaeli.csb.gov.tr/duyurular) · [Arşiv sayfası](https://kocaeli.csb.gov.tr/duyurular/10) |
| EK-19 · Hacettepe | `hacettepe-thesis` ile `11655/24961`, 2021 yüksek lisans ve açık erişim etiketi canlı geçti. Ankara `20.500.12575/72813` ortak okuyucuyla aynı kayıt SHA-256’sını verdi. Kısıtlı, silinmiş ve yanlış kimlik testleri geçti. YÖK’ün doğrudan makine erişimi açık. [Hacettepe kaydı](https://openaccess.hacettepe.edu.tr/items/176f959d-3280-4ecc-b97e-6a01bae0c979) |
| EK-31 · Finlex Antlaşma Serisi | `finlex-treaty` 68/2024 ve 69/2024 yayımlarını canlı doğruladı. İlki için belge imza/yayım tarihi 04.07/08.07.2024, ikincisi için 05.07/30.08.2024. Aynı seri Finlandiya uygulama belgelerini de içerir. Uluslararası yürürlük çıkarılmaz. Ortak XML okuyucusunda mevcut 2025/2443 veri koruma künyesi aynı SHA-256 ile yeniden geçti. [68/2024](https://www.finlex.fi/fi/valtiosopimukset/sopimussarja/2024/68) · [69/2024](https://www.finlex.fi/fi/valtiosopimukset/sopimussarja/2024/69) |
| EK-33 · GovInfo Senato belgeleri | `CDOC-119tdoc2` ve `CDOC-118tdoc1` mevcut ortak MODS rotasından canlı geçti. Yayımlanan Senato atıfları ve MODS SHA-256 korundu. Sunulma, onay ve yürürlük ayrı aşamalar. Congress.gov’un yetkili erişimi açık. [119-2](https://www.govinfo.gov/app/details/CDOC-119tdoc2) · [118-1](https://www.govinfo.gov/app/details/CDOC-118tdoc1) |

KİK/EKAP v2 önceki iki HTTP 429 sonucuyla açık kaldı. İKN ve tarih içeren yayımlanmış ön ilan daha dar resmî aramada bulunamadı. TİHEK ve NORMLEX kayıtlı beklemeleri korundu.

C# derlemesi sıfır uyarı ve hatayla tamamlandı. Birleşik testler, 84 hedefin süreçler arası hız sınırı ve 429 yalıtımı, MCP stdio ve kalıcı önbellek geçti. Windows tek dosya ve iki çevrimdışı .NET kurulum/kaldırma akışında resmî istemci 14 araştırma aracı ve 115 katalog kaydı gördü. Yerel .NET SDK iş yükü uyarısı işlemleri durdurmadı.

**24/35 tamamlandı, 11/35 (%31,4) açık.** İlk 14 işte **1/14 (%7,1)** açık. Paket 115 katalog kaydı, 84 bağımsız HTTPS hedefi ve 183 istek şablonu içeriyor. Resmî envanter 429 adres içeriyor. Paketler yerel olarak üretildi.

### 30 Kasım 2026 · Ulusal e-Satış ve YÖK erişim kabulü

| Kabul | Durum | Canlı kanıt ve sınır |
|---|---|---|
| EK-19 · Ulusal Tez Merkezi doğrudan anonim künye | **Geçti** | `yok-thesis` tam `258146` numarasıyla tek kayıt döndürdü. `başlık: Türk hukukunda karşılaştırmalı reklamlar` iki künye döndürdü; iki yöntem 258146 için aynı künye SHA-256’sını verdi. Yıl 2010, Galatasaray Üniversitesi, yüksek lisans ve Türkçe alanları eşleşti. Başlık ilk sayfadaki en çok 10 doğrulanmış eşleşmeyle sınırlı. Yazar, danışman, özet, PDF ve izin durumu çıktıya alınmaz. [Ulusal Tez Merkezi](https://tez.yok.gov.tr/UlusalTezMerkezi/) · [Yasal uyarı](https://tez.yok.gov.tr/UlusalTezMerkezi/dosyalar/yasalUyari.pdf) |
| EK-19 · YÖK yönlendirme ve kaynak yalıtımı | **Geçti** | Sabit form sırası HTTP 200 → 302 → 200. Yalnız aynı HTTPS alanındaki sabit sonuç adresi kabul edilir. Geçici çerez başlangıç, form ve sonuç aşamalarına bağlıdır. Farklı alan adı, ek parametre, dışarıdan verilmiş çerez, aynı adımı tekrar oynatma ve uygulama kabuğu reddedilir. `99999999` sorgusunun canlı sonucu `no-results`. Sentetik form 429’unda sonuç isteği çıkmadı, `Retry-After` yeniden açılan bütçede YÖK’e uygulandı ve Mevzuat bütçesi kullanılabildi. Canlı YÖK günlüğü yalnız zaman, alan adı, yöntem, durum ve sonucu taşıdı. Künye kalıcı kamu önbelleğinde `metadata` türüyle ve aynı SHA-256 ile yeniden okundu. Ayrıntılı tarama kılavuzu HTTP 200 döndürdü. [YÖK kılavuzu](https://tez.yok.gov.tr/UlusalTezMerkezi/dosyalar/detayliTarama.pdf) |
| EK-04 · Ulusal UYAP e-Satış anonim makine araması ve tekil ilan | **Açık** | Portal giriş ekranı ve e-Devlet hizmeti kimlik doğrulaması gösterdi. Doğrudan portalda hesap kullanılmadı. BİK alternatifi ve yerel PDF, ulusal UYAP çağrısı kapsamını kapatmaz. [UYAP giriş seçenekleri](https://esatis.uyap.gov.tr/up/giris.jsp) · [e-Devlet](https://www.turkiye.gov.tr/uyap-portali-satis-bilgi-sistemi) |
| EK-04 · BİK UYAP ilan kategorisi ve tekil tarayıcı açılışı | **Geçti** | Açık tarayıcıda ulusal UYAP kategorisi ile Vezirköprü Sulh Hukuk Mahkemesinin 2026/19 dosyasına ait 2308358 numaralı tekil ilan görüldü. Doğrudan bütçeli HTTP 200 yanıtları yalnız 7.966 baytlık uygulama kabuğu verdi. MCP, BİK kategorisini resmî tarayıcı alternatifi olarak gösterir. [BİK UYAP kategorisi](https://www.ilan.gov.tr/ilan/tum-ilanlar?as=UYAP) · [Tekil ilan](https://www.ilan.gov.tr/ilan/2308358/uyap-e-satis-satilik-tasinmazlar-vezirkopru-sulh-hukuk-mah-satis-memurlugu-2026-19-satis-dosyasi) |
| EK-04 · Kullanıcının seçtiği yerel Örnek 53 PDF’si | **Geçti** | Sakarya 2025/130 ve Hatay 4. Sulh Hukuk 2025/1 örneklerinde merci, dosya no, iki artırma aralığı ve SHA-256 eşleşti. Metin katmanından kimliği doğrulanamayan Kocaeli 2025/26 örneği desteklenmedi. Komut ağsızdır. [Sakarya PDF](https://webdosya.csb.gov.tr/v2/sakarya/2026/02/EK-3-1-20260209121316.pdf) · [Hatay PDF](https://hatay.bel.tr/Uploads/Docs/551ba9b9-171a-44c9-9cb9-e8ffb3e30578kep-1-satis-lani-02-02-2026-10-15-04-770.pdf) |
| Çapraz kabul · Toplu arama | **Geçti** | `public_search_batch`, e-Satış için `manual-source` ve BİK bağlantısını ayrı satırda verirken onaylı YÖK kaydını aynı oturumda korudu. Onaysız diğer kaynak kendi onay durumunu döndürür. Tarayıcı satırı ağ isteği üretmez, arama önizlemesinde aynen kalır. |

Yukarıdaki **altı kabulün beşi geçti**. Ulusal doğrudan makine erişiminde bu turun **iki hedefinden biri tamamlandı**, biri açık (**%50 kalan**). 35 ana maddede EK-04 ve EK-19 kısmi. EK-04’te ulusal anonim makine çağrısı, EK-19’da ayrı genel YSK kabulü ve YÖK’ün geniş filtre/tam metin kapsamı açık. KİK/EKAP bu turda yeniden denenmedi.

Windows tek dosya, yerel .NET manifesti ve ayrı `.NET --tool-path` kurulum/kaldırma denemeleri geçti. Resmî SDK istemcisi üç pakette de 14 araştırma aracını, 115 katalog kaydını ve ulusal kaynaklara ait iki ayrı erişim durumunu doğruladı. İki paketin SHA-256 değerleri eşleşti. Kapalı ağdaki SDK iş yükü uyarısı kurulum ve kaldırma sonucunu etkilemedi. C# derlemesi sıfır uyarı ve hatayla tamamlandı. MCP stdio, kalıcı önbellek, kaynak başına bütçe, sentetik özel kasa, yerel indeks, alıntı onayı ve DOCX/PDF/UDF regresyonları geçti. Windows sandbox’ında dizin bağlantısı oluşturulamayan özel kasa denemesi bu bilgisayarda ayrı süreçte geçti.

**Genel durum** 24/35 tamamlandı, 11/35 (**%31,4**) açık. İlk 14 işte 1/14 (**%7,1**) açık. Ana oran bir EK maddesinin bütün kabulü kapandığında değişir. Bu turda açık olan EK-04 ve EK-19 altında yeni kabuller geçti. Paket **115 kaynak kaydı**, **85 bağımsız HTTPS hedefi** ve **186 istek şablonu** içeriyor. Çalışma zamanı dışındaki adaylarla birlikte **440 resmî adres** kayıtlı. Sürüm ve GitHub yayını bekliyor.

İstanbul Anadolu Başsavcılığı’nın Mezat Takip Sistemi, UYAP’la ilişkili salon ekranı entegrasyonunu açıklıyor. Tanıtımda anonim arama arayüzü yayımlanmamış. BİK’in yayımladığı portal yönetmeliği nüshası kullanım koşulları ve telif iznini düzenliyor. BİK için doğrulanan tarayıcı bağlantısı kullanılıyor. YÖK hizmet standardında kapalı tezlerin TÜBESS kütüphane usulü açık tez erişiminden ayrı. YÖK künye entegrasyonu tam metin izni varsaymıyor. [MTS tanıtımı](https://istanbulanadolu.adalet.gov.tr/mezat-takip-sistemi-mts) · [BİK yönetmelik nüshası](https://bik.gov.tr/wp-content/uploads/2021/10/bik-ilan-portal-yonetmeligi.pdf) · [YÖK hizmet standardı](https://www.yok.gov.tr/Sayfalar/Kurumsal/hizmet_standartlari/hizmet_standartlari/dokumantasyon_hizmet_1.pdf)

### 30 Kasım 2026 · GitHub adayının kaynak kabulleri

| İş | Bu turdaki kanıt |
|---|---|
| EK-19 · YÖK | Ayrıntılı kamu formu HTTP 200, form gönderimi 302, sabit sonuç sayfası 200. Başlık, 2010, Yüksek Lisans ve Türkçe birlikte ayarlandığında tek doğrulanmış `258146` kaydı geldi ve önceki künye SHA-256’sı korundu. Ters yıl aralığı ve yinelenen filtre yerelde reddedildi. Yayımcı filtreden farklı yıl ya da tür/dil döndürürse çıktı doğrulanmış sayılmaz. Tam metin açık. [Resmî form](https://tez.yok.gov.tr/UlusalTezMerkezi/tarama.jsp) |
| EK-19 · YSK | `yayım: 2023-03-12` ana Resmî Gazete sayısı 32130’da beş bağımsız karar verdi. 2023/92–96 künyeleri ve 2023/92 için 11 Mart karar tarihi ayrıştırıldı. Genel portal, mükerrer nüshalar ve eklerdeki başlıklar açık. [Resmî fihrist](https://www.resmigazete.gov.tr/eskiler/2023/03/20230312.htm) |
| EK-13 · TİHEK | Dizin ve doğrudan 2025/124 PDF denemesi aynı kayıtlı kaynak beklemesini döndürdü. Yeni HTTP isteği oluşmadı. Bekleme bitişi 1 Aralık 00.55.46 TSİ. Her iki sorgu canlı kabul betiğinde. [Yayımcı PDF’i](https://www.tihek.gov.tr/public/images/kararlar/e8sgoe.pdf) |
| EK-15 · TÜRKPATENT | Tasarım 496 PDF’i HTTP 200 ve 177.315.863 bayt bildirdi. İndirme 165 saniyede tamamlanmadı. Marka 187, 405.733.665 bayt RAR; Marka 505, 509.851.902 bayt PDF. Gerçek kapak kabulü açık. Üç sicil ailesinde resmî tarayıcı yönlendirmesi ağsız geçti. [Bülten arşivi](https://www.turkpatent.gov.tr/tr/bultenler) |
| EK-30 · DILA | Günlük arşivlerden CASS karar ve LEGI tarihli madde kanıtı tekrar geçti. Tam stok aktarımları tamamlanmadı. Gerçek eksik arşivlerin ikisi de reddedildi. Légifrance ve Judilibre canlı API kabulleri için PISTE erişimi gerekiyor. [CASS arşivi](https://echanges.dila.gouv.fr/OPENDATA/CASS/) · [LEGI arşivi](https://echanges.dila.gouv.fr/OPENDATA/LEGI/) · [PISTE koşulları](https://www.data.gouv.fr/dataservices/legifrance) |

**Genel durum** 24/35 tamamlandı, 11/35 (**%31,4**) açık. Bu turda EK-19 altında iki canlı alt kabul geçti. Kaynak kapsamı 115 katalog kaydı, 85 HTTPS hedefi, 187 istek şablonu ve 441 resmî adrese ulaştı.

0.1.0 sürüm adayı ayrı dizinden kilitli bağımlılıklarla sıfır uyarı ve hatayla derlendi. Birleşik C# ve stdio kontrolleri geçti. Windows tek dosya, yerel .NET manifesti ve `--tool-path` için kurulum, resmî SDK istemcisi ve kaldırma doğrulandı. Üç kurulumda da onaysız oturum yerel indeks ve katalog sonucunu verirken kamu ağ günlüğü veya istek bütçesi oluşturmadı. Yerel .NET iş yükü uyarısı üç denemeyi durdurmadı.

Dağıtım ZIP’indeki EXE ve NuGet dosyası yerel paket SHA-256 değerleriyle eşleşti. Windows Defender bu iki dosyada tehdit bildirmedi. Resmî NuGet güvenlik sorgusunda doğrudan veya dolaylı bağımlılık bulgusu listelenmedi. Çevrimiçi çok motorlu tarama ve GitHub yayını sonraki aşamada. [Dağıtım ve tarama planı](resmi-erisim-ve-yayin-plani.md#github-ve-mcp-dizinleri)

### 30 Kasım 2026 · Kapanış turu ve açık kabul engelleri

**Ana kaynak işleri** 25/35 tamamlandı (**%71,4**), 10/35 açık (**%28,6**). Önceki durum %31,4 açıktı. **Mimari işler** MİM-01, MİM-03 ve MİM-04 kapandı. MİM-05 ile birlikte 4/5 tamamlandı. **Dayanıklılık** DAY-02 kapandı.

**EK-02 tamamlandı.** Resmî e-Devlet kronolojisinde 2023/22977 İKN’sinin ön ilan günü 11.01.2023, ihale ilanı 31.01.2023, iptal ilanı 03.03.2023. Aynı kaynak bütçesiyle resmî `BULTEN_11012023_DANISMANLIK.pdf` nüshası canlı MCP’de doğrulandı. İlan fiziksel sayfa 4, fihrist fiziksel sayfa 2, tür `on-ilan`. SHA-256 `b9cee68d80b79f8ab4014afb89a22539695c5b9a81b72b4d2c047ef967ecf1b1`. [Resmî kronoloji](https://www.turkiye.gov.tr/kik-ihale-sorgula?asama=detay&kayitNo=2023%2F22977)

| Açık iş | Geçen kabul | Kapanış engeli |
|---|---|---|
| EK-03 | Canlı MCP `edevlet: 2023/22977` ile üç ayrı ilan tarihini tek anonim GET’ten döndürdü. Aynı oturumda tekrar önbellekten geldi. [e-Devlet formu](https://www.turkiye.gov.tr/kik-ihale-sorgula) | EKAP v2 genel araması 14.37.14 TSİ’de 429 verdi. e-Devlet’te İKN boş bırakılan iki dar danışmanlık tarih sorgusu resmî formun sonuç aşamasına ulaştı ve kayıt döndürmedi. Genel makine araması ve KİK karar formu uçtan uca açık. |
| EK-04 | UYAP ana ekranı HTTP 200 verdi. BİK tarayıcı bağlantısı ve yerel Örnek 53 okuyucusu mevcut. [UYAP portal duyurusu](https://www.uyap.gov.tr/fiziki-ihaleden-elektronik-ihaleye-e-satis-portal) | Bu turdaki anonim UYAP yanıtı giriş sayfası ve sıfır doğrulanabilir kayıt bağlantısı verdi. e-Devlet hizmeti kimlik doğrulaması istedi. [e-Devlet işlemi](https://www.turkiye.gov.tr/uyap-portali-satis-bilgi-sistemi) |
| EK-05 | Hatay Mustafa Kemal Üniversitesi’nin yayımladığı gerçek EKAP PDF çıktısında `26DT1080824`, OKAS `30232100` ve 17.06.2026 10.00 teklif son zamanı yerel araçla doğrulandı. Bozuk iki OCR örneği reddedildi. [Resmî PDF](https://files.mku.edu.tr/uploads/website/files/19c8eb3161d94d18ad353e5dedddbdbd.pdf) | Anonim genel DTN/KSP ve güncel tam OKAS sözlüğü açık. KİK kılavuzu OKAS ağacını ve kurumun ekran akışını gösteriyor. [KİK kılavuzu](https://dosyalar.kik.gov.tr/genel/IhaleGovTr/Link/dogrudan-temin-duyuru-ekranina-iliskin-kilavuz.pdf) |
| EK-13 | KDK ve TBB güncel kabulü tamam. TİHEK’in gerçek yayımlanmış PDF kimliği ve yerel okuyucu kaydedildi. [Resmî PDF](https://www.tihek.gov.tr/public/images/kararlar/e8sgoe.pdf) | `www.tihek.gov.tr` bütçesinde 1 Aralık 00.55.46 TSİ’ye kadar inceleme beklemesi var. Dizin ve PDF için yeni istek çıkmadı. |
| EK-15 | 177.315.863 baytlık resmî Tasarım 496 PDF’si doğrulandı. Birinci sayfadaki sayı ve tarih, üçüncü sayfadaki kurum/seri içindekiler kanıtıyla eşleşti. Yanlış sayı ve seri reddedildi. [496 PDF](https://webim.turkpatent.gov.tr/file/7e5b94b0-7e8c-4234-9abf-6ee2b1569326) | TÜRKPATENT genel sicil araması doğrulamalı tarayıcıda. Marka 505 HTTP 200 ile 509.851.902 bayt bildirdi. Gövde 10 dakikalık tek denemede tamamlanmadı. [Marka 505 PDF](https://webim.turkpatent.gov.tr/file/cc8c69d4-b698-47a5-b79b-f7dfa7268e71) · [Sicil](https://www.turkpatent.gov.tr/research) |
| EK-19 | Yayımlayıcının açık erişim iznini gösterdiği YÖK `258146` tezi, onaylı yerel PDF’ye kaydedildi. 140 sayfa, 754.200 bayt. Tekrar yazma reddedildi. [YÖK yasal uyarı](https://tez.yok.gov.tr/UlusalTezMerkezi/dosyalar/yasalUyari.pdf) | YSK’nin genel arama ekranında otomatik işlemleri önleyen resim doğrulaması görüldü. Tam kayıt, Resmî Gazete ve resmî tarayıcı yönlendirmesi mevcut. [YSK genel form](https://www.ysk.gov.tr/tr/karar/liste) |
| EK-29 | İtalya’da iki tam COST ECLI mahkeme açık verisinden canlı çözüldü. İki ayrı Resmî Gazete kaydı ve 49 sayılı gazetenin PDF’si karar künyesini doğruladı. [Mahkeme açık verisi](https://dati.cortecostituzionale.it/sparql/snorql/) · [Gazete kaydı](https://www.gazzettaufficiale.it/eli/id/2024/12/04/T-240192/s1) | AB genel çözücüsü 403 verdi. İnceleme beklemesi 1 Aralık yaklaşık 14.38 TSİ. İsveç’in canlı HFD/HDO künyeleri doğrulandı. İncelenen kayıtların yayımlanmış ECLI alanları boştu. |
| EK-30 | Fransa günlük CASS kararı ve günlük LEGI tarihsel madde akışı doğrulandı. [CASS](https://echanges.dila.gouv.fr/OPENDATA/CASS/) · [LEGI](https://echanges.dila.gouv.fr/OPENDATA/LEGI/) | Tekil CASS ve LEGI tam stok istekleri 200 ile sırasıyla 263.702.285 ve 1.260.809.118 bayt bildirdi. Sırasıyla 10 ve 14 dakikalık sürelerde aktarım tamamlanmadı. Hesap ve erişim belirteci gerektiren canlı PISTE kabulü de açık. [PISTE koşulları](https://www.data.gouv.fr/dataservices/legifrance) |
| EK-31 | UNCITRAL `LGIL:211/2011` ile A Coruña mahkemesi ve 04.07.2011 karar künyesi canlı döndü. Bağlı 13 sayfalık resmî PDF ayrıca doğrulandı. Yayımcı yer tutucusu `0` CLOUT numarası sayılmadı. [Resmî dizin](https://uncitral.un.org/en/clout-abstracts-lgil) | NORMLEX beklemesi 1 Aralık yaklaşık 11.04 TSİ. WIPO Lex koşulları otomatik sorgulamayı sınırlandırıyor. [WIPO Lex koşulları](https://www.wipo.int/en/web/wipolex/terms-of-use) |
| EK-33 | Mevcut GovInfo kamu akışları ayrı kalıyor. [GovInfo](https://www.govinfo.gov/bulkdata) | Congress.gov API anahtar gerektiriyor. Kaynak beklemesi 1 Aralık 11.03.40 TSİ. Kurumun belgelediği alternatif adres aynı API olduğundan bütçe başka adresten denenmedi. [Kongre Kütüphanesi API açıklaması](https://www.loc.gov/apis/additional-apis/congress-dot-gov-api/) |

MİM-02 için proje geneli kontrolü modül bazında mimari inceleme tablosunda izlenir. DAY-04 için resmî MCP SDK ve MCP Inspector dışında markaya özgü masaüstü istemci matrisi tamamlanmadı. DAY-05 için kaynak bazlı kapsam karşılaştırması açık kaynak kabullerini izlemeye devam ediyor.

Güncellenen yerel adayda 115 katalog kaydı, 88 ayrı HTTPS hedefi, 193 istek şablonu ve envanterde 447 resmî adres var. Kilitli C# derlemesi sıfır uyarı ve hatayla, birleşik kabul paketi, 20 sözleşmeli stdio, kalıcı önbellek ve sürümler arası özel kasa testleri geçti. Arşivden açılan kaynak kodu ayrıca derlendi. Tek dosya ve iki ayrı Windows .NET aracı kurulumunda resmî SDK 14 kamu aracını ve 115 kaynak kaydını doğruladı. Defender iki son yerel dağıtım dosyası için tehdit bildirmedi. Dağıtım ZIP’i içindeki dosyaların SHA-256 değerleri yerel dosyalarla eşleşti. Çevrimiçi tarama ve yayın aşaması açık.

### 30 Kasım 2026 · Anonim erişim kapsamı ve canlı kabul

Önceki turdan kalan on iş gözden geçirildi. EK-19 ve EK-29 desteklenen resmî yolların kabulüyle tamamlandı. EK-04 ve EK-33, kalan yolları insan veya hesap doğrulamasına bağlı olduğu için aktif kapsamdan çıkarıldı. Yayımlayıcı kısıtına takılan alt yolların gerekçesi [kapsam kaydında](#aktif-iş-listesinden-çıkarılan-erişim-yolları) yer alıyor.

| İş | Bu turdaki sonuç | Aktif kalan kabul |
|---|---|---|
| EK-03 | `kik-decisions` için `edevlet: 2026/UM.IV-2866` tam karar sayısı, 18.11.2026 ve kamu idaresini anonim form üzerinden canlı MCP’de döndürdü. İkinci çağrı önbellekten geldi. e-Devlet’te 2017/UM.II-2703 da resmî formda doğrulandı. Yayımlayıcının belirsiz boş gövdesi `source-changed` döndürür. [Karar formu](https://www.turkiye.gov.tr/kik-kurul-karar-sorgula) | EKAP v2’de `2026/2217854` tam İKN araması 15.28.40 TSİ’de HTTP 429 ile durdu. `Retry-After` 15.29.11 TSİ olarak kaynak bütçesine yazıldı. Genel ihale kapsamı ve e-Devlet’te İKN’siz güvenilir sonuç açık. |
| EK-04 | **Aktif listeden çıktı.** Ulusal e-Satış kimlik doğrulaması istiyor. BİK ilanı anonim tarayıcıda okunuyor. Sitede izinli makine erişimi doğrulanamadı. Yerel Örnek 53 ve il/adliye arşivleri kullanılabiliyor. [UYAP](https://esatis.uyap.gov.tr/up/giris.jsp) · [BİK yönetmeliği](https://bik.gov.tr/wp-content/uploads/2021/10/bik-ilan-portal-yonetmeligi.pdf) | — |
| EK-05 | Pilot doğrudan temin ve resmî kılavuz bağlantısı MCP tarayıcı yönlendirmesine eklendi. Klasik kamu ekranı anonim tarayıcıda tam DTN filtresiyle HTTP 200 ve `26DT2409919` Kocasinan Belediyesi duyurusunu gösterdi. [Klasik ekran](https://ekap.kik.gov.tr/EKAP/YeniIhaleArama.aspx?dt=true&qs=1) · [KİK’in kamu ekranı duyurusu](https://ekap.kik.gov.tr/EKAP/DuyuruDetay.aspx?duyuruID=ca5f3cc3181c9ac5d104be3aa7ca4898832ef1b1071f7b0d065fbd507dbe7b11) | Klasik ekran için kişisel alanları almadan, tam DTN ve kurumsal künye ile sınırlı makine yolunun kullanım koşulu ve MCP kabulü. CAPTCHA’lı pilot/KSP ve kurum hesabı isteyen tam güncel OKAS kapsam dışında. |
| EK-13 | Dizin ve yayımlanmış PDF MCP’de kaynak beklemesini döndürdü, TİHEK’e yeni istek çıkmadı. Ardından aynı oturumda YSK fihristi beş karar döndürdü. [TİHEK dizini](https://www.tihek.gov.tr/kategori/pages/kararlar) | 1 Aralık 00.55.46 TSİ sonrasında dizin ve 2025/124 PDF’sinin canlı kabulü. |
| EK-15 | Marka 271 HTTP 200 ve 581.058.012 baytlık PDF bildirdi. 512 MiB yerel sınırını aşıyor. Marka 223 PDF yerine RAR, Marka 270 JSON döndürdü. Marka 504 HTTP 200 ile 385.398.121 baytlık PDF bildirdi. Yayımlayıcı bu PDF için bayt aralığı döndürmedi ve tam aktarım sekiz dakikada tamamlanmadı. [Marka 271](https://webim.turkpatent.gov.tr/file/c142d6dc-df78-4a00-b98a-0ea4c66e8859) · [Marka 504](https://webim.turkpatent.gov.tr/file/99ce040a-be3f-4757-a3ca-912627b6210b) | Gerçek marka PDF’sinde tam dosya, kapak ve tarih doğrulaması. CAPTCHA’lı sicil kapsam dışında. |
| EK-19 | **Tamamlandı.** İkinci mükerrer sayıda `2023/90`, 10.03.2023, sayı 32128 ve resmî PDF bağlantısı canlı geçti. `2023/224` için 24.03.2023 fihristinde karar ve ekinin birlikte yayımlandığı başlık doğrulandı. Künye ile dosya bağlantısı döner. [Mükerrer fihrist](https://resmigazete.gov.tr/fihrist?mukerrer=2&tarih=2023-03-10) · [2023/224 ve eki](https://www.resmigazete.gov.tr/eskiler/2023/03/20230324-12.pdf) | — |
| EK-29 | **Tamamlandı.** `ECLI:EU:C:2020:559`, CELLAR’da C-311/18, CELEX 62018CJ0311 ve 16.07.2020 ile canlı eşleşti. İsveç’in iki üst mahkemesinin son 30’ar resmî yayımında isteğe bağlı ECLI alanı boştu. UUID yolu canlı doğrulanmış durumda. [CELLAR](https://op.europa.eu/en/web/cellar/cellar-data/metadata/knowledge-graph) · [İsveç OpenAPI](https://rattspraxis.etjanst.domstol.se/openapi/puh-openapi.yaml) | — |
| EK-30 | CASS tam stok 263.702.285 bayt olarak aynı güçlü ETag ile tamamlandı. Arşiv SHA-256 özeti `313d5d9e69a35f55d02eca7b521c4c8d2be0e194cb5121a492702bbad6409262`. Yerel araç arşivden `JURITEXT000019603590`, 10.10.2008, `CHAMBRE_MIXTE`, dosya `04-16174` ve XML SHA-256 özeti döndürdü. [CASS tam stok](https://echanges.dila.gouv.fr/OPENDATA/CASS/Freemium_cass_global_20261108-140000.tar.gz) · [Karar künyesi](https://www.legifrance.gouv.fr/juri/id/JURITEXT000019603590) | LEGI tam stok önceki tekil aktarmada zaman aşımına uğradı. Bir baytlık yeni aralık denemesi HTTP 206 ve 1.260.809.118 bayt toplam boyut verdi. Tam LEGI dosyası ve tarihsel madde okuyucusu kabulü açık. PISTE kapsam dışında. [LEGI tam stok](https://echanges.dila.gouv.fr/OPENDATA/LEGI/Freemium_legi_global_20261108-140000.tar.gz) |
| EK-31 | ÇSGB C087, BM C087 tescili ve UNCITRAL LGIL 211/2011 canlı geçti. Dışişleri kaynağı bu tur iki denemede bağlantı kuramadı. Aynı MCP oturumunda izleyen üç kaynak sonuç verdi. WIPO Lex ve NORMLEX resmî tarayıcı yolları kılavuza eklendi. [BM C087](https://treaties.un.org/Pages/showDetails.aspx?clang=_en&objid=080000028015a947) · [UNCITRAL LGIL](https://uncitral.un.org/en/clout-abstracts-lgil) | NORMLEX için 1 Aralık 11.04 TSİ’ye kadar kayıtlı bekleme ve açık makine yolunun doğrulanması. WIPO Lex otomasyon kapsamı dışında. |
| EK-33 | **Aktif listeden çıktı.** Anahtar isteyen Congress.gov bağlantısı MCP’de tarayıcı yönlendirmesi verir. GovInfo H.R. 815, aynı resmî XML’den mevcut son işlem, Public Law 118-50 ve son beş tarihli işlemi canlı döndürdü. Yeni ağ isteği gerekmedi. [H.R. 815 resmî XML](https://www.govinfo.gov/bulkdata/BILLSTATUS/118/hr/BILLSTATUS-118hr815.xml) · [Kongre API açıklaması](https://www.loc.gov/apis/additional-apis/congress-dot-gov-api/) | — |

Kilitli C# derlemesi sıfır uyarı ve hatayla tamamlandı. Birleşik C# koşusu, 20 MCP sözleşmesi ve kalıcı kamu önbelleği regresyonu geçti. 88 bağımsız HTTPS hedefi için süreçler arası bütçe ve kaynak başına 429 yalıtımı doğrulandı. Katalogda 115 kaynak, çalışma zamanında 196 istek şablonu, envanterde 454 resmî adres var.

Windows x64 tek dosya, çevrimdışı yerel .NET manifesti ve ayrı `--tool-path` kurulumu bu bilgisayarda resmî MCP SDK ile başlatıldı, çağrıldı ve kaldırıldı. Onaysız oturum yerel işlem sırasında kamu ağı günlüğü veya istek bütçesi oluşturmadı. Yerel SDK iş yükü uyarısı kurulum ve kaldırma sonucunu etkilemedi. Yerel Windows Defender son EXE ve NuGet dosyasında tehdit bildirmedi. Çevrimiçi tarama ve GitHub yayını sonraki aşama.

### 30 Kasım 2026 · Son altı açık işin yeniden kabulü

**29/33 (%87,9) tamamlandı. 4/33 (%12,1) açık.** Önceki 27/33’e EK-15 ve EK-30 kapanışları eklendi.

| İş | Bu turdaki kabul ve kalan engel |
|---|---|
| EK-03 · EKAP | Önceki EKAP v2 tam İKN çağrısı HTTP 429 verdi. `edevlet: 2023/22977` bu tur üç ilan türünü canlı döndürdü. İkinci çağrı önbellekten geldi. e-Devlet’in genel şartları yeniden kullanım için yazılı izin koşulu yayımlıyor. İKN’siz geniş tarama ve EKAP v2 için çalışır makine araması doğrulanmadı. İzmir BŞB’nin açık lisanslı sonuç JSON’u canlı 200 verdi. Şehir kapsamlı yol İKN filtresi sunmuyor. Bir kayıt istenirken iki kayıt döndü. [e-Devlet yasal bildirimi](https://www.turkiye.gov.tr/bilgilendirme?konu=yasalBildirim) · [EKAP ihale araması](https://ekapv2.kik.gov.tr/ekap/search) · [İzmir API tanımı](https://acikveri.bizizmir.com/tr/dataset/sonuclanan-ihale-bilgileri/resource/d395bd86-70af-4b23-8278-e6547324ecea) |
| EK-05 · Doğrudan temin | Klasik kamu sayfasının tek bütçeli GET isteği HTTP 200 ve 27.467 baytlık uygulama kabuğu döndürdü. Önceki anonim tarayıcı kabulünde tam DTN görünüyordu. Yayımlanmış izinli makine veri akışı bulunmadı. Yerel CLI’nin yeni sonuç okuyucusu resmî Çınar İlçe MEM PDF’sinden tam `24DT1269314`, fiziksel sayfa 1, 27.09.2024 10.30 alım zamanı ve SHA-256 `c70785f5049277d9fd7790941e60bfc94d9d6b25217409c4ccd9d704bc9e00bd` verdi. Hatay MKÜ ilk duyuru örneği ve iki bozuk metin katmanının reddi tekrar geçti. [Klasik kamu ekranı](https://ekap.kik.gov.tr/EKAP/YeniIhaleArama.aspx?dt=true&qs=1) · [Çınar İlçe MEM PDF’si](https://cinar.meb.gov.tr/meb_iys_dosyalar/2024_10/02214509_dosyadetaygosterservlet.pdf) · [KİK kılavuzu](https://dosyalar.kik.gov.tr/genel/IhaleGovTr/Link/dogrudan-temin-duyuru-ekranina-iliskin-kilavuz.pdf) |
| EK-13 · TİHEK | 1 Aralık 00.55.46 TSİ’ye kadar kaynak beklemesi var. Bu tur ağ günlüğünde TİHEK arama veya PDF isteği yok. TBMM, Resmî Gazete ve diğer araştırılan resmî yayınlarda 2025/124’e ait ayrı tam nüsha bulunmadı. e-Devlet EBYS doğrulama ve kimlikli başvuru sunuyor. Dizin ve tam karar canlı kabulü açık. [TİHEK karar dizini](https://www.tihek.gov.tr/kategori/pages/kararlar) · [e-Devlet hizmet listesi](https://www.turkiye.gov.tr/turkiye-insan-haklari-ve-esitlik-kurumu-baskanligi) |
| EK-15 · TÜRKPATENT | **Tamamlandı.** Resmî dizinde Marka 502 ve 12.10.2026 yayım günü eşleşti. Gerçek 379.474.328 baytlık PDF bütçeli tek aktarımla alındı. Okuyucu kapaktaki sayı/tarih, içindekilerdeki marka başlıkları ve fiziksel 7. sayfanın kurum/seri/sayı/tarih altbilgisini bağladı. SHA-256 `6fab72ee4db58711f60b3e45e4db8d9efe7df1e0466776e54d4f081733aecdcc`. Yanlış sayı, tarih ve seri reddedildi. Tasarım 496 gerçek PDF’si tekrar geçti. 346, 347 ve 364 adayları 512 MiB yerel sınırının üstünde. [502 sayılı PDF](https://webim.turkpatent.gov.tr/file/99232d75-d524-46dd-8bd3-ab337b5fd318) |
| EK-30 · DILA | **Tamamlandı.** Yayımlayıcının HTTPS aralıkları ve anonim FTPS geçişi 64 KiB örtüşme kontrolleriyle 1.260.809.118 baytlık tam arşivi oluşturdu. SHA-256 `90c9dc4a0a362943eef055881f00a727ac5d5f08fb9b4ec472e9da6da572bda2`. Bağımsız okuma 18.798.950.400 açılmış bayt ve 5.881.106 TAR üyesi ölçtü. Yalnız LEGI tam stok sınırları 24 GiB ve 8 milyon üyeye çıkarıldı. Code civil m. 1 (01.11.2026) ve `LEGIARTI000022494186` (14.07.2010–22.03.2015, bitiş hariç) bu tam arşivden okundu. Gzip CRC-32 ve açılmış boyut denetimi kesik günlük LEGI kopyasını reddetti. Gerçek günlük LEGI ve tam CASS tekrar geçti. [Tam LEGI arşivi](https://echanges.dila.gouv.fr/OPENDATA/LEGI/Freemium_legi_global_20261108-140000.tar.gz) · [Yayımlayıcının erişim açıklaması](https://www.data.gouv.fr/datasets/legi-codes-lois-et-reglements-consolides) · [Gzip biçim tanımı](https://www.rfc-editor.org/rfc/rfc1952) |
| EK-31 · NORMLEX | C058 ve C059 için dört canlı BM çağrısında Türkiye’nin tarihsel onay ve fesih künyeleri, ayrı işlem tarihleri ve ülke bakımından yürürlük tarihleri geldi. İki fesih bildirimi 30.10.1998, ülke bakımından hüküm günü 30.10.1999. Cilt 2065 bağımsız yayın kanıtı. NORMLEX’in 1 Aralık 11.04.34 TSİ’ye kadarki beklemesinde ağ isteği oluşmadı. Güncel ülke statüsü ve denetim kayıtları açık. [C058](https://treaties.un.org/Pages/showDetails.aspx?clang=_en&objid=0800000280161f39) · [C059](https://treaties.un.org/Pages/showDetails.aspx?clang=_en&objid=080000028015c9a1) · [BM Cilt 2065](https://treaties.un.org/doc/Publication/UNTS/Volume%202065/v2065.pdf) |

Tam LEGI arşivindeki tarih sınırı da geçti. Aynı `LEGIARTI000022494186` başlangıç kimliği 22.03.2015 sınır gününde `LEGIARTI000027572257` ardıl sürümünü seçti ve 01.01.2017 hariç bitiş sınırını verdi. Ardıl XML SHA-256 özeti `6e4aa467d643fa8956c922bc7086286178834e2e2461b971be97385232c746a3`. [Tam arşiv](https://echanges.dila.gouv.fr/OPENDATA/LEGI/Freemium_legi_global_20261108-140000.tar.gz)

Kilitli C# derlemesi sıfır uyarı ve hatayla tamamlandı. Birleşik C# paketi, 20 MCP sözleşmesi, kalıcı önbellek ve 88 hedefin ayrı istek bütçesi kontrollü senaryolarda geçti. Windows tek dosya ve çevrimdışı yerel .NET aracı iki kurulum yönteminde MCP SDK ile çalıştı ve kaldırıldı. Yerel SDK iş yükü uyarısı kurulumu durdurmadı. Tek dosyada 502 sayılı bülten sonucu ayrıca doğrulandı. Defender son iki yerel dağıtım dosyasında tehdit bildirmedi. 115 kaynak, 196 çalışma zamanı istek şablonu ve 462 envanter adresi var. Çevrimiçi tarama ve GitHub yayını sonraki aşama.

### 30 Kasım 2026 · Kalan dört işin yeniden kabulü

**29/33 (%87,9) tamamlandı. 4/33 (%12,1) açık.** Yerel belge ve dayanıklılık alt kabulleri ilerledi. Dört ana işin aşağıdaki canlı kapsamları açık.

| Açık iş | Bu turda doğrulanan | Kalan engel |
|---|---|---|
| EK-03 · EKAP | `2026/2217854` için tek POST, 16.37.00 TSİ’de yeniden HTTP 429 verdi. Kaynak bütçesi `Retry-After` değerini 16.37.31 TSİ olarak kaydetti. Ayrı resmî bülten arşivindeki 11.01.2023 danışmanlık dosyası, aynı önceki SHA-256 ile alındı. Onaylı yerel indekste `ön ilan` sorgusu İKN girmeden eşleşti ve arama ağ isteği çıkarmadı. [KİK filtreli arama duyurusu](https://ekap.kik.gov.tr/EKAP/DuyuruDetay.aspx?duyuruID=114c9f7fac0906ffe6f3ae24fd6e7a721ec5fa8da00be3af96ef99e140574b58&slayt=1) · [Bülten arşivi](https://ekap.kik.gov.tr/ekap/ilan/bultenindirme.aspx) | KİK’in duyurduğu ülke çapındaki filtreli arama yine EKAP v2’ye yönleniyor. Seçili yerel bülten arşivi belge kapsamıyla sınırlı. İKN’siz ulusal makine araması için ayrı ve izinli veri akışı doğrulanmadı. |
| EK-05 · Doğrudan temin | Resmî okul sitesinin ikinci sonuç PDF biçimi `24DT1182897`, 10.09.2024 10.30, fiziksel sayfa 1 ve SHA-256 ile yerel okuyucudan geçti. PDF’nin bazı sabit etiketlerindeki font kaynaklı karakter boşlukları tanındı. Tam DTN ve tarih rakamları aynen doğrulanıyor. Çıktıdaki altı alan kişisel ad ve bedel içermiyor. Önceki sonuç ve ilk duyuru örnekleri geçti. [Resmî sonuç PDF’si](https://cinarzubeydehanim.meb.k12.tr/meb_iys_dosyalar/21/04/734124/dosyalar/2024_09/20112921_ekapelektronikkamualimlariplatformu.pdf) | KİK kılavuzu CSV, Excel, TXT ve XML dışa aktarımını kurum rolüne ve kendi idaresi kapsamına bağlıyor. Anonim, izinli ve yalnız kurumsal künye döndüren ulusal tam DTN araması doğrulanmadı. [KİK aktarım kılavuzu](https://ekap.kik.gov.tr/EKAP/YardimEkran/pdf/Kilavuz_IhaleBilgiGoruntuleme.pdf) |
| EK-13 · TİHEK | Yerel ve ağdan PDF okuyucuları artık kapaktaki çelişkili karar sayılarını, tarihleri ve yalnız gövdede geçen kurum adını reddediyor. Sentetik dizin yanıtı ve ona bağlı PDF doğrulandı. Bir doğrulama sayfası sonraki PDF çağrısını engelledi. Kaynak beklemesinde hem dizin hem PDF için ağ isteği çıkmadı. [Uygulama yönetmeliği](https://resmigazete.gov.tr/eskiler/2017/11/20171124-2.htm) | 1 Aralık 00.55.46 TSİ kaynak beklemesi korunuyor. TBMM, Avrupa Konseyi ve AYM’de 2025/124 kararının ayrı, eşleşen resmî nüshası bulunmadı. Doğrudan dizin ve karar PDF’si canlı kabul bekliyor. [TİHEK dizini](https://www.tihek.gov.tr/kategori/pages/kararlar) · [Avrupa Konseyi ECRI raporu](https://rm.coe.int/sixth-report-on-turkiye/1680b65698) |
| EK-31 · NORMLEX | CC BY 4.0 ILO 2026 CEACR raporu açıkça onaylanan yerel PDF’den doğrulandı. C087, C098, C100, C111, C135 ve C151 Türkiye gözlemleri basılı ve fiziksel sayfalarıyla eşleşti. Yayımlanan İngilizce düzeltme Tanzanya C087 gözlemine ait. NORMLEX yönlendirmesi resmî raporu ve yerel okuyucuyu gösteriyor. [Yıllık ILO raporu](https://www.ilo.org/resource/conference-paper/ilc/ilc114/application-international-labour-standards-2026) · [Düzeltme](https://www.ilo.org/sites/default/files/2026-03/Report%20III(A)Corrigendum-ILC114-2026-En.pdf) | 1 Aralık 11.04.34 TSİ kaynak beklemesi korunuyor. ILO, yıllık raporda doğrudan talepleri yayımlamadığını belgeliyor. Güncel ülke statüsü ve doğrudan talepler için eşdeğer bağımsız makine kanalı doğrulanmadı. [CEACR çalışma biçimi](https://www.ilo.org/international-labour-standards/applying-and-promoting-international-labour-standards-overview-ilo/ilo-standards-supervisory-system-regular-supervision/committee-experts-application-conventions-and-recommendations-ceacr) |

Son kaynak incelemesinde klasik ihale araması yalnız yenilenen EKAP v2’ye bağlantı verdi. KİK’in ulusal izleme raporları toplu istatistik yayımlıyor. 2025 tam yıl raporunun Tablo 1.5 toplamına göre 1.701.034 doğrudan teminin 177.778’i (%10,45) EKAP’ta duyuruldu. Tebliğin ilk yayımındaki m. 4, 5 ve 6, Kuruma sonuç bildirimi, DTN kaydı ve kamu duyurusunu ayrı işlemler olarak düzenliyor. Gelecekteki kamu DTN aramasının kabul kapsamı yayımlanan duyurularla sınırlı. [Klasik ihale sayfası](https://ekap.kik.gov.tr/EKAP/Ortak/ihaleArama/index.html) · [2025 KİK izleme raporu](https://dosyalar.kik.gov.tr/genel/Raporlar/2025-Y%C4%B1l%C4%B1-12-Ayl%C4%B1k-Kamu-Al%C4%B1mlar%C4%B1-%C4%B0zleme-Rapor.pdf) · [Tebliğin ilk yayımı](https://www.resmigazete.gov.tr/eskiler/2023/07/20230711-10.htm)

ILO kılavuzu Türkiye dâhil ülkelere yöneltilen doğrudan taleplerin NORMLEX’te yayımlandığını belirtiyor. ÇSGB’nin 2024 raporu taleplerin tercüme ve kurumsal dağıtım sürecini, o yıl rapor gönderilen dört sözleşmenin numarasını açıklıyor. Ayrı bir kamu talep dizini için bağlantı yayımlamıyor. [ILO kılavuzu, basılı s. 37](https://guide-supervision.ilo.org/wp-content/uploads/2021/11/The_ILO_supervisory_system_en.pdf) · [ÇSGB raporu, basılı s. 249](https://www.csgb.gov.tr/Media/022lg0wm/d%C4%B1%C5%9F-ili%C5%9Fkiler-2024-y%C4%B1l%C4%B1-raporu.pdf)

Tam hak kurulu araması, dizinde tarih aralığı dışında kalan kaydı belgeyi indirmeden elemekte ve yalnız PDF’den öğrenilen karar tarihine de filtreyi uygulamaktadır. TBB dizin tarihi ve TİHEK PDF tarihi için iki ayrı çevrimdışı regresyon geçti. Paketli MCP’de kayıtlı TİHEK beklemesi kopyası ve ILO rapor yönlendirmesi aynı oturumda ayrı durumlar döndürdü. TİHEK destek taslağı karar sayısını içermedi. Ardından gerçek yerel ihale bülteni araması aynı oturumda sonuç verdi ve ağ günlüğü oluşmadı.

Kilitli C# derlemesi sıfır uyarı ve hatayla geçti. C# kabul paketi, 20 MCP sözleşmesi, kalıcı kamu önbelleği ve onaylı yerel indeks geçti. Bu Windows bilgisayarda tek dosya, çevrimdışı yerel bildirim ve araç yolu ile .NET kurulumu, MCP SDK çağrısı ve kaldırma geçti. SDK oturumunda CEACR bağlantısı ve yerel okuyucu yönlendirmesi doğrulandı. Onaysız oturumda ağ günlüğü oluşmadı. Yerel SDK iş yükü uyarısı kurulumu durdurmadı. Defender iki yerel pakette tehdit bildirmedi. Envanter 476 adres, katalog 115 kaynak, çalışma zamanı 88 ayrı HTTPS hedefi ve 196 istek şablonu içeriyor. Çevrimiçi tarama ve yayın ayrı aşamada.

### 7 Aralık 2026 · Canlı kabul ve GitHub issue notları

Canlı deneme sonunda EK-13 tamamlandı. Önceki 33 maddelik kapsamda 30 tamamlanmış iş ve üç kaynak engeli vardı. Ardından üç engel issue takibine taşındı ve aktif kabul 30/30 oldu.

| İş | Son canlı sonuç |
|---|---|
| EK-13 | `public_search` ile `2025/124` ve `pdf:2025/124 \| e8sgoe.pdf` iki ayrı yoldan geçti. Dizin POST ve iki PDF GET isteği HTTP 200 döndürdü. Her iki yanıtta 12.03.2025 ve aynı SHA-256 `e656524367d1dfdb1c0dde5df7815b96f9c5d3cd33f008f93c9bf9d825c1ccb0` doğrulandı. [Resmî PDF](https://www.tihek.gov.tr/public/images/kararlar/e8sgoe.pdf) |
| EK-03 | EKAP v2’de `2026/1621650` için tek POST HTTP 429 döndürdü. `Retry-After` 7 Aralık 11.53.26 TSİ olarak kaydedildi. Ayrı klasik Bir Bakışta İhale yolu, bağlantı kimlikleri bilinen `2026/2217854` kaydını canlı doğruladı. [Ulusal arama](https://ekapv2.kik.gov.tr/ekap/search) · [Klasik tekil kayıt](https://ekap.kik.gov.tr/EKAP/Ortak/BirBakistaIhale.aspx) |
| EK-05 | Klasik ekran HTTP 200 ile 27.467 baytlık uygulama kabuğu döndürdü. Dönen HTML’de tanınabilir DTN alanı veya sonuç satırı yoktu. Diyarbakır MEM’in `26DT1643852` ilk duyurusu ile `22DT1219825` sonuç duyurusu MCP’de canlı doğrulandı. [Klasik ekran](https://ekap.kik.gov.tr/EKAP/YeniIhaleArama.aspx?dt=true&qs=1) · [Yerel resmî yayımcı örneği](https://diyarbakir.meb.gov.tr/www/dogrudan-temin-duyurusu-il-milli-egitim-mudurlugu-donatim-mal-alimi/icerik/7288/tr) |
| EK-31 | NORMLEX Türkiye onay sayfasındaki tek GET HTTP 403 verdi. Deneme durdu ve kaynak bütçesi 8 Aralık 11.54.42 TSİ’ye kadar inceleme beklemesine alındı. Uygulamadaki tarayıcı yönlendirmesine ülke onay ve denetim dizinleri eklendi. [Türkiye onay dizini](https://normlex.ilo.org/dyn/nrmlx_en/f?p=NORMLEXPUB%3A11200%3A0%3A%3ANO%3A%3AP11200_INSTRUMENT_SORT%2CP11200_COUNTRY_ID%3A2%2C102893) · [Türkiye denetim dizini](https://normlex.ilo.org/dyn/nrmlx_en/f?p=NORMLEXPUB%3A13201%3A0%3A%3ANO%3A%3AP13201_COUNTRY_ID%3A102893) |

Kilitli derleme, 71 C# kabul senaryosu ve 20 stdio sözleşmesi geçti. Windows tek dosyası ve çevrimdışı .NET aracı iki kurulum yöntemiyle MCP SDK, NORMLEX bağlantıları ve kaldırma kabulünü geçti. Adres envanteri 478 bağlantı içeriyor. Çalışma zamanı 196 istek şablonu kullanıyor.

### 7 Aralık 2026 · Yeni resmî yayınlar

| İş | Kaynak | Kabul |
|---|---|---|
| EK-40 | Arabuluculuk | 2026 resmî tarife PDF’i ve 33119 sayısı canlı geçti. |
| EK-41 | Bilirkişilik | 2026 tarife PDF’i, 1 Ocak 2026 pozitif ve 31 Aralık 2025 boş örneği geçti. |
| EK-42 | Uzlaştırmacı | 2026 resmî tarife PDF’i canlı geçti. |
| EK-43 | Tüketici Hakem Heyeti | 2026 Bakanlık duyurusu, 33116 sayısı ve sıkı eşik karşılaştırması canlı geçti. |
| EK-44 | TKGM | 15 Eylül 2026 tarihli 2017/2 ve 2025/8 duyurusu canlı geçti. |
| EK-45 | Adli Tıp Kurumu | Kamu kılavuz dizininde seçili yaralama yayını canlı geçti. |
| EK-46 | EUR-Lex ulusal aktarımı | Tamamlandı, tarayıcı ve onaylı yerel PDF kapsamı. Doğrudan rota HTTP 202 ile doğrulanabilir belge döndürmedi. CELEX’e özel güvenli yönlendirme ağsız doğrulandı. Canlı otomasyon ayrı issue. |
| EK-47 | Kanada federal mevzuatı | A-1 kodlu güncel İngilizce kanun XML’i canlı geçti. |
| EK-48 | ABD eCFR | Başlık 1, kısım 1 tarihli XML sorguları canlı geçti. |

#### GitHub için yerel issue taslakları

Dört canlı erişim konusu yayın kapsamından ayrı takip edilir. İlk üç konu için başka projelerin bildirdikleri çalışma biçimleri ve resmî RSS adayının sonucu araştırma kaydında yer alır. [GitHub karşılaştırması](github-ve-ek-resmi-kaynaklar.md#7-aralık-2026--üç-erişim-engelinin-github-karşılaştırması)

| Önerilen başlık | Tekrar üretme ve kapatma ölçütü |
|---|---|
| EK-03 · EKAP v2 ulusal ilan araması HTTP 429 | `public_search` ile `source=ekap-tenders` ve kamu örneği `2026/1621650` için tek onaylı çağrı yap. Bekleme bittikten sonra yayıncının desteklediği yoldan İKN’siz, sınırlı ulusal aramada tarih ve ilan türü filtrelerini doğrula. Sonuç kartındaki İKN ve ilk ilan gününü bağımsız resmî kayıtla eşleştir. |
| EK-05 · Yayımlanan doğrudan temin kayıtları için izinli tam DTN araması | Klasik kamu ekranı otomatik istemciye uygulama kabuğu döndürüyor. KİK’in izinli kamu erişimi belgelendiğinde bir ilk duyuru ve bir sonuç için tam DTN, yayımlayan idare, tür ve tarih eşleşmesini doğrula. Künye çıktısını kişisel ad, kimlik ve bedel alanlarından arındır. Kurum rolü isteyen toplu aktarım ile doğrulama ekranları kapsam dışında. |
| EK-31 · NORMLEX güncel ülke statüsü ve denetim kayıtlarına erişim | Türkiye onay dizininin anonim isteği HTTP 403 veriyor. Yayımlayıcının izin verdiği yolla C087 için güncel onay ve yürürlük statüsünü, CEACR dizininden bir gözlem ve bir doğrudan talebin türünü, yılını ve resmî adresini doğrula. Yıllık PDF yalnız gözlem kanıtı verir. |
| EK-46 · EUR-Lex ulusal aktarım tedbirlerine belgelenmiş otomatik erişim | `32019L1937` için NIM sayfası HTTP 202 ile doğrulanabilir belge döndürmedi. Bir CELLAR ilişki sorgusu boş, ikincisi zaman aşımına uğradı. Yayımcının belgelenmiş yolu üzerinden bir direktif için üye ülke ve ulusal tedbir künyelerini doğrula, boş sonuç ve kaynak beklemesini dene. Mevcut MCP, CELEX’e özel tarayıcı bağlantısı ve seçili yerel PDF arama yolu sunar. [EUR-Lex veri kullanımı](https://eur-lex.europa.eu/content/help/data-reuse/reuse-contents-eurlex-details.html?locale=en) |
