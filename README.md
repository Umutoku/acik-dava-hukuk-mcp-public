# Açık Dava Hukuk MCP

[**Windows x64 EXE indir**](https://github.com/Umutoku/acik-dava-hukuk-mcp-public/releases/latest/download/HukukMcp.exe) · [**MCPB ve .NET paketleri**](https://github.com/Umutoku/acik-dava-hukuk-mcp-public/releases/latest) · [**İlk aramayı yap**](hukuk-mcp/KULLANIM.md) · [English](README.en.md)

Açık Dava Hukuk MCP, yapay zekâ asistanına resmî hukuk kaynaklarında arama, belge okuma ve atıf doğrulama araçları verir. Asistan Türkçe sorunu bir arama isteğine dönüştürür. Uygulama, onayladığın kaynaklardan bulduğu kayıtları künye, resmî bağlantı ve erişim durumuyla asistana iletir. Açık Dava masaüstü kurulumu gerektirmez. Ücretsiz ve MIT lisanslıdır. Windows x64 tek dosya paketi ve .NET 10 aracı olarak çalışır, uyumlu bir MCP istemcisine yerel `stdio` üzerinden bağlanır.

- [Claude Desktop, Codex, Cursor, VS Code ve Antigravity kurulumu](hukuk-mcp/ISTEMCILER.md)
- [Ayrıntılı kullanım ve örnekler](hukuk-mcp/README.md)
- [İstek gönderilebilen resmî alan adları ve gönderilen alanlar](ag-istekleri.md)
- [Kaynak matrisi ve erişim koşulları](resmi-kaynak-matrisi.md)
- [Doğrulanan kabuller ve GitHub issue taslakları](kabul-ve-is-listesi.md)
- [Filtre test matrisi ve ek resmî kaynak adayları](filtre-test-matrisi.md)

Proje işinize yaradıysa GitHub’da yıldız verebilirsiniz. Eksik bir kaynak veya hatalı bir sonuç için kişisel verileri çıkararak [geri bildirim gönderin](https://github.com/Umutoku/acik-dava-hukuk-mcp-public/issues/new/choose). [Katkı rehberi](CONTRIBUTING.md) · [Güvenlik bildirimi](SECURITY.md)

## İlk arama

“Konut kiralarında depozito sınırını hangi madde düzenliyor?” gibi bir soruyla başlayın. MCP arama kapsamını ve önerilen kanunu gösterir. Resmî belgeyi açmadan önce ilgili sorguyu yerelde onaylayın. [İlk arama adımları](hukuk-mcp/KULLANIM.md)

**v0.2.0 MCPB kullanıyorsanız** form ayarı varsayılan olarak gelmez. [EXE ayarlarını ve tek sorguluk izin örneğini](hukuk-mcp/KULLANIM.md) kullanabilirsiniz.

## Ne yapar?

| İş | Uygulamada ne yapabilirsin? |
|---|---|
| **İçtihat araştırması** | Bedesten, Yargıtay, Danıştay, UYAP Emsal, AYM, Uyuşmazlık Mahkemesi ve Sayıştay kaynaklarında arama yapabilirsin. Daire, esas/karar numarası, tarih ve başvuru numarası filtreleri kaynağa göre değişir. Tam metin sunan rotalarda seçtiğin kararı ayrı onayla açabilirsin. |
| **Mevzuat ve TBMM araştırması** | Kanun, yönetmelik ve tebliğlerde kaynağın desteklediği başlık, madde ve içerik aramalarını kullanabilirsin. Resmî Gazete’de tarih, sayı veya mükerrer nüsha, TBMM’de teklif, gerekçe, komisyon kaydı ve tutanak arayabilirsin. Tarihsel kapsamı doğrulanan maddelerde yürürlükteki eski metni ve değişiklik kaynağını inceleyebilirsin. |
| **Birden fazla kaynakta arama** | Bir çağrıda en çok on iki farklı kaynak seçebilirsin. Bağımsız kaynaklar paralel ilerler. Kaynak devam sayfası bildirirse önceden onayladığın sayfalar da aranır ve yinelenen kayıtlar birleştirilir. |
| **Atıf ve kurum kayıtları** | Karar künyelerini ve kanun maddelerini resmî kayıtla karşılaştırabilirsin. Desteklenen rotalarda değişiklik zincirine, AİHM ve AB kayıtlarına, KVKK veya Rekabet Kurumu kararlarına ve DergiPark makale künyelerine ulaşabilirsin. |
| **Kendi dosyaların** | Seçtiğin klasörlerde veya izinli şifreli kasada belge arayabilir, iki dilekçeyi kıyaslayabilir ve onayladığın alıntıları kaynaklarıyla asistana verebilirsin. Yerel komutla Word/PDF raporu veya Word/PDF/UDF taslağı önizleyip seçtiğin yola kaydedebilirsin. |

### Asistana Türkçe sorabileceğin örnekler

- “Kira tespit davalarında emsal kira bedeliyle ilgili Yargıtay kararlarını bul. İki kararın esas ve karar numarasını, tarihini ve resmî bağlantısını ver.”
- “6100 sayılı Kanun’un 43. maddesinin 1 Haziran 2024’te yürürlükte olan metnini ve dayandığı Resmî Gazete kaydını göster.”
- “İzin verdiğim iki dilekçeyi kıyasla. Değişen talepleri ve bunların geçtiği kaynak sayfalarını göster.”

Asistan, yanıtı ve değerlendirmeyi hazırlar. MCP ise erişebildiği belgeleri ve doğrulama kanıtlarını sağlar. [Kurulum ve ayrıntılı örnekler](hukuk-mcp/README.md)

### İhale sorgusunda neler yapılabilir?

KİK kurul kararını yayımlanmış kimliğiyle, EKAP ihale ilanını bilinen İKN ile, Kamu İhale Bülteni’ni ise onayladığın yerel PDF üzerinden sorgulayabilirsin. Bülten araması, doğrulayabildiği eşleşmelerde PDF sayfasını ve ilan türünü gösterir. Örneğin “İKN 2026/2311312 için yayımlanan ihale ilanını ve varsa iptal kaydını getir” diyebilirsin.

“Önümüzdeki 15 günde Türkiye’deki tüm turizm ihalelerini getir” gibi ülke çapında sektör ve tarih taraması, bu sürümde doğrulanmış bir yetenek değildir. EKAP veya e-Devlet rotası erişilemezse MCP durumu bildirir ve varsa resmî tarayıcı yolunu gösterir. Çok kaynaklı bir istekte erişilebilen kaynakların sonuçları döner. [İhale arama yolları](hukuk-mcp/README.md#kik-ve-ekap-aramaları) · [Canlı erişim ve filtre testleri](filtre-test-matrisi.md)

### MCP araç adları

| Kullanım | Araçlar |
|---|---|
| Kaynakları ve erişim biçimlerini görme | `public_source_list` |
| Resmî karar ve mevzuat arama | `public_search`, `public_search_batch`, `public_search_refine`, `public_read` |
| Künye, resmî belge ve atıf doğrulama | `public_article_metadata`, `public_eu_legislation_metadata`, `public_court_metadata`, `public_official_preview`, `public_citation_verify` |
| İzinli yerel kamu belgeleri, önbellek ve Ticaret Sicili Gazetesi | `public_local_search`, `public_local_reference`, `public_cache_list`, `public_trade_registry_read` |
| Seçili yerel klasörler ve şifreli özel kasa | `case_list`, `document_search`, `document_read` |
| Dilekçe kıyaslama ve belgeye bağlı alıntı | `petition_compare`, `quote_list`, `quote_read` |

Canlı kamu araması sorgu, kaynak, sayfa ve filtre kapsamı için yerel izin kullanır. Karar metni açma ayrı belge onayı ister. Birlikte aramada çalışan kaynakların sonuçları korunur. Kaynağın yanıtı değişirse veya erişim sınırlanırsa istemci yapılandırılmış hata, varsa yeniden deneme saati ve desteklenen resmî alternatif alır.

Yerel belgelerde kullanıcı seçimi ve izin iptali uygulanır. İzinli aramada sözcük veya yerel vektör sıralaması kullanılabilir. Dilekçe kıyaslaması kaynaklı DOCX/PDF raporu ve DOCX/PDF/UDF taslağı üretir. Dosya yazımı önizleme sonrasında onaylanan yerel hedef için yapılır.

## Hangi adreslere istek gider?

Güncel tanımda **128 kaynak kartı**, **97 resmî HTTPS alan adı** ve **206 yöntem/adres şablonu** bulunur. Bir kaynak kartı birkaç şablon kullanabilir. Bu sayı her çağrıda temas edilen adresleri veya canlı erişim garantisini ifade etmez. Yalnızca seçilen işlem için gereken sabit resmî hedeflere istek gönderilir. Yöntem, URL şablonu ve her isteğin taşıdığı alanlar tam listede yer alır. [Ağ istekleri envanteri](ag-istekleri.md)

| Kaynak ailesi | Örnek hedefler ve gönderilen alanlar |
|---|---|
| İçtihat | `bedesten.adalet.gov.tr`, `karararama-services.yargitay.gov.tr`, AYM, Sayıştay ve Uyuşmazlık Mahkemesi. Aramada kaynak destekliyorsa onaylı ifade, E./K. numarası, tarih ve sayfa. Metin açmada onaylı kamu karar kimliği. |
| Mevzuat ve yasama | `www.mevzuat.gov.tr`, `www.resmigazete.gov.tr`, `www.tbmm.gov.tr`, `cdn.tbmm.gov.tr`. İşleme göre kanun ve madde numarası, ifade, Resmî Gazete günü ve sayısı ya da teklif ve tutanak kimliği. |
| İhale | `ekap.kik.gov.tr`, `www.turkiye.gov.tr`, `diyarbakir.meb.gov.tr`. Desteklenen rotalarda KİK karar kimliği, tekil İKN veya doğrudan temin duyuru numarası. İlan ve kurul aramalarında rota bazındaki erişim durumunu kaynak kartı gösterir. Kamu İhale Bülteni için tarayıcı ve onaylı yerel PDF araması sunulur. |
| Kurumlar, akademi ve uluslararası yayımlar | DergiPark, YÖK, SPK, KVKK, Rekabet Kurumu, AİHM, AB Yayınlar Ofisi, TED ve diğer envanter hedefleri. Kaynağa göre makale, karar, bülten, CELEX/ECLI, ihale veya mevzuat kimliği. |

Uygulama aynı durum dizinini kullanan süreçlerde her hedefe ayrı bütçe uygular. Alan adı başına aynı anda en fazla bir istek vardır. Başlangıçlar arasındaki asgari süre genel olarak iki saniyedir. Doğrudan Yargıtay servisi, EKAP, EKAP v2 ve e-Devlet için dört saniyedir. Bir kaynağın erişim beklemesi diğer kurumların beklemesini uzatmaz. `429`, `Retry-After` ve doğrulama gerektiren yanıtlar taşıma katmanında ele alınır.

## Yerel veri ve gizlilik

| Veri | İşlendiği yer |
|---|---|
| Kamu sorgusu, filtre ve resmî belge kimliği | Ağ onayı verilirse yalnız ilgili resmî kaynağa gönderilir. |
| Ağ günlüğü | Yerel durum dizininde UTC zamanı, alan adı, yöntem, sonuç ve HTTP durum kodu. Sorgu metni, belge kimliği, URL yolu ve yanıt gövdesi kaydedilmez. |
| Kamu önbelleği ve yerel indeks | Kullanıcının seçtiği yerel durum dizini ve belge izinleri. İsteğe bağlı. |
| Dava belgeleri, alıntılar ve dilekçeler | İzinli yerel dosyalar ve şifreli kasa. Sunucu telemetrisi, merkezi belge toplama ve harici model çağrısı yoktur. |
| MCP araç yanıtları | Yerel stdio üzerinden MCP istemcisine gider. İstemci bir bulut hizmeti kullanıyorsa kendi paylaşım ayarları ve koşulları geçerlidir. Dış model için seçilen kasa alıntısı ayrıca alıcıya ve bağlantıya bağlı onay ister. |

Kamu arama alanlarına kişisel veri yazıldığında ilgili resmî kaynak onaylı arama girdisini alır. Özel bir dosyayı araç üzerinden açmak, tek başına istemcinin bulut ayarları hakkında garanti vermez.

## Kod ve bağımlılıklar

Açık Dava’nın özgün C# kaynak kodu MIT lisansıyla sunulur. Diğer hukuk MCP projeleri özellik ve dokümantasyon karşılaştırmasında kullanıldı. Bunların kodu, sunucusu veya dağıtım paketi çalışma zamanı bileşeni olarak kullanılmaz.

Doğrudan NuGet bağımlılıkları resmî [MCP C# SDK](https://www.nuget.org/packages/ModelContextProtocol/2.3.1), PDF metin çıkarımı için [PdfPig](https://www.nuget.org/packages/PdfPig/0.1.16) ve HTML ayrıştırma için [AngleSharp](https://www.nuget.org/packages/AngleSharp/1.9.1). Sürüm ve bütünlük değerleri kilit dosyalarında, bağımlılık envanteri ve .NET lisans bildirimleri dağıtım klasöründedir. [Kaynak kodu lisansı](hukuk-mcp/LICENSE)


## İndirme

Windows x64 EXE .NET çalışma zamanını beraberinde getirir. NuGet paketi yerel .NET 10 aracı olarak kurulur. İkili dosyalar, SHA-256 sağlama toplamları, bağımlılık envanteri ve lisans bildirimleri GitHub sürümünde birlikte sunulur. [v0.3.0 dağıtım dosyaları](https://github.com/Umutoku/acik-dava-hukuk-mcp-public/releases/tag/v0.3.0) · [Kurulum ve MCP yapılandırması](hukuk-mcp/README.md#yerel-paket-kurulumu)

### Windows MCP Bundle

MCPB destekleyen istemcilerde Windows x64 yerel stdio kurulumu için aşağıdaki paketi kullanın. Paket ön kurulum veya API anahtarı gerektirmeyen ağsız kaynak kataloğuyla açılır. Canlı resmî sorgular için yerel onay yapılandırılır. [MCPB paketi](https://github.com/Umutoku/acik-dava-hukuk-mcp-public/releases/download/v0.3.0/AcikDava.HukukMcp-0.3.0-win-x64.mcpb) · [Resmî MCP Registry kaydı](https://registry.modelcontextprotocol.io/v0.1/servers/io.github.Umutoku%2Facik-dava-hukuk-mcp/versions/0.3.0) · [Paket SHA-256](server.json)

İKN’siz sektör ve tarih araması, kullanıcının seçtiği EKAP bültenleri üzerinde çalışır. Tarih filtresi bültenin yayım tarihini kullanır. Türkiye genelindeki güncel ilan kapsamı takip kaydında ele alınır.

[Glama dizinindeki proje ve kalite değerlendirmesi](https://glama.ai/mcp/servers/Umutoku/acik-dava-hukuk-mcp-public) üzerinden bağımsız dizin kaydını inceleyebilirsiniz. Glama puanı, aşağıdaki dosya taramalarından ayrıdır.

## Dağıtım dosyalarının VirusTotal raporları

12 Aralık 2026’da **v0.2.0** için tamamlanan raporların SHA-256 değerleri [GitHub dağıtım özetleriyle](https://github.com/Umutoku/acik-dava-hukuk-mcp-public/releases/download/v0.2.0/SHA256SUMS.txt) eşleşti.

| Dosya | Tespit | SHA-256 | Rapor |
|---|---:|---|---|
| `HukukMcp.exe` | **0/68** | `c3be1d836ac491998365a9950100e559ea314ce22bf3334b46971b72db4529a7` | [Windows EXE raporu](https://www.virustotal.com/gui/file/c3be1d836ac491998365a9950100e559ea314ce22bf3334b46971b72db4529a7) |
| `AcikDava.HukukMcp.0.2.0.nupkg` | **0/66** | `bea55e2dffd8c0a01019cba8a4d76fdba87f4bc7b6b59136f00aea05b5c5ca09` | [.NET araç paketi raporu](https://www.virustotal.com/gui/file/bea55e2dffd8c0a01019cba8a4d76fdba87f4bc7b6b59136f00aea05b5c5ca09) |

VirusTotal, EXE için Windows sürüm bilgisindeki özgün adı (`HukukMcp.dll`) gösterebilir. Dosyayı SHA-256 üzerinden karşılaştırın. NuGet raporu paketin bütününe aittir. VirusTotal çok dosyalı arşiv için 3 MB sınırı uyarısı verdi. İçindeki dosyaların her biri ayrı ayrı taranmadı. Bazı motorlar dosya türünü işleyemedi veya zaman aşımına uğradı. Sıfır tespit güvenlik garantisi vermez. MCPB arşivi ayrıca taranmadı.

7 Aralık 2026’da taranan **v0.1.0** Windows x64 EXE ve .NET araç paketinin SHA-256 değerleri raporlarla eşleşti.

| Dosya | Tespit | SHA-256 | Rapor |
|---|---:|---|---|
| `HukukMcp.exe` | **0/49** | `7aebca82a68bbb5264c0a645726725d091a9ed17d87a40329ef376c9f7559ec8` | [Windows EXE raporu](https://www.virustotal.com/gui/file/7aebca82a68bbb5264c0a645726725d091a9ed17d87a40329ef376c9f7559ec8) |
| `AcikDava.HukukMcp.0.1.0.nupkg` | **0/66** | `79a688636061c6d852efd119846d59b2f1264cab73e5480dbc096578af1644ab` | [.NET araç paketi raporu](https://www.virustotal.com/gui/file/79a688636061c6d852efd119846d59b2f1264cab73e5480dbc096578af1644ab) |

Raporlar, tabloda SHA-256 değeri verilen dosyalara aittir. Yeniden derlenen paketleri kendi sağlama toplamlarıyla doğrulayın.

## Kaynak kodunu doğrulama

Bu dizinden çalıştırın. Node.js yalnız stdio test betiği için gerekir.

```powershell
dotnet build ./hukuk-mcp/tests/HukukMcp.Tests.csproj -p:RestoreLockedMode=true
dotnet run --project ./hukuk-mcp/tests/HukukMcp.Tests.csproj --no-build
node ./hukuk-mcp/test-stdio.mjs ./hukuk-mcp/bin/Debug/net10.0/HukukMcp.dll
```

Yayımlanmış dosyayı cihazınızda SHA-256 ile karşılaştırabilirsiniz. Kaynak kodu lisansı, resmî sitelerdeki belgelerin kendi yeniden kullanım koşullarından ayrıdır. [MIT lisansı](hukuk-mcp/LICENSE)
