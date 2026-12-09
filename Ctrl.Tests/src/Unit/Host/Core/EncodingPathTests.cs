namespace Markwardt.ControlScript.Tests;

public sealed class EncodingPathTests
{
    private readonly CoreFixture fixture = new();

    [Fact]
    public async Task Base64EncodesStringsAndBytesAndDecodesToBytes()
    {
        V.Eq(V.S("aGVsbG8="), await fixture.Call("Base64", "Encode", V.S("hello")));
        V.Eq(V.S("AP8="), await fixture.Call("Base64", "Encode", new BytesValue(new byte[] { 0, 255 })));
        V.Eq(new BytesValue("hello"u8), await fixture.Call("Base64", "Decode", V.S("aGVsbG8=")));
        V.Eq(new BytesValue("hello"u8), await fixture.Call("Base64", "Decode", V.S(" aGVsbG8=\n")));
        await V.ThrowsTask("ValueError", async () => await fixture.Call("Base64", "Decode", V.S("not base64!")));
        await V.ThrowsTask("TypeError", async () => await fixture.Call("Base64", "Encode", V.I(1)));
    }

    [Theory]
    [InlineData("Md5", "900150983cd24fb0d6963f7d28e17f72")]
    [InlineData("Sha1", "a9993e364706816aba3e25717850c26c9cd0d89d")]
    [InlineData("Sha256", "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad")]
    [InlineData("Sha512", "ddaf35a193617abacc417349ae20413112e6fa4e89a97ea20a9eeee64b55d39a2192992a274fc1a836ba3c23a3feebbd454d4423643ce80e2a9ac94fa54ca49f")]
    public async Task HashComputesLowercaseHexadecimalDigests(string algorithm, string expected)
    {
        V.Eq(V.S(expected), await fixture.Call("Hash", "Compute", V.S("abc"), BuiltinEnumerations.HashAlgorithm.Member(algorithm)));
        V.Eq(V.S(expected), await fixture.Call("Hash", "Compute", new BytesValue("abc"u8), BuiltinEnumerations.HashAlgorithm.Member(algorithm)));
    }

    [Fact]
    public async Task HashDefaultsToSha256()
    {
        V.Eq(V.S("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"), await fixture.Call("Hash", "Compute", V.S(string.Empty)));
        await V.ThrowsTask("TypeError", async () => await fixture.Call("Hash", "Compute", V.I(1)));
    }

    [Fact]
    public async Task UuidIsARandomVersionFourIdentifier()
    {
        string first = ((StringValue)await fixture.Call("Uuid", "New")).Text;
        string second = ((StringValue)await fixture.Call("Uuid", "New")).Text;
        Assert.True(Guid.TryParse(first, out _));
        Assert.Equal('4', first[14]);
        Assert.Contains(first[19].ToString(), "89ab", StringComparison.Ordinal);
        Assert.NotEqual(first, second);
    }

    [Fact]
    public async Task UrlParseSplitsEveryPart()
    {
        RecordValue parts = (RecordValue)await fixture.Call("Url", "Parse", V.S("https://user:secret@Example.com:8080/a/b%20c?x=1&y=a%20b&z&x=2#frag"));
        Assert.Equal("UrlParts", parts.TypeName);
        V.Eq(V.S("https"), parts.Get("Scheme"));
        V.Eq(V.S("Example.com"), parts.Get("Host"));
        V.Eq(V.I(8080), parts.Get("Port"));
        V.Eq(V.S("user"), parts.Get("UserName"));
        V.Eq(V.S("/a/b%20c"), parts.Get("Path"));
        V.Eq(V.M(("x", V.S("2")), ("y", V.S("a b")), ("z", V.S(string.Empty))), parts.Get("Query"));
        V.Eq(V.S("frag"), parts.Get("Fragment"));
    }

    [Fact]
    public async Task UrlParseHandlesMissingPartsAndRelativeReferences()
    {
        RecordValue simple = (RecordValue)await fixture.Call("Url", "Parse", V.S("http://example.com"));
        V.Eq(V.Null, simple.Get("Port"));
        V.Eq(V.Null, simple.Get("UserName"));
        V.Eq(V.Null, simple.Get("Fragment"));
        V.Eq(V.S(string.Empty), simple.Get("Path"));
        V.Eq(V.M(), simple.Get("Query"));
        RecordValue relative = (RecordValue)await fixture.Call("Url", "Parse", V.S("/docs/index.html?q=1+2"));
        V.Eq(V.Null, relative.Get("Scheme"));
        V.Eq(V.Null, relative.Get("Host"));
        V.Eq(V.S("/docs/index.html"), relative.Get("Path"));
        V.Eq(V.M(("q", V.S("1 2"))), relative.Get("Query"));
        await V.ThrowsTask("ValueError", async () => await fixture.Call("Url", "Parse", V.S("http://host:99999/")));
    }

