using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using static AcikDava.HukukMcp.InstitutionDocumentParsing;

namespace AcikDava.HukukMcp;

internal static class DergiParkClient
{
    public static OfficialPublicDocument Read(byte[] bytes,string id)
    {
        if(!PublicBibliographicIdentifiers.IsArticleNumber(id))throw Unrecognized();
        XDocument xml;
        try
        {
            using var buffer=new MemoryStream(bytes,false);
            using var reader=XmlReader.Create(buffer,new(){XmlResolver=null,DtdProcessing=DtdProcessing.Prohibit,MaxCharactersInDocument=196608});
            xml=XDocument.Load(reader);
        }
        catch(XmlException){throw Unrecognized();}
        XNamespace oai="http://www.openarchives.org/OAI/2.0/",dublin="http://purl.org/dc/elements/1.1/",
            oaiDc="http://www.openarchives.org/OAI/2.0/oai_dc/";
        var root=xml.Root;
        if(root?.Name!=oai+"OAI-PMH")throw Unrecognized();
        if(root.Elements(oai+"error").Any(error=>(string?)error.Attribute("code")=="idDoesNotExist"))
            throw new ResearchFailure("not-found","DergiPark makale künyesi bulunamadı.");
        var records=root.Elements(oai+"GetRecord").SelectMany(result=>result.Elements(oai+"record")).ToArray();
        if(records.Length!=1)throw Unrecognized();
        var header=records[0].Element(oai+"header");
        var canonical=header?.Element(oai+"identifier")?.Value;
        if((string?)header?.Attribute("status")=="deleted"||
           (canonical!="oai:dergipark.org.tr:record/"+id&&canonical!="oai:dergipark.org.tr:article/"+id))
            throw Unrecognized();
        var metadata=records[0].Element(oai+"metadata")?.Element(oaiDc+"dc")??throw Unrecognized();
        string? First(string field,int max)=>metadata.Elements(dublin+field).Select(e=>e.Value.Trim())
            .FirstOrDefault(value=>value.Length is >0&&value.Length<=max&&!value.Any(char.IsControl));
        if(First("type",100)!="info:eu-repo/semantics/article")throw Unrecognized();
        var title=First("title",500)??throw Unrecognized();
        var date=Date(First("date",10)??"",["yyyy-MM-dd"]);
        var language=First("language",12)??"";
        if(!Regex.IsMatch(language,@"\A[a-z]{2,3}(?:-[A-Z]{2})?\z"))language="und";
        var identifiers=metadata.Elements(dublin+"identifier").Take(20).Select(element=>element.Value.Trim()).ToArray();
        var landing=identifiers.FirstOrDefault(value=>Regex.IsMatch(value,@"\Ahttps://dergipark\.org\.tr/(?:tr|en)/pub/[a-z0-9-]{1,80}/article/"+id+@"\z"))
            ??throw Unrecognized();
        var doi=identifiers.Where(value=>value.StartsWith("https://doi.org/",StringComparison.Ordinal))
            .Select(value=>value["https://doi.org/".Length..]).FirstOrDefault(PublicBibliographicIdentifiers.IsDoi);
        return new(title,"academic-article",id,date,language,"bibliography-only","",landing,doi);
    }
}
