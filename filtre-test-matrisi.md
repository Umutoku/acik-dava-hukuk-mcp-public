# Filtre testleri ve yeni resmî kaynak adayları

7 Aralık 2026. Bağımsız C# MCP yerel stdio üzerinden çalışır. Diğer projelerin yayımladığı özellikler ve iş akışları karşılaştırma girdisidir. Uygulama ve testler bu projeye aittir. Katalogda 119 kaynak bulunuyor. Bunların arasında tarayıcı bağlantısı veya yalnız belge kimliğiyle erişim sunan girdiler var. [Kaynak matrisi](resmi-kaynak-matrisi.md) · [Çalışma zamanı rotaları](resmi-adres-envanteri.md#mcp-çalışma-zamanı-ağ-rotaları)

## `public_search.filters` kabul matrisi

Sözleşmede **26 filtre alanı** var. 26 alanın her biri en az bir canlı test senaryosunda geçiyor. Bu tabloda canlı test dosyasındaki senaryolar, önceki kabul kayıtları ve bu tur yeniden koşturulan örnekler ayrıştırıldı. Alanın betikte geçmesi, bütün değerlerinin veya bütün kaynaklarda aynı davranışın canlı doğrulandığını göstermez. `query` içindeki belge kimliği ve seri seçicileri, `page`, yerel arama filtreleri ve ayrı araçların parametreleri 26 alana dahil değildir.

