using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using XiaobaDesktop;

internal static class AssistantModelChecks
{
    private const string Endpoint = "https://example.invalid/v1";
    private const string Token = "test-only-dummy-token";
    private const string Prompt = "请改写这句\n\"小巴，今天好！\"";

    // This handler is the entire transport. No listener, network, or actual credentials.
    private sealed class Fake : HttpMessageHandler
    {
        internal int Calls;
        internal Uri Address;
        internal string Body, Authorization;
        internal string Response = @"{""choices"":[{""message"":{""role"":""assistant"",""content"":""你好！""}}]}";
        internal HttpStatusCode Status = HttpStatusCode.OK;
        internal CancellationTokenSource Cancel;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Calls++;
            Address = request.RequestUri;
            Check(request.Method == HttpMethod.Post && request.Content.Headers.ContentType.MediaType == "application/json",
                "JSON POST");
            Body = await request.Content.ReadAsStringAsync().ConfigureAwait(false);
            Authorization = request.Headers.Authorization == null ? null : request.Headers.Authorization.ToString();
            if (Cancel != null)
            {
                Cancel.Cancel();
                Check(token.IsCancellationRequested, "cancellation reaches the transport");
                token.ThrowIfCancellationRequested();
            }
            return new HttpResponseMessage(Status) { Content = new StringContent(Response, Encoding.UTF8, "application/json") };
        }
    }

    private static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException("Assistant model: " + label);
    }

    private static T Reject<T>(Action action, string label) where T : Exception
    {
        try { action(); }
        catch (T ex) { return ex; }
        throw new InvalidOperationException("Assistant model accepted " + label);
    }

    private static string Send(AssistantModel model, Fake fake, string key = Token,
        CancellationToken token = default(CancellationToken))
    {
        return model.SendAsync(key, token, fake).GetAwaiter().GetResult();
    }

    internal static void Run()
    {
        foreach (string address in new[] { "", "http://example.invalid", "http://localhost.example.invalid",
            "http://192.0.2.1:8000", "ftp://127.0.0.1", "https://user@example.invalid",
            Endpoint + "?key=dummy", Endpoint + "#fragment", @"https://example.invalid\v1" })
            Reject<ArgumentException>(() => new AssistantModel(address, "model", Prompt), "invalid endpoint");
        foreach (string prompt in new[] { "  ", new string('字', 3001) })
            Reject<ArgumentException>(() => new AssistantModel(Endpoint, "model", prompt), "invalid prompt");
        Reject<ArgumentException>(() => new AssistantModel(Endpoint, "bad name", Prompt), "invalid model name");

        var model = new AssistantModel(Endpoint + "/", "test/model", Prompt);
        var transport = new Fake();
        Check(Send(model, transport) == "你好！" && transport.Calls == 1 && !model.Local &&
            transport.Address.AbsoluteUri == Endpoint + "/chat/completions", "standard response and endpoint");
        Check(transport.Authorization == "Bearer " + Token && !transport.Body.Contains(Token), "header-only token");
        var body = (Dictionary<string,object>)new JavaScriptSerializer().DeserializeObject(transport.Body);
        var turns = (object[])body["messages"];
        var turn = (Dictionary<string,object>)turns[0];
        Check(body.Count == 3 && (string)body["model"] == "test/model" && !(bool)body["stream"] &&
            turns.Length == 1 && turn.Count == 2 && (string)turn["role"] == "user" && (string)turn["content"] == Prompt,
            "exactly one explicit user message, no history or tools");
        const string local = "http://127.0.0.1:11434/v1/chat/completions";
        var offline = new AssistantModel(local, "demo", "下一次");
        transport = new Fake();
        Check(Send(offline, transport, "") == "你好！" && offline.Local && transport.Address.AbsoluteUri == local &&
            transport.Authorization == null && !transport.Body.Contains(Token), "local request without credentials");

        transport = new Fake();
        foreach (string invalid in new[] { "test key", "bad\r\nheader", new string('k', 1025) })
            Reject<ArgumentException>(() => Send(model, transport, invalid), "invalid token");
        Reject<OperationCanceledException>(() => Send(model, transport, Token, new CancellationToken(true)), "pre-cancel");
        Check(transport.Calls == 0, "invalid and cancelled requests never sent");
        using (var cancel = new CancellationTokenSource())
        {
            transport = new Fake { Cancel = cancel };
            Reject<OperationCanceledException>(() => Send(model, transport, Token, cancel.Token), "in-flight cancellation");
            Check(transport.Calls == 1, "no retry on cancellation");
        }
        foreach (var status in new[] { HttpStatusCode.Redirect, HttpStatusCode.Unauthorized, HttpStatusCode.BadGateway })
        {
            transport = new Fake { Status = status, Response = "PRIVATE " + Token };
            var error = Reject<IOException>(() => Send(model, transport), "HTTP failure");
            Check(transport.Calls == 1 && error.Message.Contains(((int)status).ToString()) &&
                !error.Message.Contains("PRIVATE") && !error.Message.Contains(Token), "HTTP error excludes server body");
        }
        string longText = new string('字', 8000);
        var answer = new JavaScriptSerializer().Serialize(new { choices = new[] {
            new { message = new { content = longText + "EXTRA" } }
        } });
        string shown = Send(model, new Fake { Response = answer });
        Check(shown.StartsWith(longText, StringComparison.Ordinal) && !shown.Contains("EXTRA") &&
            shown.Length < longText.Length + 100, "long answers clipped before display");
        Reject<HttpRequestException>(() => Send(model, new Fake { Response = new string('x', 262145) }),
            "oversized HTTP response");
        foreach (string response in new[] { "{", "null", "{}", @"{""choices"":[]}", @"{""choices"":[null]}",
            @"{""choices"":[{""message"":{""content"":"" ""}}]}", @"{""choices"":[{""message"":{""content"":123}}]}",
            @"{""choices"":[{""message"":{""content"":true}}]}", @"{""choices"":[{""message"":{""content"":{}}}]}" })
            Reject<IOException>(() => Send(model, new Fake { Response = response }), "missing or malformed text " + response);
    }
}
