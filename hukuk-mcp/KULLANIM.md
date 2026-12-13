# Açık Dava Hukuk MCP ile ilk arama

Açık Dava Hukuk MCP, bilgisayarınızda çalışan bir stdio sunucusudur. Stdio desteği olan MCP istemciniz sunucuyu yerel bir süreç olarak başlatır. İlk aramada resmî kaynakları seçebilir, aranan sayfaları görebilir ve dönen künyelerden kaynağa gidebilirsiniz.

## Windows’ta MCPB ile ilk arama

MCPB destekleyen istemcide yerel paketi açın ve kurulumu onaylayın. Etkileşimli onay içeren manifest, kullanıcı klasörünüzün altındaki `.acik-dava-hukuk/state` yolunu kullanır. Burada kaynağın bekleme süresi ve sorgu metni içermeyen ağ günlüğü tutulur. Özel belge ve alıntı profilleri ayrı başlatılır.

1. “Hukuk MCP’nin kaynaklarını göster” diyerek bağlantıyı ağsız kontrol edin.
2. “Bedesten’de Yargıtay için kira bedeli ara, ilk sayfadaki kararların künyelerini göster” yazın.
3. İstemci bir form açarsa kaynak, ifade, sayfa ve filtreleri inceleyin. Aramayı göndermek istiyorsanız kutuyu işaretleyip onaylayın. İptal ederseniz aynı oturumda başka bir soru sorabilirsiniz.

Form desteği olmayan istemcilerde veya eski MCPB paketinde aşağıdaki EXE ayarını kullanın. Yalnız bu aramaya izin vermek için `args` dizisinde son iki değerin yerine `"--approve-search"` ve `"{\"source\":\"yargitay\",\"query\":\"kira bedeli\",\"page\":1}"` yazıp sunucuyu yeniden başlatın. Asistanın aynı kaynağı, ifadeyi ve sayfayı kullandığını kontrol edin. Karar metnini açmak ayrı izin ister.

## Yerel istemciye EXE ile ekleyin

Windows EXE dosyasını yerel bir klasöre koyun. İstemcinin yerel MCP sunucusu ayarına aşağıdaki komut ve argümanları girin. İstemciye göre bu ayar bir JSON dosyasında veya ayar ekranında bulunabilir. `--state-directory` için yazabildiğiniz mutlak bir yerel dizin seçin. Aynı bilgisayardaki istemciler bu dizini paylaşırsa her resmî kaynağın istek aralığı ve bekleme süresi istemciler arasında da korunur. Kurulu sürümünüz etkileşimli onay seçeneğini tanımıyorsa son iki argümanı çıkarın.

```json
{
  "command": "C:/HukukMcp/HukukMcp.exe",
  "args": [
    "--state-directory",
    "C:/HukukMcp/durum",
    "--interactive-public-approval",
    "true"
  ]
}
```