| Alanlar | Test edilen kaynak ve davranış | Kanıt ve sınır |
|---|---|---|
| `court`, `esasNo`, `kararNo`, `from`, `to` | Yargıtay portalında 6. Hukuk Dairesi, E. 2014/10412 ve K. 2015/7871, 2015 tarih aralığı. Danıştay ve Emsal’de tam E./K. ve gün. AYM normda karar sayısı. RTÜK’te tek güne eşit aralık. | Önceki canlı künye ve okuma kabulü. Yargıtay’da daire filtresi dönen sayfaya uygulanır. Alanların gönderildiği yer kaynak bazında değişir. TİHEK/TBB tarih sınırları ayrıca sentetik testte. [Canlı okuma](hukuk-mcp/test-live-read.mjs) · [Yargı kabulü](kabul-ve-is-listesi.md) |
| `kind`, `language` | Bedesten kapsamlarında `decision` ve `TUR`, Mevzuat’ta `statute` ve `TUR`. | Canlı örneklerde doğru tür ve Türkçe kayıt. İstemci bu alanları sayfa eşleştirmesinde kullanır. Başka diller için genel Türkçe içtihat araması anlamına gelmez. [Canlı sorgular](hukuk-mcp/test-live.mjs) · [İstemci filtreleri](hukuk-mcp/PublicSearch.cs) |
| `effectiveOn` | Mevzuat sürüm aramasında HMK 127/1 için 27 ve 28 Temmuz 2020 sınırı. HMK 346/2 ve seçili diğer maddelerde tarihli sürüm. | Önceki canlı ve yerel katalog kontrolleri. Kapsam madde ve sürüm kataloğuyla sınırlı. [Tarih senaryoları](hukuk-mcp/test-live-legislation.mjs) |
| `searchIn`, `legislationType` | Mevzuat’ta başlık ve içerik. Kanun, yönetmelik, tebliğ ve tüzük. CBK, KHK ve mülga kanun için seçili ayrı örnekler. | Önceki canlı örnekler ve yanlış tür/alan için çevrimdışı ret. Her alt kategori ile alan birleşimi için ayrı canlı kanıt yok. [Mevzuat canlı arama](hukuk-mcp/test-live.mjs) · [Kapsam örnekleri](hukuk-mcp/test-live-legislation.mjs) |
| `issueNumber`, `supplement` | Resmî Gazete 33419 ana sayı, 33413 birinci mükerrer, YSK 32128 ikinci mükerrer. TCMB ödeme mevzuatı 33124. | Önceki canlı örnekler. Bütün tarihler ve mükerrer sayılar için sonuç garantisi yok. [Resmî Gazete ve TCMB](hukuk-mcp/test-live-legislation.mjs) · [YSK](hukuk-mcp/test-live-publications.mjs) |
| `period`, `rationaleText` | TBMM 28. dönem, 143 sıra sayılı komisyon raporu ve tarih aralıklı tutanak. 2/2239 teklif PDF’sinde “eğitim sistemimizin” gerekçe metni. | Önceki TBMM kabulü. Gerekçe bu tur yeniden geçti ve fiziksel sayfa 12 döndü. [TBMM senaryoları](hukuk-mcp/test-live-legislation.mjs) |
| `lawNumber`, `articleFrom`, `articleTo`, `paragraph`, `clause`, `documentText` | UYAP Mevzuat’ta 6098 sayılı Kanun 49–50 aralığı, 49/2, numara vermeden içerik ve HMK 119/1-a. GİB’de seçili kanun, özelge ve sirküler dayanağı için `lawNumber`. | Önceki canlı ve sentetik belge doğrulaması. Bu turdaki tekrarlar aşağıda. [Canlı mevzuat](hukuk-mcp/test-live-legislation.mjs) · [Yerel UYAP testleri](hukuk-mcp/tests/UyapStatuteChecks.cs) |
| `procurementType`, `ikn` | Kamu İhale Bülteni’nde hizmet, danışmanlık ve mal örnekleri. 2023/22977 için danışmanlık bülteninde İKN ve ön ilan. | Önceki resmî bülten doğrulaması. EKAP v2 ulusal araması farklı akıştır ve issue kapsamındadır. [İhale bülteni senaryoları](hukuk-mcp/test-live-legislation.mjs) |
| `bulletinText`, `bulletinSeries` | SPK, Reklam Kurulu ve Sigorta Tahkim bültenlerinde seçili metin. Sigorta Tahkim Hakem Karar Dergisi’nde seri ve karar numarası. | Önceki canlı kabul. SPK sayfa 2 için bu turdaki tekrar aşağıda. [Canlı bülten senaryoları](hukuk-mcp/test-live-legislation.mjs) |
| `auditCategory`, `auditYear` | Sayıştay 2024 genel bütçeli idare ve belediye denetim raporları. Adalet Bakanlığı ve Etimesgut Belediyesi. | Önceki canlı rapor kimliği, yıl ve görüş/bulgu fiziksel sayfa kontrolü. Her kategori/yıl birleşimi canlı koşulmadı. [Sayıştay senaryoları](hukuk-mcp/test-live-legislation.mjs) |

### 7 Aralık canlı tekrarları

Beş senaryo kaynak başına hız sınırıyla geçti. Aynı onayla tekrarlanan çağrılar önbellekten döndü.

| Test kimliği | Sonuç |
|---|---|
| `rationale` | TBMM 2/2239 gerekçe eşleşmesi, fiziksel PDF sayfası 12. |
| `ek06-uyap-range` | 6098 sayılı Kanun, yalnız 49 ve 50. maddeler. |
| `ek06-uyap-content` | Madde numarası girilmeden 6098 sayılı Kanun m. 49 metniyle eşleşti. |
| `ek06-uyap-clause` | 6100 sayılı Kanun m. 119/1-a, yalnız istenen bent. |
| `spk-index-page` | Dizin sayfası 2 üzerinden SPK 2026/55, 31 Ağustos 2026. Belge içi ifade fiziksel PDF sayfası 1’de eşleşti. |

### Ayrı parametre ve olumsuz durum testleri

