using System.Reflection;
using System.Reflection.Emit;
using AcikDava.HukukMcp;

internal static class ArchitectureBoundaryChecks
{
    private static readonly Dictionary<ushort, OpCode> Instructions = typeof(OpCodes)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Where(field => field.FieldType == typeof(OpCode))
        .Select(field => (OpCode)field.GetValue(null)!)
        .ToDictionary(code => unchecked((ushort)code.Value));

    internal static void Run()
    {
        var assembly = typeof(OfficialTransport).Assembly;
        var providers = assembly.GetTypes().Where(type => type.GetProperties(BindingFlags.Static | BindingFlags.NonPublic)
            .Any(property => property.PropertyType == typeof(SearchSource))).ToHashSet();
        var tools = new HashSet<Type>
        {
            typeof(PublicCatalogServer), typeof(PublicResearchToolCalls), typeof(PublicSearchToolCalls), typeof(PublicDocumentToolCalls)
        };
        var localProfiles = new HashSet<Type>
        {
            typeof(PrivateVaultCommand), typeof(PrivateVaultTools), typeof(QuoteCommand), typeof(QuoteTools),
            typeof(QuoteApproval), typeof(PetitionCommand)
        };
        var sharedSearchCalls = new HashSet<Type>();
        var sawNetworkSend = false;
        foreach (var type in assembly.GetTypes())
        {
            const BindingFlags declared = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static |
                BindingFlags.Instance | BindingFlags.DeclaredOnly;
            var caller = type;
            while (caller.DeclaringType is { } outer)
                caller = outer;

            foreach (var method in type.GetMethods(declared).Cast<MethodBase>().Concat(type.GetConstructors(declared)))
            foreach (var call in Calls(method))
            {
                var owner = call.DeclaringType;
                if (owner == typeof(PublicCatalogServer) && localProfiles.Contains(caller))
                    throw new InvalidOperationException($"{caller.Name} depends on the public MCP catalog.");
                if (caller == typeof(QuoteApproval) && owner == typeof(PrivateVaultTools))
                    throw new InvalidOperationException("Quote approval depends on the vault MCP tools.");
                var directSend = owner is not null && typeof(HttpMessageInvoker).IsAssignableFrom(owner) &&
                    (call.Name.StartsWith("Send", StringComparison.Ordinal) || call.Name.StartsWith("Get", StringComparison.Ordinal) ||
                     call.Name.StartsWith("Post", StringComparison.Ordinal) || call.Name.StartsWith("Put", StringComparison.Ordinal) ||
                     call.Name.StartsWith("Patch", StringComparison.Ordinal) || call.Name.StartsWith("Delete", StringComparison.Ordinal));
                if (directSend && caller != typeof(OfficialTransport))
                    throw new InvalidOperationException($"{caller.Name} bypasses OfficialTransport.");
                sawNetworkSend |= directSend;
                if (call.IsConstructor && owner == typeof(HttpClient) && caller != typeof(OfficialNetwork))
                    throw new InvalidOperationException($"{caller.Name} creates a separate HTTP client.");
                if (!tools.Contains(caller) || owner is null)
                    continue;
                if (providers.Contains(owner) || owner == typeof(OfficialSearchClient) || owner == typeof(OfficialTransport))
                    throw new InvalidOperationException($"{caller.Name} calls source infrastructure directly.");
                if (caller == typeof(PublicSearchToolCalls) && call.Name == "Run" &&
                    (owner == typeof(PublicSearch) || owner == typeof(PublicSearchBatch)))
                    sharedSearchCalls.Add(owner);
            }
        }
        if (!sawNetworkSend || sharedSearchCalls.Count != 2)
            throw new InvalidOperationException("The shared network or search path was not exercised by the architecture inspection.");
        Console.WriteLine("Architecture boundaries OK · shared HTTP construction and sends · MCP through shared search · isolated private profiles");
    }

    private static IEnumerable<MethodBase> Calls(MethodBase method)
    {
        var bytes = method.GetMethodBody()?.GetILAsByteArray();
        if (bytes is null)
            yield break;

        var typeArguments = method.DeclaringType?.GetGenericArguments();
        var methodArguments = (method as MethodInfo)?.GetGenericArguments();
        for (var offset = 0; offset < bytes.Length;)
        {
            var first = bytes[offset++];
            var code = Instructions[first == 0xfe ? (ushort)(0xfe00 | bytes[offset++]) : first];
            if (code.OperandType == OperandType.InlineMethod &&
                method.Module.ResolveMethod(BitConverter.ToInt32(bytes, offset), typeArguments, methodArguments) is { } target)
                yield return target;

            offset += code.OperandType switch
            {
                OperandType.InlineNone => 0,
                OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
                OperandType.InlineVar => 2,
                OperandType.InlineI8 or OperandType.InlineR => 8,
                OperandType.InlineSwitch => (BitConverter.ToInt32(bytes, offset) + 1) * sizeof(int),
                _ => sizeof(int)
            };
        }
    }
}
