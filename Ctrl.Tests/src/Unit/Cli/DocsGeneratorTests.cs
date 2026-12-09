namespace Markwardt.ControlScript.Tests;

public sealed class DocsGeneratorTests : IDisposable
{
    public DocsGeneratorTests()
        => docs = new DocsGenerator(new RegistryComposer().Documentation(host.Services), new WidgetCatalog());

    private readonly HostFixture host = new();
    private readonly DocsGenerator docs;

    public void Dispose()
        => host.Dispose();

    [Fact]
    public void OverviewListsNamespacesEnumerationsRecordsAndWidgets()
    {
        IReadOnlyList<DocsEntry> overview = docs.Overview();

        Assert.Contains(overview, entry => entry.Kind == "namespace" && entry.Name == "Http");
        Assert.Contains(overview, entry => entry.Kind == "enumeration" && entry.Name == "Alignment");
        Assert.Contains(overview, entry => entry.Kind == "record" && entry.Name == "HttpResponse");
        Assert.Contains(overview, entry => entry.Kind == "widget" && entry.Name == "Button");
    }

    [Theory]
    [InlineData("Runtime")]
    [InlineData("Automation")]
    [InlineData("Dbus")]
    [InlineData("Accessibility")]
    [InlineData("Desktop")]
    public void OverviewListsEveryDocumentedNamespace(string name)
        => Assert.Single(docs.Overview(), entry => entry.Kind == "namespace" && entry.Name == name);

    [Fact]
    public void OverviewListsTheInstanceTypeAndTopicDescribesIt()
    {
        Assert.Contains(docs.Overview(), entry => entry.Kind == "type" && entry.Name == "Instance");
        Assert.Contains(docs.Topic("Instance"), entry => entry.Signature.StartsWith("Instance.Send(", StringComparison.Ordinal));
        Assert.Contains(docs.Topic("Runtime"), entry => entry.Signature.StartsWith("Runtime.Start(", StringComparison.Ordinal));
    }

    [Fact]
    public void ANamespaceTheRegistryHasIsDescribedFromTheRegistry()
    {
        IBuiltinRegistry registry = new IBuiltinRegistry.Factory().Create();
        registry.Function("Dbus", "Ping()", "Pings the bus.", arguments => NullValue.Instance);
        DocsGenerator generator = new(registry, new WidgetCatalog());

        DocsEntry dbus = Assert.Single(generator.Overview(), entry => entry.Kind == "namespace" && entry.Name == "Dbus");

        Assert.Equal("1 functions, 0 properties", dbus.Summary);
        Assert.Equal("Dbus.Ping()", Assert.Single(generator.Topic("Dbus")).Signature);
    }

    [Fact]
    public void AnEmptyRegistryListsNoNamespaces()
    {
        DocsGenerator generator = new(new IBuiltinRegistry.Factory().Create(), new WidgetCatalog());

        Assert.DoesNotContain(generator.Overview(), entry => entry.Kind == "namespace");
        Assert.Empty(generator.Topic("Automation"));
    }

    [Fact]
    public void OverviewNamespaceCountsFunctionsAndProperties()
    {
        DocsEntry http = docs.Overview().First(entry => entry.Kind == "namespace" && entry.Name == "Http");

        Assert.Matches(@"^\d+ functions, \d+ properties$", http.Summary);
    }

    [Fact]
    public void OverviewNamespacesAreSorted()
    {
        List<string> names = [.. docs.Overview().Where(entry => entry.Kind == "namespace").Select(entry => entry.Name)];

        Assert.Equal(names.Order(StringComparer.Ordinal), names);
    }

    [Fact]
    public void TopicOfANamespaceListsItsFunctionsWithSignatures()
    {
        IReadOnlyList<DocsEntry> entries = docs.Topic("Http");

        Assert.All(entries.Where(entry => entry.Kind == "function"), entry => Assert.StartsWith("Http.", entry.Signature));
        DocsEntry getJson = Assert.Single(entries, entry => entry.Name == "GetJson");
        Assert.StartsWith("Http.GetJson(url, headers = null", getJson.Signature);
        Assert.False(string.IsNullOrWhiteSpace(getJson.Summary));
    }

