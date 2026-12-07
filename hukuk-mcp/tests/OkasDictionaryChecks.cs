using AcikDava.HukukMcp;

internal static class OkasDictionaryChecks
{
    internal static void Run()
    {
        string[] pages =
        [
            """
            Sira CPV KODU KALEM ADI
            1 03000000 Tarım ürünleri Mal
            ORTAK KAMU ALIMLARI SÖZLÜĞÜ
            TAM ÜRÜN LİSTESİ
            """,
            """
            2 454541001 Taşınmaz kültür varlıklarının restorasyon işleri Yapım
            3 4522000014 Birden fazla satıra
            yayılan açıklama
            Yapım
            """
        ];

        if (OkasDictionaryPdf.Find(pages, "03000000", 3) != new OkasDictionaryItem("Tarım ürünleri", "Mal", 1, 1) ||
            OkasDictionaryPdf.Find(pages, "454541001", 3) != new OkasDictionaryItem("Taşınmaz kültür varlıklarının restorasyon işleri", "Yapım", 2, 2) ||
            OkasDictionaryPdf.Find(pages, "4522000014", 3) != new OkasDictionaryItem("Birden fazla satıra yayılan açıklama", "Yapım", 2, 3))
            throw new InvalidOperationException("OKAS must preserve leading zero, physical page, row, type and wrapped description.");

        Expect("okas-code-not-found", () => OkasDictionaryPdf.Find(pages, "31000000", 3));
        Expect("okas-archive-unverified", () => OkasDictionaryPdf.Find(pages, "03000000", 4));
        Expect("okas-archive-unverified", () => OkasDictionaryPdf.Find(["2 03000000 Mal"], "03000000", 1));
        Expect("okas-archive-unverified", () => OkasDictionaryPdf.Find(["1 03000000 Satır Eksik"], "03000000", 1));
        Expect("okas-archive-unverified", () => OkasDictionaryPdf.Find(["1 03000000 A Mal", "2 03000000 B Mal"], "03000000", 2));

        using var output = new StringWriter();
        using var errors = new StringWriter();
        var temporary = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".pdf");
        try
        {
            File.WriteAllText(temporary, "synthetic PDF with a different digest");
            string[] arguments = [OkasDictionaryPreview.Command, "--approve-pdf", temporary, "--code", "03000000"];
            if (OkasDictionaryPreview.Run(arguments, output, errors) != 2 || output.ToString().Length != 0 ||
                !errors.ToString().Contains("okas-archive-unverified", StringComparison.Ordinal) ||
                errors.ToString().Contains(Path.GetFileName(temporary), StringComparison.Ordinal))
                throw new InvalidOperationException("OKAS must fail closed when the archive bytes differ.");

            arguments[2] = Path.GetFileName(temporary);
            Expect("invalid-parameters", () => OkasDictionaryPreview.Preview(arguments));
        }
        finally
        {
            File.Delete(temporary);
        }

        Console.WriteLine("OKAS archive OK · exact 8–10 digits · wrapped rows · no altered archive or ambiguous code");
    }

    private static void Expect(string code, Action action)
    {
        try
        {
            action();
        }
        catch (ResearchFailure failure) when (failure.Code == code)
        {
            return;
        }
        throw new InvalidOperationException($"Expected OKAS archive failure {code}.");
    }
}
