# Bağımsız hukuk MCP ağ istekleri

Uygulamada 97 resmî HTTPS alan adına bağlı 206 etkin yöntem/adres şablonu tanımlı. İlk ve devam istekleri `OfficialTransport` üzerinden geçer. `OfficialBudgetHosts` izinli hedef alan adlarını tanımlar.

128 kaynak kartının 108’i arama, 8’i tam kimlik için onaylı erişim modunda. Diğer 12 kart tarayıcı yönlendirmesi veya yerel belge yolunu gösterir. Tabloda bir kurum için birden fazla alan adı ve bir alan adı için birden fazla arama, sonuç veya belge şablonu bulunabilir. Buradaki sayı tanımlı rotaları gösterir. Canlı denemelerin sonucu [filtre test matrisinde](filtre-test-matrisi.md) yer alır. Tarayıcı referansları ve araştırma adayları için [resmî adres envanterine](resmi-adres-envanteri.md) bakın.

`RequestBudget` aynı durum dizinindeki süreçler için alan adı başına tek etkin istek uygular. Başlangıç aralığı genel olarak iki saniyedir. Doğrudan Yargıtay servisi, EKAP, EKAP v2 ve e-Devlet için dört saniyedir. Her hedef kendi bekleme zamanı ve kilidiyle çalışır. Kaynağın bildirdiği bekleme süreleri yeniden başlatma sonrasında da ilgili hedefte korunur. Yalnız yerel istek aralığı aynı işlemdeki devam çağrısını sıraya alabilir. Geliştirme denemeleri ayrı çalışma dizini kullanır ve yanıt veren hedefin HTTP 429 veya `Retry-After` süresine uyar.

Ortak taşıma katmanı gönderimden önce yerel `--state-directory/network-journal` dizininde her kamu HTTP denemesi için bir kayıt açar. Kaydedilen alanlar UTC başlangıç zamanı, resmî alan adı, yöntem, sonuç ve varsa HTTP durum kodudur. Sorgu ve filtreler, URL yolu, belge kimlikleri, başlıklar, gövdeler ve hata metinleri kayda yazılmaz. Bütçenin reddettiği çağrılar ve özel belge işlemleri ağ günlüğü kaydı üretmez.

