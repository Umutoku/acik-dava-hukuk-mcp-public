# Bağımsız Açık Dava hukuk MCP araştırması

29 Kasım 2026. Ürün özellikleri yayımlayanların dokümanlarından, Açık Dava kapsamı yerel C# ve test kaynaklarının okunmasından çıkarıldı. Ürünlerde canlı sorgu ve hesap denemesi yapılmadı. Sonraki bağımsız MCP uygulaması, resmî Bedesten ve Mevzuat denemeleri ve 59 girişin durumları ayrı kayıtlıdır. [Resmî erişim denemeleri ve yayın planı](resmi-erisim-ve-yayin-plani.md)

## Bugün hangi aramalar çalışıyor?

| Erişim | Açık Dava masaüstü | Açık iş |
|---|---|---|
| Doğrudan MCP arama | Bedesten üzerinden Yargıtay, Danıştay, istinaf hukuk ve yerel hukuk. Metin/sayfa; daire, E./K., tarih, tür ve dil filtreleri dönen en çok beş sonuç üzerinde değerlendirilir. Dil bu akışta Türkçe korpusla eşleşir. `effectiveOn` şemada kabul edilir ve tarih doğrulanamadı durumuyla döner. | KYB ayrı türü, özel Yargıtay/Danıştay/Emsal portallarında doğrudan arama, kurum bazlı sunucu filtreleri, tüm sonuçlara ilişkin kapsam. |
| Kanun | Mevzuat Bilgi Sistemi üzerinden numarayla birleşik kanun metni. Masaüstü yerel arşivinde belge adı/no, madde ve beş tür. | Başlık/içerik/tür/mülga, madde içinde arama ve tarihsel seri için geniş MCP araması. |
| Resmî kimlikle MCP künyesi | DergiPark makale ID, EUR-Lex CELEX/ELI, HUDOC başvuru/basın kimliği ve dil, InfoCuria ECLI/dava no. | Serbest metin ve kurum filtreleri, resmî metin için ayrı izinli iş akışı. |
| Kimlikle masaüstü okuyucu | HUDOC PDF, KVKK karar özeti, Rekabet PDF. | KVKK ve Rekabet için konu/karar türü/tarih ile kurum genelinde arama. |
| Yerel künye, yayın arşivi ve tarayıcı | AYM norm/bireysel başvuru, Uyuşmazlık, Sayıştay, Resmî Gazete/TBMM, KİK/EKAP, BDDK/BTK/SPK ve diğer kaynak adayları. Bazı yerel filtreler belge türüne özgü. | İlk el portal filtre kabulü ve kaynak başına canlı arama/okuma. |
| Dava ve seçili alıntı | Dava listesi, evrak arama/okuma, dilekçe karşılaştırma; ayrı önceden onaylı alıntı profili. | Masaüstüsüz kasa ve kullanıcı klasörlerinin bağımsız profillere taşınması. |

## Yayımlanmış ürün özellikleri

