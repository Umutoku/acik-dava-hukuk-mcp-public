# Resmî kaynak erişim denemeleri ve yayın planı

29 Kasım 2026. Önceki 48 hedefin tamamına kamu web erişimi denendi. Yedi yeni resmî hedef ve aynı Bedesten portalındaki dört mahkeme kaynak kimliğiyle katalog 59 girişe çıktı. Aşağıdaki kayıtlar, erişim aracının gördüğü sayfayı veya sonucu gösterir. Zaman aşımı ve boş HTML, kaynağın kurum genelinde kapalı olduğu anlamına gelmez. Canlı MCP doğrulaması için yalnız Bedesten ve Mevzuat çalıştırıldı. Kalan hedeflerin form gönderimi, çıktı doğrulaması ve sağlayıcı koşullarına ilişkin uygulama işi ayrıca açık kaydedildi.

## Canlı MCP

Açık Dava’dan taşınan yedi künye ve belge çağrısı ile TBMM kanun künyesi canlı kabulü geçti. AYM norm ve bireysel başvuru, Uyuşmazlık ve Sayıştay’ın üç araması doğrudan canlı kabulü geçti. TCMB tarihli gösterge kuru için canlı kabul açık. [Kaynak bazında yeni sonuçlar](kabul-ve-is-listesi.md#doğrudan-mahkeme-araması-kabulü) · [Ağ isteği envanteri](ag-istekleri.md)

| Kaynak ve sorgu | Sonuç |
|---|---|
| Bedesten Yargıtay · kira bedeli | 5 kayıt görüldü, 5 kayıt daire/tarih/tür/dil filtresinden geçti. Kaynağın toplamı 946.270 olarak döndü. |
| Bedesten Yargıtay · aynı konu, sentetik eşleşmez daire | Aynı toplam ve 5 taranan kayda karşı 0 eşleşme. `page-filter-empty` sonucu. |
| Bedesten Yargıtay · tırnaklı sentetik ifade | Toplam 0 ve `no-results`. |
| Bedesten Yargıtay · onaylı `public_read` | Kamu aramasındaki seçili karar 2.327 karakter, tek parça ve SHA-256 ile okundu. Kimlik onayı ve aynı oturumdaki arama koşulu canlı sınandı. |
| Mevzuat · 6098, tür `statute`, dil `TUR` | 1/1. PDF başlığından Türk Borçlar Kanunu numarası doğrulandı, PDF SHA-256 alındı. |
| Mevzuat · Türk Borçlar Kanunu | Resmî Kanunlar başlık formunun yanıtı iki kanun künyesi içerdi. 6098 bunların arasında doğrulandı. |
| Mevzuat · 6098 madde 49 | Resmî PDF sayfa 9, 255 karakter. Sonraki maddenin ara başlığı ve madde 50 metni dışarıda kaldı. Tekrar önbellekten döndü. |
| Mevzuat · kanun içeriği, temerrüt faizi | Madde numarası olmadan 29 belge. İlk sayfada 5 kanun künyesi. |
| Mevzuat · yönetmelik başlığı, Binaların Yangından Korunması | 1 belge ve resmî yanıtta Cumhurbaşkanlığı Yönetmeliği türü. |
| Mevzuat · tebliğ içeriği, beslenme bildirimi | 56 belge. İlk sayfada 5 tebliğ künyesi. |
| Mevzuat · tüzük başlığı, Tapu Sicili Tüzüğü | 1 tüzük künyesi. |
| Bedesten · birleşik, mülkiyet hakkı | 5/5; ilk sayfada istinaf ve yerel hukuk kayıtları. Kaynağın bildirdiği toplam 1.286.118. |
| Bedesten · Danıştay, imar planı | 5/5; tamamı Danıştay. Kaynağın bildirdiği toplam 51.850. |
| Bedesten · istinaf, kira bedeli | 5/5; tamamı istinaf hukuk. Kaynağın bildirdiği toplam 117.715. |
| Bedesten · yerel hukuk, kira bedeli | 5/5; tamamı yerel hukuk. Kaynağın bildirdiği toplam 326.169. |

Başarılı denemelerin aynı oturumdaki tekrarları önbellekten geldi. Bedesten toplamı kaynak beyanıdır. Daire, E./K. ve tarih filtreleri yalnız dönen sayfada uygulanır. Mevzuat başlık ve içerik araması resmî formları kullanır. İçerik sayıları belge sayısıdır. Belirli madde sorgusu seçili kanunun doğrulanmış PDF’inden yapılır. Eşleşen madde konumu, ek mevzuat türleri ve tarihsel sürüm ayrı geliştirme işidir. [Mevzuat Bilgi Sistemi](https://www.mevzuat.gov.tr/) · [Mevzuat 6098 PDF](https://www.mevzuat.gov.tr/MevzuatMetin/1.5.6098.pdf) · [Ağ isteği envanteri](ag-istekleri.md)

## Kaynak bazında deneme ve açık kabul

| Resmî hedef | Bu denemede | Sonraki kaynak kabulü |
|---|---|---|
| [Adalet Bakanlığı · Bedesten](https://mevzuat.adalet.gov.tr/) | Birleşik arama ve dört mahkeme kapsamı canlı MCP’de doğrulandı. | P1. Kurum, daire, E./K., karar tarihi, portal kaydı ve metin özeti |
| [Yargıtay · Bedesten](https://mevzuat.adalet.gov.tr/) | MCP’de kira bedeli için ilk sayfada 5/5; eşleşmez dairede 0/5; sentetik ifade toplamı 0. | P1. Mahkeme türü, birim, E./K., tarih ve resmî karar bağlantısı. |
| [Danıştay · Bedesten](https://mevzuat.adalet.gov.tr/) | Canlı MCP’de 5/5, doğru merci. Ayrı Danıştay portalının form kabulü açık. | P1. Mahkeme türü, birim, E./K., tarih ve resmî karar bağlantısı. |
| [İstinaf hukuk · Bedesten](https://mevzuat.adalet.gov.tr/) | Canlı MCP’de 5/5, tamamı istinaf hukuk. | P1. Mahkeme türü, birim, E./K., tarih ve resmî karar bağlantısı. |
| [Yerel hukuk · Bedesten](https://mevzuat.adalet.gov.tr/) | Canlı MCP’de 5/5, tamamı yerel hukuk. | P1. Mahkeme türü, birim, E./K., tarih ve resmî karar bağlantısı. |
| [UYAP Emsal](https://emsal.uyap.gov.tr/) | Portalın Bedesten form yoluyla ilk sonuç kümesi canlı geçti | P1. Kurum bazlı metin okuma ve ileri sunucu filtreleri |
| [UYAP · Kanun Yararına Bozma](https://kyb.uyap.gov.tr/) | Kamu formu ve sonuç listesi ortak host bütçesiyle canlı geçti | P2. İleri form filtreleri ve ayrı metin okuma |
| [Yargıtay](https://karararama.yargitay.gov.tr/) | Yeni portal servisi üzerinden arama ve dönen sayfada daire/tarih filtresi canlı geçti | P1. İleri sunucu filtreleri ve metin okuma |
| [Danıştay](https://karararama.danistay.gov.tr/) | Portalın kullandığı Bedesten form yolunda Danıştay kapsamı canlı geçti | P1. İleri sunucu filtreleri ve metin okuma |
| [AYM · bireysel başvuru](https://kararlarbilgibankasi.anayasa.gov.tr/kbb/pages/search/BireyselBasvuru) | Yeni KBB bireysel başvuru rotasının HTML kabuğu açıldı. Eski örnek rota açılamadı. | P1. Başvuru no ve karar tarihi, gerekirse RG |
| [AYM · norm denetimi](https://kararlarbilgibankasi.anayasa.gov.tr/kbb/pages/search/NormDenetimi) | Yeni KBB norm rotasının HTML kabuğu açıldı. Eski karar adresi yeni rota kabuğuna yönlendi. | P1. E./K. + RG sayı/tarih + ertelenmiş yürürlük |
| [Uyuşmazlık Mahkemesi](https://kararlar.uyusmazlik.gov.tr/) | Tam içerik, E. ve K. arama alanları görüldü. Bir kamu karar PDF’i açıldı. PDF üstbilgisi ayıklama kabulü açık. | P2. E./K., karar tarihi ve varsa Resmî Gazete |
| [Sayıştay · Temyiz Kurulu](https://www.sayistay.gov.tr/KararlarTemyiz/) | Formda tarih aralığı, ilam ve tutanak alanları görüldü. | P2. Tutanak no + dosya + tarih |
| [Sayıştay · daire](https://www.sayistay.gov.tr/KararlarDaire) | Formda tarih aralığı, daire ve ilam alanları görüldü. | P2. Daire + ilam no + tarih |
| [Sayıştay · Genel Kurul](https://www.sayistay.gov.tr/KararlarGenelKurul) | Ayrı Genel Kurul ekranı açıldı. Karar no ve tarih aralığı formda görüldü. | P3. Genel Kurul sayı/tarih ve yayımlandığı belge |
| [Mevzuat Bilgi Sistemi](https://www.mevzuat.gov.tr/) | MCP’de 6098 PDF’i açıldı ve ilk sayfada kimlik doğrulandı. Giriş sayfası web denemesinde zaman aşımı. | P1. Madde + RG yayımı + değişiklik + yürürlük |
| [Resmî Gazete](https://www.resmigazete.gov.tr/) | PDF arşivinde tarih, sayı, mükerrer ve tarihsel sayıdan doğrulama canlı geçti. | P1. Mevzuat değişiklik zinciri ve belge bazında erişim |
| [TBMM · kanun ve karar](https://www.tbmm.gov.tr/kanun-ve-karar-bilgi-sistemi) | Madde bazlı tarihli metin erişiminin 5496 sayılı kanundan başladığı TBMM açıklamasında görüldü. [Ek resmî kanıt](https://www.tbmm.gov.tr/Yasama/Kanunlar) | P1. Kanun no + belge türü + madde + RG |
| [TBMM · kanun teklifleri](https://www.tbmm.gov.tr/Yasama/Kanun-Teklifleri) | Esas numarasıyla teklif ve seçilen PDF’nin gerekçe bölümü canlı geçti. | P2. Geçmiş dönem, komisyon ve kanunla bağ |
| [TBMM · Genel Kurul tutanağı](https://www.tbmm.gov.tr/Tutanaklar/TutanakSorgu) | Kelime, dönem ve tarih aralığıyla arama canlı geçti. | P2. Komisyon ve ayrı tarihsel dizin |
| [KİK · Kurul kararları](https://ekapv2.kik.gov.tr/sorgulamalar/kurul-kararlari) | KİK’in yayımladığı EKAP v2 bağlantısı açıldı; arama içeriği web aracında görünmedi. [Ek resmî kanıt](https://www.ihale.gov.tr/Duyuru/202/kamuoyuna_onemli_duyuru.html) | P2. Kurul karar no + tarih, varsa İKN |
| [EKAP · ihale arama](https://ekapv2.kik.gov.tr/ekap/search) | KİK duyurusundaki güncel ihale arama bağlantısı EKAP v2 kabuğuna açıldı; form gönderimi açık. [Ek resmî kanıt](https://ihale.gov.tr/mobil_ekap-119-1.html) | P2. İKN + ilan türü/tarihi, düzeltme ve iptal sürümleri |
| [EKAP · Kamu İhale Bülteni](https://ekapv2.kik.gov.tr/) | Eski arşiv 302 ile yönlendirdi. MCP güncel resmî portalı gösteriyor ve kullanıcı tarafından seçilen bülten PDF’ini yerelde arıyor. [KİK erişim duyurusu](https://ekap.kik.gov.tr/EKAP/DuyuruDetay.aspx?duyuruID=be4ce6d156ac49fe25143be9a4b2450717e7f7f9b1f60ef328f55e5dd016cc81) | P2. Bülten tarihi + sayfa + İKN |
| [Basın İlan Kurumu · İlan.gov.tr](https://www.ilan.gov.tr/) | HTML geldi, form veya içerik gözlenmedi | P3. İlan no, yayımlayan ve tarih |
| [Rekabet Kurumu](https://www.rekabet.gov.tr/tr/Kararlar) | Web aracı HTTP 418 | P2. Karar no+tarih ve karar PDF’i |
| [KVKK](https://www.kvkk.gov.tr/Icerik/5406/kurul-karar-ozetleri) | Web aracı zaman aşımı | P2. Karar no+tarih, belge türü |
| [BDDK](https://www.bddk.org.tr/Mevzuat/Liste/55) | Kamu sayfası içeriği açıldı [Ek resmî kanıt](https://www.bddk.org.tr/Mevzuat/Liste/56) | P2. Karar no+tarih + resmî dosya |
| [BTK](https://btk.gov.tr/kurul-kararlari) | Kamu sayfası içeriği açıldı | P2. Kurul no + tarih + bağlantı |
| [SPK](https://spk.gov.tr/spk-bultenleri) | Yıllık bülten dizini, 2026 ve önceki yıllar görüldü. [Ek resmî kanıt](https://spk.gov.tr/spk-bultenleri/2026-yili-spk-bultenleri) | P2. Bülten yılı/no/sayfa + ayrı ilke kaydı |
| [EPDK](https://www.epdk.gov.tr/Detay/Icerik/3-0-136/kurul-kararlari) | Kamu sayfası içeriği açıldı | P3. Piyasa + karar no/tarih ve varsa RG |
| [GİB](https://gib.gov.tr/mevzuat/arama?tur=vergi-mevzuati) | HTML geldi, form veya içerik gözlenmedi [Ek resmî kanıt](https://ivd.gib.gov.tr/kilavuz.pdf) | P2. Sayı, tarih ve vergi türü; özelgenin olayı |
| [SGK](https://sgk.gov.tr/duyuru) | Kamu sayfası içeriği açıldı | P3. Genelge no/tarih + ekin sürümü |
| [İŞKUR](https://www.iskur.gov.tr/duyurular/) | Kamu sayfası içeriği açıldı | P3. Yayım tarihi, kurum, ek bütünlüğü |
| [KGK](https://www.kgk.gov.tr/surdurulebilirlik-duyurular) | Kamu sayfası içeriği açıldı | P3. Standart no/sürüm + varsa RG |
| [TCMB](https://www.tcmb.gov.tr/kurlar/today.xml) | Web aracı zaman aşımı | P3. XML günü, kod ve alış/satış türü |
| [Kamu Denetçiliği Kurumu](https://www.kamudenetciligi.gov.tr/KararYayinlarimiz) | Web aracı zaman aşımı | P3. KDK no/tarih + PDF sayfası |
| [TİHEK](https://www.tihek.gov.tr/kararlar) | Kamu sayfası içeriği açıldı | P3. Başvuru/karar no + tarih ve karar PDF’i |
| [Türkiye Barolar Birliği](https://www.barobirlik.org.tr/DisiplinKararlari) | Yıl sekmeleri, E./K./tarih ve bir münferit karar sayfası açıldı. | P3. TBB E./K. + tarih ve özgün bağlantı |
| [Sigorta Tahkim Komisyonu](https://www.sigortatahkim.org/sayfa/hakem-karar-dergisi) | 64 numaralı derginin 91 sayfalık PDF’i açıldı. Dergi içi arama açık. [Ek resmî kanıt](https://www.sigortatahkim.org/content/CmsFiles/FaaliyetRaporu_2024%20WEb.pdf) | P3. Sayı + sayfa + karar/tarih |
| [TÜRKPATENT](https://www.turkpatent.gov.tr/research) | Kamu sayfası içeriği açıldı | P3. Tür + tescil/başvuru no + statü tarihi |
| [YÖK Ulusal Tez Merkezi](https://tez.yok.gov.tr/UlusalTezMerkezi/) | Web aracı zaman aşımı | P3. Tez no + erişim durumu ve belge bağlantısı |
| [DergiPark](https://dergipark.org.tr/) | Kamu sayfası içeriği açıldı [Ek resmî kanıt](https://dergipark.org.tr/tr/pub/page/dergipark-politikasi) | P1. Makale ID + DOI + dergi lisansı |
| [EUR-Lex / CELLAR](https://eur-lex.europa.eu/) | HTML geldi, form veya içerik gözlenmedi [Ek resmî kanıt](https://eur-lex.europa.eu/content/help/content/help/data-reuse/reuse-contents-eurlex-details.html?locale=en) | P1. CELEX/ELI, OJ ve konsolide sürüm tarihi |
| [AİHM · HUDOC](https://hudoc.echr.coe.int/eng) | HTML geldi, form veya içerik gözlenmedi [Ek resmî kanıt](https://www.echr.coe.int/copyright-and-disclaimer) | P1. Başvuru no + HUDOC belge ID + dil ve tür |
| [ABAD · InfoCuria](https://infocuria.curia.europa.eu/tabs/advanced_search) | HTML geldi, form veya içerik gözlenmedi [Ek resmî kanıt](https://op.europa.eu/en/web/cellar/users) | P1. ECLI + dava no + tür, kayıt CELEX ile karşılaştırılır |
| [Birleşik Krallık · Legislation.gov.uk](https://www.legislation.gov.uk/) | Kök sayfanın içerik türü web aracında işlenmedi. Equality Act 2010 içerik sayfası açıldı. [Ek resmî kanıt](https://www.legislation.gov.uk/re-use) | P3. URI + sürüm tarihi + outstanding effects |
| [ILO · NORMLEX](https://normlex.ilo.org/) | NORMLEX girişinde yönlendirme engeli. ILO ülke ve sözleşme sorgu yolları keşfedildi. | P3. Belge no ve Türkiye onayı/yürürlük tarihi |
| [BM · Treaty Collection](https://treaties.un.org/) | Kamu sayfası içeriği açıldı | P3. Antlaşma numarası + taraf işlemi ve tarihi |
| [Ticaret Bakanlığı · Reklam Kurulu](https://www.ticaret.gov.tr/tuketici/ticari-reklamlar/reklam-kurulu-kararlari) | Ticaret Bakanlığı dizini ve 374 numaralı toplantı bülteni bağlantısı açıldı. | P2. Toplantı + dosya no ve bülten sayfası |
| [HSK · yargı etiği kararları](https://www.hsk.gov.tr/yargi-etigi-kararlari) | Karar dizini ve dört sayfalık bir Genel Kurul PDF’i açıldı. Görüntü tabanlı örneğin metin katmanı web aracında görülemedi. | P3. Kurul + karar no/tarih ve belge |
| [MKK · Genel Mektuplar](https://www.mkk.com.tr/genel-mektuplar) | 1079 sayılı Genel Mektup dizinde görüldü ve duyuru sayfası açıldı. | P3. Genel mektup no, tarih ve ek |
| [Borsa İstanbul · duyurular](https://borsaistanbul.com/duyurular) | Kamu sayfası içeriği açıldı | P3. Piyasa, tarih ve belge sürümü |
| [TSPB · genel kurullar](https://tspb.org.tr/genel_kurullar/) | Kamu sayfası içeriği açıldı | P3. Toplantı no/tarih + belge türü |
| [Yüksek Seçim Kurulu · kararlar](https://www.ysk.gov.tr/tr/karar/liste) | Portal ve 2024/5 sayılı 5 sayfalık PDF açıldı. Kurum faaliyet raporu CAPTCHA’yı belgeliyor. [Ek resmî kanıt](https://www.ysk.gov.tr/doc/karar/dosya/46637392/2024-5.pdf) | P2. Kurul karar no + tarih + belge URL |
| [Kamuyu Aydınlatma Platformu · bildirim sorgu](https://kap.org.tr/tr/bildirim-sorgu) | Kamu sayfası içeriği açıldı | P3. Bildirim no + gönderici + tarih + varsa düzeltme |
| [UYAP e-Satış · kamu ilanları](https://esatis.uyap.gov.tr/) | Kamu sayfası içeriği açıldı | P3. Satış birimi + ilan kimliği + yayım/takvim tarihi |
| [Strateji ve Bütçe Başkanlığı · yıllık programlar](https://www.sbb.gov.tr/yillik_programlar/) | Kamu sayfası içeriği açıldı | P3. Program yılı + belge eki + varsa RG |
| [Adalet Bakanlığı · AİHM karar yayımları](https://inhak.adalet.gov.tr/Home/TumHaberler/3) | Dizin zaman aşımına uğradı. Uzun ve diğerleri / Türkiye yayın sayfası açıldı. [Ek resmî kanıt](https://inhak.adalet.gov.tr/Home/SayfaDetay/uzun-ve-digerleri-turkiye03032026083500) | P2. Başvuru no ve karar tarihiyle HUDOC özgün metnini doğrula |
| [AYM · siyasi parti kararları](https://kararlarbilgibankasi.anayasa.gov.tr/kbb/pages/search/SiyasiParti) | HTML geldi, form veya içerik gözlenmedi | P2. Karar türü + E./K. + RG yayımı |
| [SPK · Sermaye Piyasası Mevzuat Sistemi](https://mevzuat.spk.gov.tr/) | Uygulama kabuğu ve bir sayfalık ilke kararı PDF’i açıldı. [Ek resmî kanıt](https://mevzuat.spk.gov.tr/api/IlkeKarari/File/378) | P2. İlke kararı no ve ilgili SPK bülteni |

## Uygulama ve yayın sırası

Aktif uygulama kabulü 7 Aralık 2026’da tamamlandı. KİK ve ILO’nun izinli makine erişimi doğrulanamayan üç yolu GitHub issue takibi için kaydedildi. Çevrimiçi tarama, GitHub yayını ve katalog başvuruları yayın aşamasındadır. [Kabul listesi ve issue taslakları](kabul-ve-is-listesi.md)

### 7 Aralık 2026 yerel yayın adayı kabulü

`0.1.0` için kilitli Release derlemesi 0 hata ve 0 uyarıyla tamamlandı. 72 C# senaryosu ve stdio üzerinden 14 araç, 119 kaynak ve 20 sözleşme kontrolü geçti. Önbellek, yerel indeks, özel kasa, seçili alıntı izinleri ve belge çıktıları sentetik belgelerle denendi. [Filtre ve canlı test kaydı](filtre-test-matrisi.md)

Mevcut Windows bilgisayarında tek dosyalı EXE, .NET yerel bildirimi ve `--tool-path` ile kurulum, .NET MCP SDK istemcisiyle stdio oturumu ve kaldırma geçti. Onaysız oturumda ağ günlüğü veya istek bütçesi oluşmadı. Resmî 11 Ocak 2023 danışmanlık bülteninde `ön ilan` yerel PDF araması paketli EXE üzerinden sıfır ağ isteğiyle doğrulandı.

Windows Defender aşağıdaki dosyalarda tehdit bulmadı. Çevrimiçi çok motorlu tarama, GitHub yayını ve katalog başvuruları yayın aşamasında bekliyor.

| Dosya | SHA-256 |
|---|---|
| `HukukMcp.exe` | `f3c7bc92632785485b68561d09ca64c61fc35488690762272c5dfb46c2cd15b5` |
| `AcikDava.HukukMcp.0.1.0.nupkg` | `3f23d603d7a945a1b3517044bede84b6108d532f1a574330ec5b13361ca1d69e` |

### 7 Aralık 2026 · 128 kaynaklı yerel paket

EK-40–EK-48 çalışma alanında eklendi. Sekiz kaynak MCP üzerinden canlı sonuç verdi. EUR-Lex ulusal aktarımı için canlı belge kabulü açık. Yeni Windows EXE ve yerel .NET aracı 128 kaynakla .NET MCP SDK istemcisinde çalıştı. Bu bilgisayarda çevrimdışı kurulum ve kaldırma geçti. Defender iki dosyada da tehdit bulmadı. NuGet güvenlik verisi servisine ulaşılamadığı için paketleme NU1900 uyarısı verdi. [Kabul ve test](filtre-test-matrisi.md#ek-40ek-48-canlı-filtre-kabulü)

| Dosya | SHA-256 |
|---|---|
| `HukukMcp.exe` | `31ec18a8aa00d6bb48fb5d4001b53e1c6a5c9b00dfd298459a0bec1467572d78` |
| `AcikDava.HukukMcp.0.1.0.nupkg` | `f799f5ff08c53e33788e7f1f653d8c7f6cc8107d3ba68073a9cfd6c8640e5a5d` |

### 7 Aralık 2026 · Özel GitHub adayı

Yayın kapsamı 14 ana iş ve 43 kaynak kabulü içerir. EUR-Lex ulusal aktarım kartı tarayıcı ve onaylı yerel PDF yoluyla çalışır. Doğrudan erişim ayrı issue olarak izlenir. Bu aday 128 kaynak kartı, 97 HTTPS hedefi ve 206 rota içerir. Kilitli Release derlemesi sıfır uyarı ve hatayla tamamlandı. 73 C# senaryosu ve 20 stdio sözleşmesi geçti. [Kabul kaydı](kabul-ve-is-listesi.md)

| Dosya | SHA-256 |
|---|---|
| `HukukMcp.exe` | `e8c1197701f8b790c82e4cef4c1192fd2a7ef813aa21be7b5fd214f2e62ae615` |
| `AcikDava.HukukMcp.0.1.0.nupkg` | `2b8805aab383990188629dfdc1cae73043487a9b04d8b3170676cf85557b023d` |

### GitHub ve MCP dizinleri

İlk dağıtım ücretsiz MIT kaynak kodu, Windows x64 tek dosya, .NET araç arşivi, kurulum tarifi ve SHA-256 listesinden oluşur. Yerel çalışma ve izin sınırları [GitHub giriş belgesinde](README.md), onaylı canlı sorguların alanları [ağ envanterinde](ag-istekleri.md) gösterilir. Dağıtılacak dosyaları ayrı bir kaynak dizininde kabul testinden geçirin. Çalışma günlüğü, kasa, kullanıcı belgesi, onay dosyası ve indirilmiş resmî belge yerel çalışma dizininde kalır.

Aynı SHA-256 özetine sahip son dağıtım dosyalarını yerel Defender ve ücretsiz çevrimiçi çok motorlu taramada doğrulayın. VirusTotal’un standart yükleme yolu dosyayı paylaşılabilen analiz kümesine aktarır. Çevrimiçi tarama kapsamı yayımlanacak EXE ve paketle sınırlıdır. Sonuç bağlantısı ve tarama tarihi ilgili SHA-256 ile kaydedilir. [VirusTotal yükleme ve paylaşım koşulları](https://docs.virustotal.com/docs/private-scanning)

Resmî MCP Registry için GitHub hesabına bağlı kalıcı sunucu kimliği, kamuya açık kurulum paketi ve doğrulanmış `server.json` gerekir. NuGet yolunda paket README’sindeki `mcp-name` değeri yerel stdio tanımıyla eşleşir. GitHub MCP Registry kendi katalog sürecini, Docker MCP Catalog ise imaj ve başvuru incelemesini uygular. Yerel stdio dışındaki taşıma ve erişim biçimleri ayrıca değerlendirilir. [Resmî MCP Registry](https://modelcontextprotocol.io/registry/quickstart) · [GitHub MCP Registry](https://docs.github.com/en/copilot/concepts/customizations/mcp) · [Docker MCP Catalog](https://github.com/docker/mcp-registry)

| Sıra | İş | Kapanış kanıtı |
|---|---|---|
| 1 | Rate limit, kamu arama onayı, kaynak envanteri | Aynı durum dizininde süreçler arası tek istek, dört saniye, 403/429 duruşu, yerel stdio ve gerçek Bedesten/Mevzuat sorguları. |
| 2 | Mevcut kamu aramasını tamamla | Bedesten `public_read`, Mevzuat başlığı, içerik, seçili kanunda madde adresi ve yönetmelik/tebliğ/tüzük canlı geçti. Eşleşen madde konumu, ek mevzuat türleri, tarihsel sürüm ve kalıcı onaylı yerel önbellek açık. |
| 3 | Mahkeme kaynakları | Yargıtay/Danıştay/Emsal/KYB, AYM norm/bireysel/siyasi parti/Yüce Divan, Uyuşmazlık ve Sayıştay. Ayrı form/kimlik kabulü ve bir olumlu, bir boş ya da geçersiz sorgu. |
| 4 | Yasama ve yayın | Resmî Gazete sayı/mükerrer, TBMM kanun/teklif/tutanak ve tarihsel değişiklik grafiği. Tarih ve arşiv kapsamı kaydı. |
| 5 | Kurum kararları ve ihale | KİK kararı, EKAP ilanı, Kamu İhale Bülteni ayrı. KVKK özeti, Rekabet PDF, SPK ilke/bülten, Reklam Kurulu ve Sigorta Tahkim dergi içi arama. Her kaynak için format ve erişim koşulu. |
| 6 | İlave kurumlar ve uluslararası | YSK, HSK, EPDK ve diğer adaylar; HUDOC ve AB künye sözleşmeleri, lisansı uygun literatür. YSK doğrulaması için tarayıcı bağlantısı ve yayımlanmış karar PDF’i; KAP, MKK ve Borsa kayıtlarında belge türü ayrımı. |
| 7 | Tam MCP, özel veri ve rapor işlevleri | 14 sözleşmenin yapısal ve davranışsal regresyonu, bağımsız şifreli kasa, kapsam/iptal, kaynak kartı, atıf zinciri, isteğe bağlı yerel RAG ve onaylı Word/PDF çıktısı. |
| 8 | Yerel yayın adayı | Kilitli bağımlılıklar, üçüncü taraf bildirimleri, derleme ve test, temiz .NET 10 ortamında kurulum/kaldırma, stdio istemcisi kabulü, örnek profil, hata/engellenme belgeleri ve kontrol toplamı. |
| 9 | Yayın | Kullanıcıyla yayın hedefi, paket adı, sürüm ve dağıtılacak dosyalar son durumda doğrulanır. |

Canlı yeni bir adaptör için birinci el arama/erişim yöntemi, desteklenen filtre kapsamı, pozitif ve boş sonuç, zorunlu giriş/doğrulama, hız sınırı ve alıntı/yeniden kullanım koşulu kaynak kaydında işlenir. Ürün veya sağlayıcı denemesinde hesap, UYAP oturumu ve ücretli hizmet kullanılmadı.
