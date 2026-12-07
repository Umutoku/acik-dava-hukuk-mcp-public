# Açık Dava Hukuk MCP

Açık Dava Hukuk MCP ücretsiz, MIT lisanslı ve yerel çalışan bir hukuk araştırma aracıdır. Açık Dava masaüstü gerektirmez. Windows x64 tek dosya paketi ve .NET 10 aracı olarak çalışır. MCP istemcisine yerel stdio üzerinden bağlanır.

- [Kurulum, istemci yapılandırması ve örnekler](hukuk-mcp/README.md)
- [İstek gönderilebilen resmî alan adları ve gönderilen alanlar](ag-istekleri.md)
- [Kaynak matrisi ve erişim koşulları](resmi-kaynak-matrisi.md)
- [Doğrulanan kabuller ve GitHub issue taslakları](kabul-ve-is-listesi.md)
- [Filtre test matrisi ve ek resmî kaynak adayları](filtre-test-matrisi.md)

## Ne yapar?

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

Uygulama aynı durum dizinini kullanan süreçlerde her hedefe ayrı bütçe uygular. Alan adı başına aynı anda en fazla bir istek ve iki başlangıç arasında en az dört saniye vardır. Bir kaynağın erişim beklemesi diğer kurumların beklemesini uzatmaz. `429`, `Retry-After` ve doğrulama gerektiren yanıtlar taşıma katmanında ele alınır.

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

Windows x64 EXE .NET çalışma zamanını beraberinde getirir. NuGet paketi yerel .NET 10 aracı olarak kurulur. İkili dosyalar, SHA-256 sağlama toplamları, bağımlılık envanteri ve lisans bildirimleri GitHub sürümünde birlikte sunulur. [v0.1.0 dağıtım dosyaları](https://github.com/Umutoku/acik-dava-hukuk-mcp-public/releases/tag/v0.1.0) · [Kurulum ve MCP yapılandırması](hukuk-mcp/README.md#yerel-paket-kurulumu)

### Windows MCP Bundle

MCPB destekleyen istemcilerde Windows x64 yerel stdio kurulumu için aşağıdaki paketi kullanın. Paket ön kurulum veya API anahtarı gerektirmeyen ağsız kaynak kataloğuyla açılır. Canlı resmî sorgular için yerel onay yapılandırılır. [MCPB paketi](https://github.com/Umutoku/acik-dava-hukuk-mcp-public/releases/download/v0.1.0/AcikDava.HukukMcp-0.1.0-win-x64.mcpb) · [Resmî MCP Registry kaydı](https://registry.modelcontextprotocol.io/v0.1/servers/io.github.Umutoku%2Facik-dava-hukuk-mcp/versions/0.1.0) · [Paket SHA-256](server.json)

## Dağıtım dosyalarının VirusTotal raporları

7 Aralık 2026’da taranan Windows x64 EXE ve .NET araç paketinin SHA-256 değerleri raporlarla eşleşti.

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