| Yöntem ve hedef | MCP işlemi | Gönderilen veri |
|---|---|---|
| `GET https://adb.adalet.gov.tr/Resimler/SayfaDokuman/202512261346231902026%20Y%C4%B1l%C4%B1%20Arabuluculuk%20Asgari%20%C3%9Ccret%20Tarifesi.pdf` | `mediation-tariff` | Sabit 2026 PDF. Sorgu ve tarih yerelde. |
| `GET https://bilirkisilik.adalet.gov.tr/Resimler/SayfaDokuman/202512261409476202026%20Y%C4%B1l%C4%B1%20Bilirki%C5%9Filik%20Asgari%20%C3%9Ccret%20Tarifesi.pdf` | `expert-tariff` | Sabit 2026 PDF. Sorgu ve tarih yerelde. |
| `GET https://alternatifcozumler.adalet.gov.tr/Resimler/icon/2026YiliUzlastirmaciAsgariUcretTarifesi.pdf` | `conciliation-tariff` | Sabit 2026 PDF. Sorgu ve tarih yerelde. |
| `GET https://tuketici.ticaret.gov.tr/haberler/tuketici-hakem-heyetlerine-basvurularda-2026-yili-parasal-degerleri-yeniden-belirlendi` | `consumer-threshold` | Sabit yayım. Eşik ve karşılaştırma yerelde. |
| `GET https://www.tkgm.gov.tr/duyurular/20172-ve-20258-sayili-genelgelerin-guncellemesi` | `land-registry-circulars` | Sabit 2017/2 ve 2025/8 duyurusu. Sorgu yerelde. |
| `GET https://www.atk.gov.tr/gerekli-formlar.html` | `forensic-medicine-guides` | Sabit kamu dizini. Sorgu yerelde. |
| `GET https://laws-lois.justice.gc.ca/eng/XML/{kanunKodu}.xml` | `canada-federal-law` | Onaylı, doğrulanmış İngilizce federal kanun kodu. |
| `GET https://www.ecfr.gov/api/versioner/v1/full/{yürürlükTarihi}/title-{başlık}.xml?part={kısım}` | `us-ecfr` | Onaylı başlık ve kısım numarası ile tarih. |
| `GET https://diabgm.adalet.gov.tr/Home/SayfaDetay/ceza-istinabe-adli-yardimlasma-69-2-genelge` | `judicial-assistance` · 69/2 genelgesi ve ek künyeleri | Sabit kamu dizini. Numara ve başlık yerelde eşleştirilir. |
| `GET https://www.csgb.gov.tr/uigm/tr/calisma-izni/calisma-izni-degerlendirme-kriterleri/` | `work-permit-criteria` · çalışma izni kriterleri | Sabit sayfa. Başlık, kriter ve açık yürürlük günü yerelde eşleştirilir. |
| `GET https://www.resmigazete.gov.tr/eskiler/2014/10/20141022-15.htm` | `migration-publications` · geçici koruma ilk yayımı | Sabit yayım. Karar numarası, yayım günü ve sayı yerelde doğrulanır. |
| `GET https://koop.ticaret.gov.tr/gumruk-islemleri/mevzuat/genelge/2026` | `customs-circulars` · 2026 genelgeleri | Sabit yıllık dizin. Sayı, tarih, başlık ve sayfalama yerelde. Belge bağlantısı ayrı çıktı alanıdır. |
| `POST https://bedesten.adalet.gov.tr/emsal-karar/searchDocuments` | `public_search` · birleşik içtihat, Yargıtay, Danıştay, istinaf ve yerel hukuk | Onaylı kamu sorgusu, seçili mahkeme türleri, sayfa, sayfa boyutu ve sıralama. Daire, E./K. ve tarih gibi ek karar filtreleri yerelde uygulanır. |
| `POST https://bedesten.adalet.gov.tr/emsal-karar/getDocumentContent` | `public_read` · kamu kararı | Bu oturumdaki kamu aramasında görünen ve ayrıca onaylanan karar kimliği. |
| `POST https://bedesten.adalet.gov.tr/mevzuat/mevzuatMaddeTree` | UYAP Mevzuat madde ağacı | Onaylı belge kimliği. Kanun numarası, madde ve başlıklar dönen ağaçla doğrulanır. |
| `POST https://bedesten.adalet.gov.tr/mevzuat/getDocumentContent` | UYAP Mevzuat yayımlanan kanun metni | Ağaçla doğrulanan belge. Belge içi ifade yerelde aranır. |
| `GET https://karararama-services.yargitay.gov.tr/api/kararlar/karar/{kimlik}` | Yargıtay tekil kamu kararı | O oturumda gösterilen ve ayrıca onaylanan karar kimliği. |
| `GET https://karararama-services.yargitay.gov.tr/api/kararlar` | `public_search` · Yargıtay’ın kendi portalı | Onaylı ifade, sayfa ve sabit sonuç sınırı. |
| `POST https://bedesten.adalet.gov.tr/emsal-karar/getEmsalKarar` | `public_search` · Danıştay portalı ve UYAP Emsal | Onaylı ifade, sabit sonuç sınırı ve Danıştay için `DANISTAYKARAR` kısıtı. İki kaynak aynı host bütçesini paylaşır. |
| `POST https://kyb.uyap.gov.tr/arama` | `public_search` · KYB kamu formu | Onaylı ifade. Doğrulama gelirse bekleme başlar. |
| `POST https://kyb.uyap.gov.tr/aramalist` | `public_search` · KYB sonuç listesi | Form sonuç tablosunu açtıktan sonra onaylı ifade, sayfa ve sonuç sınırı. İkinci istek aynı host bütçesinden sayılır. |
| `POST https://www.mevzuat.gov.tr/Anasayfa/MevzuatDatatable` | `public_search` · başlık veya içerik | Onaylı ifade, başlık/içerik seçimi, mevzuat türü ve sayfalama. Uygulama oturum çerezi veya hesap kullanmaz. |
| `GET https://www.mevzuat.gov.tr/MevzuatMetin/1.{tertip}.{kanunNo}.pdf` | `public_search` · kanun numarası veya belirli madde adresi | URL’de resmî kanun numarası ve tertip. Başlıktan dönülen sonucun tertibi varsa o kullanılır, başlangıç varsayımı 5’tir. Madde adresi yerel PDF çıkarımına uygulanır. |
| `GET https://dergipark.org.tr/api/public/oai/` | Makale künyesi | OAI `GetRecord`, `oai_dc` ve onaylı makale kimliği |
| `GET https://publications.europa.eu/webapi/rdf/sparql` | EUR-Lex ve ABAD / InfoCuria künyeleri, CELLAR mevzuat nüshası | Onaylı CELEX/ELI ya da ECLI/dava no. Mevzuat nüshasında istenen dil ve resmî biçim eşleşmesi. |
| `GET https://publications.europa.eu/resource/cellar/{nüshaKimliği}` | CELLAR yayımlanmış mevzuat nüshası | SPARQL ile kimliği, dili ve biçimi doğrulanan resmî dosya. |
| `POST https://api.ted.europa.eu/v3/notices/search` | TED yayımlanmış kamu ihale ilanı | Onaylı yayım no, CPV, ülke, ilan türü, tarih aralığı ve sabit sonuç sınırı. |
| `GET https://hudoc.echr.coe.int/app/transform/rss` | AİHM karar veya basın künyesi | Onaylı başvuru/basın kimliği ve dil |
| `GET https://hudoc.echr.coe.int/app/conversion/pdf/` | AİHM karar PDF’i | Resmî HUDOC belge kimliği ve sabit ECHR koleksiyonu |
| `GET https://hudoc.exec.coe.int/app/query/results` | HUDOC-EXEC karar icrası ve Bakanlar Komitesi kanıtı | Onaylı AİHM başvuru numarası veya aynı resmî veri tabanındaki Komite belge kimliği. |
| `GET https://www.edpb.europa.eu/registers/register-of-consistency-and-of-accountability-tools/national-decisions-or-measures-taken_en{?page}` | EDPB ulusal kararlar sicili | Sabit resmî sicil ve isteğe bağlı sayfa, onaylı kayıt kimliği yerelde seçilir. |
| `GET https://competition-policy.ec.europa.eu/antitrust-and-cartels/cartels-cases-and-statistics_en` | Avrupa Komisyonu yayımlanmış kamu kartel kararları | Sabit resmî arşiv. Onaylı dosya sayısı yerelde eşleştirilir. |
| `GET https://compcases-open-data-portal-files-prod.s3.eu-west-1.amazonaws.com/case-data-AT.json` | Komisyon antitröst ve kartel açık veri nüshası | Yalnız kullanıcının çalıştırdığı yerel yenileme komutu. MCP araması yerel dosyayı okur. |
| `GET https://data.rechtspraak.nl/uitspraken/content?id={ECLI}&return=META` | Hollanda yargısı ECLI künyesi | Onaylı tam ECLI:NL kimliği, yalnız yayımlanmış künye. |
| `GET https://testphase.rechtsinformationen.bund.de/v1/rechtsprechung?ecli={ECLI}&size=2&pageIndex=0` | Almanya federal ECLI künyesi | Onaylı tam ECLI:DE kimliği, sabit ilk sayfa ve azami iki aday. Karar HTML bağlantısı künyeye eklenir. |
| `GET https://data.bka.gv.at/ris/api/v2.6/Judikatur?Applikation=Vwgh&Geschaeftszahl={dosya}&EntscheidungsdatumVon={yıl}-01-01&EntscheidungsdatumBis={yıl}-12-31&{belgeTürü}=true&DokumenteProSeite=Ten&Seitennummer=1` | Avusturya VwGH ECLI künyesi | Onaylı ECLI’den türetilen resmî dosya no, karar yılı ve metin ya da ilke seçicisi. En çok on adayda tam ECLI eşleşmesi. |
| `GET https://rattspraxis.etjanst.domstol.se/api/v1/publiceringar/{uuid}` | İsveç mahkeme yayımı | Onaylı tam yayım kimliği. Yalnız tanımlı karar künyesi ve resmî bağlantı döner. |
| `GET https://www.gazzettaufficiale.it/eli/id/{publicationYear}/{publicationMonth}/{publicationDay}/{publisherCode}/s1` | İtalya Resmî Gazete · Anayasa Mahkemesi | Kullanıcının onayladığı yayım günü ve gazete kodu. İtalyan COST ECLI, karar ve gazete sayısıyla karşılaştırılır. |
| `GET https://dati.cortecostituzionale.it/sparql/endpoint?query={exactMetadataSparql}` | İtalya Anayasa Mahkemesi · açık veri | Tam COST ECLI ile sabit alanlı tekil künye sorgusu. |
| `GET https://www.turkiye.gov.tr/kik-ihale-sorgula?asama=detay&kayitNo={ikn}` | e-Devlet · kamu ihale kronolojisi | Açıkça seçilmiş tam İKN ile tekil kamu kaydının ilan tarihleri ve türleri. |
| `GET https://www.turkiye.gov.tr/kik-kurul-karar-sorgula` | e-Devlet · KİK karar künyesi formu | Onaylanan tam kurul karar sayısının anonim formunu açar. Geçici form değeri ve oturum çerezi bellekte tutulur. |
| `POST https://www.turkiye.gov.tr/kik-kurul-karar-sorgula?submit` | e-Devlet · KİK karar künyesi sonucu | Tam karar sayısı ile resmî form gönderilir. Sonuçta karar sayısı, tarih ve idare doğrulanır. |
| `GET https://uncitral.un.org/en/clout-abstracts-lgil` | UNCITRAL · iflas yasama kılavuzu | Açıkça seçilmiş ulusal dava numarası. Resmî tablo künyesi ve yayımlanan PDF bağlantısı. |
| `GET https://www.finlex.fi/fi/oikeuskaytanto/korkein-oikeus/ennakkopaatokset/{yıl}/{sayı}` | Finlex KKO ECLI | Kanonik emsal karar sayfası ve tam ECLI doğrulaması. |
| `GET https://www.finlex.fi/fi/oikeuskaytanto/korkein-hallinto-oikeus/ennakkopaatokset/{yıl}/{sayı}` | Finlex KHO ECLI | Kanonik emsal karar sayfası ve tam ECLI doğrulaması. |
| `GET https://kocaeli.csb.gov.tr/duyurular` | Kocaeli satış duyuruları | Güncel dizin sayfası, tam mahkeme/dosya/yayım tarihi. |
| `GET https://kocaeli.csb.gov.tr/duyurular/{sayfa}` | Kocaeli satış duyurusu arşivi | Sayfa 2–10, kayan arşivde tam mahkeme/dosya/yayım tarihi. |
| `GET https://opendata.finlex.fi/finlex/avoindata/v1/akn/fi/doc/treaty/{yıl}/{sayı}/fin%40` | Finlex Antlaşma Serisi | Tekil Fince Akoma Ntoso künyesi ve ayrı belge/yayım tarihleri. |
| `GET https://opendata.finlex.fi/finlex/avoindata/v1/akn/fi/judgment/data-protection-ombudsman-decision/{yıl}/{sayı}/fin%40` | Finlex veri koruma kararı | Tam Fince yayım kimliğiyle Akoma Ntoso künye ve SHA-256. |
| `GET https://ua.mfa.gov.tr/` | Dışişleri antlaşma araması | Anonim arama formunun durum alanları. |
| `POST https://ua.mfa.gov.tr/` | Dışişleri antlaşma araması | Açık onayla basit arama, ilk on künye. |
| `GET https://ua.mfa.gov.tr/detay.aspx?{kayıt}` | Dışişleri tekil antlaşma | Seçili kayıt kimliği, künye ve SHA-256. |
| `GET https://www.csgb.gov.tr/diabgm/en/foreign-relations/uluslararasi-kuruluslar/` | ÇSGB Türkiye ILO listesi | Yayımlanan toplamla eşleşen tablodan seçili kod. |
| `GET https://tez.yok.gov.tr/UlusalTezMerkezi/` | YÖK Ulusal Tez Merkezi | Anonim form ve tek sorguya ait oturum |
| `GET https://tez.yok.gov.tr/UlusalTezMerkezi/tarama.jsp` | YÖK Ulusal Tez Merkezi ayrıntılı tarama | Başlıkla birlikte yıl, tür veya dil için anonim form ve geçici oturum |
| `POST https://tez.yok.gov.tr/UlusalTezMerkezi/SearchTez` | YÖK Ulusal Tez Merkezi | Onaylı tez numarası veya başlık ve seçili yıl, tür, dil seçenekleri |
| `GET https://tez.yok.gov.tr/UlusalTezMerkezi/tezSorguSonucYeni.jsp` | YÖK Ulusal Tez Merkezi | Aynı geçici oturumun künye sonucu |
| `GET https://tez.yok.gov.tr/UlusalTezMerkezi/getTezPdf.jsp?kayitNo={cardKey}&tezNo={thesisKey}` | YÖK · onaylı yerel PDF indirme | Tam tez no ile açılan aynı oturumdaki yayımcı kartının iki geçici kimliği |
| `GET https://tez.yok.gov.tr/UlusalTezMerkezi/TezGoster?key={downloadKey}` | YÖK · yazarı açık erişime izin vermiş PDF | Yayımcının onaylı kartta verdiği aynı hedefteki tekil PDF anahtarı, açıkça seçilmiş yerel çıktı |
| `GET https://openaccess.hacettepe.edu.tr/server/oai/request?verb=GetRecord&metadataPrefix=oai_dc&identifier={oaiRecordId}` | Hacettepe Üniversitesi tez künyesi | Tam Handle ve açık tez türü doğrulaması. |
| `GET https://dspace.ankara.edu.tr/server/oai/request?verb=GetRecord&metadataPrefix=oai_dc&identifier={oaiRecordId}` | Ankara Üniversitesi tez künyesi | Tam Handle ile tekil OAI-PMH kaydı ve tez türü doğrulaması. |
| `GET https://fr.const-court.be/public/f/{yıl}/{yıl}-{üçHaneliSayı}f.pdf` | Belçika Anayasa Mahkemesi ECLI | Onaylı ECLI’den hesaplanan sabit Fransızca PDF. İlk sayfa karar kimliği, tarih ve SHA-256. |
| `GET https://www.hcch.net/en/instruments/conventions/status-table?cid={id}` | Lahey sözleşmesi ülke statüsü | Sözleşme kimliği. Ülke adı veya TUR eşleştirmesi yerelde. |
| `GET https://treaties.un.org/pages/viewdetails.aspx?chapter={chapter}&mtdsg_no={id}&src=treaty` | BM depoziter ülke statüsü | Onaylı IV-11 veya X-10 kimliği. Ülke eşleştirmesi yerelde. |
| `GET https://treaties.un.org/Pages/showDetails.aspx?clang=_en&objid={sabitTescilKimliği}` | BM Antlaşma Koleksiyonu · ILO tescili | Onaylı seçili ILO koduna bağlı sabit BM kayıt kimliği. Türkiye’nin tarihsel tescili ve C058/C059 için istenen fesih kaydı yerelde doğrulanır. |
| `GET https://uncitral.un.org/en/clout-abstracts-cisg` | UNCITRAL CLOUT · CISG | Sabit kamu endeksi. Onaylı karar sayısı yerelde aranır. |
| `GET https://uncitral.un.org/en/clout-abstracts-nyc` | UNCITRAL CLOUT · New York Sözleşmesi | Sabit kamu endeksi. Onaylı karar sayısı yerelde aranır. |
| `GET https://uncitral.un.org/en/clout-abstracts-mal` | UNCITRAL CLOUT · Ticari tahkim model kanunu | Sabit kamu endeksi. Onaylı karar sayısı yerelde aranır. |
| `GET https://uncitral.un.org/en/clout-abstracts-mlcbi` | UNCITRAL CLOUT · Sınır ötesi iflas model kanunu | Sabit kamu endeksi. Onaylı karar sayısı yerelde aranır. |
| `GET https://uncitral.un.org/en/clout-abstracts-mlec` | UNCITRAL CLOUT · Elektronik ticaret model kanunu | Sabit kamu endeksi. Onaylı karar sayısı yerelde aranır. |
| `GET https://uncitral.un.org/en/clout-abstracts-mles` | UNCITRAL CLOUT · Elektronik imza model kanunu | Sabit kamu endeksi. Onaylı karar sayısı yerelde aranır. |
| `GET https://uncitral.un.org/en/clout-abstracts-limitation-convention` | UNCITRAL CLOUT · Zamanaşımı Sözleşmesi | Sabit kamu endeksi. Onaylı karar sayısı yerelde aranır. |
| `GET https://uncitral.un.org/en/clout-abstracts-hamburg-rules` | UNCITRAL CLOUT · Hamburg Kuralları | Sabit kamu endeksi. Onaylı karar sayısı yerelde aranır. |
| `GET https://uncitral.un.org/en/clout-abstracts-mlict` | UNCITRAL CLOUT · Uluslararası kredi transferleri | Sabit kamu endeksi. Onaylı karar sayısı yerelde aranır. |
| `GET https://uncitral.un.org/en/clout-abstracts-ecc` | UNCITRAL CLOUT · Elektronik haberleşme sözleşmesi | Sabit kamu endeksi. Onaylı karar sayısı yerelde aranır. |
| `GET https://uncitral.un.org/en/clout-abstracts-mletr` | UNCITRAL CLOUT · Elektronik devredilebilir kayıtlar | Sabit kamu endeksi. Onaylı karar sayısı yerelde aranır. |
| `GET https://uncitral.un.org/en/MMLCLOUTabstracts` | UNCITRAL CLOUT · Arabuluculuk model kanunu | Sabit kamu endeksi. Onaylı karar sayısı yerelde aranır. |
| `GET https://uncitral.un.org/en/LOCCLOUTABSTRACTS` | UNCITRAL CLOUT · Bağımsız garantiler ve teminat akreditifleri | Sabit resmî özet dizininde onaylı karar sayısı ve BM belge simgesi yerelde eşleşir. |
| `GET https://www.danistay.gov.tr/assets/images/yayinlar/dergi/{catalogue-file}.pdf` | Danıştay karar bülteni ve içtihadı birleştirme derlemesi | Onaylı yerel seçkideki yayımlanmış PDF kimliği. |
| `GET https://www.anayasa.gov.tr/tr/haberler/norm-denetimi-basin-duyurulari/{slug}` | AYM norm denetimi basın duyurusu | Onaylı duyuru kısa adresi veya bilinen esas eşlemesi. |
| `GET https://kms.kaysis.gov.tr/Home/Kurum/22620739` | SGK KAYSİS yayımlanan genelge dizini | Sabit kurum sayfası. Sayı, konu ve sayfalama yerelde. |
| `GET https://www.wto.org/english/tratop_e/dispu_e/cases_e/ds{number}_e.htm` | DTÖ uyuşmazlık künyesi | Onaylı DS numarası. |
| `GET https://www.wto.org/english/tratop_e/dispu_e/{file}.pdf` | DTÖ Madde 25 tahkim kararı | Onaylı DS numarasıyla eşleştirilmiş seçili resmî PDF dosya adı. |
| `GET https://icsid.worldbank.org/cases/case-database/case-detail?CaseNo={number}` | ICSID kamu dava sicili | Onaylı kamu dava kimliği. Yayımlanmış belge bağlantısı sicilden doğrulanır. |
| `GET https://www.wipo.int/amc/en/domains/decisions/pdf/{year}/{id}.pdf` | WIPO UDRP panel kararı | Onaylı DYYYY-NNNN karar kimliği. Metinden künye denetlenir. |
| `GET https://www.govinfo.gov/metadata/pkg/{packageId}/mods.xml` | GovInfo yasa, teklif, komisyon raporu veya tutanak bölümü | Onaylı PLAW, BILLS, CRPT, CDOC Senato antlaşma, GPO-CONAN veya CREC paketi. Tutanak bölümü ve seçili atıf yerelde eşleştirilir. |
| `GET https://www.govinfo.gov/bulkdata/BILLSTATUS/{congress}/{billType}/{id}.xml` | GovInfo teklif durumu | Onaylı BILLSTATUS teklif kimliği. |
| `GET https://juris.ohchr.org/casedetails/{id}/en-US` | OHCHR komite karar künyesi | Onaylı yayımlanmış tekil kimlik. Varsa verilen BM belge simgesi yerelde karşılaştırılır. |
| `GET https://www.legislation.gov.uk/ukpga/{yıl}/{sayı}/section/{madde}/{enacted\|tarih}/data.xml` | Birleşik Krallık madde nüshası | Onaylı madde ve özgün veya tarihli sürüm. Buradaki sürüm şablonu `enacted` ya da ISO tarih alır. |
| `GET https://www.kvkk.gov.tr/Icerik/{icerikId}/{kararNo}` | Kurul karar özeti | İçerik kimliği ve karar numarası |
| `GET https://www.kvkk.gov.tr/search-decision` | KVKK karar özeti araması | Resmî özet bölümü, onaylı karar sayısı veya ifade ve sayfa. |
| `GET https://www.rekabet.gov.tr/Karar?kararId={id}` | Rekabet Kurulu karar PDF’i | Onaylı kamu karar GUID’si |
| `GET https://www.rekabet.gov.tr/tr/Kararlar` | Rekabet Kurulu karar araması | Onaylı karar sayısı veya ifade ve sayfa. |
| `GET https://gib.gov.tr/api/gibportal/mevzuat/ozelge/findById` | GİB seçili kamu özelgesi | GİB kamu sayfasının kullandığı yol, yerel seçkide sabit belge kimliği. |
| `GET https://gib.gov.tr/api/gibportal/mevzuat/sirkuler/findById` | GİB seçili kamu sirküleri | GİB kamu sayfasının kullandığı yol, yerel seçkide sabit belge kimliği. |
| `GET https://www.btk.gov.tr/kurul-kararlari` | BTK Kurul karar sayfası | Karar numarası veya tarih dönen resmî sayfada eşleştirilir. |
| `GET https://www.btk.gov.tr/s3/web-btk-site/{dizinBelgesi}` | BTK Kurul kararı PDF’i | Resmî listede yer alan aynı kaynak bağlantısı. |
| `GET https://www.btk.gov.tr/uploads/boarddecisions/{dizinBelgesi}` | BTK arşivindeki Kurul kararı PDF’i | Resmî listede yer alan eski PDF yolu. |
| `GET https://www.bddk.org.tr/Mevzuat/Liste/{55-veya-56}` | BDDK kurul karar ve yayın dizileri | Resmî Gazete ve kurum serileri ayrı kapsamdır. |
| `GET https://www.bddk.org.tr/Mevzuat/DokumanGetir/{dizinKimliği}` | BDDK seçili yayımlanmış karar | Resmî dizindeki kararın kimliği. |
| `POST https://www.epdk.gov.tr/Detay/GetFastAccessList` | EPDK elektrik düzenleyici tarife dizini | Resmî portalın yayımladığı sabit tarife serisi kimliği. |
| `GET https://www.epdk.gov.tr/Detay/DownloadDocument` | EPDK tarife karar belgesi | Resmî dizindeki yayımlanmış belge kimliği. |
| `POST https://kararlar.ombudsman.gov.tr/Arama/IndexPaging` | KDK yayımlanmış karar araması | Onaylı başvuru numarası veya konu ifadesi, karar tarihi ve sayfa. |
| `GET https://kararlar.ombudsman.gov.tr/Arama/Download` | KDK karar belgesi | Resmî dizindeki belge bağlantısının kimliği. |
| `POST https://www.tihek.gov.tr/dinamik/ajax_kararlar.php?lang=0` | TİHEK karar araması | Onaylı ifade veya karar sayısı, yıl ve sayfa. |
| `GET https://www.tihek.gov.tr/public/images/kararlar/{dosya}.pdf` | TİHEK yayımlanmış karar | Resmî dizindeki aynı kaynak PDF bağlantısı veya yerelde onaylanan yayımlanmış dosya adı. Tam karar sayısı PDF başlığıyla doğrulanır. |
| `GET https://www.barobirlik.org.tr/disiplin-kararlari` | TBB disiplin kararı araması | Onaylı ifade, yıl ve sayfa. |
| `GET https://www.barobirlik.org.tr/disiplin-kararlari/{kimlik}` | TBB yayımlanmış disiplin kararı | Resmî sonuç dizinindeki karar kimliği. |
| `GET https://www.hsk.gov.tr/yargi-etigi-kararlari` | HSK yargı etiği dizini | Sabit yayın dizini. Etiket ve konu yerelde seçilir. |
| `GET https://www.hsk.gov.tr/disiplin-kararlari_4242` | HSK yayımlanmış anonim disiplin kararları | Sabit yayın dizini. Etiket ve konu yerelde seçilir. |
| `GET https://www.hsk.gov.tr/Eklentiler/Dosyalar/{kimlik}.pdf` | HSK anonim disiplin kararı | Dizinin yayımladığı PDF bağlantısı. |
| `GET https://www.hsk.gov.tr/Eklentiler/{yargı-etiği-pdf-yolu}` | HSK yargı etiği kararı | Etik dizininde yayımlanan doğrulanmış ek yolu. |
| `GET https://www.etik.gov.tr/kararlar/etik-ihlal-kararlari/` | Kamu Görevlileri Etik Kurulu · etik ihlal kararları | Sabit yayın dizini. |
| `GET https://www.etik.gov.tr/kararlar/ilke-kararlari/` | Kamu Görevlileri Etik Kurulu · ilke kararları | Sabit yayın dizini. |
| `GET https://www.etik.gov.tr/media/{dizinDosyası}` | Kamu Görevlileri Etik Kurulu · karar eki | Resmî dizinde yayımlanmış aynı kaynak bağlantısı. |
| `GET https://www.rtuk.gov.tr/ust-kurul-kararlari` | RTÜK Üst Kurul kararları | Genel dizin, varsa yayımlanmış sayfa numarası. |
| `POST https://www.rtuk.gov.tr/ust-kurul-kararlari` | RTÜK Üst Kurul kararı araması | Onaylı toplantı ve karar numarası, konu veya tarih aralığı. |
| `GET https://www.rtuk.gov.tr/UstKurulKarar/Detay/{kimlik}` | RTÜK Üst Kurul karar belgesi | Resmî sonuç dizinindeki karar kimliği. |
| `GET https://www.rtuk.gov.tr/ust-kurul-ilke-kararlari-36` | RTÜK Üst Kurul ilke kararları | Sabit yayın dizini. Konu yerelde seçilir. |
| `GET https://www.rtuk.gov.tr/{dizindeki-karar-başlığı}/{kimlik}` | RTÜK Üst Kurul ilke kararı | Yalnız ilke dizininde yayımlanmış karar bağlantısı. |
| `GET https://www.seddk.gov.tr/tr/mevzuat/kurul-kararlari` | SEDDK Kurul kararları | Karar sayısı veya tarih dönen resmî dizinde eşleştirilir. |
| `GET https://www.seddk.gov.tr/tr/mevzuat/{sigortacilik-veya-bireysel-emeklilik-veya-katilim}/yonetmelikler` | SEDDK yönetmelik dizini | Resmî sektör dizini. Başlık ve tarih yerelde seçilir. |
| `GET https://www.seddk.gov.tr/tr/mevzuat/bireysel-emeklilik/genelge-teblig-ve-sektor-duyurulari` | SEDDK bireysel emeklilik genelge dizini | Sabit resmî dizin. Genelge sayısı yerelde seçilir. |
| `GET https://www.seddk.gov.tr/{belge-yolu}.pdf` | SEDDK seçili yayımlanmış karar veya genelge | Resmî dizinde yer alan kısıtlı dosya yolu. |
| `GET https://seddk.gov.tr/{belge-yolu}.pdf` | SEDDK alan adı varyantında yayımlanmış PDF | Resmî dizinde yer alan kısıtlı dosya yolu. |
| `GET https://www.turkpatent.gov.tr/api/bulletins?locale=tr&category={seri}&title={sayı}&date={ay}&mode=all&page={sayfa}` | TÜRKPATENT kamu bülten arşivi | Seri, sayı, ay ve sayfa. Tam tarih veya sayı yerelde ayrıca karşılaştırılır. |
| `GET https://webim.turkpatent.gov.tr/file/{kimlik}` | TÜRKPATENT seçili coğrafi işaret bülten dosyası | Dizinde yayımlanan aynı kuruma ait dosya kimliği. Yalnız sınırlı boyuttaki tekil doğrulama. |
| `GET https://ci.turkpatent.gov.tr/cografi-isaretler/{kimlik}` | TÜRKPATENT coğrafi işaret sicili | Onaylı tekil resmî kayıt kimliği. |
| `GET https://www.sgk.gov.tr/Download/DownloadFile` | SGK seçili genelge | Yerel katalogda sabit kamu belge ve dosya kimliği. |
| `GET https://sgk.gov.tr/Download/DownloadFile` | SGK arşiv nüshası | Yerel katalogda sabit kamu belge ve dosya kimliği. |
| `GET https://hitap.sgk.gov.tr/HitapWeb/dosyalar/SOSYAL_SIGORTA_ISLEMLERI_YONETMELIGI.pdf` | SGK yayımlanmış yönetmelik değişikliği kesiti | Sabit kamu belgesi. |
| `GET https://www.iskur.gov.tr/kurumsal/bilgi-sayfalari/aktif-isgucu-dokumanlari/` | İŞKUR aktif işgücü kamu mevzuatı | Sabit resmî dizin. Başlık ve tür yerelde eşleştirilir. |
| `GET https://www.iskur.gov.tr/medya/{dizinDosyası}` | İŞKUR güncel yönetmelik veya genelge | Resmî dizindeki seçili PDF ya da DOCX. |
| `GET https://www.iskur.gov.tr/medya/zeobqn2x/yururlukten-kaldirilan-mevzuat-2.zip` | İŞKUR 2024/1 arşiv genelgesi | Tam genelge kimliğiyle onaylı sabit resmî ZIP. Seçili PDF bellek içinde doğrulanır. |
| `GET https://kgk.gov.tr/DynamicContentDetail/8147/TDS-Setleri` | KGK denetim standartları setler dizini | Sabit kamu dizini. Set yılı yerelde seçilir. |
| `GET https://kgk.gov.tr/DynamicContentDetail/{setKimliği}/{setYolu}` | KGK yıllık denetim standartları seti | Resmî dizinin yayımladığı seçili yıl bağlantısı. |
| `GET https://kgk.gov.tr/Portalv2Uploads/{standartDosyası}.pdf` | KGK seçili bağımsız denetim standardı | Seçili yıllık dizinde yayımlanan PDF. |
| `GET https://www.kgk.gov.tr/DynamicContentDetail/{setKimliği}/{setYolu}` | KGK yıllık set alan adı varyantı | Resmî dizinin yayımladığı seçili yıl bağlantısı. Ortak KGK bütçesi. |
| `GET https://www.kgk.gov.tr/Portalv2Uploads/{standartDosyası}.pdf` | KGK standart PDF’i alan adı varyantı | Seçili yıllık dizinde yayımlanan PDF. Ortak KGK bütçesi. |
| `GET https://tspb.org.tr/genelgeler/` | TSPB genelge dizini | Sabit dizin. Onaylı konu, numara ve tarih yerelde seçilir. |
| `GET https://tspb.org.tr/genel_mektuplar/` | TSPB genel mektup dizini | Sabit dizin. Onaylı konu, numara ve tarih yerelde seçilir. |
| `GET https://tspb.org.tr/genelgeler/{dizinYolu}/` | TSPB genelge detay künyesi | Dizinde yayımlanan eşleşmenin yol bilgisi. |
| `GET https://tspb.org.tr/genel_mektuplar/{dizinYolu}/` | TSPB genel mektup detay künyesi | Dizinde yayımlanan eşleşmenin yol bilgisi. |
| `GET https://tspb.org.tr/wp-content/uploads/{yıl}/{ay}/{dosya}.pdf` | TSPB seçili PDF | Resmî detay sayfasında yayımlanan belge bağlantısı. |
| `GET https://mevzuat.spk.gov.tr/api/Search/{ilkeKodu}?sf=title` | SPK tam ilke kararı kodu araması | Onaylı ilke kararı kodu ve sabit başlık alanı. |
| `GET https://mevzuat.spk.gov.tr/api/IlkeKarari/File/{belgeKimliği}` | SPK yayımlanmış ilke kararı PDF’i | Onaylı resmî dosya kimliği veya tam kodla eşleşen resmî kimlik. |
| `GET https://www.titck.gov.tr/faaliyetalanlari/kozmetik/kozmetik-mevzuati` | TİTCK kozmetik mevzuatı | Sabit resmî kategori dizini. Belge başlığı veya kimliği yerelde eşleştirilir. |
| `GET https://www.titck.gov.tr/duyuru/kozmetik-firmalarinin-dikkatine-14102024155156` | TİTCK kılavuz sürüm duyurusu | Yayımlanmış sabit 14.10.2024 duyurusu. |
| `GET https://www.titck.gov.tr/storage/Archive/2024/announcement/{belge}.pdf` | TİTCK seçili kılavuz nüshası | Duyurudaki resmî ekle eşleşen dosya. |
| `GET https://www.resmigazete.gov.tr/eskiler/2023/05/20230508M1-1.htm` | TİTCK bağlantılı Kozmetik Ürünler Yönetmeliği | Dizin ve Resmî Gazete yayımlanma ile yürürlük tarihi doğrulaması. |
| `GET https://www.ysk.gov.tr/doc/karar/dosya/{belgeKimliği}/{yıl}-{sayı}.pdf` | YSK yayımlanmış tekil karar | Onaylı karar numarası ve yayımlanmış dosya kimliği. Karar numarası ve karar tarihi PDF’de doğrulanır. |
| `GET https://www.resmigazete.gov.tr/eskiler/{yıl}/{ay}/{tarih}.htm` | YSK · Resmî Gazete karar künyesi | Onaylı yayım tarihi. Tam YSK karar kimliği yerelde aranır ve dönen belge bağlantısı aynı sayıya bağlanır. |
| `GET https://resmigazete.gov.tr/fihrist?mukerrer={1..20}&tarih={yyyy-MM-dd}` | YSK · Resmî Gazete mükerrer karar künyesi | Onaylı yayım tarihi ve mükerrer sıra. Fihrist başlığı ve karar eki aynı sayı ve güne bağlanır. |
| `GET https://www.sbb.gov.tr/yillik_programlar/` | SBB yıllık program dizini | Sabit resmî dizin. Program yılı yerelde eşleştirilir. |
| `GET https://www.sbb.gov.tr/wp-content/uploads/{yıl}/{ay}/{programDosyası}.pdf` | SBB yayımlanmış yıllık programı | Resmî kamu dizininde yer alan program dosyası. |
| `GET https://inhak.adalet.gov.tr/Resimler/SayfaDokuman/{yayımlanmış-çeviri}.pdf` | Adalet Bakanlığı seçili AİHM çevirisi | Sabit resmî çeviri bağlantısı. Ayrı HUDOC çağrısıyla özgün karar künyesi eşleştirilir. |
| `POST https://siyasipartikararlar.anayasa.gov.tr/api/core/public/search` | AYM siyasi parti kararı araması | Onaylı karar sayısı, varsa esas sayısı ve sabit siyasi parti kapsamı. |
| `GET https://resmigazete.gov.tr/fihrist?mukerrer=1&tarih={programYayımTarihi}` | SBB yıllık programının Resmî Gazete fihristi | Seçili yılların resmî onay kararına ilişkin sabit yayım günü. |
| `GET https://www.ticaret.gov.tr/ithalat/ticaret-politikasi-savunma-araclari/damping-ve-subvansiyon/sorusturmalar` | Damping ve sübvansiyon ana dizini | Sabit kamu dizini, yürütülen dosya ve önlem tablolarının resmî bağlantıları. |
| `GET https://www.ticaret.gov.tr/ithalat/ticaret-politikasi-savunma-araclari/{savunmaAracı}/sorusturmalar/{dizinBölümü}` | Devam eden veya tamamlanmış soruşturma dizini | Resmî aşama dizini, varsa yayıncı sayfalaması. |
| `GET https://www.ticaret.gov.tr/ithalat/ticaret-politikasi-savunma-araclari/korunma-onlemleri/yururlukteki-onlemler` | Yürürlükteki korunma önlemi dizini | Sabit kamu dizini, varsa yayıncı sayfalaması. |
| `GET https://www.ticaret.gov.tr/ithalat/ticaret-politikasi-savunma-araclari/{savunmaAracı}/{dizinBölümü}/{dosyaYolu}` | İthalat soruşturması veya korunma önlemi ayrıntısı | Resmî dizindeki seçili dosya bağlantısı. |
| `GET https://ticaret.gov.tr/data/{yayımKimliği}/{tablo}.xlsx` | Yürütülen soruşturma veya yürürlükteki damping/sübvansiyon önlemleri | Ana dizinde yayımlanan seçili resmi XLSX tablosu. Arama alanları yerelde uygulanır. |
| `GET https://www.resmigazete.gov.tr/eskiler/{yıl}/{ay}/{tarih}-{belge}.htm` | Bakanlık kaydına bağlı Resmî Gazete tebliği | Resmî dosya veya tablodaki seçili tebliğ yolu. |
| `GET https://www.resmigazete.gov.tr/eskiler/{yıl}/{ay}/{tarih}-{belge}.pdf` | Bakanlık kaydına bağlı Resmî Gazete kararı | Resmî dosyada yayımlanan seçili karar belgesi. |
| `GET https://www.tbmm.gov.tr/Yasama/Kanun/{id}` | TBMM kanun künyesi | Onaylı yasama kayıt GUID’si |
| `GET https://resmigazete.gov.tr/eskiler/{yyyy}/{MM}/{yyyyMMdd}[M{sıra}].pdf` | Resmî Gazete tarih ve mükerrer | URL’de yayım tarihi ve varsa mükerrer sırası. Sayı PDF künyesinden doğrulanır. |
| `GET https://resmigazete.gov.tr/arsiv/{sayı}.pdf` | Resmî Gazete numaralı tarihsel arşiv | URL’de onaylı arşiv sayısı. Yayım tarihi ve sayı PDF künyesinden doğrulanır. |
| `GET https://www.resmigazete.gov.tr/eskiler/{yyyy}/{MM}/{katalogdaki-belge}.htm` | Tarihçe ve ödeme mevzuatı yayımı | Tarihçe kataloğunun ilk yayımı veya ödeme mevzuatı kataloğundaki seçili değişiklik. |
| `GET https://resmigazete.gov.tr/eskiler/2021/12/20211201-1.htm` | Ödeme hizmetleri yönetmeliğinin ilk yayımı | Sabit resmî belge ve yayım künyesi. |
| `GET https://www.tbmm.gov.tr/Yasama/Kanun-Teklifleri-Sonuc-Sayfa` | TBMM teklif araması | Onaylı ifade veya esas no, varsa geliş tarihleri, güncel dönem seçimi, sayfa. |
| `GET https://www.tbmm.gov.tr/Yasama/KanunTeklifi/{id}` | TBMM gerekçe belgesi çözümleme | Onaylı teklif GUID’si. |
| `GET https://cdn.tbmm.gov.tr/KKBSPublicFile/D{dönem}/Y{yıl}/T2/WebOnergeMetni/{id}.pdf` | TBMM teklif PDF’inde gerekçe | Teklif kaydından alınan resmî PDF kimliği. Gerekçe arama ifadesi yerelde uygulanır. |
| `GET https://www.tbmm.gov.tr/Tutanaklar/Tutanaklar-Sonuc-Sayfa` | TBMM Genel Kurul tutanak araması | Onaylı ifade, yasama dönemi, varsa tarih aralığı, sayfa. |
| `GET https://www.tbmm.gov.tr/Yasama/KomisyonRaporlari-Sonuc-Sayfa` | TBMM esas komisyon raporları | Onaylı ifade veya sıra sayısı, dönem, varsa tarih aralığı, sayfa. |
| `GET https://cdn.tbmm.gov.tr/KKBSPublicFile/{katalogdaki-yol}/KanunMetni/{id}.htm[l]` | Tarihsel sürüm ve Resmî Gazete değişiklik zinciri için metin kanıtı | Katalogdaki ilk kanun ve değişiklik kanunu belge kimlikleri. Yürürlük tarihi ve madde seçimi yerelde uygulanır. |
| `POST https://ekapv2.kik.gov.tr/b_ihalearaclari/api/KurulKararlari/GetKurulKararlari` | KİK uyuşmazlık kararı | Onaylı tam karar numarası. |
| `POST https://ekapv2.kik.gov.tr/b_ihalearaclari/api/KurulKararlari/GetKurulKararlariDk` | KİK düzenleyici karar | Onaylı tam karar numarası. |
| `POST https://ekapv2.kik.gov.tr/b_ihalearaclari/api/KurulKararlari/GetKurulKararlariMk` | KİK mahkeme kararı | Onaylı tam karar numarası. |
| `GET https://ekap.kik.gov.tr/EKAP/Vatandas/KurulKararGoster.aspx?KararId={belgeKimliği}` | KİK kamu karar nüshası | Yerelde onaylı 64 haneli onaltılık belge kimliği. |
| `GET https://ekap.kik.gov.tr/EKAP/Ortak/BirBakistaIhale.aspx?IdareId={idare}&IhaleId={ihale}` | EKAP Bir Bakışta İhale · tekil kamu kaydı | Yayımlanan bağlantıdan iki onaylı 64 haneli kimlik. Tam İKN yanıt HTML’sinde yerelde doğrulanır. |
| `GET https://diyarbakir.meb.gov.tr/www/{seçiliDuyuruYolu}` | Diyarbakır İl Millî Eğitim Müdürlüğü · doğrudan temin | Onaylı DTN ile seçili sabit kurum yayımı. Tanımlı künye alanları dışındaki metin dönmez. |
| `GET https://inebolu.adalet.gov.tr/Arsiv/duyuru-{yıl}` | İnebolu Adliyesi · tarihsel satış ilanı | Onaylı 2020–2022 arşiv yılı, tam dosya numarası yerel eşleşme. PDF bağlantısı döner, dosya indirilmez. |
| `POST https://ekapv2.kik.gov.tr/b_ihalearama/api/Ihale/GetListByParameters` | EKAP ihale kaydı arama | Onaylı İKN yılı ve sıra numarası, ilk sonuç kümesi. |
| `POST https://ekapv2.kik.gov.tr/b_ihalearama/api/Ilan/GetList` | EKAP yayımlanmış ihale ilanı | Tam İKN ile eşleşen kamu ihale kaydının kimliği. |
| `GET https://spk.gov.tr/spk-bultenleri/{yıl}-yili-spk-bultenleri` | SPK yıllık bülten dizini | Yıl ve gerekiyorsa `s` dizin sayfası. Sayı dizinde yerelde seçilir. |
| `GET https://spk.gov.tr/data/{dizin-yolu}.pdf` | SPK bülteni | Resmî dizinde bulunan seçili bültenin PDF yolu. |
| `GET https://www.ticaret.gov.tr/tuketici/ticari-reklamlar/reklam-kurulu-kararlari` | Reklam Kurulu bülten dizini | Sabit dizin. Toplantı sayısı yerelde seçilir. |
| `GET https://ticaret.gov.tr/data/{dizin-yolu}.pdf` | Reklam Kurulu basın bülteni | Resmî dizindeki toplantı PDF yolu. Resmî aynı alan adı varyantı da kabul edilir. |
| `GET https://www.sigortatahkim.org/sayfa/bultenler` | Sigorta Tahkim E-Bülten dizini | Sabit seri dizini. Sayı yerelde seçilir. |
| `GET https://www.sigortatahkim.org/sayfa/hakem-karar-dergisi` | Sigorta Tahkim Hakem Karar Dergisi dizini | Sabit seri dizini. Sayı yerelde seçilir. |
| `GET https://www.sigortatahkim.org/content/CmsFiles/{dizin-yolu}.pdf` | Sigorta Tahkim seçili bülten veya dergi | Resmî dizinde bulunan seçili yayının PDF yolu. |
| `GET https://www.tcmb.gov.tr/kurlar/{yyyyMM}/{ddMMyyyy}.xml` | Tarihli gösterge kurları | URL’de gün. Döviz kodu yerelde seçilir. |
| `GET https://tuketici.ticaret.gov.tr/yayinlar/tuketici-konsey-kararlari/tuketici-konseyi` | Tüketici Konseyi yayın dizini | Yıl ve toplantı numarası yerelde seçilir. |
| `GET https://tuketici.ticaret.gov.tr/data/{duyuruKimliği}/{dosya}` | Tüketici Konseyi seçili belge | Aynı resmî dizindeki doğrulanmış dosya. |
| `GET https://ms.hmb.gov.tr/uploads/sites/12/{katalogdakiRehber}` | MASAK sektörel kamu rehberi PDF’i | Katalogdaki resmî yol. Sektör ve tarih yerelde seçilir. |
| `POST https://kararlarbilgibankasi.anayasa.gov.tr/api/core/public/search` | AYM norm ve bireysel başvuru araması | Karar türü, onaylı ifade veya numara ve sayfa |
| `GET https://kararlar.uyusmazlik.gov.tr/` | Uyuşmazlık kamu arama formu | Anonim form sayfası; arama metni bu istekte gönderilmez |
| `POST https://kararlar.uyusmazlik.gov.tr/` | Uyuşmazlık kamu araması | Onaylı ifade ve aynı sayfanın geçici anonim form alanları |
| `GET https://kararlar.uyusmazlik.gov.tr/Uploads/{yıl-numara}.pdf` | Uyuşmazlık karar metni | Arama kartının yayımlanmış PDF yolu ve ayrı belge onayı |
| `POST https://www.sayistay.gov.tr/KararlarDaire/DataTablesList` | Sayıştay Daire araması | Onaylı ifade, sıralama ve sayfalama |
| `GET https://www.sayistay.gov.tr/KararlarDaire/Detay/{kimlik}` | Sayıştay Daire karar metni | Arama kartının yayımlanmış karar kimliği ve ayrı belge onayı |
| `POST https://www.sayistay.gov.tr/KararlarTemyiz/DataTablesList` | Sayıştay Temyiz Kurulu araması | Onaylı ifade, sıralama ve sayfalama |
| `POST https://www.sayistay.gov.tr/KararlarGenelKurul/DataTablesList` | Sayıştay Genel Kurul araması | Onaylı ifade, sıralama ve sayfalama |
| `GET https://www.sayistay.gov.tr/reports/category/6-genel-butce-kapsamindaki-kamu-idareleri` | Sayıştay genel bütçe denetim raporu araması | Onaylı kurum araması, rapor yılı ve sayfa |
| `GET https://www.sayistay.gov.tr/reports/category/31-belediyeler---bagli-idareler` | Sayıştay belediye ve bağlı idare raporu araması | Onaylı kurum araması, rapor yılı ve sayfa |
| `GET https://www.sayistay.gov.tr/reports/{raporKodu}` | Sayıştay rapor sayfası | Resmî listede bulunan tekil kurum eşleşmesi |
| `GET https://www.sayistay.gov.tr/reports/download/{raporKodu}` | Sayıştay rapor PDF’i | Rapor sayfasında yayımlanan aynı kimlikli PDF bağlantısı |

