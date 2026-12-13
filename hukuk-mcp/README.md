# Açık Dava Hukuk MCP

[Türkçe hızlı başlangıç, onay ve örnek sorular](KULLANIM.md)

Bağımsız yerel stdio uygulaması. .NET 10 ve resmî Model Context Protocol C# SDK 2.3.1 kullanır. Açık Dava masaüstü kurulumuna ihtiyaç duymaz. `public_source_list` ağsız katalog, `public_search` onaylı Bedesten ve Mevzuat araması, `public_read` onaylı Bedesten karar metni sağlar.

Proje derleme sırasında bu klasörün bir üstündeki `resmi-kaynak-katalogu.json` ve `mcp-arac-sozlesmeleri.json` dosyalarını gömer. Kaynağı taşırken ikisini proje diziniyle birlikte koruyun.

## Araç profilleri ve ağ sınırı

| Profil | Ne sağlar? |
|---|---|
| Kamu | Katalog, tekil ve toplu arama, sorguyu iyileştirme, karar metni, künye ve atıf denetimi, izinli yerel indeks ve önbellek. |
| Özel kasa | Ayrı yerel başlatma ve açık vaka kapsamıyla `case_list`, `document_search`, `document_read`. |
| Alıntı | İmzalı metin seçimi, revizyon denetimi ve alıcıya bağlı onayla `quote_list`, `quote_read`. |
| Dilekçe | Ayrı izinli profilde `petition_compare`. Yerel CLI, önizleme ve açık hedef onayıyla kaynaklı belge yazabilir. |

Sunucu bir bulut hizmeti çağırmaz. Canlı kamu kaynağına istek ancak yerel izin ve kaynak kısıtlarıyla gönderilir. Katalog, özel kasa ve belge işlemleri yerel çalışır. MCP istemcisi aldığı yanıtları kendi ayarlarına göre işler.

Tam ağ envanteri her alan adı, yöntem, URL şablonu ve gönderilen alanı listeler. Dizin bağlantısı olan kaynak kartları veya tarayıcıya yönlenen bir hata tek başına ağ isteği oluşturmaz. [Ağ istekleri](../ag-istekleri.md) · [Kapsam ve gizlilik](../README.md)

Çalışma zamanında başka bir hukuk MCP sunucusu bulunmaz. Özgün C# uygulaması resmî .NET MCP SDK’sı, PdfPig ve AngleSharp kullanır. Dağıtımda kilitli bağımlılık envanteri ve lisans bildirimleri bulunur.


## Kod yapısı ve kaynak ekleme

| Yol | Sorumluluk |
|---|---|
| `Program.cs`, `Cli/`, `Mcp/` | Komut seçimi, yerel onay parametreleri, stdio başlatma ve MCP araç çağrıları |
| `Search/` | Kamu aramasının ortak akışı, sorgu sözleşmeleri, kaynak seçimi ve oturum önbelleği |
| `Courts/`, `Legislation/`, `Procurement/`, `Institutions/`, `Academic/`, `International/` | Kaynağa özgü sorgular, istemciler ve belge ayrıştırma |
| `Infrastructure/Http/` | İzinli HTTPS hedefleri, kaynak başına kalıcı bütçe, HTTP ve yerel ağ günlüğü |
| `Infrastructure/Documents/` | Yerel belge okuma, dosya yolu ve kanıt denetimi |
| `LocalSearch/`, `Vault/`, `Quotes/`, `Petitions/`, `Research/` | Yerel belge ve kasa işlemleri, kaynak kayıtları, atıflar ve raporlar |

Örnek olarak [Bedesten](Courts/Bedesten/) klasöründen başlayın. [Kaynak tanımı](Courts/Bedesten/BedestenSource.cs) kimlikleri ve mahkeme türlerini, [arama istemcisi](Courts/Bedesten/BedestenSearchClient.cs) istek gövdesini, [yanıt ayrıştırıcısı](Courts/Bedesten/BedestenSearchPayload.cs) künye eşleştirmesini ve [karar okuyucusu](Courts/Bedesten/BedestenDecisionReader.cs) tam metin akışını gösterir.

1. Kaynağın istemci ve ayrıştırıcısını ilgili kaynak ailesine ekleyin. Kuruma özgü sorgu doğrulamasını aynı klasörde tutun.
2. Kaynakta `SearchSource` tanımını oluşturup [SearchSources](Search/SearchSources.cs) listesine bir kez kaydedin. Doğrulama ve filtrelerin uzak sorguyu değiştirip değiştirmediği bu kayıttan çözülür.
3. Dış bağlantı otomatikse sabit HTTPS hedefini izin listesi ve ağ envanterine ekleyin. Kullanıcıya sunulan kaynak kartını ve giriş şemasını güncelleyin.
4. Bir olumlu, bir boş veya geçersiz sorguyu ve bozuk yanıt davranışını doğrulayın. Uzak sorguyu değiştiren filtrelerin önbellekte ayrı anahtar aldığını kontrol edin.

Bültenlerde [dizin ayrıştırıcısı](Institutions/Bulletins/BulletinIndex.cs) ve [PDF kanıtı](Institutions/Bulletins/BulletinPdfEvidence.cs) ayrı çalışır. Tarihsel mevzuatta [kapsam kataloğu](Legislation/History/HistoryCatalog.cs), [belge doğrulaması](Legislation/History/StatuteHistoryEvidence.cs) ve [sonuç künyesi](Legislation/History/StatuteHistoryResult.cs) birbirinden ayrıdır. [Ortak HTTP taşıması](Infrastructure/Http/OfficialTransport.cs) istek bütçesi ve günlüğü işletir. Yanıt kuralları ve gövde sınırı aynı altyapı klasöründe ayrı bileşenlerdir.

[Mimari test](tests/ArchitectureBoundaryChecks.cs), derlenen uygulamadaki HTTP gönderimlerinin ortak taşıyıcıdan ve MCP aramasının ortak arama akışından geçtiğini denetler. Ayrıca özel profillerin kamu kataloğuna ve alıntı onayının kasa MCP araçlarına bağımlı olmasını engeller. Yerel derleme ve kabul komutları [depo giriş sayfasında](../README.md) yer alır.

```powershell
dotnet build HukukMcp.csproj -p:RestoreLockedMode=true
```

Stdio istemcisinde komut olarak `dotnet`, tek argüman olarak derlenen `HukukMcp.dll` dosyasının tam yolunu verin. Varsayılan derleme konumu proje dizini altında `bin/Debug/net10.0` olur. `public_source_list` boş argüman nesnesi alır. `catalog-only` girişleri tarayıcıda açılabilen kamu bağlantılarını gösterir.

## Yerel paket kurulumu

