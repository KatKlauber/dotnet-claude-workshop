using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using BookTracker.Api.Tools;
using BookTracker.Core.Dtos;

namespace BookTracker.Tests;

public class BookTrackerToolsTests
{
    private static IReadOnlyDictionary<string, JsonElement> Input(object o)
        => JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(JsonSerializer.Serialize(o))!;

    [Fact]
    public void Definitions_ExposeThreeToolsWithExpectedNames()
    {
        Assert.Equal(
            ["find_book", "get_reading_progress", "update_reading_progress"],
            BookTrackerTools.Definitions.Select(t => t.Name).ToArray());
    }

    [Theory]
    [InlineData("find_book", new[] { "query" })]
    [InlineData("get_reading_progress", new[] { "bookId" })]
    [InlineData("update_reading_progress", new[] { "bookId", "status" })]
    public void Definitions_RequireExpectedInputFields(string name, string[] required)
    {
        var tool = BookTrackerTools.Definitions.Single(t => t.Name == name);

        Assert.Equal(required, tool.InputSchema.Required!.ToArray());
        Assert.False(string.IsNullOrWhiteSpace(tool.Description));
        foreach (var field in required)
        {
            Assert.True(tool.InputSchema.Properties!.ContainsKey(field));
        }
    }

    [Fact]
    public void UpdateTool_StatusSchemaListsAllStatuses()
    {
        var status = BookTrackerTools.UpdateReadingProgress.InputSchema.Properties!["status"];

        var values = status.GetProperty("enum").EnumerateArray().Select(e => e.GetString()).ToArray();

        Assert.Equal(["WantToRead", "Reading", "Completed"], values);
    }

    [Fact]
    public async Task FindBook_ReturnsMatchingBooksAsJson()
    {
        var (tools, _, _) = AgentTestSupport.CreateTools();

        var json = await tools.ExecuteAsync("find_book", Input(new { query = "dune" }));

        var books = JsonSerializer.Deserialize<List<BookDto>>(json)!;
        Assert.Equal(["Dune", "Dune Messiah"], books.Select(b => b.Title).ToArray());
    }

    [Fact]
    public async Task FindBook_WithNoMatch_ReturnsEmptyArray()
    {
        var (tools, _, _) = AgentTestSupport.CreateTools();

        var json = await tools.ExecuteAsync("find_book", Input(new { query = "zzz" }));

        Assert.Equal("[]", json);
    }

    [Fact]
    public async Task FindBook_WithNullQuery_TreatedAsEmptyString()
    {
        var (tools, _, _) = AgentTestSupport.CreateTools();

        var json = await tools.ExecuteAsync("find_book", Input(new { query = (string?)null }));

        Assert.Equal(3, JsonSerializer.Deserialize<List<BookDto>>(json)!.Count);
    }

    [Fact]
    public async Task FindBook_WithMissingQuery_ThrowsKeyNotFound()
    {
        var (tools, _, _) = AgentTestSupport.CreateTools();

        await Assert.ThrowsAsync<KeyNotFoundException>(() => tools.ExecuteAsync("find_book", Input(new { })));
    }

    [Fact]
    public async Task FindBook_WithNonStringQuery_Throws()
    {
        var (tools, _, _) = AgentTestSupport.CreateTools();

        await Assert.ThrowsAsync<InvalidOperationException>(() => tools.ExecuteAsync("find_book", Input(new { query = 5 })));
    }

    [Fact]
    public async Task GetReadingProgress_WithRecord_ReturnsDtoJson()
    {
        var (tools, _, progress) = AgentTestSupport.CreateTools(totalPages: 200);
        progress.Items.Add(new() { BookId = 1, CurrentPage = 50, Status = BookTracker.Core.Entities.ReadingStatus.Reading });

        var json = await tools.ExecuteAsync("get_reading_progress", Input(new { bookId = 1 }));

        var dto = JsonSerializer.Deserialize<ReadingProgressDto>(json)!;
        Assert.Equal(50, dto.CurrentPage);
        Assert.Equal(200, dto.TotalPages);
        Assert.Equal("Reading", dto.Status);
        Assert.Equal(25, dto.PercentComplete);
    }

    [Theory]
    [InlineData(1)]   // book exists, no progress row
    [InlineData(999)] // book does not exist
    public async Task GetReadingProgress_WithoutRecord_ReturnsJsonNull(int bookId)
    {
        var (tools, _, _) = AgentTestSupport.CreateTools();

        var json = await tools.ExecuteAsync("get_reading_progress", Input(new { bookId }));

        Assert.Equal("null", json);
    }

    [Fact]
    public async Task GetReadingProgress_WithMissingBookId_ThrowsKeyNotFound()
    {
        var (tools, _, _) = AgentTestSupport.CreateTools();

        await Assert.ThrowsAsync<KeyNotFoundException>(() => tools.ExecuteAsync("get_reading_progress", Input(new { })));
    }