Yargıtay, Danıştay, Emsal ve KYB için karar bağlantıları künye ile döner. Bedesten ve ikincil mevzuat da resmî doğrulama bağlantısını iletir. MCP sunucusu arama sırasında bu detay adreslerini açmaz. [Kataloğun tamamı](resmi-kaynak-matrisi.md)

Ticaret Sicili Gazetesi, KAP, MKK, Borsa İstanbul, İlan.gov.tr ve ulusal UYAP e-Satış için resmî tarayıcı bağlantısı verilir. YÖK künye sorgusu üç istek kullanır. Başlıkla birlikte yıl, tür veya dil verildiğinde ilk istek ayrıntılı tarama formuna gider. YÖK’ün onaylı yerel PDF komutu aynı oturumda en çok iki ek istek yapabilir. Yerel `public_trade_registry_read` ve `uyap-sale-notice-preview` seçilen PDF’i ağsız okur.

`public_source_list`, onaysız/uygunsuz çağrılar, geçerli oturum önbelleği tekrarları ve metin devam parçaları ağ isteği üretmez. Genel HTTP yönlendirme takibi kapalıdır. YÖK formu, aynı alan adındaki sabit sonuç rotasını doğruladıktan sonra ayrı bütçeli bir GET gönderir. Kamu ağ günlüğünde oturum çerezi ve form içeriği için alan bulunmaz. Geliştirme sırasında yapılan kamu formu incelemeleri ve paket derleme/geri yükleme trafiği çalışma zamanı envanterinden ayrıdır.