- `page` filtre nesnesinden ayrı. Bülten, karar ve mevzuat sayfalama senaryoları mevcut. Dönen sayfada filtre uygulayan kaynaklarda boş eşleşme, kaynağın tamamında kayıt olmadığı anlamına gelmez. [Canlı sorgular](hukuk-mcp/test-live.mjs)
- `public_local_search` onaylı kaynak etiketi, yerel sözcüksel ve isteğe bağlı yerel vektör aramasıyla test ediliyor. Model devre dışıyken arama, izin iptali ve ayrı özel profil çevrimdışı koşuluyor. [Yerel arama testi](hukuk-mcp/test-local-search.mjs)
- GİB’de vergi türü ve belge türü, TED’de CPV ve ilan türü, ECLI/CELEX ve bazı diğer kaynaklarda kimlik veya önek `query` içinden geliyor. Bunlar ortak 26 alanın canlı kapsam sayısına dahil değil. [Canlı kurum senaryoları](hukuk-mcp/test-live-publications.mjs)
- Tarih sınırı, yanlış belge türü, kaynakta anlamı olmayan filtre, eşleşmeyen sorgu ve hatalı kimlik için çevrimdışı senaryolar var. Açık kalan test işi, kaynak × alan × değer ve boş/ters sınır kombinasyonlarını kaynak bazında işaretleyen ayrıntılı döküm. [Stdio sözleşme testi](hukuk-mcp/test-stdio.mjs)

## Eklenmeye değer resmî yayınlar

Aşağıdaki adayların desteklenen ilk kapsamı yerel MCP’ye eklendi. Her çağrı, yerel kullanıcı onayıyla sabit resmî URL’ye tek GET gönderiyor. Sorgu, filtre ve sayfa seçimi cihazda uygulanıyor. Geniş otomatik arama ve yeniden dağıtım koşulları ayrıca doğrulanır.

