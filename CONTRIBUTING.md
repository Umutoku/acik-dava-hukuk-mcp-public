# Açık Dava Hukuk MCP’ye katkı

Bir sorun bildirirken araç adını, paket sürümünü, istemciyi ve beklediğiniz sonucu yazın. Örneğinizi kamuya açık bir kaynakla veya kurgu belgeyle sınırlayın. Güvenlik ve gizlilik sorunları için [bildirim yolunu](SECURITY.md) kullanın.

## Değişikliği hazırlama

1. Değişikliği tek bir davranışla sınırlayın. Bir kaynağın erişim biçimi değiştiyse eski ve yeni davranışı açıklayın.
2. Yeni resmî kaynak için doğrudan kurum bağlantısını, belge türünü, erişim koşullarını, desteklenen filtreleri ve tam metin kapsamını ekleyin. Ağ adreslerini [istek envanterinde](ag-istekleri.md) belirtin. Kurumun doğrulama ekranı gerekiyorsa kullanıcıyı resmî sayfaya yönlendirin.
3. Ağ çağrılarında ortak taşıma katmanını, kaynak başına bekleme süresini ve onay denetimini kullanın. Hata durumunda diğer kaynakların sonuçlarını koruyun.
4. Davranışı sentetik bir örnekle sınayın. Kullanıcının klasörlerini, gerçek dava belgelerini, erişim anahtarlarını veya kişisel ağ günlüklerini depoya eklemeyin.

## Yerel doğrulama

Depo kökünde .NET 10 SDK ve Node.js ile çalıştırın.

```powershell
dotnet build ./hukuk-mcp/tests/HukukMcp.Tests.csproj -p:RestoreLockedMode=true
dotnet run --project ./hukuk-mcp/tests/HukukMcp.Tests.csproj --no-build
node ./hukuk-mcp/test-stdio.mjs ./hukuk-mcp/bin/Debug/net10.0/HukukMcp.dll
node ./hukuk-mcp/test-interactive-public-approval.mjs ./hukuk-mcp/tests/bin/Debug/net10.0/HukukMcp.Tests.dll
```

MCPB değiştiyse `node ./hukuk-mcp/test-mcpb-first-search.mjs "AÇILMIŞ_PAKET_KLASÖRÜ"` ile yerel testi çalıştırın. İsteğe bağlı `--live` denemesi, test istemcisinin Bedesten’e “kira bedeli” sorgusunu göndermesine izin verir. Yalnız elle, kaynağın bekleme süresine uyarak çalıştırın.

PR açıklamasına neyin değiştiğini, çalıştırdığınız testleri ve canlı erişimi doğrulayamadığınız durumları yazın. [Topluluk ilkeleri](CODE_OF_CONDUCT.md)