Yerel 0.3.0 çıktıları `paketler` klasöründedir. Windows x64 için `win-x64/HukukMcp.exe` dosyası .NET 10.0.15 çalışma zamanını içerir. Dosyayı seçtiğiniz yerel klasöre kopyalayın. MCP istemcisinin `command` alanına EXE’nin mutlak yolunu ve gerekiyorsa onay argümanlarını verin. `--version` sürümü gösterir. Kaldırmak için MCP oturumunu kapatıp kopyaladığınız EXE’yi silin. [Microsoft tek dosyalı dağıtım](https://learn.microsoft.com/en-us/dotnet/core/deploying/single-file/overview)

Yerel NuGet aracı için .NET 10 SDK ve çalışma zamanı gerekir. `NuGet.offline.config`, paket klasöründeki `nuget` dizinini tek kaynak olarak seçer. Proje klasöründe yerel araç bildirimi oluşturup aşağıdaki komutları çalıştırın. `$sourceConfig` paket klasöründeki yapılandırmanın mutlak yoludur. [Microsoft yerel araç kurulumu](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-tool-install)

~~~powershell
dotnet new tool-manifest
dotnet tool install AcikDava.HukukMcp --local --version 0.3.0 --configfile $sourceConfig
dotnet tool run acik-dava-hukuk -- --version
dotnet tool uninstall AcikDava.HukukMcp --local
~~~

Yerel manifestle MCP başlatırken `dotnet` komutunun argümanları `["tool","run","acik-dava-hukuk","--"]` olur ve çalışma dizini manifestin bulunduğu projedir. Çalışma dizini ayarı sunmayan istemcilerde `dotnet tool install AcikDava.HukukMcp --tool-path C:/HukukMcp/arac --version 0.3.0 --configfile $sourceConfig` ile kurup aynı dizindeki `acik-dava-hukuk.exe` yolunu kullanın. Kaldırma komutu `dotnet tool uninstall AcikDava.HukukMcp --tool-path C:/HukukMcp/arac` olur. [Microsoft araç kaldırma](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-tool-uninstall)

Paket sürümü, doğrudan ve dolaylı bağımlılıklar, SHA-256 dosya özetleri ve çalışma zamanı lisansları paket klasöründedir. `Build-LocalPackages.ps1` kilitli bağımlılıklarla iki çıktıyı yeniden üretir. `Test-WindowsPackages.ps1` yeni bir çalışma dizini ve ayrı NuGet önbelleği kullanarak çevrimdışı kurulum ile stdio kabulünü tekrarlar. Test için `tests/HukukMcp.Tests.csproj` derleme klasörünü ve paket klasörünü hedef Windows ortamına aktarın. `-ClientAssembly` argümanında test DLL’sinin, `-PackageDirectory` argümanında paket klasörünün yolunu verin.

### VirusTotal sonuçları

v0.1.0 için 7 Aralık 2026 taramasında Windows x64 EXE **0/49**, NuGet aracı **0/66** tespit aldı. Sonuçlar taranan dosyaların SHA-256 değerleriyle doğrulandı. [Windows EXE raporu](https://www.virustotal.com/gui/file/7aebca82a68bbb5264c0a645726725d091a9ed17d87a40329ef376c9f7559ec8) · [NuGet raporu](https://www.virustotal.com/gui/file/79a688636061c6d852efd119846d59b2f1264cab73e5480dbc096578af1644ab) · [Tam SHA-256 değerleri](../README.md#dağıtım-dosyalarının-virustotal-raporları)

## Canlı arama onayı

Canlı sorgu açarken MCP sunucu argümanlarına, DLL yolunun ardından, ortak yerel durum dizinini ve izin verilen çağrıyı ekleyin. Aşağıdaki dizi istemciye verilen argümanları gösterir. Örnek yolları kendi makinenizdeki mutlak yollarla değiştirin.

```json
[
  "C:/HukukMcp/HukukMcp.dll",
  "--state-directory",
  "C:/HukukMcp/ortak-bütçe",
  "--approve-search",
  "{\"source\":\"kanun\",\"query\":\"6098\",\"filters\":{\"kind\":\"statute\",\"language\":\"TUR\"}}"
]
```

İstemci `public_search` çağrısını aynı kaynak, sorgu, sayfa ve filtrelerle gönderir. Her `--approve-search` bir dış istek yetkisi verir. Aynı oturumda on dakika süreyle onaylı tekrarlar bellekteki sayfayı kullanabilir. Ayrı filtrelerle verilen onaylar aynı kaynak/sorgu/sayfa yanıtını paylaşabilir. Kalıcı istemci profiline geçici izin eklemek, profil her başlatıldığında o izni yeniden verir. Yalnız kamu sorguları girin.

Aynı makinedeki MCP istemcileri aynı yerel `--state-directory` yolunu kullandığında her resmî alan adının kilidi ve bekleme zamanı süreçler arasında korunur. Hedef başına tek etkin istek vardır. İstek başlangıçları arasında en az iki saniye, doğrudan Yargıtay servisi, EKAP, EKAP v2 ve e-Devlet için en az dört saniye beklenir. Her alan adı kendi bütçesiyle ilerler. Geliştirme denemeleri ayrı yerel durum dizini kullanır ve resmî kaynağın `Retry-After` süresini uygular.

Kamu ağ günlüğü aynı dizindeki `network-journal` alt klasöründe tutulur. Her HTTP denemesi için bir JSON dosyası UTC başlangıç zamanı, resmî alan adı, HTTP yöntemi, sonuç ve varsa sayısal durum kodunu içerir. URL yolu, sorgu, istek ve yanıt gövdesi, başlıklar, belge kimlikleri ve hata metinleri yazılmaz. Özel kasa ve alıntı profilleri ağ günlüğünü kullanmaz. Başlangıç kaydı yazılamazsa istek gönderilmez. İşlem kesilirse veya sonuç kaydı yazılamazsa mevcut kayıt `started` durumunda kalabilir.

`Retry-After` alanı saniye veya HTTP tarihi olarak işlenir. HTTP 429’da alan eksik, bozuk ya da birden fazlaysa kaynağın bütçesi 24 saat durur. 401, 403 ve tespit edilen doğrulama duvarları da 24 saatlik ara uygular. Bekleme, yanıtın geldiği hedef alan adında uygulanır. Yalnız yerel istek aralığı otomatik devam çağrısına izin verir. Kurumun bekleme kaydı sırasında MCP `rate-limited` döndürür ve yerel sorgu onayını korur. [HTTP Retry-After](https://www.rfc-editor.org/rfc/rfc9110.html#section-10.2.3)

Kamu kaynağı hatasında `issueDraft.text` kopyalanabilir bir destek taslağıdır. Araç çıktısı yalnız sürüm, kamu kaynak kimliği, araç adı, hata kodu, UTC gözlem zamanı ve varsa yeniden deneme zamanını kullanır. Taslak bu oturumda oluşturulur ve paylaşma kararı kullanıcıya aittir.

Bedesten daire, esas/karar no ve karar tarihi filtrelerini resmî kaynaktan dönen en çok beş satıra uygular. Karar okuma için başlatma argümanlarına `--approve-read` ve tam `bedesten:<kimlik>` değerini ekleyin. Karar, aynı oturumda onaylanan `public_search` çağrısının gösterilen sonuçları arasında yer almalıdır. İlk `public_read` çağrısı `{"id":"bedesten:<kimlik>","offset":0}` biçimindedir. `nextOffset`, sonraki 20.000 karakterlik parçayı oturum belleğinden döndürür. Yayımlanan belgenin hashı ve varsa kısmi çıkarım durumu kaynak künyesindedir.

Uyuşmazlık Mahkemesi PDF’leri ve Sayıştay daire kararları da arama kartındaki `nextAction` üzerinden ayrı belge onayıyla açılır. Uyuşmazlık için PDF başlığındaki esas ve karar numaraları ile tarih, Sayıştay için ayrıntı sayfasındaki daire, karar numarası ve tarih denetlenir. AYM bireysel başvurularında otomatik atıf, başvuru numarasını `kararNo` alanında taşır. `esasNo` bu başvurularda isteğe bağlıdır.

`source=kanun` ile başlık, kanun numarası veya `6098 madde 49` biçiminde madde adresi kullanın. Başlık araması resmî Kanunlar formuna gider. Madde araması seçili numaranın PDF’ini doğrular ve metin, PDF sayfa aralığı, madde adresi ve hash döndürür. Başlıkla başlayıp bir maddeye geçerken sonuçtan kanun numarasını alın ve ikinci sorguyu ayrıca onaylayın. `6098 geçici madde 2` ve `m.` kısa yazımı da tanınır. `effectiveOn` için tarih doğrulanamadı durumu döner.

Aynı araçta `filters.searchIn` ile başlık için `title`, ifade için `content`, tek kanunda konu araması için `topic` seçilir. Varsayılan `title`. `filters.legislationType` değerleri `kanun`, `yonetmelik`, `kurum-yonetmeligi`, `universite-yonetmeligi`, `bakanlar-kurulu-yonetmeligi`, `cumhurbaskanligi-yonetmeligi`, `teblig` ve `tuzuk`. Varsayılan `kanun`. İki seçim de yerel onaya ve önbellek anahtarına dahildir.

```json
{"source":"kanun","query":"temerrüt faizi","filters":{"searchIn":"content"}}
```

```json
{"source":"kanun","query":"beslenme bildirimi","filters":{"searchIn":"content","legislationType":"teblig"}}
```

İçerik araması, resmî dizinin eşleşen belge künyelerini ve bağlantılarını döndürür. Eşleşen madde veya paragrafın konumu resmî sonuçta verilmediğinde üretilmez. İkincil mevzuat sonuçlarında belge türü `legislationType` alanında gösterilir. [Tam ağ isteği envanteri](../ag-istekleri.md)

### Tek kanun içinde madde bulma

“HMK’da bozma sebepleri hangi maddede?” sorusunda `public_source_list` çevrimdışı olarak aşağıdaki aramayı önerir.

```json
{"source":"kanun","query":"bozma sebepleri","filters":{"searchIn":"content","lawNumber":"6100"}}
```

Aramayı onayladığınızda MCP resmî PDF’yi indirir, kanun numarasını doğrular ve madde konumlarını yerelde arar. Bu yolda siteye yalnızca PDF isteği gider. Kanun numarasını sorudan çıkarmak yerine konudan önerdiğinde araç kapsam uyarısı gösterir. Tüm kanunların künyelerinde arama yapmak için `lawNumber` filtresini kaldırabilirsiniz.

Madde numarasının hemen üstündeki kısa başlıklarda bulunan eşleşmeler önce gelir. Sonuçtaki `details.matchField` başlık için `caption`, gövde için `body` değerini alır. PDF düzeni başlık tespitini etkileyebilir. İlk sıradaki maddeyi ve diğer adayları resmî metinden kontrol edin. Örneğin 6100 sayılı Kanun’un 371. maddesi için `public_search` aracına `{"source":"kanun","query":"6100 madde 371"}` verin. Başlık eşleşmesi, aynı sözcüklerin madde gövdesinde de geçtiğini göstermez.

### Madde numarasını bilmeden konu arama

Örneğin “Konut kiralarında depozitonun üst sınırını hangi hüküm belirler?” sorusunu önce `public_source_list` ile planlayın. Önerilen kanun kapsamını kontrol ettikten sonra onaylı araç çağrısı şöyle olabilir.

```json
{"source":"kanun","query":"Konut kiralarında depozitonun üst sınırını hangi hüküm belirler?","filters":{"searchIn":"topic","lawNumber":"6098"}}
```

`topic` için kanun numarası gerekir. MCP resmî PDF’yi indirir. Soruyu yerelde Türkçe karakterleri ve sözcük başlarını karşılaştırarak işler. Örneğin depozito ile güvence terimlerini ilişkilendirir. Aynı kanunda seyrek geçen sözcüklere, başlıklara ve maddenin girişine daha fazla ağırlık verir. En çok 10 aday döndürür. `topic-caption` başlıkta da eşleşme bulunduğunu, `topic-body` gövdeden eşleşme geldiğini gösterir. Bu değerler birebir alıntı anlamına gelmez. Benzer sözcükler ve ortak başlıklar sıralamayı etkileyebilir. Adayı kanun ve madde numarasıyla yeniden açıp metni doğrulayın.

Konu araması için dış model gerekmez. Mevzuat sitesine yalnız PDF isteği gider. Diğer arama biçimlerinde sorgu metni siteye gidebilir. Genel katalogda ifade aramak istiyorsanız `searchIn` değerini `content` yapın ve `lawNumber` filtresini kaldırın.

### UYAP Mevzuat belge ve madde ağacı

`public_search` için `source: "uyap-mevzuat"`, `query` alanında resmî UYAP belge kimliği ve `filters.lawNumber` alanında kanun numarasını verin. UYAP Mevzuat bağlantısında kimlik `/mevzuat/` yolundan sonra gelir. Madde belirtmeden resmî madde dizini sayfalanır.

| İstenen sonuç | `filters` örneği |
|---|---|
| TBK 49–50 aralığı, belge kimliği `103273` | `{"lawNumber":"6098","articleFrom":"49","articleTo":"50"}` |
| TBK 49/2 | `{"lawNumber":"6098","articleFrom":"49","paragraph":2}` |
| HMK 119/1-a, belge kimliği `103103` | `{"lawNumber":"6100","articleFrom":"119","paragraph":1,"clause":"a"}` |
| TBK içinde ifade | `{"lawNumber":"6098","documentText":"ahlaka aykırı bir fiille"}` |

Ağaç ve belge istekleri ortak Bedesten bütçesinden geçer. `documentText` yerelde uygulanır. Metni eksik maddeler varsa doğrulanmış eşleşmeler `partial` durumu ve belirsiz toplamla döner. `sourceUpdatedAt`, UYAP kaydının güncellenme zamanıdır. Yürürlük tarihi için ilgili mevzuat sürümü ve yayım kanıtını birlikte kullanın.

### Kimlikle resmî künye ve önizleme

Her istek için sunucu argümanlarına `--approve-official` ve `{"source":"hudoc-metadata","identifier":"43835/11 ENG"}` biçiminde tek JSON argümanı ekleyin. Aynı durum dizini kullanılır. Onay kaynağa ve kimliğe bağlıdır. Başarılı tekrar oturum belleğinden döner.

| MCP aracı | Kaynak ve örnek kimlik |
|---|---|
| `public_article_metadata` | Onay kaynağı `dergipark`. Araçta `articleId` alanı, örnek `1633975`. |
| `public_eu_legislation_metadata` | Onay kaynağı `eurlex`. Araçta `identifier` alanı, örnek `32016R0679`. |
| `public_court_metadata` | `source=hudoc-metadata` için `43835/11 ENG`, `source=infocuria` için AB dava numarası `C-311/18` veya tam AB ECLI `ECLI:EU:C:2020:559`. |
| `public_official_preview` | `hudoc` belge kimliği, `kvkk` içerik/karar kimliği, `competition` karar GUID’si, `tbmm` kanun künyesi GUID’si, `tcmb-rates` için `2024-06-28 USD` veya `kik-decision-copy` için resmî karar bağlantısındaki 64 haneli onaltılık `KararId` değeri. |

`public_official_preview` karar ve özetlerde sınırlı önizleme döndürür. TBMM ve TCMB sonuçları yapılandırılmış künyedir. TCMB’nin canlı kabulü bu ortamda zaman aşımı nedeniyle açık. `node test-live-institutions.mjs ASSEMBLY STATE_DIRECTORY [source ...]` seçili resmî kaynakları dener.

KİK nüshası kararı, tarihi, belgede varsa İKN’yi, azami 12.000 karakterlik metin önizlemesini ve tam nüsha için resmî bağlantıyı döndürür. İstek sabit kamu sayfasına gider ve EKAP arama/bülten bütçesine dahildir. Yanıt biçimi tanınmadığında araç `source-changed`, ağ bağlantısı kurulamadığında `unavailable` döndürür. Oturum sonraki araç çağrılarını kabul eder.

### Doğrudan mahkeme araması

`public_search` ve `--approve-search` için `source` değerleri `aym-norm`, `aym-individual`, `uyusmazlik`, `sayistay-daire`, `sayistay-temyiz` ve `sayistay-genel`. `query` kamu arama ifadesidir. AYM normda sorguya esas numarası, bireysel başvuruda başvuru numarası da verilebilir. AYM ve Sayıştay sayfa numarasını destekler. Uyuşmazlık ilk sonuç sayfasını getirir ve kamu formunu açma/gönderme için iki ayrı bütçeli istek kullanır. Sonuçlarda künye ve resmî bağlantı yer alır. `node test-live-courts.mjs ASSEMBLY STATE_DIRECTORY [source ...]` seçili resmî mahkeme kaynaklarını dener.

Sayıştay kamu idareleri denetim raporları için `source: "sayistay-audit"`, `query` alanında kurum adı ve `filters` içinde `auditCategory` (`genel-butce` veya `belediye`) ile sayısal `auditYear` verin. Örneğin `{"source":"sayistay-audit","query":"Etimesgut Belediyesi","filters":{"auditCategory":"belediye","auditYear":2024}}`. Eşleşen tek rapor için liste, rapor sayfası ve sayfada yayımlanmış PDF aynı kaynak bütçesinden sırasıyla açılır. PDF doğrulanırsa künye, SHA-256 ve bulunan ilk bulgu ile görüşün fiziksel PDF sayfası döner. Rapor sayfası veya PDF açılmazsa resmî künye ve rapor bağlantısı `partial` durumuyla döner.

### Seçili kurum yayımları

| Kaynak | `public_search` örneği | Dönen kanıt |
|---|---|---|
| Tüketici Konseyi | `{"source":"consumer-council","query":"toplantı 30"}` | Yıl, toplantı, toplantı tarihi, tutanak veya tavsiye ayrımı ve belge bağlantısı. Yıl tek başına da kullanılabilir. |
| MASAK kamu rehberleri | `{"source":"masak","query":"yetkili-muesseseler","filters":{"from":"2025-09-12","to":"2025-09-12"}}` | Altı resmî PDF’lik seçkide belge kodu, sektör, sürüm tarihi ve fiziksel sayfa. Katalogdaki PDF sürümü gösterilir. |
| Ödeme ve elektronik para mevzuatı | `{"source":"tcmb-payments","query":"2025-12-31","filters":{"issueNumber":33124}}` | 6493 sayılı Kanun, ilk yönetmelik ve seçili yönetmelik değişikliği için MBS/Resmî Gazete künyesi ve SHA-256. |
| Rekabet Kurumu karar araması | `{"source":"competition-decisions","query":"24-27/653-272"}` | Kurul karar künyesi ve resmî karar PDF’i. |
| KVKK karar özeti araması | `{"source":"kvkk-decisions","query":"2022/1358"}` | Kurumun yayımladığı karar özeti ve karar künyesi. |
| GİB vergi belgeleri | `{"source":"gib","query":"193","filters":{"lawNumber":"193"}}` | Seçili vergi belgelerinde belge türü, sayı, tarih ve doğrulanabilen metin. |
| BTK Kurul kararı | `{"source":"btk","query":"2026/DK-ETD/217"}` | Belirtilen resmî listedeki eşleşen kararın sayısı, tarihi ve PDF bağlantısı. |
| BDDK Kurul kararı | `{"source":"bddk","query":"11257"}` | Resmî Gazete serisi. Kurum yayımı için sorguda `kurum` öneki kullanılır. |
| KDK kararı | `{"source":"kdk","query":"2017/2171"}` | Başvuru numarasıyla arama. Dizin ayrı karar sayısını ve tarihi taşır. |
| TİHEK Kurul kararı | `{"source":"tihek","query":"2025/124"}` | Karar sayısı üzerinden yayımlanan nüsha. Kaynak beklemedeyse karar dizini bağlantısı döner. |
| TBB disiplin kararı | `{"source":"tbb","query":"2026/832"}` | Yayımda yer alan esas ve karar sayıları, tarih ve resmî karar bağlantısı. |
| HSK anonim disiplin kararı | `{"source":"hsk","query":"disiplin: 63 A-1"}` | Yayımlanan dizin etiketiyle arama. Maskelenen sayı ve tarih alanları boş kalır. |
| Kamu Görevlileri Etik Kurulu | `{"source":"public-ethics","query":"ihlal: 2022/18"}` | Yayımlanmış ihlal kararı. `ilke: 2024/108` ayrı ilke dizinini açar. |
| RTÜK Üst Kurul kararı | `{"source":"rtuk","query":"2026/42/4"}` | Yıl, toplantı ve karar sayısı. `ilke:` ile ayrı ilke dizini seçilir. |
| SEDDK Kurul kararı | `{"source":"seddk","query":"1399"}` | Kurul kararı. Diğer yayımlar için seri adı ve belge numarası kullanılır. |
| TÜRKPATENT bülten arşivi | `{"source":"turkpatent","query":"cografi-isaret:112"}` | Bülten sayısı, gün/ay ve sayfa. Örnek eski sayıyı resmî arşivden doğrular. [Kurum koşulları](https://www.turkpatent.gov.tr/kullanim-kosullari) |
| TÜRKPATENT coğrafi işaret sicili | `{"source":"turkpatent","query":"sicil:3069"}` | Resmî kayıt bağlantısındaki tekil kimlikle tescil künyesi. [Kaynak kullanım koşulları](https://ci.turkpatent.gov.tr/sayfa/kullan%C4%B1m-ko%C5%9Fullar%C4%B1) |
| SGK genelgesi | `{"source":"sgk","query":"2022/14"}` | Seçili kamu genelgesi, belge üzerindeki sayı ve tarih. |
| SGK KAYSİS genelge dizini | `{"source":"sgk","query":"dizin:2022/14"}` | Yayımlanan tablodan genelge künyesi. Tüm tablonun sayfalı görünümü için `dizin:*`. |
| İŞKUR yönetmeliği | `{"source":"iskur","query":"yonetmelik:aktif işgücü"}` | Kurumun kamu aktif işgücü dizini. |
| İŞKUR 2024/1 arşivi | `{"source":"iskur","query":"arsiv:2024/1"}` | Kurumun resmî arşiv ZIP’inden 2024/1 PDF’si seçilir. Kapak, onay, sayfa sayısı ve PDF SHA-256 doğrulanır. |
| KGK standart sürümü | `{"source":"kgk","query":"2025:BDS 700"}` | Set yılı ile standartta belirtilen dönem ayrı bilgiler. |
| TSPB genelgesi | `{"source":"tspb","query":"genelge:58"}` | Yayımlanan belge türü, sayı, tarih ve resmî bağlantı. |
| SPK ilke kararı | `{"source":"spk-ilke","query":"i-SPK 128.31.a"}` | İlke kararı, Kurul kararı ve haftalık bülten sayısı ayrı alanlarda. |
| YSK kararı | `{"source":"ysk","query":"2024/5"}` | Yayımlanan kararın seçili resmî nüshası. Portal doğrulaması tarayıcıda. |
| YSK · Resmî Gazete | `{"source":"ysk","query":"2026/109 \| 2026-03-03"}` | Tam karar numarası ve Resmî Gazete yayım günü. Fihrist künyesi ve bağlantısı döner. |
| YSK · yayım gününden keşif | `{"source":"ysk","query":"yayım: 2023-03-12"}` | O günün ana Resmî Gazete nüshasındaki YSK kararlarının künyeleri. Bir kararı ve ekini aynı fihrist bağlantısı yayımlıyorsa künye ek bilgisini de içerir. |
| YSK · mükerrer nüsha | `{"source":"ysk","query":"yayım: 2023-03-10","filters":{"supplement":2}}` | Seçilen mükerrer nüshanın fihristindeki YSK karar künyeleri ve belge bağlantıları. |
| YSK · kurum PDF’si | `{"source":"ysk","query":"2026/109 \| belge:58015403"}` | Yayımlanmış belge kimliği ile karar sayısını ve tarihini PDF’de doğrular, SHA-256 döndürür. |
| SBB yıllık programı | `{"source":"sbb-yillik","query":"2026"}` | Program yılı, varsa Resmî Gazete yayımı ve dosya özeti. |
| Adalet Bakanlığı AİHM yayımı | `{"source":"inhak-aihm","query":"6783/18"}` | Türkçe Bakanlık yayımı ve özgün karar bağlantısı ayrı. |
| AYM siyasi parti kararı | `{"source":"aym-political","query":"2026/63"}` | Siyasi parti karar bankasındaki ayrı karar türü. |
| Damping soruşturması | `{"source":"trade-remedy","query":"sorusturma:2026/22"}` | Ürün, ülke ve soruşturma açılışının Resmî Gazete künyesi. |
| Korunma önlemi | `{"source":"trade-safeguard","query":"onlem:2023/6"}` | Resmî önlem kaydı, ürün ve ülke kapsamı. |
| TİTCK düzenlemesi | `{"source":"titck","query":"yonetmelik:40405"}` | Yönetmeliğin yayım ve yürürlük tarihi ayrı alanlarda. |
| TİTCK kılavuz sürümü | `{"source":"titck","query":"kilavuz:KÜD-KLVZ-11"}` | Kurum onayı, duyuru, PDF kapağı ve revizyon çizelgesi karşılaştırılır. |
| CELLAR mevzuat nüshası | `{"source":"eu-legislation-text","query":"32016R0679 \| ENG"}` | CELEX veya ELI ve resmî dil nüshası. Mevcut EUR-Lex künye aracı da kullanılabilir. |
| TED ilanı | `{"source":"ted-notices","query":"pubno:70919-2026 \| cpv:72000000 \| country:BEL \| type:cn-standard"}` | Yayım numarası, CPV, ülke ve tür. Tarih aralığı için `from` ve `to`. |
| AB Komisyonu kartel kararı | `{"source":"eu-competition","query":"AT.40547"}` | Kamu kartel arşivindeki dosya, karar türü ve yayımlanmış gizli olmayan nüsha bağlantısı. |
| EDPB sicil kaydı | `{"source":"edpb-register","query":"18-5-5"}` | Ulusal karar ile varsa ilgili Kurul kararı ayrı bağlantılarda. |
| HUDOC-EXEC icra kaydı | `{"source":"hudoc-exec","query":"28749/18"}` | Başvuru numarası, yayımlanmış icra durumu ve doğrulanabilen Komite kararı. |
| Danıştay karar bülteni | `{"source":"danistay-bulletin","query":"2025-10/11"}` | Seçili PDF kapağı, sayı ve ay. İçtihadı birleştirme seçkisi için `1965-2024`. |
| AYM norm basın duyurusu | `{"source":"aym-norm-notice","query":"2025/156"}` | Duyuru ve karar tarihleri ayrı. KBB künyesi eşleşirse asıl karar bağlantısı doğrulanır. |
| AB Komisyonu antitröst açık verisi | `{"source":"eu-competition-data","query":"AT.40099","filters":{"from":"2018-07-18","to":"2018-07-18"}}` | Yerel açık veri nüshasında dosya ve karar tarihine göre künye ve varsa yayımlanan karar bağlantısı. |
| OHCHR komite kararı | `{"source":"ohchr-juris","query":"3761 \| CCPR/C/136/D/3730/2020"}` | Resmî kimlikle komite, bildirim no, ülke, tarih ve karar türü. |
| Hollanda ECLI künyesi | `{"source":"ecli-nl","query":"ECLI:NL:HR:2016:764"}` | Tam ECLI:NL ile künye ve varsa yayımlanan kararın bağlantısı. |
| Almanya federal ECLI künyesi | `{"source":"ecli-de","query":"ECLI:DE:BVerfG:2021:rs20210324.1bvr265618"}` | Tam ECLI:DE ile NeuRIS test portalındaki seçili federal karar künyesi ve HTML bağlantısı. |
| Avusturya VwGH ECLI künyesi | `{"source":"ecli-at","query":"ECLI:AT:VWGH:2025:RA2025200093.L00"}` | VwGH Ra/Ro karar ve ilke kimliği. RIS belgesi ve kaynak lisansı döner. |
| Hacettepe Üniversitesi tez künyesi | `{"source":"hacettepe-thesis","query":"11655/24961"}` | Üniversitenin açık OAI-PMH kaydından tez künyesi. |
| YÖK Ulusal Tez Merkezi | `{"source":"yok-thesis","query":"258146"}` | Tam tez numarası veya `başlık: Türk hukukunda karşılaştırmalı reklamlar` ile resmî anonim künye araması. Başlık kapsamı ilk sayfadan en çok 10 doğrulanmış eşleşmedir. |
| Ankara Üniversitesi tez künyesi | `{"source":"ankara-university-thesis","query":"20.500.12575/72813"}` | Üniversitenin OAI-PMH servisinden yayımlanmış tez künyesi. |
| Finlandiya üst mahkeme ECLI | `{"source":"ecli-fi","query":"ECLI:FI:KHO:2024:65"}` | KKO ve KHO’nun Finlex emsal karar sayfalarından künye ve sayfa özeti. |
| Finlex · Veri Koruma Ombudsmanı | `{"source":"finlex-privacy-decision","query":"2025/2443"}` | Fince Akoma Ntoso XML’inden karar künyesi ve SHA-256. |
| Finlex · Antlaşma Serisi | `{"source":"finlex-treaty","query":"2024/68"}` | Künye ve yayımlanan belgenin ayrı imza/yayım tarihleri. |
| Kocaeli satış duyuruları | `{"source":"kocaeli-sale-archive","query":"Kocaeli 1 \| 2025/26 \| 2026-02-17","page":10}` | Mahkeme, dosya ve yayımlanma günü. Arşiv sayfası zamanla kayabilir. |
| Dışişleri antlaşma araması | `{"source":"mfa-treaties","query":"Lozan"}` veya `{"source":"mfa-treaties","query":"88"}` | İlk on künye veya seçili resmî detay. Tevdi ve yürürlük ayrı. |
| ÇSGB Türkiye ILO listesi | `{"source":"ilo-tr-ministry","query":"C087"}` | Bakanlığın yayımladığı yürürlük listesinde tam kod ve künye. |
| Belçika Anayasa Mahkemesi ECLI | `{"source":"ecli-be","query":"ECLI:BE:GHCC:2022:ARR.014"}` | Fransızca resmî PDF’den karar/dosya sayısı, tarih ve SHA-256. |
| İsveç mahkeme yayımı | `{"source":"sweden-case","query":"55d7d92c-32df-4968-9df3-a346afe239e5"}` | Yayımlanmış tam UUID ile karar künyesi. ECLI, yayıncı alanı doluysa döner. |
| İtalya · COST açık veri veya Resmî Gazete | `{"source":"ecli-it","query":"ECLI:IT:COST:2024:192"}` veya `ECLI:IT:COST:2024:192 \| 2024-12-04 \| T-240192` | Tek ECLI mahkeme açık veri künyesini verir. Gazete girdisi ayrıca yayımlanmış tarihleri ve aynı resmî alandaki nüsha bağlantısını doğrular. |
| Birleşik Krallık madde nüshası | `{"source":"uk-legislation","query":"ukpga/2018/12/section/3 \| 2024-01-01"}` | Bir UK Public General Act maddesinin tarihli nüshası. Özgün nüsha için tarih yerine `original`. |
| HCCH Lahey statü tablosu | `{"source":"hcch-status","query":"24 \| TUR"}` | Türkiye işlemi, kayıtlı yürürlük tarihi ve varsa bildirim bağlantısı. |
| BM depoziter statüsü | `{"source":"un-treaties","query":"IV-11 \| TUR"}` | Çocuk Hakları Sözleşmesi Türkiye kaydı. CISG için `X-10`. |
| UNCITRAL CLOUT | `{"source":"uncitral-clout","query":"281"}` veya `{"source":"uncitral-clout","query":"CIGSLC:1139"}` | CISG, NYC, MAL, MLCBI, MLEC, MLES, LC, HR, MLICT, ECC, MLETR, MML ve CIGSLC dizinlerinde tam sayıyla künye, ilgili hükümler ve BM yayımı. |
| UNCITRAL · iflas yasama kılavuzu | `{"source":"uncitral-clout","query":"LGIL:211/2011"}` | Ulusal dava numarasıyla mahkeme, tarih ve resmî karar bağlantısı. Yayımcının `0` işareti CLOUT numarası olarak kullanılmaz. |
| UNCITRAL · İflas Yasama Rehberi | `{"source":"uncitral-clout","query":"LGIL:211/2011"}` | Ulusal dosya numarasıyla mahkeme, karar tarihi ve yayımcının bağladığı PDF. CLOUT numarası alanı boş kalır. |
| DTÖ uyuşmazlığı | `{"source":"wto-dispute","query":"DS583"}` | İstişare tarihi ve vaka özeti. Madde 25 için örnek `DS583 \| 583-13_e.pdf`. |
| ICSID kamu sicili | `{"source":"icsid-case","query":"ARB/15/31 \| award"}` | Sicilde yayımlanmış hakem kararı künyesi ve belge bağlantısı. |
| WIPO UDRP | `{"source":"wipo-udrp","query":"D2024-0001"}` | Kamuya yayımlanan panel kararı künyesi ve resmî PDF bağlantısı. |
| GovInfo yasa, teklif veya komisyon raporu | `{"source":"govinfo-publication","query":"CRPT-118hrpt888"}` | Tam MODS paketi. Yasa için `PLAW-118publ50`, teklif sürümü için `BILLS-118hr815ih`. Rapor varsa işaretli birincil teklifi taşır. |
| GovInfo Kongre tutanağı | `{"source":"govinfo-publication","query":"CREC-2024-04-23-pt1-PgS2943-8 \| BILLSTATUS-118hr815"}` | Tam tutanak bölümü. İsteğe bağlı teklif kimliği sadece yayımlanan atfı doğrular. |
| GovInfo Constitution Annotated | `{"source":"govinfo-publication","query":"GPO-CONAN-2026-SUPP"}` | Tam cilt veya ek kimliği, yayımlanan Senato belgesi atfı ve MODS SHA-256. |
| GovInfo Senato antlaşma belgesi | `{"source":"govinfo-publication","query":"CDOC-119tdoc2"}` | Senatoya sunulan belgenin tam paketi, resmî atıf ve yayım tarihi. |
| GovInfo teklif durumu | `{"source":"govinfo-bill-status","query":"BILLSTATUS-118hr815"}` | Sunum ve son işlem tarihi, yayımlanmış en güncel beş işlem ve varsa kamu yasası ilişkisi. |
| EPDK tarife kararı | `{"source":"epdk","query":"elektrik-tarife 7602"}` | Elektrik piyasası düzenleyici tarife serisinde karar sayısı ve tarihi. |

YÖK başlık sorgusuna `| yıl: 2010` veya `| yıl: 2009-2011`, `| tür: Yüksek Lisans` veya `| tür: Doktora`, `| dil: Türkçe` veya `| dil: İngilizce` eklenebilir. MCP aynı sorgudaki filtreleri resmî formda uygular ve dönen künyeden yeniden doğrular. İlk sayfada en çok 10 eşleşme döner.

YÖK canlı kabulünü `node test-live-publications.mjs ASSEMBLY STATE_DIRECTORY yok-thesis` ile çalıştırabilirsiniz. Test tam numarayı, başlığı, ayrıntılı filtreleri, boş sonucu ve tarayıcı yönlendirmesini sınar. Aynı MCP oturumundaki toplu çağrıda YÖK künyesinin e-Satış yönlendirmesiyle birlikte döndüğünü kontrol eder. `STATE_DIRECTORY` için diğer resmî denemelerde kullandığınız yerel ağ bütçesi dizinini seçin.

YÖK’ün izinli olarak işaretlediği tezin tam PDF’si, tez numarası ve yerel hedef için açık onayla komut satırından kaydedilebilir. Başlık resmî künye ve PDF kapağında eşleştirilir. Komut 24 MiB’ye kadar PDF kabul eder ve yeni bir dosya adı gerektirir. Sonuç yalnız sayfa sayısı, bayt ve SHA-256 kanıtı içerir. YÖK’ün araştırma ve yeniden kullanım koşulları geçerlidir. [YÖK yasal uyarısı](https://tez.yok.gov.tr/UlusalTezMerkezi/dosyalar/yasalUyari.pdf)

```powershell
acik-dava-hukuk yok-thesis-pdf-download --state-directory 'C:\HukukMcp\durum' --approve-thesis 258146 --approve-save 'C:\HukukMcp\258146.pdf'
```

Rekabet Kurumu ve KVKK aramasında konu ifadesi ve `page` de kullanılabilir. İsteğe bağlı `from` ve `to` karar tarihi alanları dönen sayfayı daraltır. Tam numara eşleşmesinde bağlantılı belge künyesi resmî nüshadan doğrulanır.

AB Komisyonu antitröst ve kartel verisini açıkça yenilemek için aşağıdaki komutu yerel mutlak bir dizinle çalıştırın. MCP’yi aynı `--state-directory` ile başlatın ve dosya numarasına göre aramayı normal yerel sorgu onayıyla açın. Yenileme resmî dosyayı ortak hız sınırıyla indirir ve doğrulanmış önceki nüshayı yeni nüsha hazır olduğunda değiştirir. MCP araması yerel nüshayı kullanır. [Komisyon açık veri koşulları](https://competition-policy.ec.europa.eu/about/news/dg-competitions-case-data-available-open-data-2025-03-18_en)

```powershell
acik-dava-hukuk competition-data-refresh --state-directory "C:\HukukMcp\state"
```

### Yerel TİHEK karar künyesi

`tihek-decision-preview` açıkça seçilen yerel PDF’nin ilk sayfasında kurum adı, karar sayısı ve toplantı tarihini doğrular. Kullanıcının verdiği resmî PDF bağlantısını ve yerel dosyanın SHA-256 özetini döndürür. Resmî bağlantıyla bayt eşitliği için ayrıca karşılaştırma gerekir. Komut ağ isteği yapmaz.

~~~powershell
acik-dava-hukuk tihek-decision-preview --approve-pdf 'C:\Hukuk\karar.pdf' --source-pdf 'https://www.tihek.gov.tr/public/images/kararlar/e8sgoe.pdf' --decision 2025/124 --meeting-on 2025-03-12
~~~

### Yerel UYAP satış ilanı künyesi

`uyap-sale-notice-preview` açıkça seçtiğiniz Örnek 53 PDF’sinde satış merciini, dosya numarasını ve iki artırma aralığını doğrular. Çıktı yerel SHA-256 özetini de içerir. Güncel ihale durumu için resmî portalı kullanın. [Örnek resmî duyuru](https://webdosya.csb.gov.tr/v2/sakarya/2026/02/EK-3-1-20260209121316.pdf)

~~~powershell
acik-dava-hukuk uyap-sale-notice-preview --approve-pdf 'C:\Hukuk\satis-ilani.pdf' --issuer 'Sakarya Sulh Hukuk Mahkemeleri Satış Memurluğu' --case 2025/130
~~~

### Yerel OKAS sözlüğü

`okas-dictionary-preview` Sağlık Bilimleri Üniversitesinin yayımladığı arşiv sözlüğünden tam kodla satır seçer. Komut, seçilen PDF’nin hash’ini bilinen arşiv nüshasıyla eşleştirir. Kod açıklamasını, alım türünü, fiziksel PDF sayfasını ve arşiv SHA-256 özetini döndürür. Güncel EKAP kodları ayrıca kontrol edilmelidir. [Üniversite arşivi](https://sgdb.sbu.edu.tr/yardimci-bilgiler/dogrudan-temin-4734-22-d-ve-pazarlik-usulu-4734-21-f-percent10-limit-takibi/)

`ekap-direct-procurement-preview --approve-pdf <yerel-PDF> --dtn 26DT1080824` seçilen resmî EKAP PDF çıktısını yerelde okur. İlk sayfada tam DTN, teklif son tarihi ve yayımlanan OKAS kodunu doğrular. [Doğrulanan kamu PDF’i](https://files.mku.edu.tr/uploads/website/files/19c8eb3161d94d18ad353e5dedddbdbd.pdf)

`public_search` için `{"source":"ekap-tenders","query":"edevlet: 2023/22977"}` tam İKN’nin kamuya açık e-Devlet ilan kronolojisini getirir. Ön ilan, ihale ilanı ve iptal tarihleri ayrı kartlardır. [Örnek resmî kronoloji](https://www.turkiye.gov.tr/kik-ihale-sorgula?asama=detay&kayitNo=2023%2F22977)

~~~powershell
acik-dava-hukuk okas-dictionary-preview --approve-pdf 'C:\Hukuk\ortakkamualimlarisozlugu-74f81dc6.pdf' --code 454541001
~~~

### Yerel EKAP doğrudan temin PDF’si

`ekap-direct-procurement-preview` elle seçilen yerel EKAP PDF’sinin ilk sayfasından tam DTN, duyuru türü, fiziksel sayfa ve SHA-256 özetini doğrular. İlk duyuruda OKAS kodu ve teklif son zamanı, sonuç duyurusunda yayımlanan alım zamanı döner. Metin katmanında rakam ile harf karıştığında künye doğrulanamaz. Komut yalnız açılan nüshayı okur. [İlk duyuru](https://files.mku.edu.tr/uploads/website/files/19c8eb3161d94d18ad353e5dedddbdbd.pdf) · [Çınar İlçe MEM sonuç duyurusu](https://cinar.meb.gov.tr/meb_iys_dosyalar/2024_10/02214509_dosyadetaygosterservlet.pdf)

~~~powershell
acik-dava-hukuk ekap-direct-procurement-preview --approve-pdf 'C:\Hukuk\ekap-duyuru.pdf' --dtn 26DT1080824
acik-dava-hukuk ekap-direct-procurement-preview --approve-pdf 'C:\Hukuk\ekap-sonuc.pdf' --dtn 24DT1269314
~~~

### Yerel Denizli Büyükşehir Belediyesi ihale ilanı

`denizli-tender-notice-preview` tarayıcıdan HTML olarak kaydettiğiniz bir Denizli Büyükşehir Belediyesi hizmet alımı ilanını açar. Tam İKN’yi denetler ve ihale saatiyle son teklif saatini ayrı alanlarda döndürür. Son teklif zamanı, açıkça yazılmış bir tarih alanından ya da tekliflerin ihale saatine kadar gönderileceğini belirten maddeden alınır. Bu kanıt eksikse `submissionDeadlineLocal` ve `submissionDeadlineEvidence` alanları `null` döner.

Komut seçtiğiniz dosyanın SHA-256 özetini ve verdiğiniz resmî ilan bağlantısını döndürür. Çevrimdışı çalışır ve ilan gövdesini çıktıdan çıkarır. Bu komut tekil Denizli hizmet alımı ilanı içindir. [Doğrulanan resmî ilan](https://www.denizli.bel.tr/haber-detay-25740?tip=ihale)

~~~powershell
acik-dava-hukuk denizli-tender-notice-preview --approve-html 'C:\Hukuk\denizli-ihale.html' --source-url 'https://www.denizli.bel.tr/haber-detay-25740?tip=ihale' --ikn 2026/2311312
~~~

### Yerel İtalya Anayasa Mahkemesi ECLI

`italy-ecli-preview` kullanıcının seçtiği resmî dönem arşivi ya da tek yıllık ZIP içinden tam ECLI ile karar künyesini seçer. Arşiv diske açılmaz. Çıktı karar ve kaleme bırakılma tarihlerini, yıllık XML SHA-256 özetini, resmî bağlantıyı ve varsa yayımcının tarih çelişkisini içerir. Komut karar gövdesini döndürmez. [Açık veri ve CC BY-SA 3.0 koşulları](https://dati.cortecostituzionale.it/Scarica_i_dati/Scarica_i_dati)

~~~powershell
acik-dava-hukuk italy-ecli-preview --approve-archive 'C:\Hukuk\CC_OpenPronunce_2001_oggi.zip' --ecli ECLI:IT:COST:2024:192
~~~

### Yerel TÜRKPATENT bülten kapağı

`turkpatent-bulletin-preview` mutlak yoluyla onaylanan marka veya tasarım PDF’sinin ilk sayfasında sayı ve yayım tarihini denetler. Logo ve seri başlığı görsel olan tasarım bülteninde üçüncü sayfadaki resmî içindekiler denetlenir. Bu biçimdeki marka bülteninde içindekiler ve yedinci sayfanın yayımlayıcı altbilgisi kapaktaki sayı ve tarihle eşleştirilir. Araç, 512 MiB’ye kadar olan yerel PDF’nin künyesini ve SHA-256 özetini döndürür. Gerekli metin kanıtı eksik veya çelişkiliyse inceleme hatası verir. [Resmî arşiv](https://www.turkpatent.gov.tr/tr/bultenler)

```powershell
acik-dava-hukuk turkpatent-bulletin-preview --approve-pdf 'C:\Belgeler\tasarim-496.pdf' --series tasarim --issue 496 --published-on 2026-11-09
```

### Yerel Ticaret Sicili Gazetesi PDF’i

TOBB portalındaki ücretsiz gazete görüntülemesi oturum gerektirir. Kullanıcı kendi PDF’ini yerelde seçip sayı, yayım tarihi, basılı sayfa ve ilan sıra numarasını terminalde önizleyebilir. [TOBB ücretsiz sorgu ekranı](https://www.ticaretsicil.gov.tr/?id=3&pageID=39)

```powershell
'{"issueNumber":10063,"publicationDate":"2020-04-21","printedPage":281,"noticeNumber":5645}' |
  acik-dava-hukuk trade-registry-preview 'C:\Belgeler\gazete.pdf' --prepare-approval
```

Önizlemedeki `approval` nesnesini, paylaşımı onaylıyorsanız seçtiğiniz yerel bir JSON dosyasına kaydedin. MCP sunucusunu `--approve-trade-registry <yerel-onay.json>` ile başlatıp `public_trade_registry_read` aracını boş parametreyle çağırın. Onay on dakika ve süreç başına bir kullanım için geçerlidir. MCP dosya özetini yeniden denetler ve yalnız eşleşme künyesini döndürür.

`public_search` içinde `ekap-direct-procurement`, `manual-source` sonucu ile klasik arama ekranını, EKAP v2’deki pilot duyuru ekranını ve arama adımlarını verir. EKAP v2 güvenlik kontrolü gösterdiğinde aramayı tarayıcıda yapın. Kurumun yayımladığı duyuru ve sonuç, alım kartındaki **Duyuru Bilgileri** bölümünde açılır. [EKAP v2 Doğrudan Teminler](https://ekapv2.kik.gov.tr/ekap-dt/search) · [KİK duyuru ekranı kılavuzu](https://dosyalar.kik.gov.tr/genel/IhaleGovTr/Link/dogrudan-temin-duyuru-ekranina-iliskin-kilavuz.pdf)

Yargıtay portalı için `yargitay-portal`, Danıştay portalı için `danistay-portal`, UYAP Emsal için `uyap-emsal`, Kanun Yararına Bozma için `kyb` kullanın. `yargitay` ve `danistay` Bedesten arama kapsamları olarak kullanılabilir. Yargıtay, Danıştay ve UYAP Emsal’de esas/karar numarası ve tarih aralığı sunucuya gönderilir. Danıştay ve UYAP Emsal ortak Bedesten form servisinin ilk sonuç kümesini getirir. Daire filtresi dönen sayfada doğrulanır. Yargıtay portalı ve KYB sayfalama destekler. KYB formu ile sonuç listesi iki bütçeli istektir. Portal doğrulama isterse işlem durur.

`public_read` için aramada çıkan tam kimliği `--approve-read` ile ayrıca onaylayın ve yeni oturumun ilk aramasında seçili kararı tekrar görüntüleyin. Yargıtay kendi tekil karar servisini, Danıştay ve UYAP Emsal ortak Bedesten karar servisini, AYM kendi kamu karar servisini kullanır. Araç aramada gösterilen künye ile gelen kararın kimliğini karşılaştırır. Kimlik veya kaynak yanıtı doğrulanamazsa yapılandırılmış hata ve resmî bağlantı döner. `node test-live-read.mjs ASSEMBLY STATE_DIRECTORY [source ...]` seçili kamu kararlarını dener.

Kullanıcının elinde resmî Bedesten bağlantısı ve tam künye varsa `--approve-bedesten-reference` ile tam `id`, `court`, `esasNo`, `kararNo` ve ISO `date` taşıyan tek bir JSON argümanı verebilir. `public_read` yalnız bu kimliği Bedesten üzerinden okur. Asıl metindeki karar başlığı ve hüküm tarihi onaylı künye ile eşleşirse metin ve atıf girdisi döner. Kaynak başına bekleme süresi bu çağrıda da geçerlidir.

Stdio kabul testini proje dizininde `node test-stdio.mjs` ile çalıştırabilirsiniz. Node.js yalnız test için gerekir. Farklı bir derleme konumu kullanıyorsanız DLL yolunu teste tek argüman olarak verin.

### Resmî Gazete ve TBMM araması

| Kaynak | `public_search` örneği |
|---|---|
| Resmî Gazete | `{"source":"resmigazete","query":"2026-10-27","filters":{"issueNumber":33413,"supplement":1}}` |
| TBMM teklif | `{"source":"tbmm-teklif","query":"2/2239"}`. İfade de kullanılabilir. |
| TBMM gerekçe | `{"source":"tbmm-gerekce","query":"cc07c843-0c29-4bf5-9187-019054a60bee","filters":{"rationaleText":"eğitim sistemimizin"}}` |
| TBMM tutanak | `{"source":"tbmm-tutanak","query":"öğretmenlik mesleği","filters":{"period":28,"from":"2024-06-01","to":"2024-07-31"}}` |

Resmî Gazete’de mükerrer belirtilmezse ana sayı aranır. Tarihsel arşive yalnız sayı ile bakmak için `query` alanına sayıyı yazın. Teklif araması güncel dönemin sonuç tablosunu kullanır. Gerekçe araması teklif kaydındaki PDF’nin metin katmanında yapılır. `rationaleText` yerelde kalır. Doğrulanabilir bir gerekçe bölümü çıkmazsa künye ve resmî PDF bağlantısı `rationale-text-unverified` durumuyla gelir. Tutanakta dönem seçilmezse 28 kullanılır. `node test-live-legislation.mjs ASSEMBLY STATE_DIRECTORY [case ...]` canlı kabul örneklerini çalıştırır.

| Kaynak | `public_search` örneği |
|---|---|
| TBMM esas komisyon raporu | `{"source":"tbmm-komisyon","query":"143","filters":{"period":28}}` |
| Tarihsel hüküm | `{"source":"mevzuat-surum","query":"6100 madde 127","filters":{"effectiveOn":"2020-07-27"}}` |
| Kaynak yıllarıyla tarihsel hüküm | `{"source":"mevzuat-surum","query":"6100 madde 43","filters":{"effectiveOn":"2024-06-01"}}` |
| Resmî Gazete değişiklik zinciri | `{"source":"resmigazete-zincir","query":"6100 madde 346"}` |

Doğrulanan bir tarihsel hükmü çevrimdışı aramak için kullanıcı onayıyla yeni bir yerel derleme dizini oluşturun. Örnek HMK 43/2’nin 1 Haziran 2024 sürümünü doğrular, kaynak ve metin özetiyle birlikte kaydeder.

~~~powershell
acik-dava-hukuk history-corpus-save --state-directory 'C:\Hukuk\state' --approve-output 'C:\Hukuk\hmk43-20240601' --query '6100 madde 43' --effective-on 2024-06-01
~~~

Kaydetme sonucundaki `public-index.json` dosyasını `--public-index-manifest` ile açın. `public_local_search` için `sourceLabel` değeri `Tarihsel mevzuat`. Çevrimdışı kullanım için ağ durum dizini gerekmez. Derleme, doğrulanan kaynaklar ve tarihlerle sınırlıdır. Yeni sürüm ayrı kullanıcı onayı ve hedef gerektirir.
| Kanun PDF’sinde madde konumu | `{"source":"kanun","query":"Kusurlu ve hukuka aykırı","filters":{"searchIn":"content","lawNumber":"6098"}}` |

Tarihçe [katalogla](../mevzuat-tarihce-katalogu.json) sınırlıdır. İlk kapsam HMK 127/1 ve 346/2. Sonuç kabul, yayım, yürürlük ve varsa geçiş bilgisini ayrı alanlarda verir. `textEvidenceUrl` doğrulamada kullanılan metne gider. Değişiklik zincirinde ilk yayım Resmî Gazete HTML nüshasından, değişiklik hükmü TBMM metninden ve değişiklik sayısı Resmî Gazete PDF künyesinden doğrulanır. `sha256` kaynak yanıtını, `details.passageSha256` dönen pasajı doğrular. Katalog dışında veya metin kanıtında uyuşmazlık olduğunda `needs-review` döner.

Mevzuat türü alanında `cumhurbaskanligi-kararnamesi`, `kanun-hukmunde-kararname` ve `mulga-kanun` da kullanılabilir. Mülga kayıtlar kendi belge türü ve resmî künye adresiyle döner.

Önceden elde ettiğiniz Judilibre karar JSON’unu `judilibre-decision-preview` ile yerelde doğrulayın. Bir karar veya tek dışa aktarım paketi içinden açıkça verilen Cour de cassation kimliği seçilir. Çıktı karar tarihi, dosya numarası, yayımlanmışsa ECLI ve dosyanın SHA-256 özetini içerir. Komut ağ isteği yapmaz ve karar gövdesini çıktıya eklemez. [Judilibre API tanımı](https://www.data.gouv.fr/dataservices/api-judilibre)

~~~powershell
acik-dava-hukuk judilibre-decision-preview --approve-json 'C:\Hukuk\judilibre-decision.json' --id 5fca7d162a251e6bf9c78514
~~~

DILA CASS için `dila-cass-decision-preview` ile onaylı yerel XML veya tek bir resmî `.tar.gz` arşivi kullanın. Tek gzip üyeli arşiv akış halinde okunur ve gzip sonundaki CRC-32 ile açılmış bayt sayısı doğrulanır. Komut tam karar kimliğini, tarih, daire, dosya numarası ve seçili XML’in SHA-256 özetini döndürür. [DILA CASS veri kümesi](https://www.data.gouv.fr/datasets/cass)

~~~powershell
acik-dava-hukuk dila-cass-decision-preview --approve-xml 'C:\Hukuk\JURITEXT000055128152.xml' --id JURITEXT000055128152
acik-dava-hukuk dila-cass-decision-preview --approve-cass-archive 'C:\Hukuk\CASS_20261124-221545.tar.gz' --id JURITEXT000055128152
~~~

Fransa DILA LEGI için önceden elde ettiğiniz madde XML’lerini `legi-article-preview` ile önizleyin. Her dosya mutlak yoluyla ayrı onaylanır. Komut en fazla sekiz XML okur ve ağ isteği ya da dosya yazma işlemi yapmadan tarihli madde metnini, sürüm sınırlarını ve SHA-256 özetini yazdırır. Bitiş günü sonraki sürüme aittir. Eksik sürümün kimliği hatada bildirilir. [DILA veri kümesi](https://www.data.gouv.fr/datasets/legi-codes-lois-et-reglements-consolides)

~~~powershell
acik-dava-hukuk legi-article-preview --approve-xml 'C:\Hukuk\LEGIARTI000017868542.xml' --article LEGIARTI000017868542 --effective-on 2015-01-15
~~~

`--approve-legi-archive` aynı sorguyu, özgün dosya adıyla indirilen tek gzip üyeli yerel DILA `.tar.gz` arşivinde çalıştırır. Arşiv akış halinde okunur, gzip sonundaki CRC-32 ile açılmış bayt sayısı doğrulanır ve içerik diske açılmaz. Seçilen kaynak ve sürüm XML’lerinin SHA-256 özeti, arşiv adı ve bu addan türetilen zaman damgası ile DILA bağlantısı döner. Günlük pakette ilgili iki sürüm birlikte bulunmayabilir. Komut birden fazla paketi birleştirmez. Sıkıştırılmış dosya sınırı 2 GiB, seçilen XML sınırı 1 MiB’dir. Açılmış akış ve TAR üyesi sınırı günlük arşiv için 16 GiB ve 5 milyon, resmî LEGI tam stoku için 24 GiB ve 8 milyondur. [DILA arşivi](https://echanges.dila.gouv.fr/OPENDATA/LEGI/) · [Yeniden kullanım koşulları](https://echanges.dila.gouv.fr/OPENDATA/LEGI/DILA_LEGI_Presentation_20170824.pdf)

~~~powershell
acik-dava-hukuk legi-article-preview --approve-legi-archive 'C:\Hukuk\LEGI_20261108-210452.tar.gz' --article LEGIARTI000006832870 --effective-on 2010-07-14
~~~

### KİK ve EKAP aramaları

TED’in resmî CPV listesini HTML olarak kaydettiyseniz `ted-cpv-preview` ile sekiz haneli kodu çevrimdışı doğrulayın. Komut listede beyan edilen sürümü, İngilizce açıklamayı ve yerel dosyanın SHA-256 özetini döndürür. Kaynak AB sınıflamasıdır. [TED CPV listesi](https://docs.ted.europa.eu/eforms/latest/reference/code-lists/cpv.html)

~~~powershell
acik-dava-hukuk ted-cpv-preview --approve-html 'C:\Hukuk\cpv.html' --code 60170000
~~~

| Kaynak | `public_search` örneği |
|---|---|
| KİK Kurul kararı | `{"source":"kik-decisions","query":"2026/UM.IV-2866"}` |
| e-Devlet Kurul kararı | `{"source":"kik-decisions","query":"edevlet: 2026/UM.IV-2866"}` · yayımlanan numara, tarih ve idare künyesi. |
| EKAP ihale ilanı | `{"source":"ekap-tenders","query":"2026/1621650"}` |
| EKAP yayımlanmış tekil ihale | `{"source":"ekap-tender-detail","query":"İKN \| IdareId \| IhaleId"}` · iki kimliği yayımlanan Bir Bakışta İhale bağlantısından alın. |
| Diyarbakır İl MEM doğrudan temin | `{"source":"meb-direct-procurement","query":"26DT1643852"}` · seçili iki resmî duyuru künyesi. |
| İnebolu Adliyesi tarihsel satış ilanı | `{"source":"inebolu-sale-archive","query":"2022 \| 2022/29"}` · 2020–2022 arşivlerinden künye ve PDF bağlantısı. |
| Kamu İhale Bülteni | `{"source":"ekap-bulletin","query":"2026-11-26"}` resmî tarayıcı ve yerel PDF arama yolunu gösterir. Seçili nüshayı onaylı kamu indeksine alın ve `public_local_search` kullanın. |

Bülten aramasında tür `mal`, `yapim`, `hizmet` veya `danismanlik` olabilir. İlan ve sonuç PDF’leri ayrı künyelerle döner. `filters.ikn` verilince İKN PDF metin katmanında yerelde aranır. `details.noticeType` ön ilan, ilk ilan, düzeltme, iptal, sonuç veya doğrulanamadı durumunu taşır. `matchPage` ilan kanıtının fiziksel PDF sayfasıdır. Daha önceki bir sayfada yalnız İKN göndermesi varsa `referencePage` alanında verilir. Bir bölümde 450 sayfalık tarama sınırı aşılırsa doğrulanmış eşleşmeler `partial` durumuyla döner ve toplam bilinmeyen olarak işaretlenir. Eşleşme doğrulanamazsa `needs-review` döner. Kurul kararı ve ihale ilanı için canlı arama kabulü EKAP v2’nin HTTP 429 yanıtı nedeniyle açık. Her EKAP alan adı kendi bekleme süresine tabidir.

### Kurum bültenleri ve Hakem Karar Dergisi

| Kaynak | `public_search` örneği |
|---|---|
| SPK | `{"source":"spk","query":"2026/86","filters":{"bulletinText":"sermaye artırımı"}}` |
| Reklam Kurulu | `{"source":"advertising-board","query":"373","filters":{"bulletinText":"iletişim hizmetleri"}}` |
| Sigorta Tahkim E-Bülteni | `{"source":"insurance","query":"67","filters":{"bulletinText":"Hakem Listesi"}}` |
| Sigorta Tahkim Hakem Karar Dergisi | `{"source":"insurance","query":"66","filters":{"bulletinSeries":"hakem-karar-dergisi","bulletinText":"K-2026/343892"}}` |

SPK yıllık dizininde `page` portalın dizin sayfasını seçer. Reklam Kurulu toplantı sayısı, Sigorta Tahkim yayın sayısı ile aranır. Bülten içi ifade ve karar numarası yerelde aranır. Sonuç resmî PDF bağlantısını, SHA-256 ve varsa eşleşen PDF sayfalarını döndürür. Eski Word dosyaları ve görüntü tabanlı metinler bu PDF aramasının kapsamı dışındadır.

### Çok kaynaklı arama ve yeniden arama

Bir soruyu birkaç farklı ifadeyle araştırmak için `public_search_refine` aracına `"mode":"expand"` verin. İsteğe bağlı `topics` her turda ayrıca aranacak ifadeleri belirtir. Yanıttaki `arguments` ilk arama, `rounds[].arguments` ek arama çağrılarıdır. Yeni sorgu ilk sayfadan başlar. Esas/karar filtreleri, kesin mevzuat ve ihale kimlikleri korunur. İncelediğiniz turları aynı süreçte onaylamak için `--approve-search-batch` seçeneğini her tur için ayrı ayrı kullanabilirsiniz.

Bir toplu aramanın `continuation.arguments` alanı, devam sayfası olan kaynakların hazır `public_search_batch` girdisidir. Tamamlanan kaynaklar `exhausted` alanındadır. Yeni bir sayfa için izin eksikse araç `continuation.approvalArguments` ile onaylanacak kesin sayfayı gösterir. Kaynak beklemesi, tarayıcı erişimi ve yinelenen sayfa `deferred` altında görünür. Bu durumlardaki kaynaklar devam çağrısına otomatik eklenmez.

Sonuçsuz biten bir kaynak için `refinement`, aynı filtrelerle güvenli bir yeni ifade bulursa önceki ve yeni sorguyu verir. Sayfalama devam ediyorsa sıradaki sayfayı kullanın. `refinement.arguments` önceden onaylanmış yeni sorguları taşır. `refinement.approvalArguments` için ayrı onay gerekir. İsterseniz toplu aramada `"autoRefine":true` verin. MCP aynen önceden onaylanmış yeni sorguları ilk sayfada bir kez çalıştırır ve sonucu `refinement.executed` altında gösterir. Yayımcının bekleme süresi ve kaynak başına istek aralığı ek turda da geçerlidir.

Araştırmaya hangi kaynaklardan başlayacağınızı bilmiyorsanız, `public_source_list` aracına `{"query":"Yargıtay kira bedeli"}` verin. İsterseniz `intent` ile araştırma alanını belirtin. Bu çağrı ağ kullanmaz. Öneride her kaynağın kapsamı, filtreleri ve erişim biçimi görünür. `arguments` varsa yerel onayla `public_search_batch` girdisi olarak kullanılabilir. Kimlik, yerel belge veya tarayıcı gerektiren rotalar ayrıca gösterilir. Aracı boş çağırmak tam kataloğu getirir.

Arama, toplu arama, sorgu önizlemesi, karar okuma, kurum künyesi ve atıf doğrulama yanıtları MCP istemcisine `structuredContent` ile sunulur. Metin bloğu aynı JSON verisini içerir. `nextSearchArguments` doğrudan `public_search` girdisidir. Bir kayıtta `nextAction` varsa `tool`, `arguments` ve `coverage` alanları sonraki adımı ve sunabileceği kanıtı gösterir. `approvalFlag` ve `approvalArguments` gerekli yerel onayın kapsamını belirtir. Yerel belge yolu kullanıcı tarafından seçilir.

`public_search_batch` en çok on iki farklı kaynak için `searches` dizisi alır. Her eleman tekli `public_search` ile aynı kaynak, sorgu, başlangıç sayfası ve filtre sözleşmesini kullanır. Farklı alan adları paralel ilerler. Aynı alan adına giden çağrılar sıraya girer ve o alan adının kalıcı hız sınırına uyar. `Retry-After`, erişim kısıtı ve tarayıcı yönlendirmesi ilgili kaynak için döner. Önbellekteki tekrarlar ağsızdır.

`maxPages` her kaynak için başlangıç sayfası dahil aranabilecek sayfa sayısıdır. Varsayılanı 1, üst sınırı 10’dur. Örneğin `"maxPages": 3` ile arama, kaynak `hasMore` bildirdikçe en çok üç sayfa ilerler. İlk sayfada yerel filtreye uyan kayıt olmasa da devam sinyali değerlendirilir. Sayfaları ayrı ayrı `--approve-search` ile veya başlangıçta `--approve-search-batch` seçeneğine aynı toplu arama JSON’unu vererek birlikte onaylayabilirsin. Onay her sayfada kaynak, sorgu ve filtreyle eşleşir. Tarayıcıya yönlendirilen kaynak için ağ onayı gerekmez. Onaysız sayfa ağ isteği çıkarmadan `needs-review` döner. `runs` her denenen sayfayı kaynak ve sayfa sırasıyla gösterir, `cards` bütün başarılı sayfalardaki kayıtları tekilleştirir.

NORMLEX (`ilo`), WIPO Lex (`wipo-lex`) ve Congress.gov (`congress-bills`) sorguları resmî tarayıcı bağlantısı ve kullanım açıklaması döndürür. Türkiye ILO yürürlük listesi için `ilo-tr-ministry`, seçili BM tescilleri için `ilo-unts`, ABD teklif durumu için `govinfo-bill-status` ayrı onayla kullanılabilir.

NORMLEX yönlendirmesinde ILO’nun 2026 CEACR İngilizce raporu da yer alır. `ilo-ceacr-pdf-preview` açıkça seçilen resmî PDF nüshasının hash’ini ve Türkiye dizinini doğrular. C087, C098, C100, C111, C135 ve C151 için basılı sayfa, fiziksel PDF sayfası ve kaynak bağlantısı verir. Yıllık rapor yayımlanmış gözlemleri kapsar. Güncel ülke statüsü ve doğrudan talepler için NORMLEX ayrı kaynaktır. [ILO raporu](https://www.ilo.org/resource/conference-paper/ilc/ilc114/application-international-labour-standards-2026)

```powershell
acik-dava-hukuk ilo-ceacr-pdf-preview --approve-pdf 'C:\Belgeler\ceacr-2026-en.pdf' --convention C087
```

`ilo-unts` kaynağında `C058` veya `C059` Türkiye’nin tarihsel onayını gösterir. `C058 | denunciation` ve `C059 | denunciation` aynı BM tescilinden fesih bildirimi ile ülke bakımından hüküm gününü ayrı alanlarda döndürür. [BM C058 kaydı](https://treaties.un.org/Pages/showDetails.aspx?clang=_en&objid=0800000280161f39) · [BM C059 kaydı](https://treaties.un.org/Pages/showDetails.aspx?clang=_en&objid=080000028015c9a1)

Ulaşım, hız sınırı veya biçim değişikliği gibi kaynak hatalarında `guidance.sourceUrl` alanı doğrulanmış katalog adresini, `guidance.action` ise `browser-link` önerisini taşır. İlan.gov.tr ve UYAP e-Satış tekil veya toplu sorguda resmî tarayıcı bağlantısı verir. UYAP e-Satış ve YÖK için `guidance.instructions` resmî kılavuzu ve kısa tarayıcı adımlarını içerir. e-Satış ayrıca BİK’in anonim UYAP ilan kategorisine bağlanır. YÖK’ün onaylı numara ve başlık sorguları üç sabit HTTPS isteğinde tek kullanımlık anonim oturum açar. Diğer tez sorguları tarayıcıya yönlendirilir.

```json
{"searches":[{"source":"kanun","query":"6098 madde 49"},{"source":"bedesten","query":"kira bedeli"},{"source":"yargitay","query":"kira bedeli"}]}
```

`public_search_refine` aynı `searches` dizisini ve isteğe bağlı `focus` ile `mode` alır. `narrow` odak ifadesini ekler. `replace` serbest metni veya seçili belge içindeki arama ifadesini değiştirir. Kanun, madde, bülten ve ihale kimlikleri korunur. Tarayıcı yolundaki sorgular önizlemeye aynen taşınır. Değişen serbest sorgu ilk sayfaya döner. Önizlemedeki `arguments` yeniden aramada kullanılabilir. Sunucuyu yerel olarak başlatırken korunacak izinlere `localApprovalArgs` içindeki değişiklik izinlerini ekleyin. Önizleme kendi başına onay oluşturmaz.

Toplu aramanın `runs` alanı kaynak bazında sonuç, upstream toplam, sayfa, önbellek ve varsa hata/bekleme zamanı verir. Kartlar, aynı kaynak kimliğini veya Yargıtay ve Danıştay için kurum, daire, esas, karar ve tarih birlikte eşleşen künyeleri birleştirir. Kaynak bağlantıları ve belgeler `evidence` altında tutulur. Toplamlar dönen kayıtları ve tekil kartları ayrı gösterir.

`node test-live-research.mjs ASSEMBLY STATE_DIRECTORY` canlı toplu aramayı, ağsız önizlemeyi, yeni onay kontrolünü ve önbellek tekrarını sınar.

`node test-adaptive-search.mjs TEST_DLL` otomatik ek turu, onay sınırını ve tek tur davranışını sentetik yanıtlarla sınar. `node test-live-adaptive-search.mjs APP_DLL STATE_DIRECTORY` resmî TSPB arşivinde aynı akışı iki onaylı HTTPS isteğiyle doğrular.

### Atıf doğrulama

`public_citation_verify` tek çağrıda en çok altı künye alır. `decision` için aynı oturumdaki aramada gösterilen okunabilir kamu kararının kimliği ve `--approve-read` gerekir. Sonuç künyesinde daire, esas, karar ve ISO tarih bulunmalıdır. Önceki araç `citationVerifyArguments` veriyorsa bu girdiyi kullanın. `statute` için `--approve-search` ile tam kanun/madde sorgusu, tarihsel hüküm için aynı onaya `effectiveOn` filtresi gerekir. `eurlex` CELEX ve ELI adresini veya sonekini, `infocuria` ECLI ve AB dava numarasını kabul eder. Bu ikisi için `--approve-official` kullanılır. ELI adresi için yerel onayda `reg/2016/679/oj` gibi sonek kullanın.

Bir karar okunurken `nextReadArguments` varsa sonraki parçaya geçmek için doğrudan `public_read` girdisi olarak kullanılabilir. Okunan Bedesten kararının künyesi uygunsa `citationVerifyArguments` alanı, tek kararın `public_citation_verify` girdisini hazır verir.

Doğrulanabilir kanun maddesi sonuçlarında aynı alan tekli aramadan veya toplu aramanın ilgili `runs` satırından alınabilir. Tarihsel sonuçta istenen yürürlük tarihi ve kaynak özeti korunur. Künye araması, güncelliği doğrulanmamış çıktı veya doğrulanamayan madde bu alanı sunmaz.

~~~json
{"claims":[{"key":"madde","kind":"statute","identifier":"6098 madde 49"},{"key":"ab","kind":"eurlex","identifier":"32016R0679","language":"ENG"}]}
~~~

Her kontrol `verified`, `conflict` veya `unresolved` durumuyla gelir. Belge bağlantısı, görülen künye, metin kapsamı ve hash türü kaynak kanıtında yer alır. Gönderilen kısa pasaj kaynak metniyle yerelde karşılaştırılır. AB bağdaştırıcıları İngilizce künye bilgisi verir. `translationStatus` tam metin çevirisi için ayrı kanıt durumunu gösterir.

Zincir, gönderilmiş ve doğrulanmış belgeler arasındaki tanınan atıfları kaynak pasajıyla gösterir. `links` ile ayrıca kontrol edilecek yönlü bağlantılar seçilebilir. Metinde bulunamayan bağlantı veya kanıtı eksik künye `unresolved` durumuyla gelir. Döngüye ait kenarlarda `inCycle` yer alır. Her kenar, belgenin metinde hangi atfı yaptığını gösterir. Tarihsel sürümü doğrulamak için ayrıca `asOf` kullanılır.

`node test-live-citation.mjs ASSEMBLY STATE_DIRECTORY` Bedesten künyesini, kararın madde atfını, tarihsel maddeyi, CELEX/ELI/ECLI künyelerini ve çelişki davranışını hedef başına istek bütçesiyle sınar.

### Kalıcı kamu önbelleği ve yerel künye onayı

Stdio sunucusuna `--public-cache-directory <mutlak-yerel-dizin>` ekleyin. Önbellek, onaylı canlı arama ve okuma sonuçlarının künyelerini bu dizinde atomik olarak saklar. Dizin seçilmediyse kalıcı yazma devreye girmez. Belge gövdeleri, sorgular ve özel arşiv verileri önbelleğe yazılmaz.

`public_cache_list` ağsız çalışır ve isteğe bağlı `query` ile başlık, kaynak, daire ve künye alanlarını arar. En çok 100 künye döner. MCP Apps destekleyen istemciler en çok 20 kartı ve atlanan bozuk kayıt sayısını gösterebilir. `retrievedAt` kaynağın son gözlem zamanıdır. [MCP Apps kaynak ve araç bağlantısı](https://apps.extensions.modelcontextprotocol.io/api/documents/overview.html)

`public_local_reference` parametresizdir. Önce paketi yerelde önizleyin.

~~~powershell
$cache = 'C:\Hukuk\Kamu\onbellek'
$approvalFile = 'C:\Hukuk\Kamu\kunye-onayi.json'
$preview = dotnet HukukMcp.dll public-reference-preview $cache '2020/123' | ConvertFrom-Json
$preview.bundle
~~~

Seçimi inceledikten sonra onayı kendi yerel dosyanıza yazın ve istemcinin başlatma argümanlarına `--approve-local-reference` ile bu dosyanın mutlak yolunu ekleyin.

~~~powershell
$preview.approval | ConvertTo-Json -Compress | Set-Content -LiteralPath $approvalFile -Encoding utf8
~~~

Onay on dakika geçerlidir ve oturumda bir kez kullanılabilir. Dosyayı kaldırmak onayı iptal eder. Seçilen künyeler değişirse yeni önizleme gerekir. İki araç da canlı arama veya belge okuma izni oluşturmaz.

`node test-public-cache.mjs APP_DLL TEST_DLL` ayrı MCP süreçlerinde kalıcılık, bozuk kayıt, onay ve onarım senaryolarını sentetik kamu yanıtlarıyla sınar.

### Yerel belge araması

Kamu ve özel aramalar ayrı süreçlerde ve ayrı izin listeleriyle çalışır. Kamu için sunucuyu `--public-index-manifest <mutlak-dosya-yolu>` ile başlatıp `public_local_search` çağırın. Özel belgeler doğrudan yerel `private-local-search` komutundan aranır. Özel sorgu JSON olarak standart girdiden okunur.

~~~powershell
'{"query":"görev","mode":"lexical"}' | dotnet HukukMcp.dll private-local-search 'C:\Hukuk\Ozel\izinler.json'
~~~

Her izin listesinde `scope` alanı `public` veya `private` olur. `documents` dizisine açıkça seçilen her belge için eşsiz `id`, izin listesine göre göreli `path`, `title`, `sourceLabel` ve dosyanın `sha256` değeri yazılır. Kamu girdileri isteğe bağlı bir HTTPS `sourceUrl` içerebilir. Bağlantı ve etiket izin listesinden alınır. PowerShell’de dosya özetini `(Get-FileHash -LiteralPath 'C:\Hukuk\Kamu\metin.pdf' -Algorithm SHA256).Hash` ile alabilirsiniz.

~~~json
{"query":"görev","mode":"vector","limit":5,"sourceLabel":"Mevzuat"}
~~~

Varsayılan `lexical` Türkçe karakterleri katlayarak sözcük eşleştirir. `vector` üç karakterli dizilerin kosinüs benzerliğini, `exact` ise ifade sınırları içinde tam eşleşmeyi kullanır. Tüm modlar `modelEnabled: false` döndürür ve ağ isteği yapmaz. `sourceLabel` tam etikete, `sha256` onaylı belge özetine, `exact` modundaki `page` fiziksel PDF sayfasına sınırlar. Sayfa seçildiğinde karakter konumu o sayfanın çıkarılan metnine göredir.

EKAP bültenlerini tarih aralığında taramak için seçili resmî ZIP arşivlerini EKAP v2’deki Sorgulamalar sayfasının Kamu İhale Bülteni bölümünden indirin. PDF’leri özgün dosya adı ve SHA-256 özetiyle kamu izin dosyasına ekleyin. `sourceUrl` için güncel resmî ekranı veya önceki EKAP bülten adresini kullanın. [EKAP v2 sorgulamaları](https://ekapv2.kik.gov.tr/sorgulamalar) · [Önceki bülten adresi](https://ekap.kik.gov.tr/ekap/ilan/bultenindirme.aspx)

~~~json
{"query":"2023/22977","mode":"exact","bulletin":{"from":"2023-01-11","to":"2023-01-31"}}
~~~

Konu sorgusunda `mode` değeri `lexical` olur ve terimler aynı ilan gövdesinde aranır. Tarih aralığı iki uç dahil en çok 31 gün olabilir. İsteğe bağlı `bulletin.procurementType` yerel dosya adındaki alım türüne (`mal`, `yapim`, `hizmet`, `danismanlik`), `bulletin.bulletinSection` ise `ilan` veya `sonuc` nüshalarına sınırlar. Tarih bültenin yayım tarihidir.

`editions` hangi nüshaların ve sayfaların tarandığını, `uncoveredDates` seçimde okunabilen nüshası bulunmayan günleri, `partialDates` ise seçimde hem tarama yapılmış hem de eksik kalan nüshası bulunan günleri gösterir. Bir günde tarama yapılmış olması o günün tüm arşivinin kapsandığını göstermez. Sonuçlar İKN, ilan türü, fiziksel PDF sayfası ve belge özetini içerir.

Her kapsamda en çok 32 adet UTF-8 TXT, Markdown, DOCX ana metni veya metin katmanlı PDF desteklenir. Belge başına 4 MiB dosya ve 120.000 karakter indeksleme sınırı vardır. Dizin dışına çıkan yollar ve yeniden ayrıştırma noktaları reddedilir. İndeks bellekte tutulur. Bir belgenin iznini iptal etmek için izin listesindeki girdisini kaldırın. Bir sonraki sorgu listeyi yeniden okur ve kaldırılan girdiyi bellekten düşürür. Dosya değişirse yeni hash ile tekrar onaylanana kadar sonuçtan çıkarılır.

`node test-local-search.mjs ASSEMBLY` sentetik dosyalarla kamu stdio ve özel komut aramalarını, vektör seçimini ve açık oturumda kamu izninin iptalini sınar. C# testleri özel indeksin yeniden kullanımında iptali ve yeni hash ile yeniden indekslemeyi de sınar.

### Şifreli özel kasa ve MCP

Kasa, sizin seçtiğiniz klasörlerde açıkça listelenen belgelerin şifreli kopyasını saklar. Her dava için mutlak yerel klasör, her belge için göreli yol ve dosyanın SHA-256 özeti girilir. Dosyaları tarayıp otomatik ekleme yapılmaz. TXT, Markdown, DOCX ve metin katmanlı PDF desteklenir. Bir kasaya en çok 32 dava, toplam 32 belge ve 16 MiB kaynak dosya eklenir. Belge başına sınır 4 MiB’dir.

~~~json
{"cases":[{"id":"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa","title":"Örnek dava","folder":"C:/Hukuk/Secili","documents":[{"id":"bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb","title":"Dilekçe","path":"dilekce.docx","sha256":"<dosyanin-64-haneli-sha256-degeri>"}]}]}
~~~

`.advault` dosyası AES-256-GCM ile şifrelenir. Paroladan anahtar, rastgele salt ve 600.000 PBKDF2-HMAC-SHA256 turuyla türetilir. Parola yalnız kasa komutunu başlatan süreç ortamından alınır. Aşağıdaki örnekte PowerShell 7 parolayı maskeli okur. [Microsoft AES-GCM](https://learn.microsoft.com/en-us/dotnet/api/system.security.cryptography.aesgcm.encrypt?view=net-10.0) · [OWASP PBKDF2](https://cheatsheetseries.owasp.org/cheatsheets/Password_Storage_Cheat_Sheet.html#pbkdf2)

~~~powershell
$vault = 'C:\Hukuk\Ozel\dava.advault'
$selection = 'C:\Hukuk\Ozel\secim.json'
$env:ACIK_DAVA_VAULT_PASSWORD = Read-Host -MaskInput 'Kasa parolası'
$created = dotnet HukukMcp.dll private-vault-create $vault $selection | ConvertFrom-Json
~~~

Özel MCP’ye açacağınız davaları ayrı yerel izin dosyasında belirtin. `vaultId` ve `vaultRevision` ilk veya son başarılı yazma komutundan alınır.

~~~powershell
$scope = 'C:\Hukuk\Ozel\mcp-izni.json'
@{ vaultId = $created.vaultId; vaultRevision = $created.vaultRevision; caseIds = @('aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa') } |
  ConvertTo-Json -Compress | Set-Content -LiteralPath $scope -Encoding utf8
dotnet HukukMcp.dll private-vault-mcp $vault --private-vault-scope $scope --approve-private-mcp-output
~~~

İstemcinizi aynı komut ve argümanlarla çalıştırın. `--approve-private-mcp-output`, izinli belge metninin bağlanan istemciye verilebilmesi için açık kullanıcı onayıdır. Bu ayrı stdio profili `case_list`, `document_search`, `document_read` ve `petition_compare` araçlarını sunar. Dava izinleri ve kasa sürümü her çağrıda denetlenir. İzin dosyasını kaldırarak açık süreçteki erişimi iptal edebilirsiniz. `document_read` ilk parçadan sonraki çağrıda `nextOffset` ve aynı yanıttan `textHash` değerini ister.

Türkçe taramalar için özel kasa komutuna `--private-vault-ocr <mutlak-onay-dosyası>` ekleyin. Onay dosyasında güvenilir yerel Tesseract çalıştırılabilir dosyası ile `tur.traineddata` için mutlak yolları ve küçük harfli SHA-256 değerlerini belirtin. Motor, dil modeli ve motorun kendi DLL’leri ayrı yerel bileşenlerdir. MCP, onaylı kasanın metinsiz ve tek tam sayfa JPEG görüntüsü içeren sayfalarını bellekte dönüştürüp yerel motorun standart girdisine verir. Çıkarılan metin `pdf-ocr` olarak işaretlenir ve fiziksel sayfaya bağlanır. Dava ve çıktı izinleri aynen uygulanır. [Tesseract kurulum belgeleri](https://tesseract-ocr.github.io/tessdoc/Installation.html)

~~~json
{"enginePath":"C:/Hukuk/OCR/tesseract.exe","engineSha256":"<küçük-harfli-64-haneli-özet>","turkishModelPath":"C:/Hukuk/OCR/tessdata/tur.traineddata","turkishModelSha256":"<küçük-harfli-64-haneli-özet>"}
~~~

Seçilen klasörlerdeki dosya değişiklikleri şifreli kopyaya kendiliğinden yansımaz. Güncel SHA-256 ile seçim dosyasını yenileyip `private-vault-replace <kasa> <seçim> <beklenen-kasa-sürümü>` çalıştırın. Sonuçtaki yeni sürüm için MCP izin dosyasını güncelleyin. Örnek oturum bitince `Remove-Item Env:ACIK_DAVA_VAULT_PASSWORD` ile PowerShell süreç ortamını temizleyebilirsiniz.

`node test-private-vault.mjs ASSEMBLY` sentetik dosyalarla özel MCP sözleşmelerini ve yeniden açma, parola, dosya bütünlüğü, dava izni, yol kaçışı ve bağlantı denetimlerini sınar. Dosya bağlantısı adı oluşturabilen bir test ortamı gerekir.

### Seçili alıntılar ve dış model onayı

`private-quotes-mcp` ayrı bir yerel stdio profilidir. `quote_list` onaylı alıntı kimliği ve konumunu, `quote_read` yalnız o kimliğin pasajını ve kaynak kanıtını verir. Bir onaya en çok 12 alıntı eklenir. Her alıntı en çok 2.000 UTF-16 birimidir ve bir kaynak bölümü ya da PDF sayfası içinde kalır.

Yerel seçim dosyasında alıcıyı ve `mode` olarak `local` veya `external-model` değerini belirtin. `document_read` yanıtından `textHash` ve pasajın mutlak konumunu kullanın.

~~~json
{"recipient":"istemci / sağlayıcı / model","mode":"external-model","quotes":[{"documentId":"bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb","start":0,"length":20,"expectedTextHash":"<belgenin-64-haneli-metin-ozeti>"}]}
~~~

Kasa parolasını, kasa başlatma örneğindeki gibi süreç ortamında sağlayın. Seçili pasajı yerelde inceleyin ve ardından ayrı komutla onaylayın.

~~~powershell
$selection = 'C:\Hukuk\Ozel\alinti-secimi.json'
$approval = 'C:\Hukuk\Ozel\alinti-onayi.json'
$preview = dotnet HukukMcp.dll private-quotes-preview $vault $selection | ConvertFrom-Json
$preview.preview
$grant = dotnet HukukMcp.dll private-quotes-approve $vault $selection $approval $preview.previewSha256 --approve-external-model | ConvertFrom-Json
~~~

Dış model modu için istemcinizin başlatma komutuna ayrıca `--allow-external-model-output` ekleyin.

~~~powershell
dotnet HukukMcp.dll private-quotes-mcp $vault $approval --quote-connection $grant.connectionId --quote-recipient $grant.recipient --allow-external-model-output
~~~

Yerel istemci için seçimde `local`, onay komutunda `--approve-local-quotes` kullanın. Başlatma argümanlarında dış aktarım seçeneğini eklemeyin. Sunucu alıcı etiketini ve bağlantı kimliğini imzalı onayla eşleştirir. Gerçek istemci ve bağlı modelin seçimi yerel başlatıcıya aittir. Künye ve pasaj için herhangi bir model API’sine doğrudan ağ isteği yapılmaz.

Onay dosyası pasaj metnini içermez. Onay seçilen dosya yoluna bağlıdır ve on dakika boyunca geçerlidir. Dosya kaldırıldığında açık oturumda da iptal olur. Alıntı, dosya özeti, kasa sürümü veya alıcı değişirse yeniden önizleme ve onay gerekir. İstemcinin MCP çağrısı onay oluşturamaz.

`node test-quotes.mjs ASSEMBLY_OR_EXE` sentetik pasajlarla izin, alıcı/bağlantı ayrımı, mod uyuşmazlığı, imza değişikliği, açık oturumda iptal ve kaynak sürümü testlerini yürütür.

### Dilekçe kıyaslama, rapor ve taslak

Yerel `petition_compare` komutu ve aynı adlı özel MCP aracı `leftId` ile `rightId` alır. İki kimlik de özel izin listesindeki 32 haneli küçük harfli onaltılık belge kimliğidir. Kıyas, belge sürümlerini, değişen alanları ve en çok 20 fark satırını döndürür. Metin katmanlı PDF’de alıntılar fiziksel kaynak sayfasını gösterir. Her belgede en çok 600 satır ve 100.000 karakter kıyaslanır. Eksik çıkarım kaynakça kartında işaretlenir.

Özel MCP yalnız `private-petition-mcp <mutlak-özel-izin-listesi> --approve-private-mcp-output` ile açılır. Bu seçenek, izinli belge pasajlarının bağlanan istemciye gösterilmesi için açık onaydır. Yerel komut üzerinden kıyaslama, önizleme ve kaydetme ayrıca çalışır.

`petition-export-preview` dosya oluşturmadan kaynakça ve paragraf önizlemesini döndürür. `report` kıyaslama raporu üretir. `draft` güncel dilekçeden alınan kaynak pasajlarını, merci ve istem için düzenlenebilir alanlarla sunar. Rapor için `.docx` veya `.pdf`, taslak için ayrıca `.udf` seçilebilir. UDF taslağı imzasızdır ve yerel C# kodu tarafından yazılır. Açma ve sayfa düzeni UYAP Doküman Editörü 5.4.20 ile doğrulandı. PDF için Windows’ta Arial, Linux’ta DejaVu Sans yazı tipleri kullanılır. [UYAP Editör yardımı](https://uyap.gov.tr/Uyap-Editor-Yardim)

~~~powershell
$izinler = 'C:\Hukuk\Ozel\izinler.json'
$hedef = 'C:\Hukuk\Ozel\dilekce-kiyas.docx'
$istek = @{ leftId = 'aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa'; rightId = 'bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb'; kind = 'report' }
$istek | ConvertTo-Json | dotnet HukukMcp.dll petition-export-preview $izinler --target $hedef
~~~

Önizlemeyi inceledikten sonra çıktıdaki `previewSha256` değerini `$istek.previewSha256` alanına ekleyin ve aynı hedefi doğrudan onaylayın.

~~~powershell
$istek | ConvertTo-Json | dotnet HukukMcp.dll petition-export-save $izinler --approve-output $hedef
~~~

Hedef, çıktı türü, kaynak pasajı veya belge sürümü değişirse yeni önizleme gerekir. Kaydetme sırasında izinler yeniden okunur. Var olan dosyanın üzerine yazma reddedilir.

İsteğe bağlı kamu pasajları için iki komuta da `--public-sources <mutlak-kamu-izin-listesi>` ekleyin. JSON isteğinde en çok altı `publicSources` girdisi gönderin. Her girdide kamu izin listesindeki `id` ve kaynak satırında birebir bulunan `passage` yer alır. İzin listesi girdisindeki HTTPS bağlantısı ile dosya hash’i kaynakçaya eklenir. Pasaj yerel dosyada doğrulanır ve kayıtlı HTTPS bağlantısı kaynakça bilgisi olarak kullanılır.

`node test-petition-export.mjs ASSEMBLY [NEW_FIXTURE_DIRECTORY]` sentetik belgelerle özel MCP kıyasını, önizleme ve izin denetimini, DOCX/PDF raporunu ve DOCX/PDF/UDF taslağını sınar.

`dotnet run --project tests/HukukMcp.Tests.csproj` iki süreçli rate limit, arama, karar okuma ve madde sınırı testlerini yürütür. `node test-live.mjs ASSEMBLY STATE_DIRECTORY --mevzuat-articles` resmî başlık ve madde sorgularını dener. `node test-live-read.mjs ASSEMBLY STATE_DIRECTORY` onaylı kamu kararını arama, seçme ve okuma akışını dener. Bu betikler aynı hosttaki resmî istekler arasında bekler.

Kalan araç ve izin kapsamı [iş listesi ve kabul matrisinde](../kabul-ve-is-listesi.md) izlenir. Kaynak kodu MIT lisanslıdır. Resmî belgelerin erişim ve yeniden kullanım koşulları her kaydın kendi kurumuna aittir.
### Tarifeler, kurum yayınları ve karşılaştırmalı mevzuat

Aşağıdaki örnekleri `public_search` ile aynı kaynak, sorgu ve filtreleri içeren ayrı `--approve-search` izniyle çalıştırın.

| Kaynak | Örnek argüman | Kapsam |
|---|---|---|
| Arabuluculuk | `{"source":"mediation-tariff","query":"2026"}` | 2026 resmî tarife PDF’i |
| Bilirkişilik | `{"source":"expert-tariff","query":"2026","filters":{"effectiveOn":"2026-01-01"}}` | 2026 resmî tarife PDF’i |
| Uzlaştırma | `{"source":"conciliation-tariff","query":"2026"}` | 2026 resmî tarife PDF’i |
| Tüketici Hakem Heyeti | `{"source":"consumer-threshold","query":"2026"}` | 2026 duyurusu, dayanak sayı ve eşik karşılaştırması |
| Tapu ve Kadastro | `{"source":"land-registry-circulars","query":"2025/8"}` | 2017/2 ve 2025/8 sayılı genelgelerin güncelleme duyurusu |
| Adli Tıp | `{"source":"forensic-medicine-guides","query":"yaralama-kilavuzu"}` | Resmî kılavuz dizininde seçili yayın |
| EUR-Lex | `{"source":"eu-transposition","query":"32019L1937"}` | Direktifin resmî ulusal aktarım sayfasına tarayıcı bağlantısı ve onaylı yerel PDF yolu. |
| Kanada | `{"source":"canada-federal-law","query":"A-1"}` | Güncel İngilizce federal kanun XML’i |
| eCFR | `{"source":"us-ecfr","query":"1 1","filters":{"effectiveOn":"2025-01-01"}}` | Başlık ve kısım numarasıyla tarihli ABD federal düzenlemesi |

Yıllık kaynaklarda `effectiveOn` seçili 2026 nüshasına uygulanır. Başka yıl için kayıt bulunmaz. Kamu yayınlarından sınırlı pasaj ve SHA-256 döner. Kanada girdisi güncel konsolidasyonu, eCFR girdisi seçilen tarihi gösterir.

