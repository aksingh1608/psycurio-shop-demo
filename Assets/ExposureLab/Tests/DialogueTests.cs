using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace PsyCurio.ExposureLab.Tests
{
    public class DialogueTests
    {
        private sealed class FakeHttp : IHttpClient
        {
            public Func<Task<HttpResult>> Respond = () => Task.FromResult(new HttpResult(200, Reply("Morning! Lovely day for shopping.")));
            public string LastBody;
            public IReadOnlyDictionary<string, string> LastHeaders;
            public string LastUrl;

            public Task<HttpResult> PostJsonAsync(string url, IReadOnlyDictionary<string, string> headers, string body,
                CancellationToken cancel)
            {
                LastUrl = url;
                LastHeaders = headers;
                LastBody = body;
                return Respond();
            }
        }

        private static string Reply(string text) =>
            "{\"id\":\"msg_1\",\"type\":\"message\",\"role\":\"assistant\",\"content\":[{\"type\":\"text\",\"text\":\"" + text + "\"}]}";

        private static readonly DialogueContext Hello = new(DialogueEvent.Hello, ShopkeeperManner.Impatient, 2);

        private static DialogueLine Run(FakeHttp http, DialogueContext context, double timeoutSeconds = 2.5) =>
            new AnthropicDialogueProvider(http, "test-key", timeout: TimeSpan.FromSeconds(timeoutSeconds))
                .GetLineAsync(context).GetAwaiter().GetResult();

        [Test]
        public void SystemPrompt_HasMannerAndQueue()
        {
            string prompt = AnthropicDialogueProvider.SystemPrompt(Hello);
            StringAssert.Contains("Impatient", prompt);
            StringAssert.Contains("2 other customers are waiting", prompt);
            StringAssert.Contains("At most 20 words", prompt);
            StringAssert.Contains("English", prompt);
        }

        [Test]
        public void Request_HasNoSessionIdNoSudsAndNoKey()
        {
            var http = new FakeHttp();
            Run(http, Hello);

            string body = http.LastBody.ToLowerInvariant();
            StringAssert.DoesNotContain("session", body);
            StringAssert.DoesNotContain("suds", body);
            StringAssert.DoesNotContain("rating", body);
            StringAssert.DoesNotContain("test-key", body);
            StringAssert.Contains("\"model\":\"claude-haiku-5-5\"", http.LastBody);
        }

        [Test]
        public void Request_UsesMessagesEndpointAndHeaders()
        {
            var http = new FakeHttp();
            Run(http, Hello);

            Assert.AreEqual("https://api.anthropic.com/v1/messages", http.LastUrl);
            Assert.AreEqual("test-key", http.LastHeaders["x-api-key"]);
            Assert.IsTrue(http.LastHeaders.ContainsKey("anthropic-version"));
        }

        [Test]
        public void ItemReaction_NamesTheItem()
        {
            var ctx = new DialogueContext(DialogueEvent.ItemAdded, ShopkeeperManner.Friendly, 0, "Apple");
            StringAssert.Contains("Apple", AnthropicDialogueProvider.UserMessage(ctx));
            StringAssert.Contains("Nobody is waiting", AnthropicDialogueProvider.SystemPrompt(ctx));
        }

        [Test]
        public void Success_GivesAnAiLine()
        {
            DialogueLine line = Run(new FakeHttp(), Hello);
            Assert.AreEqual(DialogueLine.Ai, line.Source);
            Assert.AreEqual("Morning! Lovely day for shopping.", line.Text);
        }

        [Test]
        public void Timeout_FallsBackToTheScriptedLine()
        {
            var http = new FakeHttp { Respond = () => new TaskCompletionSource<HttpResult>().Task };
            DialogueLine line = Run(http, Hello, 0.05);

            Assert.AreEqual(DialogueLine.Script, line.Source);
            Assert.AreEqual(MannerLines.For(ShopkeeperManner.Impatient).Hello, line.Text);
        }

        [Test]
        public void HttpError_FallsBackToTheScriptedLine()
        {
            var http = new FakeHttp { Respond = () => Task.FromResult(new HttpResult(529, "{\"type\":\"error\"}")) };
            Assert.AreEqual(DialogueLine.Script, Run(http, Hello).Source);
        }

        [Test]
        public void Exception_FallsBackToTheScriptedLine()
        {
            var http = new FakeHttp { Respond = () => Task.FromException<HttpResult>(new InvalidOperationException("offline")) };
            Assert.AreEqual(DialogueLine.Script, Run(http, Hello).Source);
        }

        [Test]
        public void EmptyReply_FallsBackToTheScriptedLine()
        {
            var http = new FakeHttp { Respond = () => Task.FromResult(new HttpResult(200, Reply(""))) };
            Assert.AreEqual(DialogueLine.Script, Run(http, Hello).Source);
        }

        [Test]
        public void ScriptedFallback_HasNoItemReaction()
        {
            var http = new FakeHttp { Respond = () => Task.FromResult(new HttpResult(500, "")) };
            DialogueLine line = Run(http, new DialogueContext(DialogueEvent.ItemAdded, ShopkeeperManner.Friendly, 0, "Can"));
            Assert.IsNull(line.Text);
        }

        [Test]
        public void Clamp_KeepsAtMostTwentyWords()
        {
            string longText = string.Join(" ", Enumerable.Range(1, 30).Select(i => "word" + i));
            string clamped = AnthropicDialogueProvider.Clamp(longText);

            Assert.AreEqual(20, clamped.Split(' ').Length);
            StringAssert.EndsWith(".", clamped);
        }

        [Test]
        public void Clamp_RemovesStageDirectionsQuotesAndLineBreaks()
        {
            Assert.AreEqual("Hi there! Next, please.",
                AnthropicDialogueProvider.Clamp("*sighs* \"Hi there!\nNext, please.\""));
        }

        [Test]
        public void ParseText_ReadsTheTextBlocks()
        {
            Assert.AreEqual("Hello!", AnthropicDialogueProvider.ParseText(Reply("Hello!")));
            Assert.IsNull(AnthropicDialogueProvider.ParseText("not json"));
        }

        [Test]
        public void ApiKey_EnvironmentFirstThenFile()
        {
            string Env(string name) => name == ApiKeySource.EnvVar ? " env-key " : null;
            Assert.AreEqual("env-key", ApiKeySource.Find(Env, _ => "file-key", "/home/x"));
            Assert.AreEqual("file-key", ApiKeySource.Find(_ => null, _ => "file-key\n", "/home/x"));
            Assert.IsNull(ApiKeySource.Find(_ => null, _ => null, "/home/x"));
        }
    }
}
