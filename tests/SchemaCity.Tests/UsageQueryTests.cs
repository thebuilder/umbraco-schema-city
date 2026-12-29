using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using NPoco;
using SchemaCity.Models;
using SchemaCity.Usage;
using UmbracoConstants = Umbraco.Cms.Core.Constants;

namespace SchemaCity.Tests;

/// <summary>The usage queries against SQLite tables with the columns they read.</summary>
public sealed class UsageQueryTests : IDisposable
{
    private static readonly Guid PageKey = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid CardKey = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid BlocksKey = Guid.Parse("33333333-3333-3333-3333-333333333333");

    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly Database _database;

    public UsageQueryTests()
    {
        _connection.Open();
        _database = new Database(_connection, DatabaseType.SQLite);
        foreach (string table in new[]
        {
            "umbracoNode (id INTEGER, uniqueId TEXT, nodeObjectType TEXT, level INTEGER, trashed INTEGER)",
            "umbracoContent (nodeId INTEGER, contentTypeId INTEGER)",
            "umbracoDocument (nodeId INTEGER, published INTEGER)",
            "umbracoContentVersion (id INTEGER, nodeId INTEGER, versionDate TEXT, [current] INTEGER)",
            "umbracoDocumentCultureVariation (nodeId INTEGER, languageId INTEGER, available INTEGER)",
            "umbracoLanguage (id INTEGER, languageISOCode TEXT)",
            "umbracoRelation (relType INTEGER, parentId INTEGER, childId INTEGER)",
            "umbracoRelationType (id INTEGER, alias TEXT)",
            "umbracoPropertyData (versionId INTEGER, propertyTypeId INTEGER, textValue TEXT)",
            "cmsPropertyType (id INTEGER, contentTypeId INTEGER, dataTypeId INTEGER, Alias TEXT)",
            "umbracoDataType (nodeId INTEGER, propertyEditorAlias TEXT)",
            "cmsContentType2ContentType (childContentTypeId INTEGER, parentContentTypeId INTEGER)",
        })
        {
            _database.Execute("CREATE TABLE " + table);
        }

        AddType(1, PageKey);
        AddType(2, CardKey);
        _database.Execute("INSERT INTO umbracoNode VALUES (3, @0, @1, 1, 0)", BlocksKey, UmbracoConstants.ObjectTypes.DataType);
        _database.Execute("INSERT INTO umbracoDataType VALUES (3, 'Umbraco.BlockList')");
        _database.Execute("INSERT INTO cmsPropertyType VALUES (1, 2, 3, 'blocks')");
        _database.Execute("INSERT INTO umbracoLanguage VALUES (1, 'en-US')");
    }

    public void Dispose()
    {
        _database.Dispose();
        _connection.Dispose();
    }

    [Fact]
    public void Elements_in_the_library_are_counted_with_their_state_cultures_and_blocks()
    {
        AddLibrary();
        AddElement(10, published: true, trashed: false);
        AddElement(11, published: false, trashed: false);
        AddElement(12, published: false, trashed: true);
        _database.Execute("INSERT INTO umbracoElementCultureVariation VALUES (10, 1, 1)");
        AddBlockValue(10);

        UsageReport report = Read(hasLibrary: true);

        TypeUsage card = report.ByType[CardKey.ToString()];
        Assert.Equal((3, 1, 1, 1), (card.Total, card.Published, card.Drafts, card.Trashed));
        Assert.Equal(["en-US"], card.Cultures);
        Assert.Equal(1, report.Blocks!.ValuesRead);
        Assert.Equal(new ElementBlocks(PageKey.ToString(), 1, 0, 1), Assert.Single(Assert.Single(report.Blocks.ByDataType).Elements));
    }

    [Fact]
    public void An_element_at_the_top_of_the_library_is_not_a_root_of_the_content_tree()
    {
        AddLibrary();
        AddElement(10, published: true, trashed: false);
        AddDocument(20);

        UsageReport report = Read(hasLibrary: true);

        Assert.Equal(0, report.ByType[CardKey.ToString()].RootInstances);
        Assert.Equal(1, report.ByType[PageKey.ToString()].RootInstances);
    }

    [Fact]
    public void Umbraco_17_has_no_library_tables_to_read()
    {
        AddDocument(20);
        AddBlockValue(20);

        UsageReport report = Read(hasLibrary: false);

        TypeUsage page = report.ByType[PageKey.ToString()];
        Assert.Equal((1, 1, 0, 0), (page.Total, page.Published, page.Drafts, page.Trashed));
        Assert.Equal(1, report.Blocks!.ValuesRead);
        Assert.False(report.Blocks.Partial);
    }

    private UsageReport Read(bool hasLibrary) =>
        new UsageCollector(null!, NullLogger<UsageCollector>.Instance).Read(_database, hasLibrary);

    private void AddLibrary()
    {
        _database.Execute("CREATE TABLE umbracoElement (nodeId INTEGER, published INTEGER)");
        _database.Execute("CREATE TABLE umbracoElementCultureVariation (nodeId INTEGER, languageId INTEGER, available INTEGER)");
    }

    private void AddType(int id, Guid key) =>
        _database.Execute("INSERT INTO umbracoNode VALUES (@0, @1, @2, 1, 0)", id, key, UmbracoConstants.ObjectTypes.DocumentType);

    private void AddElement(int id, bool published, bool trashed)
    {
        AddInstance(id, typeId: 2, trashed);
        _database.Execute("INSERT INTO umbracoElement VALUES (@0, @1)", id, published);
    }

    private void AddDocument(int id)
    {
        AddInstance(id, typeId: 1, trashed: false);
        _database.Execute("INSERT INTO umbracoDocument VALUES (@0, 1)", id);
    }

    private void AddInstance(int id, int typeId, bool trashed)
    {
        _database.Execute("INSERT INTO umbracoNode VALUES (@0, @1, @2, 1, @3)", id, Guid.NewGuid(), Guid.NewGuid(), trashed);
        _database.Execute("INSERT INTO umbracoContent VALUES (@0, @1)", id, typeId);
        _database.Execute("INSERT INTO umbracoContentVersion VALUES (@0, @0, '2026-09-01 12:00:00', 1)", id);
    }

    /// <summary>A stored block list with one Page block, on the version that shares the instance's id.</summary>
    private void AddBlockValue(int id) =>
        _database.Execute(
            "INSERT INTO umbracoPropertyData VALUES (@0, 1, @1)",
            id,
            $$"""{"contentData":[{"contentTypeKey":"{{PageKey}}","values":[]}],"settingsData":[]}""");
}