    [Fact]
    public async Task UrlBuildAssemblesTheText()
    {
        RecordValue parts = BuiltinRecords.UrlParts.Create([], [new("Scheme", V.S("https")), new("Host", V.S("example.com")), new("Port", V.I(8080)), new("UserName", V.S("me")), new("Path", V.S("/a b")), new("Query", V.M(("q", V.S("x y")), ("n", V.I(2)))), new("Fragment", V.S("top"))]);
        V.Eq(V.S("https://me@example.com:8080/a b?q=x%20y&n=2#top"), await fixture.Call("Url", "Build", parts));
        V.Eq(V.S("https://example.com/p"), await fixture.Call("Url", "Build", BuiltinRecords.UrlParts.Create([], [new("Scheme", V.S("https")), new("Host", V.S("example.com")), new("Path", V.S("p"))])));
        await V.ThrowsTask("TypeError", async () => await fixture.Call("Url", "Build", BuiltinRecords.TimeParts.Create([V.I(1), V.I(1), V.I(1), V.I(0), V.I(0), V.I(0), V.I(0), BuiltinEnumerations.Weekday.Member("Monday")], [])));
    }

    [Fact]
    public async Task UrlParseAndBuildRoundTrip()
    {
        string text = "https://example.com:8443/path?a=1&b=two%20words#section";
        ScriptValue parts = await fixture.Call("Url", "Parse", V.S(text));
        V.Eq(V.S("https://example.com:8443/path?a=1&b=two%20words#section"), await fixture.Call("Url", "Build", parts));
    }

    [Fact]
    public async Task UrlEncodeAndDecodeComponents()
    {
        V.Eq(V.S("a%20b%26c%3Dd%2Fe"), await fixture.Call("Url", "Encode", V.S("a b&c=d/e")));
        V.Eq(V.S("a b&c=d/e"), await fixture.Call("Url", "Decode", V.S("a%20b%26c%3Dd%2Fe")));
        V.Eq(V.S("%C3%A9"), await fixture.Call("Url", "Encode", V.S("é")));
    }

    [Fact]
    public async Task PathCombineJoinsAndAbsolutePartsReset()
    {
        V.Eq(V.S("a/b/c"), await fixture.Call("Path", "Combine", V.S("a"), V.S("b"), V.S("c")));
        V.Eq(V.S("a/b"), await fixture.Call("Path", "Combine", V.S("a/"), V.S("b")));
        V.Eq(V.S("/x/y"), await fixture.Call("Path", "Combine", V.S("a"), V.S("/x"), V.S("y")));
        V.Eq(V.S("a"), await fixture.Call("Path", "Combine", V.S(string.Empty), V.S("a")));
        V.Eq(V.S(string.Empty), await fixture.Call("Path", "Combine"));
        await V.ThrowsTask("TypeError", async () => await fixture.Call("Path", "Combine", V.S("a"), V.I(1)));
    }

    [Theory]
    [InlineData("/a/b.txt", "/a", "b.txt", "b", ".txt")]
    [InlineData("b.tar.gz", "", "b.tar.gz", "b.tar", ".gz")]
    [InlineData("/a/b/", "/a", "b", "b", "")]
    [InlineData("/a", "/", "a", "a", "")]
    [InlineData("/", "/", "", "", "")]
    [InlineData("/home/.bashrc", "/home", ".bashrc", ".bashrc", "")]
    [InlineData("a/b.d/c", "a/b.d", "c", "c", "")]
    public async Task PathComponents(string path, string directory, string fileName, string stem, string extension)
    {
        V.Eq(V.S(directory), await fixture.Call("Path", "Directory", V.S(path)));
        V.Eq(V.S(fileName), await fixture.Call("Path", "FileName", V.S(path)));
        V.Eq(V.S(stem), await fixture.Call("Path", "Stem", V.S(path)));
        V.Eq(V.S(extension), await fixture.Call("Path", "Extension", V.S(path)));
    }

