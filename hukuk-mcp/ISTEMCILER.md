# Windows’ta MCP istemcisine bağlanma

[Windows x64 EXE’yi indirin](https://github.com/Umutoku/acik-dava-hukuk-mcp-public/releases/latest/download/HukukMcp.exe). Örneklerde dosya `C:/HukukMcp/HukukMcp.exe` konumunda, durum dizini `C:/HukukMcp/durum`. Kendi yazılabilir yerel yollarınızı kullanın. Aynı durum dizini, kaynak başına beklemeyi istemciler arasında korur. Mevcut ayarlara yalnızca yeni sunucu kaydını ekleyin.

## Claude Desktop

Windows’ta `%APPDATA%\Claude\claude_desktop_config.json` dosyasını açın. Kaydı ekledikten sonra uygulamadan tamamen çıkıp yeniden başlatın. MCPB ile eklediyseniz aynı sunucuyu ikinci kez tanımlamayın. [Yerel sunucu rehberi](https://py.sdk.modelcontextprotocol.io/get-started/real-host/)

```json
{
  "mcpServers": {
    "acik-dava-hukuk": {
      "command": "C:/HukukMcp/HukukMcp.exe",
      "args": ["--state-directory", "C:/HukukMcp/durum", "--interactive-public-approval", "true"]
    }
  }
}
```

## Codex

Kullanıcı klasörünüzdeki `.codex/config.toml` dosyasına bu tabloyu ekleyin. Yeni oturumda `/mcp` ile sunucu durumunu inceleyin. [Codex MCP ayarları](https://developers.openai.com/codex/mcp/)

```toml
[mcp_servers.acik-dava-hukuk]
command = "C:/HukukMcp/HukukMcp.exe"
args = ["--state-directory", "C:/HukukMcp/durum", "--interactive-public-approval", "true"]
```

## Cursor

Seçili proje için `.cursor/mcp.json`, tüm projeler için kullanıcı klasöründeki `.cursor/mcp.json` dosyasını kullanın. MCP ayarlarında yeni sunucunun araçlarını kontrol edin. [Cursor rehberi](https://cursor.com/guides/coding-agent-mcp)

```json
{
  "mcpServers": {
    "acik-dava-hukuk": {
      "command": "C:/HukukMcp/HukukMcp.exe",
      "args": ["--state-directory", "C:/HukukMcp/durum", "--interactive-public-approval", "true"]
    }
  }
}
```

## VS Code

Yerel çalışma alanında `.vscode/mcp.json` dosyasını açın. Bu istemcide kök anahtar `servers` olur. Komut paletinde `MCP: List Servers` ile sunucuyu seçip başlatın. [VS Code ayarları](https://code.visualstudio.com/docs/agents/reference/mcp-configuration)

```json
{
  "servers": {
    "acik-dava-hukuk": {
      "type": "stdio",
      "command": "C:/HukukMcp/HukukMcp.exe",
      "args": ["--state-directory", "C:/HukukMcp/durum", "--interactive-public-approval", "true"]
    }
  }
}
```

## Google Antigravity

İstemcinin MCP ayarlarından `mcp_config.json` dosyasını açın. Çalışma alanı için `.agents/mcp_config.json`, genel kullanım için kullanıcı klasöründeki `.gemini/config/mcp_config.json` konumunu kullanın. Sunucu listesini yenileyin. [Antigravity MCP rehberi](https://antigravity.google/docs/ide/mcp)

```json
{
  "mcpServers": {
    "acik-dava-hukuk": {
      "command": "C:/HukukMcp/HukukMcp.exe",
      "args": ["--state-directory", "C:/HukukMcp/durum", "--interactive-public-approval", "true"]
    }
  }
}
```

## Bağlantıyı sınayın

1. “Açık Dava’nın `public_source_list` aracını çağır. Yargıtay için hangi kaynaklar var?” deyin. Katalog ağsız açılır.
2. “`public_search` ile `yargitay` kaynağında ‘kira bedeli’ ifadesini ilk sayfada ara” deyin. Kaynak ve kapsamı inceledikten sonra formu onaylayın. Karar numarası ve resmî bağlantı isteyin.
3. Form açılmadan `needs-review` gelirse son iki argümanı [tek sorguluk izin örneğiyle](KULLANIM.md) değiştirip yeniden başlatın. Tam metin ve özel belge erişimi ayrı izin ister.

**Kabul kapsamı.** Beş örneğin her biri hem v0.2.0 EXE hem de yerel adayla sınandı. Dört JSON dosyası ve bir TOML dosyası ayrıştırıldı. Test istemcisi yalnızca yerel yolları değiştirerek her oturumda 14 kamu aracını ve 128 kaynak kartını ağ isteği olmadan listeledi. Önceki Codex CLI kabulünde onaylı arama, karar okuma ve atıf kontrolü çalıştı. Bu adayın form akışı kontrollü stdio test istemcisinde sınandı. Claude Desktop, Cursor, VS Code ve Antigravity uygulamalarında uçtan uca kurulum doğrulaması bekliyor.