.NET 10 ile DLL çalıştırmak için `command` alanına `dotnet` yazın ve `args` dizisinin başına DLL’nin mutlak yolunu ekleyin. Kaynak kodundan DLL oluşturmak için depo kökünde aşağıdaki komutu çalıştırın. [Ayrıntılı kurulum](README.md#yerel-paket-kurulumu)

```powershell
dotnet build ./hukuk-mcp/HukukMcp.csproj -p:RestoreLockedMode=true
```

DLL yolu `hukuk-mcp/bin/Debug/net10.0/HukukMcp.dll` olur. Bağlantıyı doğrulamak için istemcide “Hukuk MCP’nin resmî kaynak kataloğunu göster” yazın. `public_source_list` kataloğu ve arama planını ağ isteği göndermeden hazırlar.

## İlk sorular

- “Hukuk MCP ile HMK 43. maddenin 2. fıkrasını 31 Mayıs ve 1 Haziran 2024 için ayrı ayrı doğrula. Süre değişikliğini ve resmî nüshalarını göster.” Tarihsel sorgu, doğrulanmış madde ve tarih aralıklarında çalışır. [İlk yayım](https://www.resmigazete.gov.tr/eskiler/2011/02/20110204-2.htm) · [7499 sayılı Kanun](https://www.resmigazete.gov.tr/eskiler/2024/03/20240312-1.htm)
- “TBMM’de 2/2239 sayılı teklifin künyesini ve gerekçesini bul. Gerekçenin PDF sayfasına bağlantı ver.” [Teklif](https://www.tbmm.gov.tr/Yasama/KanunTeklifi/cc07c843-0c29-4bf5-9187-019054a60bee) · [Teklif ve gerekçe PDF’si](https://cdn.tbmm.gov.tr/KKBSPublicFile/D28/Y2/T2/WebOnergeMetni/48b39fc1-3ada-4ff7-8ec9-4392eac77642.pdf)
- “KVKK’nın 2022/1358 sayılı karar özetini resmî sitede doğrula.” [KVKK karar özeti](https://www.kvkk.gov.tr/Icerik/7595/2022-1358)
- “EUR-Lex’te 32016R0679’un ve HUDOC’ta 43835/11’in İngilizce künyesini göster. Yayım dilini ve resmî bağlantıyı yaz.” Bu örneklerde araç künye ve dil bilgisi döndürür. [EUR-Lex](https://eur-lex.europa.eu/legal-content/EN/TXT/?uri=CELEX:32016R0679) · [HUDOC](https://hudoc.echr.coe.int/eng?i=002-9952)
- “Turizm hizmeti ihaleleri için aranabilecek kaynakları göster. Arayabildiğin kaynakları, tarih aralığını ve doğrulayamadığın yerleri yaz.” İKN biliniyorsa sorguya ekleyin. Bazı EKAP yolları tarayıcı veya yerel bülten gerektirebilir. Sonuçları, kullanılan kaynaklar ve tarih aralığı kapsamında değerlendirin. [EKAP](https://ekap.kik.gov.tr/)

Birden çok kurumu içeren sorularda kaynak planını ve sonuç kartlarını isteyin. Tarih filtresinin kurumun tamamına, taranan sayfaya veya belirli bir kataloğa uygulandığını plan üzerinden kontrol edebilirsiniz.

## Onay ve kaldığınız yer

- İstemci MCP onay formlarını destekliyorsa etkileşimli ayar, canlı arama öncesinde kaynak, sorgu, filtre ve sayfaları gösterir. Formda açık onay verdiğiniz arama bu oturumda çalışır. Reddedilen arama `approval-declined` ile kapanır. Kamu sorgusuna kişisel veri eklemeyin. Özel belge ve alıntı erişimi kendi yerel izinleriyle açılır.
- Form açılmazsa `needs-review` dönebilir. Planın `arguments` nesnesini tek bir JSON argümanı olarak `--approve-search-batch` seçeneğine ekleyip istemciyi yeniden başlatın. Farklı arama planlarını onaylamak için bu seçenek her JSON nesnesiyle ayrı ayrı tekrarlanabilir. Ardından istemciden aynı planı `public_search_batch` aracına vermesini isteyin. Belge okuma ve bazı özel kurum araçları kendi onay seçeneğini bildirir.
- Bir kaynak geçici olarak erişilemezse diğer kaynakların başarılı sonuçları kullanılabilir. `continuation.arguments` hazır devam çağrısı, `continuation.approvalArguments` ek sayfa onayı, `continuation.deferred` ise ertelenen kaynakları gösterir. Kaynak hız sınırı uyguladığında varsa bildirilen tekrar zamanını bekleyin. Kaynak tarayıcı erişimi gerektiriyorsa çıktıda verilen resmî bağlantıyı kullanın.
- Sonuçsuz biten kaynak için `refinement` yeni bir ifade önerebilir. “Daha geniş ara” dediğinizde önce kalan sayfaları kullanabilir, ardından yeni sorguyu onaylayabilirsiniz. `autoRefine` açıkken yalnız daha önce aynen onaylanan yeni sorgu bir kez çalışır.
- “Bu kaydın resmî belgesini aç” dediğinizde istemci varsa kartın `nextAction` alanını kullanabilir. Bu alan aracı, hazır girdiyi ve gereken onayı gösterir. Kamu bültenini yerelde incelemek için onaylı dosyayı kendiniz seçersiniz.
- Birden fazla bülten günü için “Kamu İhale Bülteni: turizm” gibi bir konu ve iki tarih verin. İstemci `public_source_list` planından `public_local_search` çağrısını alabilir. Sonuçta yalnız onayladığınız resmî PDF’ler taranır ve kapsanmayan günler ayrı görünür.
