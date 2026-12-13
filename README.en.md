# Açık Dava Hukuk MCP

[Türkçe](README.md) · [Windows download and checksums](https://github.com/Umutoku/acik-dava-hukuk-mcp-public/releases/latest)

Search Turkish case law, statutes, parliamentary records and procurement publications from a local MCP client. The server runs over stdio on Windows x64. Results and prompts are primarily in Turkish. You can use the server independently of the Açık Dava desktop application.

## Try a first search

Open the MCPB in a compatible client or download the self-contained Windows EXE. For a client that accepts a local server definition, replace the example paths with the executable location and a writable local state directory.

```json
{
  "command": "C:/HukukMcp/HukukMcp.exe",
  "args": ["--state-directory", "C:/HukukMcp/state", "--interactive-public-approval", "true"]
}
```

1. Ask your assistant to call `public_source_list`. The catalogue is available offline.
2. Ask for the first page of Yargıtay cases matching “kira bedeli” on Bedesten. Check the source, search phrase, filters and pages before approving the request.
3. If your client cannot display an approval form, replace the last two arguments with `"--approve-search"` and `"{\"source\":\"yargitay\",\"query\":\"kira bedeli\",\"page\":1}"`. Restart the server and repeat that exact query. Reading a decision requires separate document approval.

For the .NET 10 local tool, see the [installation guide](hukuk-mcp/README.md#yerel-paket-kurulumu). The [Turkish quick start](hukuk-mcp/KULLANIM.md) includes sample questions and the approval workflow.

## Coverage and privacy

The public profile exposes 14 tools. Its 128 catalogue entries include searchable sources, lookups by identifier and links that require a browser. Some procurement searches use user-selected official PDFs. Check the source URL, available dates and citations before relying on a result. [Source matrix](resmi-kaynak-matrisi.md)

Approved searches send the query and filters to the selected official sources. Use a shared local state directory across clients to preserve per-host request limits. The network journal stores technical request metadata and omits the search text. [Request inventory](ag-istekleri.md)

The private document profile and selected quotation profile require separate permissions. Your MCP client receives tool results and may forward them to a cloud model depending on its settings. Review those settings before sharing private material.

The software is available under the [MIT license](LICENSE). Source publishers set their own reuse terms.
