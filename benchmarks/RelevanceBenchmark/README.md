# Türkçe hukuk aramasında alaka ölçümü

`relevance-v1.json`, içtihat, mevzuat ve ihale için altı sentetik senaryo içerir. Her senaryoda Türkçe soru, gerçek giriş sözleşmesine uyan aramalar, aday kayıtlar ve önceden belirlenmiş ilgili kayıt kimlikleri yer alır. Gerçek kişilere ait veri ve canlı kurum erişimi kullanılmaz.

Kaynak kodunun kökünde çalıştırın.

```powershell
dotnet run --project benchmarks/RelevanceBenchmark -c Release --artifacts-path artifacts/relevance -- benchmarks/RelevanceBenchmark/relevance-v1.json
```

Program, aynı adaylar için önce yayımcı sırasını, ardından MCP’nin yerel alaka sıralamasını ölçer. Senaryo, ilk beşteki beklenen isabet sayısı karşılanırsa ve belirlenmişse tam künye ilk sırada gelirse geçer. Sonuçtaki `precision`, dönen ilk beş kaydın ne kadarının ilgili olduğunu gösterir. `recall`, etiketlenen ilgili kayıtların ne kadarının ilk beşte bulunduğunu gösterir. Kaynak kapsamı alanı yalnız senaryoda istenen kaynaklar için sentetik kayıt bulunduğunu ölçer.

`rankerMilliseconds` değerleri yerel sıralama işlevinin çalıştırma süreleridir. Yayımcı gecikmesi, veri tabanının kapsamı ve sohbet istemcisinin yanıt süresi ayrı ölçülür. Birkaç elle yazılmış örnekten genel isabet oranı çıkarılmaz. Benzer numaralar ve konu dışı başlıklar, yerel sıralamanın davranışını sınamak için adaylara yerleştirilmiştir. Bu kayıtlar, resmî sağlayıcıların yanlış kayıt döndürdüğüne dair gözlem oluşturmaz.

## Karar metninden kanıt

```powershell
dotnet run --project benchmarks/RelevanceBenchmark -c Release --artifacts-path artifacts/relevance -- --case-evidence
```

Bu ek test, tarihleri ve sonuçları farklı iki sentetik kararı karşılaştırır. İki sonucun pasajları ayrı ayrı doğrulanır. Bir kararın diğerine atıf yaptığı ancak ilgili mahkeme ve künye asıl metinde geçiyorsa gösterilir. Kaynakta ilgili pasaj yoksa karşı yönde karar iddiası doğrulanmış sayılmaz. Tarih sıralaması, metnin dili veya arama puanı kararlar arasındaki hukuki ilişkiyi belirlemez.

## Yerel tekilleştirme ve sıralama süresi

```powershell
dotnet run --project benchmarks/RelevanceBenchmark -c Release --artifacts-path artifacts/relevance -- --scale
```

Ölçüm, aynı daireye ait birbirinden farklı sentetik künyelerle 50, 200 ve 600 adayı çalıştırır. Her boyutta üç ısınma turundan sonra 15 örneğin medyanı ve %95'lik dilimi raporlanır. `unindexedGroupComparisons`, önceki yöntemin deneyeceği grup sayısını verir. Güncel yöntem aday grupları kaynak kimliği ve tam künye üzerinden bulur. Çelişen belge özetlerini ve eksik künyeleri korumak için aday grubun tüm kayıtları karşılaştırılır.

8 Aralık 2026 yerel ölçümünde 600 kayıt için tekilleştirme medyanı 204,34 ms’den 2,40 ms’ye, %95’lik dilim 270,10 ms’den 2,71 ms’ye indi. Her iki çalıştırmada da aynı 600 tekil künye döndü. Bu ölçüm ağ, sayfalama, önbellek ve sohbet istemcisi süresini içermez.

## Canlı MCP kabulü

8 Aralık 2026’da beş önceden belirlenmiş hedefin üçüne ulaşıldı. Başarı, satırdaki beklenen belge veya kanıtın kapsamıyla birlikte döndürülmesidir. Kaynak hatası ve ilk beşe giremeyen emsaller de sayıldı.

| Soru türü | Beklenen kanıt | Gözlem |
| --- | --- | --- |
| AYM kesin künye | E. 2025/237, K. 2026/130 | İki metin parçası, resmî künye ve belge özeti doğrulandı. |
| TBMM belge geçişi | 2/2239 teklifinin gerekçesi | Teklifin verdiği hazır girdiyle resmî PDF’nin 12. sayfası bulundu. |
| TSPB sonuçsuz sorgu | Varlıkların değerleme esaslarındaki değişiklik genelgesi | İlk tur 0 ve onaylı otomatik ek tur 7 künye döndürdü. Beklenen resmî belge ek turda yer aldı. |
| Bedesten geniş konu | Kira bedeli tespiti için önceden seçilmiş iki resmî emsalden en az biri | Yargıtay ve istinaf toplam 10 kayıt döndürdü. Beklenen iki emsal ilk beşte görünmedi. |
| Doğrudan Yargıtay kesin künye | E. 2022/8106, K. 2023/12 | Kaynak `blocked` ve tekrar zamanı döndürdü. |

Geniş Bedesten toplu araması tek MCP çağrısında 2,52 sn sürdü. Ayrı UYAP Emsal tam künye denemesinde ilk künye 1,04 sn, kararın ilk okuması 0,34 sn sürdü. Bu süreler ayrı araç çağrılarının gidiş dönüşüdür. TSPB için gerçek Codex sohbetinde yararlı araç sonucu 9,95 sn’de geldi ve sohbet turu 14,75 sn’de tamamlandı. Otomatik tur dahil iki resmî HTTPS isteği yapıldı. Bu tek çalıştırma bir kullanıcı gecikmesi garantisi vermez. [TSPB sonucu](https://tspb.org.tr/genelgeler/tspb-kolektif-yatirim-kurulusu-portfoylerinde-yer-alan-varliklarin-degerleme-esaslarina-iliskin-yonergede-degisiklik-yapilmasi/) · [UYAP Emsal](https://mevzuat.adalet.gov.tr/ictihat/1236838600)

Seçili kabul komutları `hukuk-mcp/test-live-read.mjs`, `hukuk-mcp/test-live-dated-law-parliament.mjs`, `hukuk-mcp/test-live-adaptive-search.mjs` ve `hukuk-mcp/test-live-case-comparison.mjs` dosyalarında bulunur. Canlı sorgularda geliştirilen MCP’nin kaynak başına bekleme ve kapsam onayı geçerlidir.