    [Theory]
    [InlineData("http")]
    [InlineData("HTTP")]
    [InlineData("Http")]
    public void TopicsAreCaseInsensitive(string topic)
        => Assert.NotEmpty(docs.Topic(topic));

    [Fact]
    public void TopicOfAGlobalFunction()
    {
        DocsEntry print = Assert.Single(docs.Topic("Print"));

        Assert.Equal("function", print.Kind);
        Assert.StartsWith("Print(", print.Signature);
    }

    [Fact]
    public void TopicOfAnEnumerationListsItsMembers()
    {
        DocsEntry alignment = Assert.Single(docs.Topic("Alignment"));

        Assert.Equal("enumeration", alignment.Kind);
        Assert.Contains("Center", alignment.Signature);
    }

    [Fact]
    public void TopicOfARecordListsItsFields()
    {
        DocsEntry record = Assert.Single(docs.Topic("HttpResponse"));

        Assert.StartsWith("HttpResponse(", record.Signature);
    }

    [Fact]
    public void TopicOfAWidgetListsPropertiesAndEvents()
    {
        IReadOnlyList<DocsEntry> entries = docs.Topic("Button");

        Assert.Contains(entries, entry => entry.Kind == "widget");
        Assert.Contains(entries, entry => entry.Kind == "widget-property" && entry.Name == "Variant");
        Assert.Contains(entries, entry => entry.Kind == "widget-event" && entry.Name == "Click");
    }

    [Fact]
    public void WidgetPropertySignaturesCarryTheirTypes()
    {
        DocsEntry variant = docs.Topic("Button").First(entry => entry.Kind == "widget-property" && entry.Name == "Variant");

        Assert.Matches(@"^Button\.Variant: \w+", variant.Signature);
    }

    [Fact]
    public void TheDefaultEventIsMarked()
    {
        IReadOnlyList<DocsEntry> events = [.. docs.Topic("Button").Where(entry => entry.Kind == "widget-event")];

        Assert.Contains(events, entry => entry.Summary.Contains("default event", StringComparison.Ordinal));
    }

    [Fact]
    public void UnknownTopicIsEmpty()
        => Assert.Empty(docs.Topic("DoesNotExist"));

    [Fact]
    public void SearchMatchesNamesAndDescriptions()
    {
        IReadOnlyList<DocsEntry> byName = docs.Search("GetJson");
        IReadOnlyList<DocsEntry> byDescription = docs.Search("Json body");

        Assert.Contains(byName, entry => entry.Name == "GetJson");
        Assert.Contains(byDescription, entry => entry.Name == "GetJson");
    }

    [Fact]
    public void SearchIsCaseInsensitive()
        => Assert.Equal(docs.Search("getjson").Count, docs.Search("GETJSON").Count);

    [Fact]
    public void SearchFindsEnumerationMembersAndWidgets()
    {
        Assert.Contains(docs.Search("Center"), entry => entry.Kind == "enumeration");
        Assert.Contains(docs.Search("Button"), entry => entry.Kind == "widget");
    }

    [Fact]
    public void SearchWithNoHitsIsEmpty()
        => Assert.Empty(docs.Search("zzzzqqqq"));

    [Fact]
    public void NamesAreSortedDistinctAndIncludeWidgetsAndGlobals()
    {
        IReadOnlyList<string> names = docs.Names();

        Assert.Equal(names.Distinct().Order(StringComparer.Ordinal), names);
        Assert.Contains("Http", names);
        Assert.Contains("Button", names);
        Assert.Contains("Print", names);
        Assert.Contains("Alignment", names);
    }

    [Fact]
    public void SuggestFindsCloseNames()
    {
        Assert.Contains("Http", docs.Suggest("Htpp"));
        Assert.Contains("Button", docs.Suggest("Buton"));
    }

    [Fact]
    public void SuggestIsCappedAtFive()
        => Assert.True(docs.Suggest("a").Count <= 5);

    [Fact]
    public void SuggestNothingForNonsense()
        => Assert.Empty(docs.Suggest("qqqqqqqqqqqqqqqqqqqq"));
}
