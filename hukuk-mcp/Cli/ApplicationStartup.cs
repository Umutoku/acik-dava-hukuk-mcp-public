using System.Text;

namespace AcikDava.HukukMcp;

internal static class ApplicationStartup
{
    internal static Task<int> Run(string[] args) => args.FirstOrDefault() switch
    {
        "--version" when args.Length == 1 => Task.FromResult(WriteVersion()),
        PublicCacheTools.PreviewCommand => Task.FromResult(PublicCacheTools.RunPreview(args)),
        LegiArticlePreview.Command => Task.FromResult(LegiArticlePreview.Run(args, Console.Out, Console.Error)),
        JudilibreDecisionPreview.Command => Task.FromResult(JudilibreDecisionPreview.Run(args, Console.Out, Console.Error)),
        DilaCassDecisionPreview.Command => Task.FromResult(DilaCassDecisionPreview.Run(args, Console.Out, Console.Error)),
        IloCeacrPdfPreview.Command => Task.FromResult(IloCeacrPdfPreview.Run(args, Console.Out, Console.Error)),
        ItalyEcliPreview.Command => Task.FromResult(ItalyEcliPreview.Run(args, Console.Out, Console.Error)),
        TurkPatentBulletinPreview.Command => Task.FromResult(TurkPatentBulletinPreview.Run(args, Console.Out, Console.Error)),
        TihekDecisionPreview.Command => Task.FromResult(TihekDecisionPreview.Run(args, Console.Out, Console.Error)),
        TedCpvPreview.Command => Task.FromResult(TedCpvPreview.Run(args, Console.Out, Console.Error)),
        OkasDictionaryPreview.Command => Task.FromResult(OkasDictionaryPreview.Run(args, Console.Out, Console.Error)),
        DirectProcurementPdfPreview.Command => Task.FromResult(DirectProcurementPdfPreview.Run(args, Console.Out, Console.Error)),
        DenizliTenderNoticePreview.Command => Task.FromResult(DenizliTenderNoticePreview.Run(args, Console.Out, Console.Error)),
        CesmeTenderNoticePreview.Command => Task.FromResult(CesmeTenderNoticePreview.Run(args, Console.Out, Console.Error)),
        UyapSaleNoticePreview.Command => Task.FromResult(UyapSaleNoticePreview.Run(args, Console.Out, Console.Error)),
        YokThesisPdfCommand.Command or CompetitionOpenDataset.RefreshCommand or StatuteHistoryCorpus.Command =>
            PublicMaintenanceCommands.Run(args),
        TradeRegistryGazetteCommand.PreviewCommand => RunTradeRegistry(args),
        { } command when PrivateVaultCommand.Handles(command) => PrivateVaultCommand.Run(args),
        { } command when QuoteCommand.Handles(command) => QuoteCommand.Run(args),
        { } command when PetitionCommand.Handles(command) => PetitionCommand.Run(args),
        LocalSearchRequest.PrivateCommand => RunPrivateSearch(args),
        _ => ResearchMcpHost.Run(args)
    };

    private static int WriteVersion()
    {
        Console.WriteLine(AppInfo.Version);
        return 0;
    }

    private static async Task<int> RunTradeRegistry(string[] args)
    {
        Console.InputEncoding = Encoding.UTF8;
        return await TradeRegistryGazetteCommand.Run(args, Console.In, Console.Out, Console.Error);
    }

    private static async Task<int> RunPrivateSearch(string[] args)
    {
        Console.InputEncoding = Encoding.UTF8;
        return await PrivateLocalSearchCommand.Run(args, Console.In, Console.Out, Console.Error);
    }
}