SPK, Reklam Kurulu ve Sigorta Tahkim bülten içi arama ifadeleri hiçbir kurum isteğinde gönderilmez. İfade, seçilen PDF’nin metin katmanına yerelde uygulanır.

`public_search_batch` mevcut `public_search` rotalarını kaynak bazında kullanır. Bir toplu aramada en çok beş farklı kaynak sıraya alınır. Yeni bir servis adresi eklenmedi. `public_search_refine` ve kaynak kartı tekilleştirmesi ağsızdır.

`public_citation_verify` önceden onaylanmış Bedesten okuması, Mevzuat kanun/madde sorgusu, tarihsel sürüm sorgusu ve AB Yayınlar Ofisi CELLAR künyesi rotalarında hedef başına istek bütçesi kullanır. Zincir, pasaj ve hash karşılaştırmaları yerelde yapılır. Atıf kenarları yeni ağ isteği oluşturmaz.

`public_local_search` ve `private-local-search` dosya izin listesini ve onaylı belgeleri yerelde okur. Sözcük ve vektör modları ağ isteği ve model çağrısı yapmaz. Kaynak URL’si sonuçta künye alanı olarak taşınır.

`petition_compare`, `petition-export-preview` ve `petition-export-save` ağ isteği yapmaz. İsteğe bağlı kamu pasajları, onaylı yerel kamu kopyasında doğrulanır. Kaynakça bağlantıları belgeye künye olarak yazılır.

`public_cache_list` ve `public_local_reference` yerel künye dosyalarından çalışır. `public-reference-preview` ve gömülü kaynak kartı görünümü de ağ isteği yapmaz. Kalıcı kayıt yalnız daha önce onaylanmış kamu arama ve okuma sonuçlarından oluşturulur.

`private-vault-mcp`, seçili davaların şifreli yerel kopyası ve yerel izin dosyasıyla ayrı stdio oturumunda açılır. `case_list`, `document_search`, `document_read` ve kasa içi `petition_compare` ağ isteği yapmaz.

`private-quotes-mcp` aynı kasadan yalnız onaylı pasajları yerel stdio istemcisine sunar. `quote_list`, `quote_read`, alıntı önizlemesi ve imzalı onay üretimi ağ isteği yapmaz. Dış model modu, bağlı istemciye teslim için ayrı onay gerektirir.