    [Fact]
    public async Task GetReadingProgress_WithStringBookId_Throws()
    {
        var (tools, _, _) = AgentTestSupport.CreateTools();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => tools.ExecuteAsync("get_reading_progress", Input(new { bookId = "1" })));
    }

    [Fact]
    public async Task UpdateReadingProgress_StartsBook_CreatesRecord()
    {
        var (tools, _, progress) = AgentTestSupport.CreateTools();

        var json = await tools.ExecuteAsync("update_reading_progress",
            Input(new { bookId = 1, currentPage = 30, status = "Reading" }));

        var dto = JsonSerializer.Deserialize<ReadingProgressDto>(json)!;
        Assert.Equal("Reading", dto.Status);
        Assert.Equal(30, dto.CurrentPage);
        Assert.Equal(10, dto.PercentComplete);
        Assert.NotNull(dto.StartedOn);
        Assert.Single(progress.Items);
    }

    [Fact]
    public async Task UpdateReadingProgress_WithoutCurrentPage_DefaultsToZero()
    {
        var (tools, _, _) = AgentTestSupport.CreateTools();

        var json = await tools.ExecuteAsync("update_reading_progress", Input(new { bookId = 1, status = "Reading" }));

        Assert.Equal(0, JsonSerializer.Deserialize<ReadingProgressDto>(json)!.CurrentPage);
    }

    [Fact]
    public async Task UpdateReadingProgress_StatusIsCaseInsensitive()
    {
        var (tools, _, _) = AgentTestSupport.CreateTools();

        var json = await tools.ExecuteAsync("update_reading_progress", Input(new { bookId = 1, status = "reading" }));

        Assert.Equal("Reading", JsonSerializer.Deserialize<ReadingProgressDto>(json)!.Status);
    }

    [Fact]
    public async Task UpdateReadingProgress_SkippingToCompleted_ThrowsValidation()
    {
        var (tools, _, _) = AgentTestSupport.CreateTools();

        await Assert.ThrowsAsync<ValidationException>(() => tools.ExecuteAsync("update_reading_progress",
            Input(new { bookId = 1, currentPage = 10, status = "Completed" })));
    }

    [Fact]
    public async Task UpdateReadingProgress_PageBeyondTotal_ThrowsValidation()
    {
        var (tools, _, _) = AgentTestSupport.CreateTools(totalPages: 100);

        await Assert.ThrowsAsync<ValidationException>(() => tools.ExecuteAsync("update_reading_progress",
            Input(new { bookId = 1, currentPage = 101, status = "Reading" })));
    }

    [Fact]
    public async Task UpdateReadingProgress_UnknownStatus_ThrowsValidation()
    {
        var (tools, _, _) = AgentTestSupport.CreateTools();

        var ex = await Assert.ThrowsAsync<ValidationException>(() => tools.ExecuteAsync("update_reading_progress",
            Input(new { bookId = 1, status = "Abandoned" })));

        Assert.Contains("Abandoned", ex.Message);
    }

    [Fact]
    public async Task UpdateReadingProgress_UnknownBook_ThrowsKeyNotFound()
    {
        var (tools, _, _) = AgentTestSupport.CreateTools();

        await Assert.ThrowsAsync<KeyNotFoundException>(() => tools.ExecuteAsync("update_reading_progress",
            Input(new { bookId = 999, status = "Reading" })));
    }

    [Fact]
    public async Task UpdateReadingProgress_MissingStatus_ThrowsKeyNotFound()
    {
        var (tools, _, _) = AgentTestSupport.CreateTools();

        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => tools.ExecuteAsync("update_reading_progress", Input(new { bookId = 1 })));
    }

    [Fact]
    public async Task UpdateReadingProgress_NullStatus_TreatedAsEmptyAndRejected()
    {
        var (tools, _, _) = AgentTestSupport.CreateTools();

        await Assert.ThrowsAsync<ValidationException>(() => tools.ExecuteAsync("update_reading_progress",
            Input(new { bookId = 1, status = (string?)null })));
    }

    [Fact]
    public async Task UpdateReadingProgress_FractionalPage_Throws()
    {
        var (tools, _, _) = AgentTestSupport.CreateTools();

        await Assert.ThrowsAsync<FormatException>(() => tools.ExecuteAsync("update_reading_progress",
            Input(new { bookId = 1, currentPage = 1.5, status = "Reading" })));
    }

    [Theory]
    [InlineData("nope")]
    [InlineData("")]
    [InlineData("FIND_BOOK")]
    public async Task ExecuteAsync_UnknownTool_ReturnsUnknownToolMessage(string name)
    {
        var (tools, _, _) = AgentTestSupport.CreateTools();

        var result = await tools.ExecuteAsync(name, Input(new { }));

        Assert.Equal($"Unknown tool: {name}", result);
    }
}
