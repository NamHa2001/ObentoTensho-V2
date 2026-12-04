using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using ObentoTensho.Contracts.Enums;
using ObentoTensho.Core.Chat.Domain;
using ObentoTensho.Core.Chat.Tools;
using ObentoTensho.Infrastructure.Chat;

namespace ObentoTensho.UnitTests.Chat;

// docs/srs/24 bước 4: nối Google generateContent. Khóa chỉ ở header, đổi đúng định dạng lượt/công cụ, lỗi ⇒ null
public sealed class GoogleChatModelTests
{
    private const string Key = "test-key-123";
    private const string Model = "test-model";
    private const string Busy = """{"error":{"status":"UNAVAILABLE"}}""";

    [Fact]
    public async Task Khoa_nam_o_header_khong_nam_trong_URL_va_goi_dung_mo_hinh()
    {
        var handler = new StubHandler(HttpStatusCode.OK, """{"candidates":[{"content":{"parts":[{"text":"Xin chào"}]}}]}""");

        var reply = await Create(handler).CompleteAsync(Prompt([new ChatTurn(ChatRole.User, "Chào")]), CancellationToken.None);

        Assert.Equal("Xin chào", reply?.Text);
        Assert.Equal($"https://google.test/v1beta/models/{Model}:generateContent", handler.Uri);
        Assert.DoesNotContain(Key, handler.Uri, StringComparison.Ordinal);
        Assert.Equal(Key, handler.ApiKey);
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests, """{"error":{"code":429,"status":"RESOURCE_EXHAUSTED"}}""")]
    [InlineData(HttpStatusCode.ServiceUnavailable, """{"error":{"code":503,"status":"UNAVAILABLE"}}""")]
    [InlineData(HttpStatusCode.OK, """{"candidates":[{"finishReason":"SAFETY"}]}""")]
    [InlineData(HttpStatusCode.OK, """{"promptFeedback":{"blockReason":"OTHER"}}""")]
    public async Task Google_loi_het_han_muc_hoac_chan_noi_dung_thi_tra_null(HttpStatusCode status, string body)
    {
        Assert.Null(await Create(new StubHandler(status, body)).CompleteAsync(Prompt([new ChatTurn(ChatRole.User, "Chào")]), CancellationToken.None));
    }

    [Fact]
    public async Task Google_qua_tai_503_thi_thu_lai_mot_lan()
    {
        var handler = new StubHandler((HttpStatusCode.ServiceUnavailable, Busy), (HttpStatusCode.OK, """{"candidates":[{"content":{"parts":[{"text":"Được rồi"}]}}]}"""));

        var reply = await Create(handler).CompleteAsync(Prompt([new ChatTurn(ChatRole.User, "Chào")]), CancellationToken.None);

        Assert.Equal("Được rồi", reply?.Text);
        Assert.Equal(2, handler.Calls);
    }

    [Fact]
    public async Task Het_han_muc_429_khong_thu_lai_qua_tai_hai_lan_thi_dung()
    {
        var quota = new StubHandler(HttpStatusCode.TooManyRequests, """{"error":{"status":"RESOURCE_EXHAUSTED"}}""");
        Assert.Null(await Create(quota).CompleteAsync(Prompt([new ChatTurn(ChatRole.User, "Chào")]), CancellationToken.None));
        Assert.Equal(1, quota.Calls);

        var busy = new StubHandler(HttpStatusCode.ServiceUnavailable, Busy);
        Assert.Null(await Create(busy).CompleteAsync(Prompt([new ChatTurn(ChatRole.User, "Chào")]), CancellationToken.None));
        Assert.Equal(2, busy.Calls);
    }

    [Fact]
    public void Gui_luot_cong_cu_dung_dinh_dang_va_giu_chu_ky()
    {
        var call = new ChatToolCall(ChatToolNames.GetMenuItem, JsonSerializer.SerializeToElement(new { slug = "com-ga" }), "call-1", "sig-abc");
        var turns = new[]
        {
            new ChatTurn(ChatRole.User, "Cơm gà bao nhiêu?"),
            new ChatTurn(ChatRole.Assistant, string.Empty) { ToolCalls = [call] },
            new ChatTurn(ChatRole.User, string.Empty) { ToolResults = [new ChatToolResult(ChatToolNames.GetMenuItem, """{"price":65000}""", "call-1")] },
        };

        var request = GoogleChatPayload.Request(Prompt(turns), 600);

        Assert.Equal("Lời dặn", request["systemInstruction"]!["parts"]![0]!["text"]!.GetValue<string>());
        var contents = request["contents"]!.AsArray();
        Assert.Equal(["user", "model", "user"], contents.Select(c => c!["role"]!.GetValue<string>()), StringComparer.Ordinal);
        var modelPart = contents[1]!["parts"]![0]!;
        Assert.Equal("sig-abc", modelPart["thoughtSignature"]!.GetValue<string>());
        Assert.Equal("com-ga", modelPart["functionCall"]!["args"]!["slug"]!.GetValue<string>());
        Assert.Equal("call-1", modelPart["functionCall"]!["id"]!.GetValue<string>());
        var response = contents[2]!["parts"]![0]!["functionResponse"]!;
        Assert.Equal(65000, response["response"]!["price"]!.GetValue<int>());
        Assert.Equal(600, request["generationConfig"]!["maxOutputTokens"]!.GetValue<int>());
    }

    [Fact]
    public void Cong_cu_khong_doi_so_thi_bo_parameters_cong_cu_co_doi_so_thi_gui_luoc_do()
    {
        var declarations = GoogleChatPayload.Request(Prompt([new ChatTurn(ChatRole.User, "x")]), 600)["tools"]![0]!["functionDeclarations"]!.AsArray();

        Assert.Equal(ChatToolCatalog.All.Count, declarations.Count);
        var hours = declarations.Single(d => string.Equals(d!["name"]!.GetValue<string>(), ChatToolNames.GetOpeningHours, StringComparison.Ordinal))!;
        Assert.Null(hours["parameters"]);
        var item = declarations.Single(d => string.Equals(d!["name"]!.GetValue<string>(), ChatToolNames.GetMenuItem, StringComparison.Ordinal))!;
        Assert.Equal("slug", item["parameters"]!["required"]![0]!.GetValue<string>());
    }

    [Fact]
    public void Doc_yeu_cau_cong_cu_kem_chu_ky_va_bo_phan_suy_nghi()
    {
        var body = JsonDocument.Parse("""
            {"candidates":[{"content":{"role":"model","parts":[
              {"text":"đang nghĩ","thought":true},
              {"functionCall":{"name":"find_menu_items","args":{"query":"gà"},"id":"c9"},"thoughtSignature":"sig-1"},
              {"functionCall":{"name":"get_opening_hours"}}
            ]}}]}
            """).RootElement;

        var reply = GoogleChatPayload.Reply(body)!;

        Assert.Null(reply.Text);
        Assert.Equal(2, reply.ToolCalls.Count);
        Assert.Equal("gà", reply.ToolCalls[0].Arguments.GetProperty("query").GetString());
        Assert.Equal(("c9", "sig-1"), (reply.ToolCalls[0].Id, reply.ToolCalls[0].ProviderState));
        Assert.Equal(JsonValueKind.Object, reply.ToolCalls[1].Arguments.ValueKind);
    }

    [Theory]
    [InlineData("""{"error":{"status":"RESOURCE_EXHAUSTED","message":"chi tiết"}}""", "RESOURCE_EXHAUSTED")]
    [InlineData("không phải JSON", null)]
    public void Log_chi_lay_ma_trang_thai_loi(string body, string? expected)
    {
        Assert.Equal(expected, GoogleChatPayload.ErrorStatus(body));
    }

    private static ChatPrompt Prompt(IReadOnlyList<ChatTurn> turns) => new("Lời dặn", turns, ChatToolCatalog.All);

    private static GoogleChatModel Create(StubHandler handler) =>
        new(new StubFactory(handler), Options.Create(new ChatOptions { Provider = ChatOptions.Google, ApiKey = Key, Model = Model }), TimeProvider.System, NullLogger<GoogleChatModel>.Instance);

    private sealed class StubFactory(StubHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false) { BaseAddress = new Uri("https://google.test/v1beta/") };
    }

    // Trả lần lượt các phản hồi; hết danh sách thì lặp phản hồi cuối
    private sealed class StubHandler(params (HttpStatusCode Status, string Body)[] responses) : HttpMessageHandler
    {
        public StubHandler(HttpStatusCode status, string body)
            : this([(status, body)])
        {
        }

        public int Calls { get; private set; }

        public string? Uri { get; private set; }

        public string? ApiKey { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Uri = request.RequestUri?.ToString();
            ApiKey = request.Headers.TryGetValues("x-goog-api-key", out var values) ? values.Single() : null;
            var (status, body) = responses[Math.Min(Calls, responses.Length - 1)];
            Calls++;
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
        }
    }
}