    [Fact]
    public async Task AbsoluteNormalizesAgainstTheWorkingDirectory()
    {
        V.Eq(V.S("/work/project/a/c"), await fixture.Call("Path", "Absolute", V.S("a/b/../c/")));
        V.Eq(V.S("/x"), await fixture.Call("Path", "Absolute", V.S("/x//y/..")));
        V.Eq(V.S("/"), await fixture.Call("Path", "Absolute", V.S("/")));
        V.Eq(V.S("/work/project"), await fixture.Call("Path", "Absolute", V.S(".")));
    }

    [Fact]
    public async Task RelativeHasNoDotPrefix()
    {
        V.Eq(V.S("b/c.txt"), await fixture.Call("Path", "Relative", V.S("/a/b/c.txt"), V.S("/a")));
        V.Eq(V.S("../x"), await fixture.Call("Path", "Relative", V.S("/a/x"), V.S("/a/b")));
        V.Eq(V.S("src"), await fixture.Call("Path", "Relative", V.S("src"), V.S("/work/project")));
        V.Eq(V.S("."), await fixture.Call("Path", "Relative", V.S("/a"), V.S("/a")));
    }

    [Fact]
    public async Task ExpandReplacesALeadingTilde()
    {
        V.Eq(V.S("/home/user"), await fixture.Call("Path", "Expand", V.S("~")));
        V.Eq(V.S("/home/user/docs"), await fixture.Call("Path", "Expand", V.S("~/docs")));
        V.Eq(V.S("/x/~/y"), await fixture.Call("Path", "Expand", V.S("/x/~/y")));
        V.Eq(V.S("~other"), await fixture.Call("Path", "Expand", V.S("~other")));
    }

    [Theory]
    [InlineData("*.log", "a.log", true)]
    [InlineData("*.log", "/var/log/a.log", true)]
    [InlineData("*.log", "a.logx", false)]
    [InlineData("a?.txt", "ab.txt", true)]
    [InlineData("a?.txt", "a/.txt", false)]
    [InlineData("build/**", "build/x/y.o", true)]
    [InlineData("build/**", "other/build/x", false)]
    [InlineData("**/*.log", "a.log", true)]
    [InlineData("**/*.log", "x/y/a.log", true)]
    [InlineData("src/*.cs", "src/a.cs", true)]
    [InlineData("src/*.cs", "src/deep/a.cs", false)]
    [InlineData("src/**/*.cs", "src/deep/er/a.cs", true)]
    [InlineData("src/**/*.cs", "src/a.cs", true)]
    [InlineData("a.b", "aXb", false)]
    [InlineData("(x)", "(x)", true)]
    public async Task MatchesFollowsTheGlobRules(string pattern, string path, bool expected)
        => V.Eq(V.B(expected), await fixture.Call("Path", "Matches", V.S(pattern), V.S(path)));

    [Fact]
    public async Task WithinReturnsPathsInsideTheBase()
    {
        V.Eq(V.S("/base/dir/file.txt"), await fixture.Call("Path", "Within", V.S("/base/dir"), V.S("/base/dir/file.txt")));
        V.Eq(V.S("/base/dir/file.txt"), await fixture.Call("Path", "Within", V.S("/base/dir"), V.S("file.txt")));
        V.Eq(V.S("/base/dir/b"), await fixture.Call("Path", "Within", V.S("/base/dir"), V.S("a/../b")));
        V.Eq(V.S("/base/dir"), await fixture.Call("Path", "Within", V.S("/base/dir"), V.S(".")));
    }

    [Fact]
    public async Task WithinRejectsEscapes()
    {
        await V.ThrowsTask("ValueError", async () => await fixture.Call("Path", "Within", V.S("/base/dir"), V.S("../other")));
        await V.ThrowsTask("ValueError", async () => await fixture.Call("Path", "Within", V.S("/base/dir"), V.S("/etc/passwd")));
        await V.ThrowsTask("ValueError", async () => await fixture.Call("Path", "Within", V.S("/base/dir"), V.S("/base/dir2/file")));
    }

    [Fact]
    public async Task WithinResolvesSymbolicLinksThroughTheContext()
    {
        fixture.PathContext.Setup(context => context.ResolveSymbolicLinks("/base/dir/link")).Returns("/etc");
        await V.ThrowsTask("ValueError", async () => await fixture.Call("Path", "Within", V.S("/base/dir"), V.S("link")));
        fixture.PathContext.Setup(context => context.ResolveSymbolicLinks("/base/dir")).Returns("/real/dir");
        fixture.PathContext.Setup(context => context.ResolveSymbolicLinks("/real/dir/ok")).Returns("/real/dir/ok");
        V.Eq(V.S("/real/dir/ok"), await fixture.Call("Path", "Within", V.S("/base/dir"), V.S("ok")));
    }
}