| Öncelik ve kurum | Belge, erişim, kapsam | Filtre ve kabul |
|---|---|---|
| P1 · Adalet Bakanlığı, Dış İlişkiler ve AB Genel Müdürlüğü | 69/2 genelgesi ve ekleri, resmî sabit HTML ve belge bağlantıları. Ülke uygulamaları ve antlaşma ekleri. Yayımlanmış belge seçkisi, sürüm geçmişi ve toplu yeniden kullanım koşulu teyitsiz. [69/2 ve ekleri](https://diabgm.adalet.gov.tr/Home/SayfaDetay/ceza-istinabe-adli-yardimlasma-69-2-genelge) | Genelge no, ek no, ülke, iş birliği türü. Ana metin, ülke uygulaması ve ikili anlaşma listesini ayrı belge olarak eşleştir. |
| P1 · ÇSGB, Uluslararası İşgücü Genel Müdürlüğü | Çalışma izni değerlendirme kriterleri ve yürürlük duyuruları resmî HTML. 2024 duyurusu ve metinde 2026 tarihli hüküm görüldü. Tam tarihsel seri ve toplu kullanım izni teyitsiz. [Kriterler](https://www.csgb.gov.tr/uigm/tr/calisma-izni/calisma-izni-degerlendirme-kriterleri/) · [Yürürlük duyurusu](https://www.csgb.gov.tr/uigm/tr/duyurular/01102024/) | Sektör, meslek, kriter bölümü ve belirtilen yürürlük günü. Tarih satırını sadece ait olduğu kuralla bağla. Kişisel başvuru akışı kapsam dışında. |
| P1 · Göç İdaresi Başkanlığı | İkamet, uluslararası koruma ve geçici koruma hakkında resmî açıklamalar ve kurum PDF’leri. Yayımlanan seçki. PDF’nin güncel konsolide metin olması ve toplu kullanım izni teyitsiz. [İkamet bilgileri](https://www.goc.gov.tr/ikamet-genel-bilgiler/) · [Geçici koruma](https://www.goc.gov.tr/gecici-koruma) | Belge türü, kanun/yönetmelik numarası ve madde. Mevzuat metnini RG/MBS ile eşleştir, kurum açıklamalarını ayrı etiketle. |
| P2 · Ticaret Bakanlığı, Gümrükler Genel Müdürlüğü | Yıl bazlı genelgeler ve tasarruflu yazılar. Açık HTML tablo ve bağlantılı resmî belge. 2026 genelge listesi açıldı. Arşiv bütünlüğü ve makine/yeniden dağıtım koşulları teyitsiz. [2026 listesi](https://koop.ticaret.gov.tr/gumruk-islemleri/mevzuat/genelge/2026) · [Tasarruflu yazılar](https://www.ticaret.gov.tr/gumruk-islemleri/mevzuat/tasarruflu-yazilar) | Tür, yıl, sayı ve tarih. Genelge 2026/7 ile değiştirilen 2025/13’ü iki resmî belge olarak bağla. Mevcut ticaret politikası önlemleri adaptörüyle karıştırma. |

### Dört yeni kaynak için MCP kabulü

| MCP kaynağı | Canlı doğrulanan | Desteklenen kapsam |
|---|---|---|
| `judicial-assistance` | `69/2 EK-6` resmî bağlantı verdi. `69/2 EK-99` boş. | 69/2 merkezî dizinindeki ana metin ve ek künyeleri. Ülke satırı ve ek metni ayrı kapsam. |
| `work-permit-criteria` | Bilişim 1.1 döndü, 1.99 boş. İstisna 4.1 için 03.08.2026 yürürlük filtresi geçti. | Kriter kimliği ve sınırlı hüküm pasajı. Tarih yalnız resmî metindeki aynı hükümde açıkça belirtilmişse döner. |
| `migration-publications` | `2014/6883` ve 29153 sayılı ilk yayım geçti. `to=2014-10-21` kaydı eledi. | Kaynak Resmî Gazete. Göç İdaresi’nin kendi HTML ve PDF adresleri HTTP 500 verdi. Güncel konsolide metin ve diğer göç belgeleri ayrı kapsam. |
| `customs-circulars` | 2026/7 için 27.02.2026 filtresi geçti, bir gün öncesi dışladı. 2026/11’de yayıncıdaki hatalı tarih doğrulanamadı olarak döndü. | 2026 dizinindeki ana genelge künyeleri ve resmî dosya bağlantıları. Diğer yıllar, tasarruflu yazılar ve önceki genelge metni ayrı kapsam. |

10 canlı sorgu ve dört kaynak için sentetik olumlu, boş, kapsam dışı ve bozuk yanıt testleri geçti. Canlı istekler kaynak başına bütçeye tabi. [Canlı MCP testleri](hukuk-mcp/test-live-publications.mjs) · [C# regresyon testleri](hukuk-mcp/tests/PublicInstitutionPublicationChecks.cs)

### Sayfalama, önbellek ve kaynak hatası kabulü

| Durum | Doğrulanan |
|---|---|
| Gümrük sayfalama sınırı | Canlı ikinci sayfada 2026/12 tek kayıt döndü ve `hasMore=false`. On iki kayıtlı sentetik tabloda ilk sayfa 10, ikinci sayfa 2, üçüncü sayfa 0 kayıt verdi. Sayfalar çakışmadı ve toplam 12 kaldı. |
| Tarih filtresi ve önbellek | Aynı sorgunun tarihli ve tarihsiz sonuçları ayrı hesaplandı. İkisi de kendi tekrarlanan onaylı çağrısında önbellekten doğru döndü. |
| Toplu aramada bozuk kaynak | Gümrük HTML yapısının değişmesi `source-changed` döndürdü. Aynı toplu çağrıda Resmî Gazete sonucu geldi ve toplu durum `partial` oldu. |
| Toplu aramada HTTP 429 | Sentetik 429 sonrasında `Retry-After` kaydedildi. Bekleme içindeki yeni Gümrük çağrısı HTTP’ye çıkmadı. Resmî Gazete sonucu aynı oturumda döndü. |

Kalan genişletme testi, 26 ortak alanın desteklendiği her kaynak için farklı değerleri, sınırları ve filtre birleşimlerini tek tek işaretlemek. EKAP v2, ulusal DTN ve NORMLEX’in erişim bekleyen senaryoları ayrı issue takibinde. [Issue taslakları](kabul-ve-is-listesi.md#github-için-yerel-issue-taslakları)

### Yayın adayı son canlı tekrar

- Resmî Gazete 33419 ve birinci mükerrer 33413, TBMM 28. dönem 143 sıra sayılı komisyon raporu ve HMK 127 için 27/28 Temmuz 2020 sürüm sınırı geçti.
- Rekabet Kurumu 24-27/653-272 ve KVKK 2022/1358 için tam karar ve tarih ile ayrı konu araması geçti.
- Doğrudan Yargıtay portalı HTTP 403 verdi. Kaynak beklemesi 8 Aralık 12.29 TSİ’ye kadar kayıtlı. Ayrı Bedesten kaynağında daire filtresinin boş sayfası ve metin aramasının gerçek boş sonucu geçti.
- Eski Kamu İhale Bülteni formu HTTP 302 ile EKAP ana sayfasına yönlendirdi. MCP tarayıcı ve yerel arama yönlendirmesi veriyor. SDK dışındaki doğrudan yerel stdio testinde onaylı gerçek PDF “ön ilan” aramasında döndü. Ağ günlüğü oluşmadı. [KİK erişim duyurusu](https://ekap.kik.gov.tr/EKAP/DuyuruDetay.aspx?duyuruID=be4ce6d156ac49fe25143be9a4b2450717e7f7f9b1f60ef328f55e5dd016cc81)
## EK-40–EK-48 canlı filtre kabulü

| Kaynak | Deneme | Sonuç |
|---|---|---|
| Arabuluculuk | `2026` | Resmî PDF, 26.12.2025 yayımı ve 33119 sayısı doğrulandı. |
| Bilirkişilik | `2026`, `effectiveOn=2026-01-01` ve `2025-12-31` | İlkinde resmî PDF, ikincisinde ağsız boş sonuç. |
| Uzlaştırmacı | `2026` | Resmî PDF ve 2026 yürürlük kaydı doğrulandı. |
| Tüketici Hakem Heyeti | `2026` | Resmî duyuruda 33116 sayısı, 186000 Türk lirası ve sınırın altında olma koşulu doğrulandı. |
| TKGM | `2025/8` | 2017/2 ve 2025/8 güncellemesi ve 15.09.2026 duyuru tarihi doğrulandı. |
| Adli Tıp | `yaralama-kilavuzu` | Kamu dizinindeki hedef başlık doğrulandı. |
| EUR-Lex | `32019L1937` | HTTP 202 sonrasında belge doğrulanamadı. MCP `source-changed` ve resmî tarayıcı adresini döndürdü. Aynı oturum Kanada ve eCFR ile devam etti. [Direktifin ulusal aktarım sayfası](https://eur-lex.europa.eu/legal-content/EN/NIM/?uri=CELEX:32019L1937) |
| Kanada | `A-1` | Resmî İngilizce XML’de kanun kodu ve başlık doğrulandı. |
| eCFR | `1 1`, `effectiveOn=2024-01-01` ve `2025-01-01` | İki tarihli resmî istek doğrulandı. İki yanıtta belge hash’i aynı. |

Özel yayın adayında EUR-Lex için doğrudan rota çıkarıldı. Tam direktif kimliği resmî NIM bağlantısına yönlendirir. Düz metin sorgusu genel resmî koleksiyonu gösterir. MCP, onaylı yerel PDF araması yolunu da döndürür. Tekil çağrı ve karma toplu aramada kaynak kartı ağsız üretilir. [Canlı deneme komutu ve örnekleri](hukuk-mcp/test-live-publications.mjs)