| Ürün | Belgelenen kapsam | Açık Dava için fark |
|---|---|---|
| Yargı MCP ve Yargı PRO | Eski ücretsiz barındırılan uç noktanın kapatıldığı açıklanıyor. Güncel PRO, mahkeme/AYM araması, mevzuat içinde/madde düzeyinde arama, Resmî Gazete, 18 kurum, bazı bülten/dergilerde içerik arama; ayrıca UDF araçları ve masaüstü UYAP işlevleri yayımlıyor. | Yargı kaynaklarında ve 18 kurumda arama/okuma paritesi açık. UDF yazma, gerçek UYAP entegrasyonu ve ürün beceri paketi bağımsız yerel, salt okunur ilk kapsamın dışında. [Geçiş açıklaması](https://github.com/saidsurucu/yargi-mcp) · [Güncel araç rehberi](https://www.yargipro.com/rehber/claude-chatgpt-gemini-turk-hukuku-mcp) |
| Ipsa Verba / Dayanak | Canlı karar/mevzuat, yerel korpus, sözcüksel ve anlamsal arama, doğrulanabilir atıf, taslak, DOCX/UDF, maskeleme. | İzinli yerel RAG, alıntı denetimi, kanıtlı rapor ve yerel maskeleme için kabul eklenir. Kaynak ve lisans bazında kendi yerel verimiz kullanılır. [Yayımlayanın proje sayfası](https://avfatihsozer.com/projeler/ipsa-verba) |
| Mütalaa | Açık kaynak sürüm karar ve mevzuat bulma, madde/belge okuma ve resmî bağlantı veriyor. Yayımlayan uzak ürünü ayrı tanıtıyor; uzak ürün sayfası bu taramada açılamadı. | Türkiye içtihadı ve mevzuata ulaşma akışı ile kullanıcıya açık künye doğrulama. [Yayımlayanın açık kaynak dokümanı](https://github.com/hburaktasyurek/MutalaaMCP) |
| Mevzuat MCP | Çeşitli meri ve mülga türler, tür/numara/başlık/içerik ve madde araması; yayımlayan taranmış belge OCR’si açıklıyor. | Yerel modda geniş mevzuat filtresi, madde çıkarma ve eksik OCR durumunun açık işaretlenmesi. [Yayımlayanın paket dokümanı](https://pypi.org/project/mevzuat-mcp/0.3.0/) |
| Türk Hukuku İçtihat ve Mevzuat MCP | Resmî karar bankaları, Yargıtay/BAM, Danıştay ve AYM bireysel başvuru; madde metni, doğrulama bağlantısı ve erişim engelinde durma. | AYM canlı arama ve künye çözümleme; resmi arama sayfasına doğrudan geçiş. [Yayımlayanın araç sayfası](https://turk-hukuku.com/mcp/) |
| İhale MCP | EKAP ilan arama/detay, İlan.gov.tr ve doğrudan temin; il, tür, tarih, durum, idare gibi filtreler. Bazı filtreler oturum gerektiriyor. | Yalnız kamu ekranı alanları. İKN, ilan ve bülten ilişkisi, KİK kararı ayrı erişim. [Yayımlayanın araç dokümanı](https://github.com/saidsurucu/ihale-mcp) |
| Türkiye MCP | Hukuk, mali kaynaklar, ihale ve piyasalar; belge üzerinden emsal, birden çok model ve yerel masaüstü. | SGK/İŞKUR/GİB ve ihale veri akışlarında kaynak bazlı filtre. Belgeden kamu sorgusuna geçişte açık onay. [Yayımlayanın ürün dokümanı](https://github.com/ayzekhdawy/turkiye-mcp) |
| HukukFix MCP | Barındırılan, izin iptalli içtihat/mevzuat ve bazı planlarda 10 kurum; kullanım ve sayfalama sınırları yayımlanmış. | Kapsam, oran ve sonuç sınırlarını görünür kılma. [Ürün dokümanı](https://hukukfix.com/hukuk-mcp) |
| Yargı MCP topluluk uygulaması | Kurum ve karar araması, Markdown metin ve karar atıf zinciri yayımlıyor. | Atıf zincirinde kaynak pasajı, çözümlenemeyen atıf ve yön bilgisi. [Yayımlayanın araç dokümanı](https://github.com/ailurophile99/yargi-mcp) |

## Yargı PRO’nun 18 kurumuyla tek tek eşleşme

| Kurum | Mevcut Açık Dava kanıtı |
|---|---|
| BDDK | Kurul kararı dizini ve tarayıcı bağlantısı |
| BTK | Kurul kararı kaynak adayı ve bağlantı |
| KVKK | Karar özeti, resmî kimlikle masaüstü okuma |
| Rekabet Kurumu | Kurul kararı, resmî kimlikle masaüstü PDF |
| SPK | Bülten dizini; ilke kararı ve bülten içi arama açık |
| KİK | EKAP v2 Kurul kararı dizini; MCP canlı arama açık |
| Sayıştay | Daire ve temyiz yerel künye; Genel Kurul ayrı aday |
| GİB | Yerel özelge kaydı ve kamu arama bağlantısı |
| EPDK | Açık Dava’nın taranan MCP kaynak kodunda özel kaynak bulunmadı; bağımsız katalogda resmî kurul kararları adayı |
| KDK | Yerel künye ve karar yayımı dizini |
| TBB Disiplin | Yerel künye ve karar dizini |
| Uyuşmazlık Mahkemesi | Yerel E./K./tarih filtresi ve karar portalı |
| Sigorta Tahkim | Karar dergisi dizini ve yerel künye; dergi içi arama açık |
| Reklam Kurulu | Bağımsız kataloğa eklendi. Bakanlığın 374 sayılı toplantı bülteni dizinde görüldü. |
| HSK | Bağımsız kataloğa eklendi. Yargı etiği Genel Kurul karar dizini açıldı. |
| MKK | Bağımsız kataloğa eklendi. 1079 numaralı Genel Mektup dizinde görüldü. |
| Borsa İstanbul | Bağımsız kataloğa eklendi. Piyasa prosedürü ve dönemsel duyurular listelendi. |
| TSPB | Bağımsız kataloğa eklendi. Genel kurul belge dizini açıldı. |

Yargı PRO kapsamı yayındaki ürün beyanıdır. Katalogdaki MKK, Borsa İstanbul ve TSPB yayımlarının PRO koleksiyonlarıyla bire bir örtüşmesi teyit edilmedi. 18 kurumun üstündeki ayrı kapsamlar TBMM teklif/tutanak, EKAP ilanı ve ihale bülteni, TİHEK, TÜRKPATENT, YÖK/DergiPark, AİHM/AB ve kamu yayınlarının kaynak türü olarak kaydıdır. Bunların çalışır MCP arama derinliği matriste ayrı gösterilir. [Yargı PRO kurum listesi](https://www.yargipro.com/) · [Kurum filtreleri rehberi](https://www.yargipro.com/en/guides/search-turkish-regulator-decisions-in-one-place) · [Resmî kaynak matrisi](resmi-kaynak-matrisi.md)

### Yeni altı kaynağın kamu yayımı denemesi

Altı kurum için doğrudan yayın dizini açıldı. Reklam Kurulu’nun 374 sayılı bülten bağlantısı ve MKK 1079’un duyuru sayfası ayrıca açıldı. Bu deneme portal filtresi veya programatik sorgu kabulü sayılmadı. EKAP v2 Kurul kararı rotası HTML verdi ancak arama içeriği bu taramada okunamadı. KVKK liste sayfası zaman aşımı verdi. [Reklam Kurulu bülteni](https://ticaret.gov.tr/data/5d1c9edd13b87615344cd4c8/374.%20RK%20Bas%C4%B1n%20B%C3%BClteni.pdf) · [MKK 1079](https://www.mkk.com.tr/genel-mektuplar/mkk-2026-yili-olaganustu-durum-tatbikati-tarih-degisikligi) · [EPDK](https://www.epdk.gov.tr/Detay/Icerik/3-0-136/kurul-kararlari) · [HSK](https://www.hsk.gov.tr/yargi-etigi-kararlari) · [Borsa İstanbul](https://borsaistanbul.com/duyurular) · [TSPB](https://tspb.org.tr/genel_kurullar/) · [EKAP v2](https://ekapv2.kik.gov.tr/sorgulamalar/kurul-kararlari)

## Yerel backlog denetimi

Aşağıdaki durumlar masaüstü backlog’una aittir. Kod/test izi salt okunur incelendi. Test kaynaklarının varlığı, testlerin bu sohbetten yeniden yürütüldüğünü göstermez. TokenSave bu checkout için başlatılmış bir indeks bulamadı; odaklı dosya taraması kullanıldı. Referans klasöründe Git metaverisi görünmedi.

| Kayıt | Masaüstü durumu | Kod veya kabul izi |
|---|---|---|
| MCP-01 · Resmî MCP SDK ve protokol uyumluluğu | Tamamlandı | McpServer.cs, NativeMcpClientChecks.cs |
| MCP-02 · Kamu araştırması ile özel dava araçlarını ayırma | Tamamlandı | McpServer.cs, SecurityPolicy.cs |
| MCP-03 · Bağlayıcıya özel izin ve iptal | Tamamlandı | SecurityPolicy.cs, ConnectionSafeguards.cs |
| MCP-04 · Salt okunur araç sözleşmeleri | Tamamlandı | McpServer.cs, SecurityPolicy.cs |
| MCP-05 · Şema doğrulaması ve çıktı bütçesi | Tamamlandı | McpServer.cs, BoundedLineStream.cs, McpResearchChecks.cs |
| MCP-06 · Seçili evrak alıntısını paylaşma | Tamamlandı | ConnectionSafeguards.cs, QuoteGrant.cs |
| MCP-07 · İstemci yapılandırma önizlemesi | Tamamlandı | Api/Security/McpEndpoints.cs; desktop/main.cjs |
| MCP-08 · Kurulum geri alma ve bağlantı sağlık testi | Tamamlandı | NativeMcpClientChecks.cs; tarihsel CLI geri alma backlog kanıtı |
| MCP-09 · Güvenilmeyen araç değişikliğini algılama | Tamamlandı | ConnectionSafeguards.cs, SecurityPolicy.cs |
| MCP-10 · Dış MCP için lisans ve ağ bağımlılığı envanteri | Tamamlandı | Backlog/inceleme dokümanı; bağımsız pakette dış MCP bağımlılığı yok |
| MCP-11 · Araç çağrısına kaynak ve süre kaydı | Tamamlandı | SecurityPolicy.cs, McpResearchHistory.cs |
| MCP-12 · Durdurma düğmesi ve eşzamanlılık sınırı | Tamamlandı | ConnectionSafeguards.cs, SecurityPolicy.cs |
| SRC-01 · Kaynak kataloğu ve güven sınıfları | Tamamlandı | ResearchSourceDirectoryService.cs, OfficialSourceCatalog.cs |
| SRC-02 · Mevzuat Bilgi Sistemi okuma adaptörü | Tamamlandı | MevzuatResearchClient.cs, StatuteArticles.cs |
| SRC-03 · Resmî Gazete değişiklik izleme | Tamamlandı | OfficialReferenceSearch.cs, LegislativeReferences.cs; yerel ayrım |
| SRC-04 · Bedesten ve Yargıtay kamu karar araması | Tamamlandı | BedestenResearchClient.cs |
| SRC-05 · Danıştay kamu karar araması | Tamamlandı | BedestenResearchClient.cs, ResearchSearchPolicy.cs; sayfa sonrası filtre |
| SRC-06 · AYM bireysel başvuru ve norm ayrımı | Tamamlandı | OfficialReferenceSearch.cs, OfficialDecisionIdentifiers.cs; yerel künye |
| SRC-07 · AİHM HUDOC adaptörü | Tamamlandı | OfficialInstitutionClient.cs, HudocMetadataClient.cs; PDF ve künye yolları ayrı |
| SRC-08 · Uyuşmazlık ve Sayıştay kaynakları | Tamamlandı | OfficialReferenceSearch.cs, OfficialDecisionIdentifiers.cs; yerel künye |
| SRC-09 · KVKK ve Rekabet kamu kararları | Tamamlandı | OfficialInstitutionClient.cs; kimlikle HTML/PDF |
| SRC-10 · KİK, BDDK ve SPK kaynak adayları | Kısmen tamamlandı | OfficialSourceCatalog.cs; bağlantı düzeyi |
| SRC-11 · GİB özelgeleri ve diğer kurumlar | Tamamlandı | OfficialSourceCatalog.cs, OfficialArchiveService.cs; yerel özelge kaydı |
| SRC-12 · Yargı MCP eski paketinin incelemesi | Kısmen tamamlandı | Backlog inceleme kaydı; yeni görevde ürün dokümanı üzerinden |
| SRC-13 · Mevzuat MCP bulut OCR bağımlılığı incelemesi | Tamamlandı | Backlog inceleme kaydı; yeni görevde PyPI yayımlayan açıklaması |
| SRC-14 · Global Law Türkiye paketini değerlendirme | Tamamlandı | Backlog değerlendirmesi; bağımsız üretim kodunda entegrasyon yok |
| SRC-15 · Makale arşivi izin ve atıf kuralları | Tamamlandı | OfficialResearchIndex.cs, DergiParkClient.cs; künye kapsamı |
| SRC-16 · Kaynak kısıtları, önbellek ve nezaketli erişim | Tamamlandı | PublicResearchTransport.cs, ResearchSearchPolicy.cs |
| SRC-17 · Mevzuat maddesini iki tarih arasında karşılaştırma | Tamamlandı | StatuteTimelines.cs, StatuteTimelineChecks.cs |
| MCP-13 · Güvenilir hukuk kaynakları için salt okunur filtreli araştırma MCP’si | Kısmen tamamlandı | McpServer.cs, ResearchSearchPolicy.cs, BedestenResearchClient.cs |
| MCP-14 · Araştırma MCP’sinde kaynak kimliği, sorgu önizlemesi ve veri çıkış kapısı | Tamamlandı | SecurityPolicy.cs, McpResearchApproval.cs |
| MCP-15 · Filtreli araştırma MCP’sinde kaynak kanıtı ve regresyon matrisi | Tamamlandı | McpResearchChecks.cs, McpPublicSourceCards.cs |
| SRC-18 · Araştırma kaynakları için yönetilebilir izin, kapsam ve sağlık görünümü | Tamamlandı | ResearchSourceDirectoryService.cs, OfficialSourceCatalog.cs |
| SRC-19 · İzinli hukuk literatürü ve yabancı hukuk koleksiyonlarını genişletme | Tamamlandı | OfficialResearchIndex.cs, DergiParkMetadataChecks.cs; yerel künye |
| SRC-20 · Mevzuat değişikliğinin dayanak ve bağlı madde haritası | Tamamlandı | StatuteTimelines.cs, StatuteTimelineChecks.cs |
| MCP-16 · Tek kamu sorgusunu izinli kurum MCP adaptörlerine dağıtma | Kısmen tamamlandı | PublicResearchFanoutPlan.cs, PublicResearchPlanner.cs; MCP tek kaynak alır |
| MCP-17 · ChatGPT ve diğer AI istemcilerinde doğal dilden kamu MCP aramasına geçiş | Kısmen tamamlandı | LocalOfficialMcp.cs, HermesMcpSession.cs; istemci bazlı kabul açık |
| MCP-18 · MCP kaynak kartlarının ilgili sohbet yanıtında otomatik görünmesi | Tamamlandı | McpPublicSourceCards.cs, ResearchMcpResults.cs; masaüstü sohbet bağı ayrı |
| SRC-21 · Birleşik Bedesten ve resmî içtihat bankalarının MCP kapsamı | Kısmen tamamlandı | BedestenResearchClient.cs, CourtPortalCatalog.cs; ayrı portal canlı araması yok |
| SRC-22 · Mevzuat Bilgi Sistemi ve Bedesten mevzuatında kelime, tür ve madde araması | Kısmen tamamlandı | LocalStatuteSearch.cs, LocalStatuteSearchService.cs; geniş arama yerel |
| SRC-23 · Resmî Gazete ve TBMM belgelerinde aranabilir MCP kaynakları | Kısmen tamamlandı | LegislativeReferences.cs, OfficialReferenceSearch.cs; yerel yayın |
| SRC-24 · AYM ve Uyuşmazlık Mahkemesi karar aramasını MCP’ye açma | Kısmen tamamlandı | OfficialReferenceSearch.cs; AYM norm/BB ve Uyuşmazlık yerel |
| SRC-25 · Sayıştay, KVKK, Rekabet, BTK, BDDK ve SPK arama adaptörleri | Kısmen tamamlandı | OfficialSourceCatalog.cs, OfficialInstitutionClient.cs; KVKK/Rekabet kimlikle |
| SRC-26 · EKAP, KİK kararları, Kamu İhale Bülteni ve İlan.gov.tr bağlantıları | Kısmen tamamlandı | OfficialSourceCatalog.cs; EKAP ilanı, KİK kararı, bülten, Basın İlan ayrı |
| SRC-27 · GİB, SGK, İŞKUR, KGK ve TCMB kamu verilerini MCP’den araştırma | Kısmen tamamlandı | OfficialSourceCatalog.cs; kamu sayfaları ve TCMB resmî XML doğrulaması |
| SRC-28 · KDK, TİHEK, TBB ve Sigorta Tahkim kamu karar dizinleri | Tamamlandı | OfficialResearchIndex.cs; yayım dizinleri ve yerel kimlik |
| SRC-29 · TÜRKPATENT, YÖK Tez ve DergiPark MCP araştırması | Kısmen tamamlandı | OfficialResearchIndex.cs, DergiParkClient.cs; DergiPark MCP künye |
| SRC-30 · HUDOC, EUR-Lex ve InfoCuria kaynaklarının MCP’den aranması | Tamamlandı | HudocMetadataClient.cs, EurLexClient.cs, InfoCuriaClient.cs; tam kimlikli künye |
| SRC-31 · Ekran yardımından çevrimdışı mevzuata geçiş ve izlenen kanun metni farkı | Tamamlandı | LocalStatuteSearch.cs, StatuteWatchService.cs, StatuteWatchChecks.cs |
| SRC-32 · Onaylı düzenli mevzuat kontrolü ve yayımlanan değişikliğin kaynağı | Planlandı | StatuteWatchService.cs; onaylı yerel takip mevcut, düzenli resmî sorgu backlog’da |
